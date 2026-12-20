using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow
{
    [Serializable]
    public class FeedbackMixerSettings
    {
        [Range(8, 48)] public int sfxPoolSize = 20;
        [Tooltip("Hard anti-spam floor (seconds) preventing rapid combo bursts (< 40ms) from clipping or phase-cancelling.")]
        public float minComboCooldownSec = 0.04f;
        public float minPitchClamp = 0.55f;
        public float maxPitchClamp = 2.20f;

        [Header("Auto-Headroom & Polyphony")]
        public float headroomWindowSec = 0.22f;
        public float headroomScalePerVoice = 0.32f;
        public int progressiveAttenuationStartVoice = 2;
        public float progressiveVoiceScaleFactor = 0.78f;
        public int maxTotalActiveSfx = 6;
        public float tonalBusMinGapSec = 0.048f;
        public float voiceChokeFadeSec = 0.016f;
        public float sfxBurstBgmDuckMultiplier = 0.85f;
        public float sfxBurstBgmDuckHoldSec = 0.16f;

        [Header("Musical Scales & Pitch Curves (D Major Pentatonic)")]
        public float ascendComboWindowSec = 2.8f;
        public float[] pentatonicScaleRatios = { 1.000f, 1.122f, 1.260f, 1.498f, 1.682f, 2.000f };
        public float[] majorTriadRatios = { 1.000f, 1.260f, 1.498f };
        public float[] schoolChainPitchRatios = { 1.080f, 1.180f, 1.300f };
        public float linearPitchStep = 0.05f;
        public float linearPitchMaxOffset = 0.50f;
        public float inverseLinearMinPitch = 0.95f;
        public float inverseLinearMaxPitch = 1.12f;
        public float toggleOnPitch = 1.06f;
        public float toggleOffPitch = 0.88f;
        public float fastSpeedTogglePitch = 1.08f;
        public float normalSpeedTogglePitch = 0.94f;
        public float directionPositivePitch = 1.04f;
        public float directionNegativePitch = 0.96f;
        public float rainbowPitchMultiplier = 1.00f;
        public float superHardAlertPitchMultiplier = 0.92f;

        [Header("Combo, Danger & Timing Rules")]
        public int pearlChargeMinStack = 4;
        public float pearlChargePitchStep = 0.08f;
        public float dangerGraceDurationSec = 1.20f;
        public float dangerGraceTickIntervalSec = 0.42f;
        public float dangerGracePitchStep = 0.06f;
        public float confettiDelayAfterWinSec = 0.08f;
        public float reviveBgmResumeDelaySec = 0.45f;

        [Header("Adaptive BGM & Focus Filter")]
        public int climaxComboThreshold = 5;
        public float climaxExitHoldSec = 1.00f;
        public float fastSpeedBgmPitch = 1.00f;
        public float normalSpeedBgmPitch = 1.00f;
        public float focusVolumeMultiplier = 0.60f;
        public float focusLowPassCutoffHz = 900f;
        public float normalLowPassCutoffHz = 22000f;
        public float focusTransitionSec = 0.22f;
        public float dangerLevel1StemMultiplier = 0.45f;
        public float dangerLevel2StemMultiplier = 1.00f;
        public float dangerLevel2BedMultiplier = 0.63f;
        public float codexSanctuaryBedMultiplier = 0.72f;
        public float codexRitualDuckMultiplier = 0.35f;
    }

    [Serializable]
    public class HapticPulseStep
    {
        public string modeKey;
        public HapticStepMode mode = HapticStepMode.Transient;
        [Tooltip("Delay in milliseconds from the start of the pattern.")]
        public int delayMs;
        [Range(0f, 1f)] public float intensity = 0.5f;
        [Range(0f, 1f)] public float endIntensity = 0.5f;
        [Range(0f, 1f)] public float sharpness = 0.5f;
        public int durationMs = 20;

        public void Normalize()
        {
            if (!string.IsNullOrEmpty(modeKey) && Enum.TryParse(modeKey, true, out HapticStepMode parsed))
                mode = parsed;
        }
    }

    [Serializable]
    public class HapticCueConfig
    {
        public bool enabled;
        public string fallbackKindKey;
        public HapticKind fallbackKind = HapticKind.Selection;
        [Range(0f, 1f)] public float intensity = 0.35f;
        [Range(0f, 1f)] public float sharpness = 0.5f;
        public int durationMs = 15;
        public HapticPulseStep[] pattern = Array.Empty<HapticPulseStep>();

        public void Normalize()
        {
            if (!string.IsNullOrEmpty(fallbackKindKey) && Enum.TryParse(fallbackKindKey, true, out HapticKind parsed))
                fallbackKind = parsed;
            if (pattern != null)
            {
                for (int i = 0; i < pattern.Length; i++)
                    pattern[i]?.Normalize();
            }
        }
    }

    [Serializable]
    public class HapticEngineSettings
    {
        [Tooltip("Anti-mud coalescing window (seconds). Suppresses weaker pulses within < 45ms.")]
        public float coalesceWindowSec = 0.045f;
        [Tooltip("Score margin required for an incoming pulse to preempt an active pulse inside the coalesce window.")]
        public float preemptScoreMargin = 0.12f;
        [Tooltip("Rolling anti-congestion window (seconds) to prevent actuator saturation during rapid bursts.")]
        public float rollingWindowSec = 0.50f;
        public int maxPulsesPerRollingWindow = 8;
        public int maxConcurrentPatterns = 2;

        [Header("Low-End Device Fallback Rules")]
        [Tooltip("On Android buzzers without amplitude control, ignore subtle micro-ticks below this intensity.")]
        public float lowEndMinIntensityThreshold = 0.35f;
        public int lowEndMaxDurationMs = 35;

        [Header("Dynamic Escalation Curves")]
        public int comboMidTierThreshold = 3;
        public int comboDoubleTapThreshold = 5;
        public float comboMidIntensity = 0.50f;
        public float comboMidSharpness = 0.75f;
        public int comboMidDurationMs = 18;
        public HapticPulseStep[] comboHighPattern = Array.Empty<HapticPulseStep>();

        public float[] starHitIntensities = { 0.40f, 0.60f, 0.88f };
        public float[] starHitSharpnesses = { 0.70f, 0.80f, 0.95f };
        public int[] starHitDurationsMs = { 20, 25, 40 };

        public float toggleOnIntensity = 0.40f;
        public float toggleOnSharpness = 0.85f;
        public int toggleOnDurationMs = 18;
        public float toggleOffIntensity = 0.25f;
        public float toggleOffSharpness = 0.40f;
        public int toggleOffDurationMs = 15;

        public void Normalize()
        {
            if (comboHighPattern != null)
            {
                for (int i = 0; i < comboHighPattern.Length; i++)
                    comboHighPattern[i]?.Normalize();
            }
        }
    }

    [Serializable]
    public class DuckingEnvelopeConfig
    {
        public string tierKey;
        public DuckingTier tier = DuckingTier.None;
        [Range(0f, 1f)] public float volumeMultiplier = 1f;
        public float attackSec = 0.07f;
        public float holdSec = 0.30f;
        public float releaseSec = 0.45f;

        public void Normalize()
        {
            if (!string.IsNullOrEmpty(tierKey) && Enum.TryParse(tierKey, true, out DuckingTier parsed))
                tier = parsed;
        }
    }

    [Serializable]
    public class HarmonicStaggerRule
    {
        public string incomingKey;
        public FeedbackId incomingId;
        public string recentTriggerKey;
        public FeedbackId recentTriggerId;
        public float withinWindowSec = 0.08f;
        public float delaySec = 0.09f;

        public void Normalize()
        {
            if (!string.IsNullOrEmpty(incomingKey) && Enum.TryParse(incomingKey, true, out FeedbackId inc))
                incomingId = inc;
            if (!string.IsNullOrEmpty(recentTriggerKey) && Enum.TryParse(recentTriggerKey, true, out FeedbackId rec))
                recentTriggerId = rec;
        }
    }

    [Serializable]
    public class LegacySfxMappingEntry
    {
        public string sfxKey;
        public SfxId sfxId;
        public string feedbackKey;
        public FeedbackId feedbackId;

        public void Normalize()
        {
            if (!string.IsNullOrEmpty(sfxKey) && Enum.TryParse(sfxKey, true, out SfxId s))
                sfxId = s;
            if (!string.IsNullOrEmpty(feedbackKey) && Enum.TryParse(feedbackKey, true, out FeedbackId f))
                feedbackId = f;
        }
    }

    [Serializable]
    public class LegacyMusicMappingEntry
    {
        public string musicKey;
        public MusicId musicId;
        public string bgmStateKey;
        public BgmStateId bgmStateId;

        public void Normalize()
        {
            if (!string.IsNullOrEmpty(musicKey) && Enum.TryParse(musicKey, true, out MusicId m))
                musicId = m;
            if (!string.IsNullOrEmpty(bgmStateKey) && Enum.TryParse(bgmStateKey, true, out BgmStateId b))
                bgmStateId = b;
        }
    }

    [Serializable]
    public class LegacyHapticPresetEntry
    {
        public string kindKey;
        public HapticKind kind;
        [Range(0f, 1f)] public float intensity = 0.4f;
        [Range(0f, 1f)] public float sharpness = 0.5f;
        public int durationMs = 18;
        public HapticPulseStep[] pattern = Array.Empty<HapticPulseStep>();

        public void Normalize()
        {
            if (!string.IsNullOrEmpty(kindKey) && Enum.TryParse(kindKey, true, out HapticKind k))
                kind = k;
            if (pattern != null)
            {
                for (int i = 0; i < pattern.Length; i++)
                    pattern[i]?.Normalize();
            }
        }
    }

    [Serializable]
    public class FeedbackEntry
    {
        public string eventKey;
        public FeedbackId id;
        public bool hasFallbackSfx = true;
        public string fallbackSfxKey;
        public SfxId fallbackCatalogSfx;
        public AudioClip[] clips = Array.Empty<AudioClip>();

        public string priorityKey;
        public SoundPriority priority = SoundPriority.P3_Medium;

        public string duckingKey;
        public DuckingTier duckingTier = DuckingTier.TierC_Transparent;

        [Range(0f, 1.5f)] public float volume = 0.8f;
        [Range(0f, 0.5f)] public float volumeJitter = 0.04f;
        [Range(0.5f, 2f)] public float basePitch = 1f;
        [Range(0f, 0.5f)] public float pitchJitter = 0.03f;

        public string pitchScaleModeKey;
        public PitchScaleMode pitchScaleMode = PitchScaleMode.None;
        public float pitchStepAmount = 0.05f;

        [Tooltip("Cooldown between two triggers of this event (seconds).")]
        public float cooldownSec = 0.04f;
        [Tooltip("If true, enforces at least mixer.minComboCooldownSec (40ms) to block rapid burst audio clipping.")]
        public bool enforceAntiSpamFloor = true;
        [Range(1, 12)] public int maxConcurrentVoices = 3;

        public HapticCueConfig haptic = new();

        public void Normalize()
        {
            if (!string.IsNullOrEmpty(eventKey) && Enum.TryParse(eventKey, true, out FeedbackId parsedId))
                id = parsedId;
            if (!string.IsNullOrEmpty(fallbackSfxKey) && Enum.TryParse(fallbackSfxKey, true, out SfxId parsedSfx))
                fallbackCatalogSfx = parsedSfx;
            if (!string.IsNullOrEmpty(priorityKey) && Enum.TryParse(priorityKey, true, out SoundPriority parsedPrio))
                priority = parsedPrio;
            if (!string.IsNullOrEmpty(duckingKey) && Enum.TryParse(duckingKey, true, out DuckingTier parsedDuck))
                duckingTier = parsedDuck;
            if (!string.IsNullOrEmpty(pitchScaleModeKey) && Enum.TryParse(pitchScaleModeKey, true, out PitchScaleMode parsedPitch))
                pitchScaleMode = parsedPitch;
            haptic?.Normalize();
        }
    }

    [Serializable]
    public class BgmStateEntry
    {
        public string stateKey;
        public BgmStateId state;
        public bool hasFallbackMusic = true;
        public string fallbackMusicKey;
        public MusicId fallbackCatalogMusic;

        public AudioClip mainClip;
        public AudioClip climaxStemClip;
        public AudioClip dangerStemClip;

        [Range(0f, 1f)] public float volume = 0.5f;
        [Range(0f, 1f)] public float climaxStemVolume = 0f;
        [Range(0f, 1f)] public float dangerStemVolume = 0f;
        public float crossfadeOutSec = 0.35f;
        public float crossfadeInSec = 0.65f;
        public float fadeInDelaySec = 0f;
        public bool applyLowPass;
        public float lowPassCutoffHz = 22000f;

        public void Normalize()
        {
            if (!string.IsNullOrEmpty(stateKey) && Enum.TryParse(stateKey, true, out BgmStateId parsedState))
                state = parsedState;
            if (!string.IsNullOrEmpty(fallbackMusicKey) && Enum.TryParse(fallbackMusicKey, true, out MusicId parsedMusic))
                fallbackCatalogMusic = parsedMusic;
        }
    }

    [Serializable]
    public class FeedbackConfigJsonDocument
    {
        public FeedbackMixerSettings mixer = new();
        public HapticEngineSettings haptics = new();
        public DuckingEnvelopeConfig[] duckingTiers = Array.Empty<DuckingEnvelopeConfig>();
        public HarmonicStaggerRule[] staggerRules = Array.Empty<HarmonicStaggerRule>();
        public LegacySfxMappingEntry[] legacySfxMappings = Array.Empty<LegacySfxMappingEntry>();
        public LegacyMusicMappingEntry[] legacyMusicMappings = Array.Empty<LegacyMusicMappingEntry>();
        public LegacyHapticPresetEntry[] legacyHapticPresets = Array.Empty<LegacyHapticPresetEntry>();
        public BgmStateEntry[] bgmStates = Array.Empty<BgmStateEntry>();
        public FeedbackEntry[] events = Array.Empty<FeedbackEntry>();
    }

    /// <summary>
    /// Data-Driven configuration asset for CarpFlow's Core Audio &amp; Haptics System.
    /// Supports authoring via Unity Inspector (ScriptableObject), external JSON (<see cref="TextAsset"/>),
    /// and automatic clip fallback to <see cref="AudioCatalog"/> so zero paths or parameters are hardcoded in gameplay logic.
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Feedback Config", fileName = "FeedbackConfig")]
    public class FeedbackConfig : ScriptableObject
    {
        [Header("Data Sources")]
        [Tooltip("Optional JSON configuration asset containing all manifest parameters. Hydrated at init if loadFromJson is enabled.")]
        public TextAsset jsonSource;
        public bool loadFromJson = true;

        [Tooltip("Existing AudioCatalog used to resolve AudioClips when custom clips are not explicitly assigned on an entry.")]
        public AudioCatalog fallbackCatalog;

        [Header("Global Engine & Mixer Settings")]
        public FeedbackMixerSettings mixer = new();
        public HapticEngineSettings haptics = new();

        [Header("Mixing & Routing Tables")]
        public DuckingEnvelopeConfig[] duckingTiers = Array.Empty<DuckingEnvelopeConfig>();
        public HarmonicStaggerRule[] staggerRules = Array.Empty<HarmonicStaggerRule>();
        public LegacySfxMappingEntry[] legacySfxMappings = Array.Empty<LegacySfxMappingEntry>();
        public LegacyMusicMappingEntry[] legacyMusicMappings = Array.Empty<LegacyMusicMappingEntry>();
        public LegacyHapticPresetEntry[] legacyHapticPresets = Array.Empty<LegacyHapticPresetEntry>();

        [Header("Adaptive BGM States")]
        public BgmStateEntry[] bgmStates = Array.Empty<BgmStateEntry>();

        [Header("Event Matrix (SFX + Haptics)")]
        public FeedbackEntry[] events = Array.Empty<FeedbackEntry>();

        /// <summary>
        /// Builds an initialized, normalized runtime snapshot merging JSON data (if enabled),
        /// Inspector-assigned AudioClips, <see cref="AudioCatalog"/> fallback clips, and an optional active <see cref="SoundPackDefinition"/>.
        /// </summary>
        public FeedbackRuntimeData BuildRuntimeData(AudioCatalog runtimeFallbackCatalog = null, SoundPackDefinition activePack = null)
        {
            var catalog = fallbackCatalog != null ? fallbackCatalog : runtimeFallbackCatalog;

            FeedbackMixerSettings activeMixer = mixer ?? new FeedbackMixerSettings();
            HapticEngineSettings activeHaptics = haptics ?? new HapticEngineSettings();
            DuckingEnvelopeConfig[] activeDucking = duckingTiers ?? Array.Empty<DuckingEnvelopeConfig>();
            HarmonicStaggerRule[] activeStagger = staggerRules ?? Array.Empty<HarmonicStaggerRule>();
            LegacySfxMappingEntry[] activeLegacySfx = legacySfxMappings ?? Array.Empty<LegacySfxMappingEntry>();
            LegacyMusicMappingEntry[] activeLegacyMusic = legacyMusicMappings ?? Array.Empty<LegacyMusicMappingEntry>();
            LegacyHapticPresetEntry[] activeLegacyHaptics = legacyHapticPresets ?? Array.Empty<LegacyHapticPresetEntry>();
            BgmStateEntry[] activeBgm = bgmStates ?? Array.Empty<BgmStateEntry>();
            FeedbackEntry[] activeEvents = events ?? Array.Empty<FeedbackEntry>();

            if (loadFromJson && jsonSource != null && !string.IsNullOrWhiteSpace(jsonSource.text))
            {
                try
                {
                    var doc = JsonUtility.FromJson<FeedbackConfigJsonDocument>(jsonSource.text);
                    if (doc != null)
                    {
                        if (doc.mixer != null) activeMixer = doc.mixer;
                        if (doc.haptics != null) activeHaptics = doc.haptics;
                        if (doc.duckingTiers != null && doc.duckingTiers.Length > 0) activeDucking = doc.duckingTiers;
                        if (doc.staggerRules != null && doc.staggerRules.Length > 0) activeStagger = doc.staggerRules;
                        if (doc.legacySfxMappings != null && doc.legacySfxMappings.Length > 0) activeLegacySfx = doc.legacySfxMappings;
                        if (doc.legacyMusicMappings != null && doc.legacyMusicMappings.Length > 0) activeLegacyMusic = doc.legacyMusicMappings;
                        if (doc.legacyHapticPresets != null && doc.legacyHapticPresets.Length > 0) activeLegacyHaptics = doc.legacyHapticPresets;
                        if (doc.bgmStates != null && doc.bgmStates.Length > 0) activeBgm = MergeBgmClipsFromInspector(doc.bgmStates, bgmStates);
                        if (doc.events != null && doc.events.Length > 0) activeEvents = MergeEventClipsFromInspector(doc.events, events);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[FeedbackConfig] Failed to parse JSON config '{jsonSource.name}': {ex.Message}");
                }
            }

            if (activePack != null)
            {
                activeMixer = ApplySoundPackMixer(activeMixer, activePack);
                activeBgm = ApplySoundPackBgm(activeBgm, activePack);
                activeEvents = ApplySoundPackEvents(activeEvents, activePack);
            }

            return new FeedbackRuntimeData(
                activeMixer,
                activeHaptics,
                activeDucking,
                activeStagger,
                activeLegacySfx,
                activeLegacyMusic,
                activeLegacyHaptics,
                activeBgm,
                activeEvents,
                catalog);
        }

        private static FeedbackMixerSettings ApplySoundPackMixer(FeedbackMixerSettings source, SoundPackDefinition pack)
        {
            var copy = JsonUtility.FromJson<FeedbackMixerSettings>(JsonUtility.ToJson(source ?? new FeedbackMixerSettings()));
            if (copy == null) copy = new FeedbackMixerSettings();

            if (pack.overrideScaleRatios)
            {
                if (pack.pentatonicScaleRatios != null && pack.pentatonicScaleRatios.Length > 0)
                    copy.pentatonicScaleRatios = (float[])pack.pentatonicScaleRatios.Clone();
                if (pack.majorTriadRatios != null && pack.majorTriadRatios.Length > 0)
                    copy.majorTriadRatios = (float[])pack.majorTriadRatios.Clone();
            }
            return copy;
        }

        private static BgmStateEntry[] ApplySoundPackBgm(BgmStateEntry[] sourceEntries, SoundPackDefinition pack)
        {
            if (sourceEntries == null || sourceEntries.Length == 0) return Array.Empty<BgmStateEntry>();
            float gain = Mathf.Clamp(pack.bgmMasterGain, 0.2f, 2f);
            var result = new BgmStateEntry[sourceEntries.Length];

            for (int i = 0; i < sourceEntries.Length; i++)
            {
                var src = sourceEntries[i];
                if (src == null) continue;
                src.Normalize();

                var cloned = new BgmStateEntry
                {
                    stateKey = src.stateKey,
                    state = src.state,
                    hasFallbackMusic = src.hasFallbackMusic,
                    fallbackMusicKey = src.fallbackMusicKey,
                    fallbackCatalogMusic = src.fallbackCatalogMusic,
                    mainClip = src.mainClip,
                    climaxStemClip = src.climaxStemClip,
                    dangerStemClip = src.dangerStemClip,
                    volume = src.volume,
                    climaxStemVolume = src.climaxStemVolume,
                    dangerStemVolume = src.dangerStemVolume,
                    crossfadeOutSec = src.crossfadeOutSec,
                    crossfadeInSec = src.crossfadeInSec,
                    fadeInDelaySec = src.fadeInDelaySec,
                    applyLowPass = src.applyLowPass,
                    lowPassCutoffHz = src.lowPassCutoffHz,
                };

                if (pack.TryGetBgm(cloned.state, out var tr) && tr != null)
                {
                    if (tr.mainClip != null) cloned.mainClip = tr.mainClip;
                    if (tr.climaxStemClip != null) cloned.climaxStemClip = tr.climaxStemClip;
                    if (tr.dangerStemClip != null) cloned.dangerStemClip = tr.dangerStemClip;
                    if (tr.volumeOverride >= 0f) cloned.volume = tr.volumeOverride;
                }

                cloned.volume = Mathf.Clamp01(cloned.volume * gain);
                result[i] = cloned;
            }
            return result;
        }

        private static FeedbackEntry[] ApplySoundPackEvents(FeedbackEntry[] sourceEntries, SoundPackDefinition pack)
        {
            if (sourceEntries == null || sourceEntries.Length == 0) return Array.Empty<FeedbackEntry>();
            float gain = Mathf.Clamp(pack.sfxMasterGain, 0.2f, 2f);
            var result = new FeedbackEntry[sourceEntries.Length];

            for (int i = 0; i < sourceEntries.Length; i++)
            {
                var src = sourceEntries[i];
                if (src == null) continue;
                src.Normalize();

                var cloned = new FeedbackEntry
                {
                    eventKey = src.eventKey,
                    id = src.id,
                    hasFallbackSfx = src.hasFallbackSfx,
                    fallbackSfxKey = src.fallbackSfxKey,
                    fallbackCatalogSfx = src.fallbackCatalogSfx,
                    clips = src.clips,
                    priorityKey = src.priorityKey,
                    priority = src.priority,
                    duckingKey = src.duckingKey,
                    duckingTier = src.duckingTier,
                    volume = src.volume,
                    volumeJitter = src.volumeJitter,
                    basePitch = src.basePitch,
                    pitchJitter = src.pitchJitter,
                    pitchScaleModeKey = src.pitchScaleModeKey,
                    pitchScaleMode = src.pitchScaleMode,
                    pitchStepAmount = src.pitchStepAmount,
                    cooldownSec = src.cooldownSec,
                    enforceAntiSpamFloor = src.enforceAntiSpamFloor,
                    maxConcurrentVoices = src.maxConcurrentVoices,
                    haptic = src.haptic,
                };

                if (pack.TryGetSfx(cloned.id, out var cue) && cue != null)
                {
                    if (cue.clips != null && cue.clips.Length > 0)
                        cloned.clips = cue.clips;
                    cloned.volume = Mathf.Clamp(cloned.volume * cue.volumeScale * gain, 0f, 1.5f);
                }
                else
                {
                    cloned.volume = Mathf.Clamp(cloned.volume * gain, 0f, 1.5f);
                }

                result[i] = cloned;
            }
            return result;
        }

        private static FeedbackEntry[] MergeEventClipsFromInspector(FeedbackEntry[] jsonEntries, FeedbackEntry[] inspectorEntries)
        {
            if (inspectorEntries == null || inspectorEntries.Length == 0) return jsonEntries;

            var inspectorById = new Dictionary<FeedbackId, FeedbackEntry>(inspectorEntries.Length);
            for (int i = 0; i < inspectorEntries.Length; i++)
            {
                var ie = inspectorEntries[i];
                if (ie == null) continue;
                ie.Normalize();
                if (ie.id != FeedbackId.None && ie.clips != null && ie.clips.Length > 0)
                    inspectorById[ie.id] = ie;
            }

            for (int i = 0; i < jsonEntries.Length; i++)
            {
                var je = jsonEntries[i];
                if (je == null) continue;
                je.Normalize();
                if (inspectorById.TryGetValue(je.id, out var overrideEntry))
                    je.clips = overrideEntry.clips;
            }

            return jsonEntries;
        }

        private static BgmStateEntry[] MergeBgmClipsFromInspector(BgmStateEntry[] jsonEntries, BgmStateEntry[] inspectorEntries)
        {
            if (inspectorEntries == null || inspectorEntries.Length == 0) return jsonEntries;

            var inspectorByState = new Dictionary<BgmStateId, BgmStateEntry>(inspectorEntries.Length);
            for (int i = 0; i < inspectorEntries.Length; i++)
            {
                var ib = inspectorEntries[i];
                if (ib == null) continue;
                ib.Normalize();
                if (ib.state != BgmStateId.None)
                    inspectorByState[ib.state] = ib;
            }

            for (int i = 0; i < jsonEntries.Length; i++)
            {
                var jb = jsonEntries[i];
                if (jb == null) continue;
                jb.Normalize();
                if (inspectorByState.TryGetValue(jb.state, out var overrideBgm))
                {
                    if (overrideBgm.mainClip != null) jb.mainClip = overrideBgm.mainClip;
                    if (overrideBgm.climaxStemClip != null) jb.climaxStemClip = overrideBgm.climaxStemClip;
                    if (overrideBgm.dangerStemClip != null) jb.dangerStemClip = overrideBgm.dangerStemClip;
                }
            }

            return jsonEntries;
        }
    }

    /// <summary>
    /// Pre-indexed, zero-GC lookup tables constructed once at service startup from <see cref="FeedbackConfig"/> / <see cref="AudioCatalog"/>.
    /// </summary>
    public sealed class FeedbackRuntimeData
    {
        public FeedbackMixerSettings Mixer { get; }
        public HapticEngineSettings Haptics { get; }

        private readonly Dictionary<FeedbackId, FeedbackEntry> _events = new();
        private readonly Dictionary<string, FeedbackId> _keys = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<BgmStateId, BgmStateEntry> _bgmStates = new();
        private readonly Dictionary<DuckingTier, DuckingEnvelopeConfig> _ducking = new();
        private readonly Dictionary<FeedbackId, List<HarmonicStaggerRule>> _staggerByIncoming = new();
        private readonly Dictionary<SfxId, FeedbackId> _legacySfx = new();
        private readonly Dictionary<MusicId, BgmStateId> _legacyMusic = new();
        private readonly Dictionary<HapticKind, LegacyHapticPresetEntry> _legacyHaptics = new();

        public FeedbackRuntimeData(
            FeedbackMixerSettings mixer,
            HapticEngineSettings haptics,
            DuckingEnvelopeConfig[] duckingTiers,
            HarmonicStaggerRule[] staggerRules,
            LegacySfxMappingEntry[] legacySfx,
            LegacyMusicMappingEntry[] legacyMusic,
            LegacyHapticPresetEntry[] legacyHaptics,
            BgmStateEntry[] bgmStates,
            FeedbackEntry[] events,
            AudioCatalog fallbackCatalog)
        {
            Mixer = mixer ?? new FeedbackMixerSettings();
            Haptics = haptics ?? new HapticEngineSettings();
            Haptics.Normalize();

            if (duckingTiers != null)
            {
                for (int i = 0; i < duckingTiers.Length; i++)
                {
                    var d = duckingTiers[i];
                    if (d == null) continue;
                    d.Normalize();
                    _ducking[d.tier] = d;
                }
            }

            if (staggerRules != null)
            {
                for (int i = 0; i < staggerRules.Length; i++)
                {
                    var r = staggerRules[i];
                    if (r == null) continue;
                    r.Normalize();
                    if (r.incomingId == FeedbackId.None || r.recentTriggerId == FeedbackId.None) continue;
                    if (!_staggerByIncoming.TryGetValue(r.incomingId, out var list))
                    {
                        list = new List<HarmonicStaggerRule>(2);
                        _staggerByIncoming[r.incomingId] = list;
                    }
                    list.Add(r);
                }
            }

            if (legacySfx != null)
            {
                for (int i = 0; i < legacySfx.Length; i++)
                {
                    var m = legacySfx[i];
                    if (m == null) continue;
                    m.Normalize();
                    if (m.feedbackId != FeedbackId.None)
                        _legacySfx[m.sfxId] = m.feedbackId;
                }
            }

            if (legacyMusic != null)
            {
                for (int i = 0; i < legacyMusic.Length; i++)
                {
                    var m = legacyMusic[i];
                    if (m == null) continue;
                    m.Normalize();
                    _legacyMusic[m.musicId] = m.bgmStateId;
                }
            }

            if (legacyHaptics != null)
            {
                for (int i = 0; i < legacyHaptics.Length; i++)
                {
                    var h = legacyHaptics[i];
                    if (h == null) continue;
                    h.Normalize();
                    _legacyHaptics[h.kind] = h;
                }
            }

            if (bgmStates != null)
            {
                for (int i = 0; i < bgmStates.Length; i++)
                {
                    var b = bgmStates[i];
                    if (b == null) continue;
                    b.Normalize();
                    if (b.state == BgmStateId.None) continue;
                    if (b.mainClip == null && b.hasFallbackMusic && fallbackCatalog != null)
                    {
                        var catMusic = fallbackCatalog.Get(b.fallbackCatalogMusic);
                        if (catMusic != null)
                            b.mainClip = catMusic.clip;
                    }
                    _bgmStates[b.state] = b;
                }
            }

            if (events != null)
            {
                for (int i = 0; i < events.Length; i++)
                {
                    var e = events[i];
                    if (e == null) continue;
                    e.Normalize();
                    if (e.id == FeedbackId.None) continue;

                    if ((e.clips == null || e.clips.Length == 0) && e.hasFallbackSfx && fallbackCatalog != null)
                    {
                        var catSfx = fallbackCatalog.Get(e.fallbackCatalogSfx);
                        if (catSfx != null && catSfx.clips != null && catSfx.clips.Length > 0)
                            e.clips = catSfx.clips;
                    }

                    _events[e.id] = e;
                    string key = !string.IsNullOrEmpty(e.eventKey) ? e.eventKey : e.id.ToString();
                    _keys[key] = e.id;
                }
            }

            // If FeedbackConfig had empty events (e.g. only Legacy AudioCatalog assigned), synthesize baseline entries from AudioCatalog
            if (_events.Count == 0 && fallbackCatalog != null && fallbackCatalog.sfx != null)
            {
                BuildFallbackEntriesFromLegacyCatalog(fallbackCatalog);
            }

            EnsureChallengeEventEntries();
        }

        private void EnsureChallengeEventEntries()
        {
            RegisterChallengeEntry(FeedbackId.SFX_EVT_REVERSE_ON, SoundPriority.P2_High, DuckingTier.TierB_MusicalAccent,
                0.90f, 0.25f, PitchScaleMode.None, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Medium,
                    intensity = 0.65f,
                    sharpness = 0.45f,
                    durationMs = 28,
                });

            RegisterChallengeEntry(FeedbackId.SFX_EVT_REVERSE_BOUNCE, SoundPriority.P3_Medium, DuckingTier.TierC_Transparent,
                0.85f, 0.15f, PitchScaleMode.None, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Warning,
                    intensity = 0.42f,
                    sharpness = 0.35f,
                    durationMs = 22,
                });

            RegisterChallengeEntry(FeedbackId.SFX_EVT_REVERSE_BREAK, SoundPriority.P2_High, DuckingTier.TierB_MusicalAccent,
                0.95f, 0.20f, PitchScaleMode.None, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Success,
                    intensity = 0.85f,
                    sharpness = 0.85f,
                    durationMs = 30,
                    pattern = new[]
                    {
                        new HapticPulseStep { mode = HapticStepMode.Transient, delayMs = 0, intensity = 0.50f, sharpness = 0.70f, durationMs = 16 },
                        new HapticPulseStep { mode = HapticStepMode.Transient, delayMs = 65, intensity = 0.90f, sharpness = 0.88f, durationMs = 26 },
                    },
                });

            RegisterChallengeEntry(FeedbackId.SFX_EVT_FROST_FREEZE, SoundPriority.P2_High, DuckingTier.TierB_MusicalAccent,
                0.85f, 0.25f, PitchScaleMode.None, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Medium,
                    intensity = 0.40f,
                    sharpness = 0.60f,
                    durationMs = 120,
                    pattern = new[]
                    {
                        new HapticPulseStep { mode = HapticStepMode.Continuous, delayMs = 0, intensity = 0.28f, endIntensity = 0.45f, sharpness = 0.60f, durationMs = 220 },
                    },
                });

            RegisterChallengeEntry(FeedbackId.SFX_EVT_FROST_CRACK, SoundPriority.P2_High, DuckingTier.TierC_Transparent,
                0.92f, 0.08f, PitchScaleMode.MajorTriadStep, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Medium,
                    intensity = 0.65f,
                    sharpness = 0.80f,
                    durationMs = 20,
                });

            RegisterChallengeEntry(FeedbackId.SFX_EVT_FROST_SHATTER, SoundPriority.P2_High, DuckingTier.TierA_DeepHero,
                1.00f, 0.20f, PitchScaleMode.None, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Heavy,
                    intensity = 0.95f,
                    sharpness = 0.95f,
                    durationMs = 35,
                    pattern = new[]
                    {
                        new HapticPulseStep { mode = HapticStepMode.Transient, delayMs = 0, intensity = 0.95f, sharpness = 0.95f, durationMs = 28 },
                        new HapticPulseStep { mode = HapticStepMode.Continuous, delayMs = 45, intensity = 0.42f, endIntensity = 0.12f, sharpness = 0.45f, durationMs = 140 },
                    },
                });

            RegisterChallengeEntry(FeedbackId.SFX_EVT_VORTEX_SPAWN, SoundPriority.P2_High, DuckingTier.TierB_MusicalAccent,
                0.85f, 0.25f, PitchScaleMode.None, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Medium,
                    intensity = 0.55f,
                    sharpness = 0.50f,
                    durationMs = 24,
                });

            RegisterChallengeEntry(FeedbackId.SFX_EVT_VORTEX_HIT, SoundPriority.P3_Medium, DuckingTier.TierC_Transparent,
                0.90f, 0.06f, PitchScaleMode.MajorTriadStep, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Medium,
                    intensity = 0.62f,
                    sharpness = 0.78f,
                    durationMs = 18,
                });

            RegisterChallengeEntry(FeedbackId.SFX_EVT_VORTEX_BREAK, SoundPriority.P2_High, DuckingTier.TierB_MusicalAccent,
                0.95f, 0.20f, PitchScaleMode.None, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Success,
                    intensity = 0.90f,
                    sharpness = 0.90f,
                    durationMs = 30,
                });

            RegisterChallengeEntry(FeedbackId.SFX_EVT_STORM_ON, SoundPriority.P2_High, DuckingTier.TierB_MusicalAccent,
                0.88f, 0.25f, PitchScaleMode.None, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Warning,
                    intensity = 0.52f,
                    sharpness = 0.35f,
                    durationMs = 180,
                    pattern = new[]
                    {
                        new HapticPulseStep { mode = HapticStepMode.Continuous, delayMs = 0, intensity = 0.45f, endIntensity = 0.25f, sharpness = 0.35f, durationMs = 200 },
                    },
                });

            RegisterChallengeEntry(FeedbackId.SFX_EVT_STORM_CRACK, SoundPriority.P2_High, DuckingTier.TierC_Transparent,
                0.90f, 0.08f, PitchScaleMode.MajorTriadStep, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Medium,
                    intensity = 0.70f,
                    sharpness = 0.80f,
                    durationMs = 22,
                });

            RegisterChallengeEntry(FeedbackId.SFX_EVT_STORM_BREAK, SoundPriority.P2_High, DuckingTier.TierA_DeepHero,
                1.00f, 0.20f, PitchScaleMode.None, new HapticCueConfig
                {
                    enabled = true,
                    fallbackKind = HapticKind.Success,
                    intensity = 1.00f,
                    sharpness = 0.85f,
                    durationMs = 40,
                    pattern = new[]
                    {
                        new HapticPulseStep { mode = HapticStepMode.Transient, delayMs = 0, intensity = 1.00f, sharpness = 0.88f, durationMs = 34 },
                        new HapticPulseStep { mode = HapticStepMode.Transient, delayMs = 160, intensity = 0.45f, sharpness = 0.72f, durationMs = 14 },
                        new HapticPulseStep { mode = HapticStepMode.Transient, delayMs = 230, intensity = 0.55f, sharpness = 0.80f, durationMs = 16 },
                    },
                });
        }

        private void RegisterChallengeEntry(
            FeedbackId id,
            SoundPriority priority,
            DuckingTier duckingTier,
            float volume,
            float cooldownSec,
            PitchScaleMode pitchScaleMode,
            HapticCueConfig haptic)
        {
            if (_events.ContainsKey(id)) return;
            string key = id.ToString();
            var clip = Resources.Load<AudioClip>($"Audio/ChallengeEvents/{key}");
            var entry = new FeedbackEntry
            {
                eventKey = key,
                id = id,
                hasFallbackSfx = false,
                clips = clip != null ? new[] { clip } : Array.Empty<AudioClip>(),
                priority = priority,
                duckingTier = duckingTier,
                volume = volume,
                volumeJitter = 0.03f,
                basePitch = 1f,
                pitchJitter = pitchScaleMode == PitchScaleMode.None ? 0.03f : 0.01f,
                pitchScaleMode = pitchScaleMode,
                cooldownSec = cooldownSec,
                enforceAntiSpamFloor = false,
                maxConcurrentVoices = 3,
                haptic = haptic ?? new HapticCueConfig(),
            };
            entry.Normalize();
            _events[id] = entry;
            _keys[key] = id;
        }

        private void BuildFallbackEntriesFromLegacyCatalog(AudioCatalog catalog)
        {
            foreach (var s in catalog.sfx)
            {
                if (s == null) continue;
                var fbId = MapDefaultLegacySfx(s.id);
                if (fbId == FeedbackId.None) continue;
                _legacySfx[s.id] = fbId;
                _events[fbId] = new FeedbackEntry
                {
                    id = fbId,
                    eventKey = fbId.ToString(),
                    clips = s.clips,
                    volume = s.volume,
                    pitchJitter = s.pitchJitter,
                    cooldownSec = Mathf.Max(Mixer.minComboCooldownSec, s.cooldown),
                    enforceAntiSpamFloor = true,
                    maxConcurrentVoices = 3,
                    priority = SoundPriority.P3_Medium,
                    duckingTier = DuckingTier.TierC_Transparent,
                };
            }

            if (catalog.music != null)
            {
                foreach (var m in catalog.music)
                {
                    if (m == null) continue;
                    var state = m.id == MusicId.Menu ? BgmStateId.BGM_MENU_ZEN :
                                m.id == MusicId.Game ? BgmStateId.BGM_GAME_FLOW : BgmStateId.None;
                    if (state == BgmStateId.None) continue;
                    _legacyMusic[m.id] = state;
                    _bgmStates[state] = new BgmStateEntry
                    {
                        state = state,
                        stateKey = state.ToString(),
                        mainClip = m.clip,
                        volume = m.volume,
                    };
                }
            }
        }

        private static FeedbackId MapDefaultLegacySfx(SfxId sfx) => sfx switch
        {
            SfxId.UiClick => FeedbackId.UI_BTN_TAP,
            SfxId.FishTap => FeedbackId.SFX_CORE_FISH_TAP,
            SfxId.Splash => FeedbackId.SFX_CORE_POND_SPLASH,
            SfxId.Blocked => FeedbackId.SFX_MECH_LANE_LOCKED,
            SfxId.FishToGate => FeedbackId.SFX_CORE_FISH_TO_GATE,
            SfxId.DragonAscend => FeedbackId.SFX_CORE_DRAGON_ASCEND,
            SfxId.TaskComplete => FeedbackId.SFX_CORE_TASK_COMPLETE,
            SfxId.Warning => FeedbackId.SFX_DANGER_POND_FULL_TAP,
            SfxId.Booster => FeedbackId.SFX_BOOST_TARGET_START,
            SfxId.Win => FeedbackId.SFX_RESULT_WIN_FANFARE,
            SfxId.Lose => FeedbackId.SFX_RESULT_LOSE_SIGH,
            SfxId.Confetti => FeedbackId.SFX_RESULT_CONFETTI_BURST,
            SfxId.LevelStart => FeedbackId.SFX_CORE_LEVEL_START,
            SfxId.Reward => FeedbackId.SFX_META_REWARD_POPUP,
            _ => FeedbackId.None,
        };

        public bool TryGetEvent(FeedbackId id, out FeedbackEntry entry) => _events.TryGetValue(id, out entry);
        public bool TryResolveKey(string key, out FeedbackId id)
        {
            if (!string.IsNullOrEmpty(key))
            {
                if (_keys.TryGetValue(key, out id)) return true;
                if (Enum.TryParse(key, true, out id) && id != FeedbackId.None) return true;
            }
            id = FeedbackId.None;
            return false;
        }

        public bool TryGetBgmState(BgmStateId state, out BgmStateEntry entry) => _bgmStates.TryGetValue(state, out entry);
        public bool TryGetDucking(DuckingTier tier, out DuckingEnvelopeConfig env) => _ducking.TryGetValue(tier, out env);
        public bool TryGetStaggerRules(FeedbackId incoming, out List<HarmonicStaggerRule> rules) => _staggerByIncoming.TryGetValue(incoming, out rules);
        public bool TryMapLegacySfx(SfxId sfx, out FeedbackId feedbackId)
        {
            if (_legacySfx.TryGetValue(sfx, out feedbackId)) return true;
            feedbackId = MapDefaultLegacySfx(sfx);
            return feedbackId != FeedbackId.None;
        }

        public bool TryMapLegacyMusic(MusicId music, out BgmStateId stateId)
        {
            if (_legacyMusic.TryGetValue(music, out stateId)) return true;
            stateId = music switch
            {
                MusicId.Menu => BgmStateId.BGM_MENU_ZEN,
                MusicId.Game => BgmStateId.BGM_GAME_FLOW,
                _ => BgmStateId.None,
            };
            return stateId != BgmStateId.None;
        }

        public bool TryGetLegacyHaptic(HapticKind kind, out LegacyHapticPresetEntry preset) => _legacyHaptics.TryGetValue(kind, out preset);
    }
}

