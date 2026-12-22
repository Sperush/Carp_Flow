using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Core
{
    public interface IFeedbackService
    {
        FeedbackRuntimeData RuntimeData { get; }
        BgmStateId CurrentBgmState { get; }
        SoundPackCatalog SoundPackCatalog { get; }
        SoundPackDefinition ActiveSoundPack { get; }
        string ActiveSoundPackId { get; }

        bool IsBgmEnabled { get; }
        bool IsSfxEnabled { get; }
        bool IsHapticsEnabled { get; }
        float BgmVolume { get; }
        float SfxVolume { get; }

        void SetBgmEnabled(bool enabled);
        void SetSfxEnabled(bool enabled);
        void SetHapticsEnabled(bool enabled);
        void SetBgmVolume(float volume01);
        void SetSfxVolume(float volume01);

        bool IsSoundPackUnlocked(string packId);
        bool UnlockSoundPack(string packId);
        bool SwitchSoundPack(string packId, bool persistToSave = true, bool immediateBgmSwap = false);
        void ResetToDefaultSoundPack();

        void Play(FeedbackId id);
        void Play(FeedbackId id, in FeedbackContext context);
        void PlayByKey(string eventKey, in FeedbackContext context = default);
        void PlayDelayed(FeedbackId id, float delaySec, in FeedbackContext context = default);
        void StopFeedback(FeedbackId id);

        void SetBgmState(BgmStateId state, bool immediate = false);
        void SetFocusMode(bool focused);
        void SetFastSpeedMode(bool fast);
        void SetDangerOverlay(int dangerLevel, float loseProgress);
        void SetRitualDuck(bool active);
    }

    /// <summary>
    /// Unified, Event-Driven Core Audio &amp; Haptics Engine.
    /// Synchronizes Pooled SFX Channels (Priority 1-5 voice stealing, &lt; 40ms anti-spam throttling,
    /// automatic pitch/volume jitter, harmonic stagger), Adaptive Multi-Deck BGM (crossfade, LPF,
    /// Priority 1 multi-tier sidechain ducking), and <see cref="HapticService"/> in zero-GC runtime loops.
    /// </summary>
    public sealed class FeedbackService : MonoBehaviour, IFeedbackService
    {
        private struct PooledVoice
        {
            public AudioSource Source;
            public FeedbackId ActiveId;
            public SoundPriority Priority;
            public float StartUnscaledTime;
            public bool IsChoking;
            public float ChokeFadeSpeed;
        }

        private struct ScheduledTrigger
        {
            public bool Active;
            public FeedbackId Id;
            public FeedbackContext Context;
            public float FireUnscaledTime;
            public bool BypassStagger;
        }

        private enum DuckStage
        {
            Idle = 0,
            Attack = 1,
            Hold = 2,
            Release = 3,
        }

        private FeedbackConfig _feedbackConfig;
        private AudioCatalog _legacyCatalog;
        private SoundPackCatalog _soundPackCatalog;
        private SoundPackDefinition _activeSoundPack;
        private FeedbackRuntimeData _data;
        private SaveService _save;
        private HapticService _haptics;

        // SFX Pool & Anti-Spam / Headroom State
        private PooledVoice[] _voices = Array.Empty<PooledVoice>();
        private int _voiceRoundRobin;
        private readonly Dictionary<FeedbackId, float> _lastPlayTime = new(64);
        private ScheduledTrigger[] _scheduledQueue = Array.Empty<ScheduledTrigger>();
        private float[] _headroomTimestamps = Array.Empty<float>();
        private int _headroomHead;
        private int _headroomCount;

        // BGM Dual-Deck + Synced Stems + LowPass Filter Rig
        private AudioSource _deckA;
        private AudioSource _deckB;
        private AudioLowPassFilter _lpfA;
        private AudioLowPassFilter _lpfB;
        private AudioSource _climaxStem;
        private AudioSource _dangerStem;
        private bool _activeIsDeckA = true;

        private BgmStateId _currentBgmState = BgmStateId.None;
        private float _deckATargetVol;
        private float _deckBTargetVol;
        private float _deckAFadeSpeed = 2f;
        private float _deckBFadeSpeed = 2f;
        private float _pendingDeckFadeInTimer;
        private float _pendingDeckTargetVol;
        private float _pendingDeckFadeInSpeed = 2f;

        private float _climaxStemTargetVol;
        private float _climaxStemFadeSpeed = 2f;
        private float _dangerStemTargetVol;
        private float _dangerStemFadeSpeed = 2f;

        private float _baseLpfCutoffHz = 22000f;
        private float _currentLpfCutoffHz = 22000f;
        private bool _focusMode;
        private bool _fastSpeedMode;
        private bool _ritualDuckActive;
        private int _dangerLevel;
        private bool _appPaused;

        // Sidechain Ducking Envelope State
        private DuckStage _duckStage = DuckStage.Idle;
        private float _currentDuckMultiplier = 1f;
        private float _duckTargetMultiplier = 1f;
        private float _duckAttackDuration = 0.05f;
        private float _duckHoldRemaining;
        private float _duckReleaseDuration = 0.45f;
        private float _lastTonalPlayUnscaledTime = -10f;
        private float _sfxBurstDuckHoldRemaining;
        private float _sfxBurstDuckCurrent = 1f;

        public FeedbackRuntimeData RuntimeData => _data;
        public BgmStateId CurrentBgmState => _currentBgmState;
        public SoundPackCatalog SoundPackCatalog => _soundPackCatalog;
        public SoundPackDefinition ActiveSoundPack => _activeSoundPack;
        public string ActiveSoundPackId => _activeSoundPack != null ? _activeSoundPack.packId : string.Empty;

        public bool IsBgmEnabled => _save?.Data == null || _save.Data.music;
        public bool IsSfxEnabled => _save?.Data == null || _save.Data.sound;
        public bool IsHapticsEnabled => _save?.Data == null || _save.Data.haptic;
        public float BgmVolume => _save?.Data != null ? Mathf.Clamp01(_save.Data.musicVolume) : 1f;
        public float SfxVolume => _save?.Data != null ? Mathf.Clamp01(_save.Data.sfxVolume) : 1f;

        public void Init(
            FeedbackConfig feedbackConfig,
            AudioCatalog legacyCatalog,
            SaveService save,
            SoundPackCatalog soundPackCatalog = null,
            IHapticDriver customHapticDriver = null)
        {
            _feedbackConfig = feedbackConfig;
            _legacyCatalog = legacyCatalog;
            _save = save;
            _soundPackCatalog = soundPackCatalog;
            _activeSoundPack = ResolveInitialSoundPack();

            RebuildRuntimeData();
            _haptics = new HapticService(this, _data.Haptics, customHapticDriver);

            PreallocateTables();
            BuildSfxPool();
            BuildBgmRig();
            SyncSettingsFromSave();
        }

        private SoundPackDefinition ResolveInitialSoundPack()
        {
            if (_soundPackCatalog == null) return null;
            string desiredId = _soundPackCatalog.forceCatalogDefaultAtRuntime
                ? _soundPackCatalog.defaultPackId
                : (!string.IsNullOrEmpty(_save?.Data?.soundPackId) ? _save.Data.soundPackId : _soundPackCatalog.defaultPackId);
            return _soundPackCatalog.Get(desiredId);
        }

        private void RebuildRuntimeData()
        {
            _data = _feedbackConfig != null
                ? _feedbackConfig.BuildRuntimeData(_legacyCatalog, _activeSoundPack)
                : new FeedbackRuntimeData(null, null, null, null, null, null, null, null, null, _legacyCatalog);
        }

        public bool IsSoundPackUnlocked(string packId)
        {
            if (string.IsNullOrEmpty(packId) || _soundPackCatalog == null) return false;
            var pack = _soundPackCatalog.Get(packId);
            if (pack == null) return false;
            if (pack.unlockedByDefault) return true;
            var unlocked = _save?.Data?.unlockedSoundPackIds;
            if (unlocked == null) return false;
            for (int i = 0; i < unlocked.Count; i++)
            {
                if (string.Equals(unlocked[i], pack.packId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool UnlockSoundPack(string packId)
        {
            if (string.IsNullOrEmpty(packId) || _save?.Data == null) return false;
            var pack = _soundPackCatalog != null ? _soundPackCatalog.Get(packId) : null;
            string canonicalId = pack != null ? pack.packId : packId;
            _save.Data.unlockedSoundPackIds ??= new List<string>();
            for (int i = 0; i < _save.Data.unlockedSoundPackIds.Count; i++)
            {
                if (string.Equals(_save.Data.unlockedSoundPackIds[i], canonicalId, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
            _save.Data.unlockedSoundPackIds.Add(canonicalId);
            _save.Save();
            return true;
        }

        public bool SwitchSoundPack(string packId, bool persistToSave = true, bool immediateBgmSwap = false)
        {
            if (_soundPackCatalog == null) return false;
            var target = _soundPackCatalog.Get(packId);
            if (target == null) return false;

            bool changed = !ReferenceEquals(_activeSoundPack, target) ||
                           !string.Equals(ActiveSoundPackId, target.packId, StringComparison.OrdinalIgnoreCase);

            _activeSoundPack = target;
            if (persistToSave && _save?.Data != null && !_soundPackCatalog.forceCatalogDefaultAtRuntime)
            {
                _save.Data.soundPackId = target.packId;
                _save.Save();
            }

            if (!changed && _data != null) return true;

            RebuildRuntimeData();
            if (_currentBgmState != BgmStateId.None)
            {
                ApplyBgmState(_currentBgmState, immediateBgmSwap, forceTransition: true);
            }

            EventBus<SoundPackChangedEvent>.Raise(new SoundPackChangedEvent { packId = target.packId });
            return true;
        }

        public void ResetToDefaultSoundPack()
        {
            string defaultId = (_soundPackCatalog != null && !string.IsNullOrEmpty(_soundPackCatalog.defaultPackId))
                ? _soundPackCatalog.defaultPackId
                : "zen_classic";
            SwitchSoundPack(defaultId, persistToSave: true, immediateBgmSwap: true);
        }

        private void PreallocateTables()
        {
            _lastPlayTime.Clear();
            var allIds = (FeedbackId[])Enum.GetValues(typeof(FeedbackId));
            for (int i = 0; i < allIds.Length; i++)
                _lastPlayTime[allIds[i]] = -100f;

            _scheduledQueue = new ScheduledTrigger[24];
            _headroomTimestamps = new float[32];
            _headroomHead = 0;
            _headroomCount = 0;
        }

        private void BuildSfxPool()
        {
            int poolSize = Mathf.Clamp(_data.Mixer.sfxPoolSize, 8, 48);
            _voices = new PooledVoice[poolSize];

            var poolRoot = new GameObject("[SFX Pool]");
            poolRoot.transform.SetParent(transform, false);

            for (int i = 0; i < poolSize; i++)
            {
                var chGo = new GameObject($"SfxChannel_{i:00}");
                chGo.transform.SetParent(poolRoot.transform, false);
                var src = chGo.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;

                _voices[i] = new PooledVoice
                {
                    Source = src,
                    ActiveId = FeedbackId.None,
                    Priority = SoundPriority.P5_Ambient,
                    StartUnscaledTime = -100f,
                };
            }
        }

        private void BuildBgmRig()
        {
            var bgmRoot = new GameObject("[BGM Rig]");
            bgmRoot.transform.SetParent(transform, false);

            (_deckA, _lpfA) = CreateFilteredBgmDeck(bgmRoot.transform, "BGM_DeckA");
            (_deckB, _lpfB) = CreateFilteredBgmDeck(bgmRoot.transform, "BGM_DeckB");
            _climaxStem = CreateStemSource(bgmRoot.transform, "BGM_StemClimax");
            _dangerStem = CreateStemSource(bgmRoot.transform, "BGM_StemDanger");

            _baseLpfCutoffHz = _data.Mixer.normalLowPassCutoffHz;
            _currentLpfCutoffHz = _baseLpfCutoffHz;
        }

        private static (AudioSource, AudioLowPassFilter) CreateFilteredBgmDeck(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0f;

            var lpf = go.AddComponent<AudioLowPassFilter>();
            lpf.cutoffFrequency = 22000f;
            lpf.lowpassResonanceQ = 1f;
            lpf.enabled = false;
            return (src, lpf);
        }

        private static AudioSource CreateStemSource(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        // ------------------------------------------------------------------
        // User Settings Persistence API
        // ------------------------------------------------------------------

        public void SyncSettingsFromSave()
        {
            if (_deckA == null) return;
            bool bgmOn = IsBgmEnabled;
            bool sfxOn = IsSfxEnabled;
            bool hapOn = IsHapticsEnabled;

            _deckA.mute = !bgmOn;
            _deckB.mute = !bgmOn;
            _climaxStem.mute = !bgmOn;
            _dangerStem.mute = !bgmOn;

            if (!sfxOn)
            {
                StopAllSfxVoices();
            }

            _haptics?.SetEnabled(hapOn);
        }

        public void SetBgmEnabled(bool enabled)
        {
            if (_save?.Data == null || _save.Data.music == enabled) return;
            _save.Data.music = enabled;
            _save.Save();
            SyncSettingsFromSave();
            EventBus<SettingsChangedEvent>.Raise(default);
        }

        public void SetSfxEnabled(bool enabled)
        {
            if (_save?.Data == null || _save.Data.sound == enabled) return;
            _save.Data.sound = enabled;
            _save.Save();
            SyncSettingsFromSave();
            EventBus<SettingsChangedEvent>.Raise(default);
        }

        public void SetHapticsEnabled(bool enabled)
        {
            if (_save?.Data == null || _save.Data.haptic == enabled) return;
            _save.Data.haptic = enabled;
            _save.Save();
            SyncSettingsFromSave();
            if (enabled)
            {
                // Play immediate tactile confirmation pulse when user turns Haptics ON
                var confirmCtx = FeedbackContext.WithToggle(true);
                confirmCtx.SuppressSfx = true;
                Play(FeedbackId.UI_TOGGLE_SWITCH, confirmCtx);
            }
            EventBus<SettingsChangedEvent>.Raise(default);
        }

        public void SetBgmVolume(float volume01)
        {
            if (_save?.Data == null) return;
            float clamped = Mathf.Clamp01(volume01);
            if (Mathf.Approximately(_save.Data.musicVolume, clamped)) return;
            _save.Data.musicVolume = clamped;
            _save.Save();
            EventBus<SettingsChangedEvent>.Raise(default);
        }

        public void SetSfxVolume(float volume01)
        {
            if (_save?.Data == null) return;
            float clamped = Mathf.Clamp01(volume01);
            if (Mathf.Approximately(_save.Data.sfxVolume, clamped)) return;
            _save.Data.sfxVolume = clamped;
            _save.Save();
            EventBus<SettingsChangedEvent>.Raise(default);
        }

        public void NotifyApplicationPaused(bool paused)
        {
            _appPaused = paused;
            if (paused)
            {
                _haptics?.StopAll();
            }
        }

        // ------------------------------------------------------------------
        // Unified SFX + Haptics Playback API
        // ------------------------------------------------------------------

        public void Play(FeedbackId id) => PlayInternal(id, FeedbackContext.Default, bypassStagger: false);

        public void Play(FeedbackId id, in FeedbackContext context) => PlayInternal(id, context, bypassStagger: false);

        public void PlayByKey(string eventKey, in FeedbackContext context = default)
        {
            if (_data != null && _data.TryResolveKey(eventKey, out var resolved))
                PlayInternal(resolved, context, bypassStagger: false);
        }

        public void PlayDelayed(FeedbackId id, float delaySec, in FeedbackContext context = default)
        {
            if (id == FeedbackId.None) return;
            if (delaySec <= 0.001f)
            {
                PlayInternal(id, context, bypassStagger: false);
                return;
            }
            EnqueueDelayed(id, delaySec, context, bypassStagger: true);
        }

        public void PlayLegacySfx(SfxId sfxId, float pitch = 1f)
        {
            if (_data == null || !_data.TryMapLegacySfx(sfxId, out var fbId)) return;
            var ctx = new FeedbackContext
            {
                PitchMultiplier = pitch,
                VolumeMultiplier = 1f,
                SuppressHaptic = true, // Legacy Sfx.Play only played audio; Haptics.Play handled haptics separately
            };
            PlayInternal(fbId, ctx, bypassStagger: false);
        }

        public void PlayLegacyMusic(MusicId musicId)
        {
            if (_data == null) return;
            if (musicId == MusicId.None)
            {
                FadeOutAllBgm(0.25f);
                _currentBgmState = BgmStateId.None;
                return;
            }
            if (_data.TryMapLegacyMusic(musicId, out var stateId))
                SetBgmState(stateId);
        }

        public void PlayLegacyHaptic(HapticKind kind)
        {
            if (_appPaused || !IsHapticsEnabled) return;
            _haptics?.TriggerLegacyPreset(kind, _data);
        }

        public void StopAllHaptics() => _haptics?.StopAll();

        public void StopFeedback(FeedbackId id)
        {
            if (id == FeedbackId.None) return;

            for (int i = 0; i < _scheduledQueue.Length; i++)
            {
                if (_scheduledQueue[i].Active && _scheduledQueue[i].Id == id)
                    _scheduledQueue[i].Active = false;
            }

            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].ActiveId == id && _voices[i].Source != null && _voices[i].Source.isPlaying)
                {
                    _voices[i].Source.Stop();
                    _voices[i].ActiveId = FeedbackId.None;
                }
            }

            _haptics?.CancelCue(id);
        }

        private void StopAllSfxVoices()
        {
            for (int i = 0; i < _scheduledQueue.Length; i++)
                _scheduledQueue[i].Active = false;

            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].Source != null && _voices[i].Source.isPlaying)
                {
                    _voices[i].Source.Stop();
                    _voices[i].ActiveId = FeedbackId.None;
                }
            }
        }

        private void PlayInternal(FeedbackId id, in FeedbackContext ctx, bool bypassStagger)
        {
            if (id == FeedbackId.None || _data == null || _appPaused) return;
            if (!_data.TryGetEvent(id, out var entry) || entry == null) return;

            float now = Time.unscaledTime;

            // 1. Data-driven Harmonic Stagger (prevents simultaneous chord collisions like DragonAscend + TaskComplete)
            if (!bypassStagger && _data.TryGetStaggerRules(id, out var staggerRules))
            {
                for (int i = 0; i < staggerRules.Count; i++)
                {
                    var rule = staggerRules[i];
                    if (_lastPlayTime.TryGetValue(rule.recentTriggerId, out float recentTime) &&
                        now - recentTime >= 0f &&
                        now - recentTime < rule.withinWindowSec)
                    {
                        EnqueueDelayed(id, rule.delaySec, ctx, bypassStagger: true);
                        return;
                    }
                }
            }

            // 1b. Global Tonal Bus Inter-Onset Stagger (prevents same-frame melodic dissonance across tonal events)
            bool isTonal = IsTonalBusEvent(id);
            if (!bypassStagger && isTonal && _data.Mixer.tonalBusMinGapSec > 0.001f)
            {
                float minNext = _lastTonalPlayUnscaledTime + _data.Mixer.tonalBusMinGapSec;
                if (now < minNext && (minNext - now) <= 0.25f)
                {
                    _lastTonalPlayUnscaledTime = minNext;
                    EnqueueDelayed(id, minNext - now, ctx, bypassStagger: true);
                    return;
                }
            }

            // 2. Cooldown / Throttling (< 40ms rapid combo anti-spam floor)
            float minFloor = entry.enforceAntiSpamFloor ? _data.Mixer.minComboCooldownSec : 0f;
            float effectiveCooldown = Mathf.Max(minFloor, entry.cooldownSec);
            if (_lastPlayTime.TryGetValue(id, out float prevTime) && now - prevTime < effectiveCooldown)
                return;

            _lastPlayTime[id] = now;
            if (isTonal)
                _lastTonalPlayUnscaledTime = Mathf.Max(_lastTonalPlayUnscaledTime, now);

            SoundPriority effectivePriority = ResolveEffectivePriority(id, entry.priority, ctx);

            // 3. Synchronized SFX Channel Dispatch
            if (!ctx.SuppressSfx && IsSfxEnabled && entry.clips != null && entry.clips.Length > 0)
            {
                DispatchPooledSfx(entry, effectivePriority, ctx, now);
            }

            // 4. Synchronized Haptic Cue Dispatch
            if (!ctx.SuppressHaptic && IsHapticsEnabled && entry.haptic != null && entry.haptic.enabled)
            {
                DispatchSynchronizedHaptic(id, effectivePriority, entry.haptic, ctx);
            }
        }

        private SoundPriority ResolveEffectivePriority(FeedbackId id, SoundPriority basePriority, in FeedbackContext ctx)
        {
            if (id == FeedbackId.SFX_COMBO_ASCEND_CHAIN &&
                ctx.StepIndex + 1 >= _data.Haptics.comboDoubleTapThreshold &&
                basePriority > SoundPriority.P2_High)
            {
                return SoundPriority.P2_High;
            }
            return basePriority;
        }

        private void DispatchPooledSfx(FeedbackEntry entry, SoundPriority priority, in FeedbackContext ctx, float now)
        {
            int activeSame = 0;
            int oldestSameIdx = -1;
            float oldestSameStart = float.MaxValue;
            int totalActive = 0;

            for (int i = 0; i < _voices.Length; i++)
            {
                ref var v = ref _voices[i];
                if (!v.Source.isPlaying || v.IsChoking)
                    continue;

                totalActive++;
                if (v.ActiveId == entry.id)
                {
                    activeSame++;
                    if (v.StartUnscaledTime < oldestSameStart)
                    {
                        oldestSameStart = v.StartUnscaledTime;
                        oldestSameIdx = i;
                    }
                }
            }

            if (activeSame >= Mathf.Max(1, entry.maxConcurrentVoices))
            {
                if (oldestSameIdx >= 0)
                {
                    StartVoiceChoke(oldestSameIdx);
                    activeSame--;
                    totalActive--;
                }
                else
                {
                    return;
                }
            }

            int maxTotal = _data.Mixer.maxTotalActiveSfx;
            if (maxTotal > 0 && totalActive >= maxTotal)
            {
                int chokeIdx = FindVoiceToChoke(priority, (int)entry.id);
                if (chokeIdx < 0)
                    return;
                StartVoiceChoke(chokeIdx);
            }

            int channelIdx = AcquireVoiceChannel(priority);
            if (channelIdx < 0) return;

            var clip = entry.clips.Length == 1
                ? entry.clips[0]
                : entry.clips[UnityEngine.Random.Range(0, entry.clips.Length)];
            if (clip == null) return;

            // Compute Auto-Headroom + Progressive Polyphony Attenuation
            PruneHeadroomWindow(now);
            float headroom = priority == SoundPriority.P1_Critical
                ? 1f
                : 1f / (1f + _data.Mixer.headroomScalePerVoice * _headroomCount);
            RecordHeadroomTimestamp(now);

            float polyScale = 1f;
            if (activeSame + 1 >= _data.Mixer.progressiveAttenuationStartVoice)
            {
                int extra = activeSame + 1 - _data.Mixer.progressiveAttenuationStartVoice;
                polyScale = Mathf.Pow(_data.Mixer.progressiveVoiceScaleFactor, extra + 1);
            }

            float ctxVol = ctx.VolumeMultiplier > 0f ? ctx.VolumeMultiplier : 1f;
            float volJitter = entry.volumeJitter > 0f
                ? 1f + UnityEngine.Random.Range(-entry.volumeJitter, entry.volumeJitter)
                : 1f;
            float finalVolume = Mathf.Clamp01(entry.volume * SfxVolume * ctxVol * volJitter * headroom * polyScale);

            float scalePitch = EvaluatePitchScaleMode(entry, ctx);
            float ctxPitch = ctx.PitchMultiplier > 0f ? ctx.PitchMultiplier : 1f;
            float jitterOffset = entry.pitchJitter > 0f
                ? UnityEngine.Random.Range(-entry.pitchJitter, entry.pitchJitter)
                : 0f;
            float finalPitch = Mathf.Clamp(
                entry.basePitch * scalePitch * ctxPitch + jitterOffset,
                _data.Mixer.minPitchClamp,
                _data.Mixer.maxPitchClamp);

            ref var voice = ref _voices[channelIdx];
            voice.Source.Stop();
            voice.Source.clip = clip;
            voice.Source.volume = finalVolume;
            voice.Source.pitch = finalPitch;
            voice.Source.Play();

            voice.ActiveId = entry.id;
            voice.Priority = priority;
            voice.StartUnscaledTime = now;
            voice.IsChoking = false;
            voice.ChokeFadeSpeed = 0f;

            // 5. Priority 1, Multi-Tier BGM Ducking & Subtle SFX-Burst Ducking
            if (priority <= SoundPriority.P3_Medium && _data.Mixer.sfxBurstBgmDuckHoldSec > 0f)
                _sfxBurstDuckHoldRemaining = Mathf.Max(_sfxBurstDuckHoldRemaining, _data.Mixer.sfxBurstBgmDuckHoldSec);

            DuckingTier duckTier = entry.duckingTier;
            if (priority == SoundPriority.P1_Critical && duckTier < DuckingTier.TierA_DeepHero)
                duckTier = DuckingTier.TierA_DeepHero;

            if (duckTier >= DuckingTier.TierB_MusicalAccent)
                TriggerBgmDuck(duckTier);
        }

        private float EvaluatePitchScaleMode(FeedbackEntry entry, in FeedbackContext ctx)
        {
            var m = _data.Mixer;
            switch (entry.pitchScaleMode)
            {
                case PitchScaleMode.PentatonicCombo:
                    if (m.pentatonicScaleRatios == null || m.pentatonicScaleRatios.Length == 0) return 1f;
                    return m.pentatonicScaleRatios[Mathf.Clamp(ctx.StepIndex, 0, m.pentatonicScaleRatios.Length - 1)];

                case PitchScaleMode.MajorTriadStep:
                    if (m.majorTriadRatios == null || m.majorTriadRatios.Length == 0) return 1f;
                    return m.majorTriadRatios[Mathf.Clamp(ctx.StepIndex, 0, m.majorTriadRatios.Length - 1)];

                case PitchScaleMode.LinearStep:
                    float step = entry.pitchStepAmount > 0f ? entry.pitchStepAmount : m.linearPitchStep;
                    float offset = Mathf.Clamp(ctx.StepIndex * step, -m.linearPitchMaxOffset, m.linearPitchMaxOffset);
                    return 1f + offset;

                case PitchScaleMode.InverseLinearStep:
                    return Mathf.Lerp(m.inverseLinearMaxPitch, m.inverseLinearMinPitch, Mathf.Clamp01(ctx.NormalizedProgress));

                case PitchScaleMode.StateTogglePair:
                    if (!ctx.HasToggleState) return 1f;
                    if (entry.id == FeedbackId.UI_SPEED_TOGGLE)
                        return ctx.ToggleOn ? m.fastSpeedTogglePitch : m.normalSpeedTogglePitch;
                    return ctx.ToggleOn ? m.toggleOnPitch : m.toggleOffPitch;

                case PitchScaleMode.DirectionPair:
                    if (ctx.DirectionSign == 0) return 1f;
                    return ctx.DirectionSign > 0 ? m.directionPositivePitch : m.directionNegativePitch;

                default:
                    return 1f;
            }
        }

        private void DispatchSynchronizedHaptic(FeedbackId id, SoundPriority priority, HapticCueConfig cue, in FeedbackContext ctx)
        {
            var h = _data.Haptics;

            // Dynamic escalation for Pentatonic Ascend Combo (Tier 1-2 -> Tier 3-4 -> Tier 5+ Double-Tap)
            if (id == FeedbackId.SFX_COMBO_ASCEND_CHAIN)
            {
                int comboOneBased = ctx.StepIndex + 1;
                if (comboOneBased >= h.comboDoubleTapThreshold && h.comboHighPattern != null && h.comboHighPattern.Length > 0)
                {
                    _haptics.TriggerCue(id, SoundPriority.P2_High, cue, patternOverride: h.comboHighPattern);
                    return;
                }
                if (comboOneBased >= h.comboMidTierThreshold)
                {
                    _haptics.TriggerCue(id, priority, cue, h.comboMidIntensity, h.comboMidSharpness, h.comboMidDurationMs);
                    return;
                }
            }
            // Dynamic Star Stamp escalation (Star 1 -> Star 2 -> Star 3)
            else if (id == FeedbackId.SFX_RESULT_STAR_HIT)
            {
                int idx = Mathf.Max(0, ctx.StepIndex);
                float sInt = h.starHitIntensities != null && h.starHitIntensities.Length > 0
                    ? h.starHitIntensities[Mathf.Clamp(idx, 0, h.starHitIntensities.Length - 1)]
                    : cue.intensity;
                float sSharp = h.starHitSharpnesses != null && h.starHitSharpnesses.Length > 0
                    ? h.starHitSharpnesses[Mathf.Clamp(idx, 0, h.starHitSharpnesses.Length - 1)]
                    : cue.sharpness;
                int sDur = h.starHitDurationsMs != null && h.starHitDurationsMs.Length > 0
                    ? h.starHitDurationsMs[Mathf.Clamp(idx, 0, h.starHitDurationsMs.Length - 1)]
                    : cue.durationMs;
                _haptics.TriggerCue(id, priority, cue, sInt, sSharp, sDur);
                return;
            }
            // Toggle ON vs OFF tactile distinction
            else if (id == FeedbackId.UI_TOGGLE_SWITCH && ctx.HasToggleState)
            {
                if (ctx.ToggleOn)
                    _haptics.TriggerCue(id, priority, cue, h.toggleOnIntensity, h.toggleOnSharpness, h.toggleOnDurationMs);
                else
                    _haptics.TriggerCue(id, priority, cue, h.toggleOffIntensity, h.toggleOffSharpness, h.toggleOffDurationMs);
                return;
            }
            // Speed Toggle 1x uses single soft tap instead of 2x double-shift
            else if (id == FeedbackId.UI_SPEED_TOGGLE && ctx.HasToggleState && !ctx.ToggleOn)
            {
                _haptics.TriggerCue(id, priority, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Selection,
                    intensity = 0.30f,
                    sharpness = 0.40f,
                    durationMs = 20,
                    pattern = Array.Empty<HapticPulseStep>(),
                });
                return;
            }

            _haptics.TriggerCue(id, priority, cue);
        }

        private int AcquireVoiceChannel(SoundPriority incomingPriority)
        {
            int len = _voices.Length;
            for (int i = 0; i < len; i++)
            {
                int idx = (_voiceRoundRobin + i) % len;
                if (!_voices[idx].Source.isPlaying)
                {
                    _voiceRoundRobin = (idx + 1) % len;
                    return idx;
                }
            }

            // Second preference: reuse a voice already choking out with the lowest remaining gain
            int chokingVictim = -1;
            float lowestVol = float.MaxValue;
            for (int i = 0; i < len; i++)
            {
                int idx = (_voiceRoundRobin + i) % len;
                if (_voices[idx].IsChoking && _voices[idx].Source.volume < lowestVol)
                {
                    lowestVol = _voices[idx].Source.volume;
                    chokingVictim = idx;
                }
            }

            if (chokingVictim >= 0)
            {
                _voiceRoundRobin = (chokingVictim + 1) % len;
                return chokingVictim;
            }

            // Pool full: find lowest-priority voice (highest numeric SoundPriority, oldest StartUnscaledTime)
            int victim = -1;
            int victimPrio = (int)incomingPriority;
            float oldestStart = float.MaxValue;

            for (int i = 0; i < len; i++)
            {
                int idx = (_voiceRoundRobin + i) % len;
                int p = (int)_voices[idx].Priority;

                // Never steal a P1_Critical voice unless incoming is also P1_Critical and older
                if (_voices[idx].Priority == SoundPriority.P1_Critical && incomingPriority != SoundPriority.P1_Critical)
                    continue;

                if (p > victimPrio || (p == victimPrio && _voices[idx].StartUnscaledTime < oldestStart))
                {
                    victimPrio = p;
                    oldestStart = _voices[idx].StartUnscaledTime;
                    victim = idx;
                }
            }

            if (victim >= 0)
                _voiceRoundRobin = (victim + 1) % len;

            return victim;
        }

        private static bool IsTonalBusEvent(FeedbackId id)
        {
            return id == FeedbackId.SFX_COMBO_ASCEND_CHAIN
                || id == FeedbackId.SFX_COMBO_PEARL_CHARGE
                || id == FeedbackId.SFX_MECH_SCHOOL_CHAIN
                || id == FeedbackId.SFX_CORE_DRAGON_ASCEND
                || id == FeedbackId.SFX_CORE_TASK_COMPLETE
                || id == FeedbackId.SFX_CORE_FISH_TO_GATE
                || id == FeedbackId.SFX_META_COIN_FLY_LAND;
        }

        private int FindVoiceToChoke(SoundPriority incomingPriority, int incomingId)
        {
            int victim = -1;
            int victimPrio = (int)incomingPriority;
            float oldestStart = float.MaxValue;

            for (int i = 0; i < _voices.Length; i++)
            {
                ref var v = ref _voices[i];
                if (!v.Source.isPlaying || v.IsChoking)
                    continue;

                int p = (int)v.Priority;
                if (v.Priority == SoundPriority.P1_Critical && incomingPriority != SoundPriority.P1_Critical)
                    continue;

                if (p > victimPrio || (p == victimPrio && v.StartUnscaledTime < oldestStart))
                {
                    victimPrio = p;
                    oldestStart = v.StartUnscaledTime;
                    victim = i;
                }
            }

            return victim;
        }

        private void StartVoiceChoke(int idx)
        {
            if (idx < 0 || idx >= _voices.Length) return;
            ref var v = ref _voices[idx];
            if (!v.Source.isPlaying || v.IsChoking) return;
            float fadeSec = Mathf.Max(0.008f, _data != null ? _data.Mixer.voiceChokeFadeSec : 0.016f);
            v.IsChoking = true;
            v.ChokeFadeSpeed = Mathf.Max(0.02f, v.Source.volume) / fadeSec;
        }

        private void TickVoiceChokes(float dt)
        {
            for (int i = 0; i < _voices.Length; i++)
            {
                ref var v = ref _voices[i];
                if (!v.IsChoking) continue;
                if (!v.Source.isPlaying)
                {
                    v.IsChoking = false;
                    v.ChokeFadeSpeed = 0f;
                    continue;
                }

                float nextVol = v.Source.volume - v.ChokeFadeSpeed * dt;
                if (nextVol <= 0.001f)
                {
                    v.Source.Stop();
                    v.Source.volume = 0f;
                    v.IsChoking = false;
                    v.ChokeFadeSpeed = 0f;
                }
                else
                {
                    v.Source.volume = nextVol;
                }
            }
        }

        private void EnqueueDelayed(FeedbackId id, float delaySec, in FeedbackContext ctx, bool bypassStagger)
        {
            float fireAt = Time.unscaledTime + Mathf.Max(0.005f, delaySec);
            for (int i = 0; i < _scheduledQueue.Length; i++)
            {
                if (!_scheduledQueue[i].Active)
                {
                    _scheduledQueue[i] = new ScheduledTrigger
                    {
                        Active = true,
                        Id = id,
                        Context = ctx,
                        FireUnscaledTime = fireAt,
                        BypassStagger = bypassStagger,
                    };
                    return;
                }
            }
        }

        // ------------------------------------------------------------------
        // Adaptive BGM Crossfade, Stems, LPF & Ducking Engine
        // ------------------------------------------------------------------

        public void SetBgmState(BgmStateId state, bool immediate = false)
        {
            ApplyBgmState(state, immediate, forceTransition: false);
        }

        private void ApplyBgmState(BgmStateId state, bool immediate, bool forceTransition)
        {
            if (_data == null || _deckA == null) return;
            if (state == BgmStateId.None)
            {
                FadeOutAllBgm(immediate ? 0.01f : 0.3f);
                _currentBgmState = BgmStateId.None;
                return;
            }

            if (_currentBgmState == state && !immediate && !forceTransition) return;
            if (!_data.TryGetBgmState(state, out var cfg) || cfg == null) return;

            _currentBgmState = state;
            AudioSource currentDeck = _activeIsDeckA ? _deckA : _deckB;
            AudioSource standbyDeck = _activeIsDeckA ? _deckB : _deckA;

            float outSec = immediate ? 0.01f : Mathf.Max(0.02f, cfg.crossfadeOutSec);
            float inSec = immediate ? 0.01f : Mathf.Max(0.02f, cfg.crossfadeInSec);

            // Same underlying main clip -> stay phase-locked on current deck and smoothly morph volume/stems/LPF!
            if (currentDeck.isPlaying && currentDeck.clip == cfg.mainClip && cfg.mainClip != null)
            {
                _pendingDeckFadeInTimer = 0f;
                if (_activeIsDeckA)
                {
                    _deckATargetVol = cfg.volume;
                    _deckAFadeSpeed = ComputeFadeSpeed(_deckA.volume, cfg.volume, inSec);
                    _deckBTargetVol = 0f;
                    _deckBFadeSpeed = ComputeFadeSpeed(_deckB.volume, 0f, outSec);
                }
                else
                {
                    _deckBTargetVol = cfg.volume;
                    _deckBFadeSpeed = ComputeFadeSpeed(_deckB.volume, cfg.volume, inSec);
                    _deckATargetVol = 0f;
                    _deckAFadeSpeed = ComputeFadeSpeed(_deckA.volume, 0f, outSec);
                }
            }
            else
            {
                // Horizontal crossfade onto standby deck
                if (_activeIsDeckA)
                {
                    _deckATargetVol = 0f;
                    _deckAFadeSpeed = ComputeFadeSpeed(_deckA.volume, 0f, outSec);
                }
                else
                {
                    _deckBTargetVol = 0f;
                    _deckBFadeSpeed = ComputeFadeSpeed(_deckB.volume, 0f, outSec);
                }

                _activeIsDeckA = !_activeIsDeckA;
                int syncedSample = 0;
                if (currentDeck != null && currentDeck.isPlaying && currentDeck.clip != null &&
                    cfg.mainClip != null && cfg.mainClip.samples > 0 &&
                    cfg.mainClip.samples == currentDeck.clip.samples)
                {
                    syncedSample = currentDeck.timeSamples % cfg.mainClip.samples;
                }

                standbyDeck.clip = cfg.mainClip;
                standbyDeck.volume = 0f;

                if (cfg.mainClip != null)
                {
                    if (!immediate && cfg.fadeInDelaySec > 0.01f)
                    {
                        _pendingDeckFadeInTimer = cfg.fadeInDelaySec;
                        _pendingDeckTargetVol = cfg.volume;
                        _pendingDeckFadeInSpeed = ComputeFadeSpeed(0f, cfg.volume, inSec);
                        if (_activeIsDeckA) _deckATargetVol = 0f;
                        else _deckBTargetVol = 0f;
                    }
                    else
                    {
                        _pendingDeckFadeInTimer = 0f;
                        standbyDeck.timeSamples = syncedSample;
                        standbyDeck.Play();
                        if (_activeIsDeckA)
                        {
                            _deckATargetVol = cfg.volume;
                            _deckAFadeSpeed = ComputeFadeSpeed(0f, cfg.volume, inSec);
                        }
                        else
                        {
                            _deckBTargetVol = cfg.volume;
                            _deckBFadeSpeed = ComputeFadeSpeed(0f, cfg.volume, inSec);
                        }
                    }
                }
            }

            // Configure synced vertical stems (Climax / Danger) if clips are assigned
            ConfigureStem(_climaxStem, cfg.climaxStemClip, cfg.climaxStemVolume, inSec, outSec, ref _climaxStemTargetVol, ref _climaxStemFadeSpeed);
            ConfigureStem(_dangerStem, cfg.dangerStemClip, cfg.dangerStemVolume, inSec, outSec, ref _dangerStemTargetVol, ref _dangerStemFadeSpeed);

            _baseLpfCutoffHz = cfg.applyLowPass ? cfg.lowPassCutoffHz : _data.Mixer.normalLowPassCutoffHz;
            if (immediate) _currentLpfCutoffHz = ResolveTargetLpfCutoff();
        }

        private void ConfigureStem(
            AudioSource stemSrc,
            AudioClip stemClip,
            float targetVol,
            float inSec,
            float outSec,
            ref float storedTarget,
            ref float storedSpeed)
        {
            if (stemClip != null && stemSrc.clip != stemClip)
            {
                stemSrc.clip = stemClip;
                stemSrc.volume = 0f;
            }

            float effectiveTarget = stemClip != null ? targetVol : 0f;
            if (stemClip != null && effectiveTarget > 0.0001f && !stemSrc.isPlaying)
            {
                EnsureStemPlayingPhaseLocked(stemSrc);
            }

            storedTarget = effectiveTarget;
            float dur = effectiveTarget > stemSrc.volume ? inSec : outSec;
            storedSpeed = ComputeFadeSpeed(stemSrc.volume, effectiveTarget, dur);
        }

        private void EnsureStemPlayingPhaseLocked(AudioSource stemSrc)
        {
            if (stemSrc == null || stemSrc.clip == null) return;
            AudioSource master = _activeIsDeckA ? _deckA : _deckB;
            if (master != null && master.isPlaying && master.clip != null && stemSrc.clip.samples > 0)
            {
                stemSrc.timeSamples = master.timeSamples % stemSrc.clip.samples;
            }
            if (!stemSrc.isPlaying)
            {
                stemSrc.Play();
            }
        }

        private void FadeOutAllBgm(float durationSec)
        {
            _pendingDeckFadeInTimer = 0f;
            _deckATargetVol = 0f;
            _deckBTargetVol = 0f;
            _climaxStemTargetVol = 0f;
            _dangerStemTargetVol = 0f;
            float spd = 1f / Mathf.Max(0.01f, durationSec);
            _deckAFadeSpeed = spd;
            _deckBFadeSpeed = spd;
            _climaxStemFadeSpeed = spd;
            _dangerStemFadeSpeed = spd;
        }

        public void SetFocusMode(bool focused) => _focusMode = focused;

        public void SetFastSpeedMode(bool fast) => _fastSpeedMode = fast;

        public void SetDangerOverlay(int dangerLevel, float loseProgress)
        {
            _dangerLevel = Mathf.Clamp(dangerLevel, 0, 2);
            if (_dangerStem != null && _dangerStem.clip != null)
            {
                _dangerStemTargetVol = _dangerLevel == 2
                    ? _data.Mixer.dangerLevel2StemMultiplier
                    : (_dangerLevel == 1 ? _data.Mixer.dangerLevel1StemMultiplier : 0f);
                _dangerStemFadeSpeed = _dangerLevel == 2 ? 6.5f : 2.5f;
                if (_dangerStemTargetVol > 0.0001f && !_dangerStem.isPlaying)
                {
                    EnsureStemPlayingPhaseLocked(_dangerStem);
                }
            }
        }

        public void SetRitualDuck(bool active) => _ritualDuckActive = active;

        public void TriggerBgmDuck(DuckingTier tier)
        {
            if (_data == null || !_data.TryGetDucking(tier, out var env) || env == null) return;
            if (env.volumeMultiplier >= 0.999f) return;

            // Take the deeper attenuation if already ducking so a weaker duck never snaps volume upward mid-stinger
            if (_duckStage == DuckStage.Idle || env.volumeMultiplier <= _duckTargetMultiplier)
            {
                _duckTargetMultiplier = Mathf.Clamp01(env.volumeMultiplier);
                _duckAttackDuration = Mathf.Max(0.01f, env.attackSec);
                _duckHoldRemaining = Mathf.Max(_duckHoldRemaining, env.holdSec);
                _duckReleaseDuration = Mathf.Max(0.05f, env.releaseSec);
                _duckStage = DuckStage.Attack;
            }
            else if (_duckStage == DuckStage.Hold)
            {
                _duckHoldRemaining = Mathf.Max(_duckHoldRemaining, env.holdSec * 0.5f);
            }
        }

        // ------------------------------------------------------------------
        // Zero-GC Per-Frame Runtime Loop
        // ------------------------------------------------------------------

        private void Update()
        {
            if (_data == null) return;

            float now = Time.unscaledTime;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

            TickScheduledTriggers(now);
            TickVoiceChokes(dt);
            _haptics?.Tick(now);
            TickDuckingEnvelope(dt);
            TickBgmRig(dt);
        }

        private void TickScheduledTriggers(float now)
        {
            for (int i = 0; i < _scheduledQueue.Length; i++)
            {
                if (!_scheduledQueue[i].Active || now < _scheduledQueue[i].FireUnscaledTime) continue;
                var item = _scheduledQueue[i];
                _scheduledQueue[i].Active = false;
                PlayInternal(item.Id, item.Context, item.BypassStagger);
            }
        }

        private void TickDuckingEnvelope(float dt)
        {
            switch (_duckStage)
            {
                case DuckStage.Attack:
                    float attackStep = dt / _duckAttackDuration;
                    _currentDuckMultiplier = Mathf.MoveTowards(_currentDuckMultiplier, _duckTargetMultiplier, attackStep);
                    if (Mathf.Approximately(_currentDuckMultiplier, _duckTargetMultiplier))
                        _duckStage = DuckStage.Hold;
                    break;

                case DuckStage.Hold:
                    _duckHoldRemaining -= dt;
                    if (_duckHoldRemaining <= 0f)
                        _duckStage = DuckStage.Release;
                    break;

                case DuckStage.Release:
                    float releaseStep = dt / _duckReleaseDuration;
                    _currentDuckMultiplier = Mathf.MoveTowards(_currentDuckMultiplier, 1f, releaseStep);
                    if (Mathf.Approximately(_currentDuckMultiplier, 1f))
                    {
                        _currentDuckMultiplier = 1f;
                        _duckTargetMultiplier = 1f;
                        _duckStage = DuckStage.Idle;
                    }
                    break;
            }

            float targetBurst = _sfxBurstDuckHoldRemaining > 0f
                ? Mathf.Clamp(_data.Mixer.sfxBurstBgmDuckMultiplier, 0.5f, 1f)
                : 1f;
            if (_sfxBurstDuckHoldRemaining > 0f)
                _sfxBurstDuckHoldRemaining = Mathf.Max(0f, _sfxBurstDuckHoldRemaining - dt);

            float burstSpeed = targetBurst < _sfxBurstDuckCurrent ? 16f : 3.2f;
            _sfxBurstDuckCurrent = Mathf.MoveTowards(_sfxBurstDuckCurrent, targetBurst, burstSpeed * dt);
        }

        private void TickBgmRig(float dt)
        {
            if (_deckA == null) return;

            if (_pendingDeckFadeInTimer > 0f)
            {
                _pendingDeckFadeInTimer -= dt;
                if (_pendingDeckFadeInTimer <= 0f)
                {
                    AudioSource activeDeck = _activeIsDeckA ? _deckA : _deckB;
                    if (activeDeck.clip != null && !activeDeck.isPlaying)
                        activeDeck.Play();

                    if (_activeIsDeckA)
                    {
                        _deckATargetVol = _pendingDeckTargetVol;
                        _deckAFadeSpeed = _pendingDeckFadeInSpeed;
                    }
                    else
                    {
                        _deckBTargetVol = _pendingDeckTargetVol;
                        _deckBFadeSpeed = _pendingDeckFadeInSpeed;
                    }
                }
            }

            float userVol = BgmVolume;
            float stateMod = 1f;
            if (_focusMode) stateMod *= _data.Mixer.focusVolumeMultiplier;
            if (_dangerLevel == 2) stateMod *= _data.Mixer.dangerLevel2BedMultiplier;
            if (_ritualDuckActive) stateMod *= _data.Mixer.codexRitualDuckMultiplier;

            float masterScale = userVol * stateMod * _currentDuckMultiplier * _sfxBurstDuckCurrent;

            StepDeckVolume(_deckA, _deckATargetVol * masterScale, _deckAFadeSpeed, dt);
            StepDeckVolume(_deckB, _deckBTargetVol * masterScale, _deckBFadeSpeed, dt);
            StepDeckVolume(_climaxStem, _climaxStemTargetVol * masterScale, _climaxStemFadeSpeed, dt);
            StepDeckVolume(_dangerStem, _dangerStemTargetVol * userVol * _currentDuckMultiplier, _dangerStemFadeSpeed, dt);

            // Gentle speed tempo cue without chipmunk Time.timeScale pitch distortion
            float desiredPitch = (_fastSpeedMode && !_focusMode && IsGameplayBgm(_currentBgmState))
                ? _data.Mixer.fastSpeedBgmPitch
                : _data.Mixer.normalSpeedBgmPitch;
            _deckA.pitch = Mathf.MoveTowards(_deckA.pitch, desiredPitch, dt * 1.5f);
            _deckB.pitch = Mathf.MoveTowards(_deckB.pitch, desiredPitch, dt * 1.5f);
            if (_climaxStem != null) _climaxStem.pitch = _deckA.pitch;
            if (_dangerStem != null) _dangerStem.pitch = _deckA.pitch;

            // Low-Pass Filter Sweep (Focus / Danger / Sanctuary)
            float targetCutoff = ResolveTargetLpfCutoff();
            float lpfRate = Mathf.Abs(targetCutoff - _currentLpfCutoffHz) / Mathf.Max(0.05f, _data.Mixer.focusTransitionSec);
            _currentLpfCutoffHz = Mathf.MoveTowards(_currentLpfCutoffHz, targetCutoff, Mathf.Max(1500f, lpfRate) * dt);

            bool lpfActive = _currentLpfCutoffHz < _data.Mixer.normalLowPassCutoffHz - 250f;
            ApplyLowPass(_lpfA, lpfActive, _currentLpfCutoffHz);
            ApplyLowPass(_lpfB, lpfActive, _currentLpfCutoffHz);
        }

        private float ResolveTargetLpfCutoff()
        {
            if (_focusMode)
                return Mathf.Min(_baseLpfCutoffHz, _data.Mixer.focusLowPassCutoffHz);
            return _baseLpfCutoffHz;
        }

        private static void ApplyLowPass(AudioLowPassFilter lpf, bool active, float cutoffHz)
        {
            if (lpf == null) return;
            if (lpf.enabled != active) lpf.enabled = active;
            if (active) lpf.cutoffFrequency = cutoffHz;
        }

        private static void StepDeckVolume(AudioSource src, float targetVol, float speed, float dt)
        {
            if (src == null) return;
            src.volume = Mathf.MoveTowards(src.volume, targetVol, Mathf.Max(0.2f, speed) * dt);
            if (targetVol <= 0.0001f && src.volume <= 0.0001f && src.isPlaying)
                src.Stop();
        }

        private static float ComputeFadeSpeed(float from, float to, float durationSec)
        {
            float dist = Mathf.Max(0.15f, Mathf.Abs(to - from));
            return dist / Mathf.Max(0.01f, durationSec);
        }

        private static bool IsGameplayBgm(BgmStateId state) =>
            state is BgmStateId.BGM_GAME_FLOW or BgmStateId.BGM_GAME_CLIMAX or BgmStateId.BGM_GAME_DANGER or BgmStateId.BGM_GAME_FOCUS;

        private void PruneHeadroomWindow(float now)
        {
            float win = _data.Mixer.headroomWindowSec;
            while (_headroomCount > 0)
            {
                int tail = (_headroomHead - _headroomCount + _headroomTimestamps.Length) % _headroomTimestamps.Length;
                if (now - _headroomTimestamps[tail] > win)
                    _headroomCount--;
                else
                    break;
            }
        }

        private void RecordHeadroomTimestamp(float now)
        {
            _headroomTimestamps[_headroomHead] = now;
            _headroomHead = (_headroomHead + 1) % _headroomTimestamps.Length;
            if (_headroomCount < _headroomTimestamps.Length)
                _headroomCount++;
        }

        private void OnDestroy()
        {
            _haptics?.StopAll();
        }
    }
}
