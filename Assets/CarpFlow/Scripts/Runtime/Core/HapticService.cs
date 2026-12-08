using System;
using MoreMountains.NiceVibrations;
using UnityEngine;

namespace CarpFlow.Core
{
    /// <summary>
    /// Platform-agnostic hardware driver contract for tactile feedback.
    /// Decouples <see cref="HapticService"/> from concrete SDKs and OS APIs.
    /// </summary>
    public interface IHapticDriver
    {
        bool IsSupported { get; }
        void SetActive(bool active);
        void PlayTransient(float intensity, float sharpness, int durationMs, HapticKind fallbackKind);
        void PlayContinuous(float startIntensity, float endIntensity, float sharpness, int durationMs, HapticKind fallbackKind, MonoBehaviour host);
        void UpdateContinuous(float intensity, float sharpness);
        void StopAll();
    }

    /// <summary>
    /// Safe no-op driver for Unity Editor, desktop, or devices without vibration hardware.
    /// </summary>
    public sealed class NullHapticDriver : IHapticDriver
    {
        public bool IsSupported => false;
        public void SetActive(bool active) { }
        public void PlayTransient(float intensity, float sharpness, int durationMs, HapticKind fallbackKind) { }
        public void PlayContinuous(float startIntensity, float endIntensity, float sharpness, int durationMs, HapticKind fallbackKind, MonoBehaviour host) { }
        public void UpdateContinuous(float intensity, float sharpness) { }
        public void StopAll() { }
    }

    /// <summary>
    /// Production multi-tier mobile haptic driver built over NiceVibrations with custom Android Waveform/Amplitude
    /// precision and tiered graceful fallback:
    /// Tier 1: iOS Core Haptics (Transient / Continuous dynamic curves) &amp; Android API 26+ Amplitude Control.
    /// Tier 2: Legacy iOS Taptic Engine (<see cref="HapticTypes"/> presets).
    /// Tier 3: Low-end Android buzzer fallback (suppresses micro-ticks to avoid harsh rattle, clamps duration).
    /// </summary>
    public sealed class NiceVibrationsHapticDriver : IHapticDriver
    {
        private readonly float _lowEndMinIntensity;
        private readonly int _lowEndMaxDurationMs;

        // Pre-allocated 4-slice Android envelope buffers (0-delay, slice1, 0-gap, slice2...) -> Zero GC per continuous haptic
        private readonly long[] _androidWaveTimings = new long[8];
        private readonly int[] _androidWaveAmplitudes = new int[8];

        private readonly bool _isIos;
        private readonly bool _isAndroid;
        private readonly bool _hasCoreHaptics;
        private readonly bool _hasAndroidAmplitude;
        private readonly bool _supported;

        public bool IsSupported => _supported;

        public NiceVibrationsHapticDriver(HapticEngineSettings settings)
        {
            _lowEndMinIntensity = settings != null ? settings.lowEndMinIntensityThreshold : 0.35f;
            _lowEndMaxDurationMs = settings != null ? Mathf.Max(10, settings.lowEndMaxDurationMs) : 35;

            _isIos = MMVibrationManager.iOS();
            _isAndroid = MMVibrationManager.Android();
            _supported = MMVibrationManager.HapticsSupported();
            _hasCoreHaptics = _isIos && MMVibrationManager.iOSVersion >= 13f && _supported;
            _hasAndroidAmplitude = _isAndroid && _supported && MMNVAndroid.AndroidHasAmplitudeControl();
        }

        public void SetActive(bool active)
        {
            MMVibrationManager.SetHapticsActive(active);
            if (!active) StopAll();
        }

        public void PlayTransient(float intensity, float sharpness, int durationMs, HapticKind fallbackKind)
        {
            if (!_supported) return;

            float clampedIntensity = Mathf.Clamp01(intensity);
            float clampedSharpness = Mathf.Clamp01(sharpness);
            if (clampedIntensity <= 0.01f) return;

            if (_isIos)
            {
                if (_hasCoreHaptics)
                {
                    MMVibrationManager.TransientHaptic(clampedIntensity, clampedSharpness, true);
                }
                else
                {
                    MMVibrationManager.Haptic(ResolvePreset(fallbackKind, clampedIntensity, clampedSharpness));
                }
                return;
            }

            if (_isAndroid)
            {
                int safeMs = Mathf.Clamp(durationMs > 0 ? durationMs : 15, 6, 200);
                if (_hasAndroidAmplitude)
                {
                    // Sharpness biases perceived snap on linear resonant actuators (LRA)
                    float perceived = Mathf.Clamp01(clampedIntensity * Mathf.Lerp(0.85f, 1.12f, clampedSharpness));
                    int amp = Mathf.Clamp(Mathf.RoundToInt(perceived * 255f), 1, 255);
                    MMNVAndroid.AndroidVibrate(safeMs, amp);
                }
                else
                {
                    // Tier 3 low-end buzzer fallback: skip light micro-ticks so budget motors never buzz obnoxiously
                    if (clampedIntensity < _lowEndMinIntensity) return;
                    long clampedLowEndMs = Mathf.Min(safeMs, _lowEndMaxDurationMs);
                    MMNVAndroid.AndroidVibrate(clampedLowEndMs);
                }
            }
        }

        public void PlayContinuous(float startIntensity, float endIntensity, float sharpness, int durationMs, HapticKind fallbackKind, MonoBehaviour host)
        {
            if (!_supported) return;

            float sInt = Mathf.Clamp01(startIntensity);
            float eInt = Mathf.Clamp01(endIntensity);
            float sharp = Mathf.Clamp01(sharpness);
            int safeMs = Mathf.Clamp(durationMs, 20, 2000);

            if (_isIos)
            {
                HapticTypes fallback = ResolvePreset(fallbackKind, Mathf.Max(sInt, eInt), sharp);
                if (_hasCoreHaptics)
                {
                    MMVibrationManager.ContinuousHaptic(
                        Mathf.Max(0.02f, sInt),
                        sharp,
                        safeMs * 0.001f,
                        fallback,
                        host,
                        alsoRumble: false,
                        threaded: false,
                        fullIntensity: true);
                }
                else
                {
                    MMVibrationManager.Haptic(fallback);
                }
                return;
            }

            if (_isAndroid)
            {
                if (_hasAndroidAmplitude)
                {
                    // Approximate smooth envelope across 4 contiguous amplitude steps on Android Waveform API
                    long sliceMs = Mathf.Max(10, safeMs / 4);
                    for (int s = 0; s < 4; s++)
                    {
                        float t = s / 3f;
                        float stepIntensity = Mathf.Lerp(sInt, eInt, t);
                        int amp = Mathf.Clamp(Mathf.RoundToInt(stepIntensity * 255f), 1, 255);
                        _androidWaveTimings[s * 2] = 0;
                        _androidWaveAmplitudes[s * 2] = 0;
                        _androidWaveTimings[s * 2 + 1] = sliceMs;
                        _androidWaveAmplitudes[s * 2 + 1] = amp;
                    }
                    MMNVAndroid.AndroidVibrate(_androidWaveTimings, _androidWaveAmplitudes, -1);
                }
                else if (Mathf.Max(sInt, eInt) >= _lowEndMinIntensity)
                {
                    MMNVAndroid.AndroidVibrate(Mathf.Min(safeMs, _lowEndMaxDurationMs));
                }
            }
        }

        public void UpdateContinuous(float intensity, float sharpness)
        {
            if (_hasCoreHaptics)
            {
                MMVibrationManager.UpdateContinuousHaptic(Mathf.Clamp01(intensity), Mathf.Clamp01(sharpness));
            }
        }

        public void StopAll()
        {
            if (!_supported) return;
            MMVibrationManager.StopContinuousHaptic(false);
        }

        public static HapticTypes ResolvePreset(HapticKind kind, float intensity, float sharpness) => kind switch
        {
            HapticKind.Light => sharpness > 0.8f ? HapticTypes.RigidImpact : HapticTypes.LightImpact,
            HapticKind.Medium => HapticTypes.MediumImpact,
            HapticKind.Heavy => HapticTypes.HeavyImpact,
            HapticKind.Success => HapticTypes.Success,
            HapticKind.Failure => HapticTypes.Failure,
            HapticKind.Warning => HapticTypes.Warning,
            HapticKind.Selection => intensity > 0.35f ? HapticTypes.SoftImpact : HapticTypes.Selection,
            _ => HapticTypes.Selection,
        };
    }

    /// <summary>
    /// Anti-congestion &amp; coalescing haptic scheduler.
    /// Prevents actuator mud (&lt; 45ms window), enforces rolling pulse saturation caps,
    /// and executes multi-step rhythmic patterns with zero GC allocations.
    /// </summary>
    public sealed class HapticService
    {
        private struct PatternSlot
        {
            public bool Active;
            public FeedbackId SourceId;
            public SoundPriority Priority;
            public HapticKind FallbackKind;
            public HapticPulseStep[] Steps;
            public int NextStepIndex;
            public float StartUnscaledTime;
            public float EndUnscaledTime;

            // Active continuous interpolation state for iOS Core Haptics
            public bool ContinuousRunning;
            public float ContStartTime;
            public float ContEndTime;
            public float ContStartIntensity;
            public float ContEndIntensity;
            public float ContSharpness;
        }

        private readonly MonoBehaviour _host;
        private readonly IHapticDriver _driver;
        private readonly HapticEngineSettings _settings;
        private readonly PatternSlot[] _patternSlots;
        private readonly float[] _pulseRingTimestamps;

        private int _ringHead;
        private int _ringCount;
        private bool _enabled = true;
        private float _lastPulseTime = -10f;
        private float _lastPulseScore;

        public bool IsSupported => _driver.IsSupported;
        public bool IsEnabled => _enabled;

        public HapticService(MonoBehaviour host, HapticEngineSettings settings, IHapticDriver customDriver = null)
        {
            _host = host;
            _settings = settings ?? new HapticEngineSettings();
            _driver = customDriver ?? CreatePlatformDriver(_settings);

            int maxPatterns = Mathf.Clamp(_settings.maxConcurrentPatterns, 1, 6);
            _patternSlots = new PatternSlot[maxPatterns];

            int ringCap = Mathf.Clamp(_settings.maxPulsesPerRollingWindow * 2, 8, 64);
            _pulseRingTimestamps = new float[ringCap];
        }

        private static IHapticDriver CreatePlatformDriver(HapticEngineSettings settings)
        {
            if (Application.isEditor)
                return new NullHapticDriver();
            if (MMVibrationManager.iOS() || MMVibrationManager.Android())
                return new NiceVibrationsHapticDriver(settings);
            return new NullHapticDriver();
        }

        public void SetEnabled(bool enabled)
        {
            if (_enabled == enabled) return;
            _enabled = enabled;
            _driver.SetActive(enabled);
            if (!enabled) StopAll();
        }

        public void StopAll()
        {
            for (int i = 0; i < _patternSlots.Length; i++)
                _patternSlots[i].Active = false;
            _ringCount = 0;
            _lastPulseTime = -10f;
            _lastPulseScore = 0f;
            _driver.StopAll();
        }

        public void CancelCue(FeedbackId id)
        {
            if (id == FeedbackId.None) return;
            bool stoppedAny = false;
            for (int i = 0; i < _patternSlots.Length; i++)
            {
                if (_patternSlots[i].Active && _patternSlots[i].SourceId == id)
                {
                    _patternSlots[i].Active = false;
                    stoppedAny = true;
                }
            }
            if (stoppedAny) _driver.StopAll();
        }

        /// <summary>
        /// Triggers a configured haptic cue (either single transient or multi-step pattern)
        /// subject to user toggle, anti-mud coalescing, and rolling rate-limiting.
        /// </summary>
        public void TriggerCue(
            FeedbackId sourceId,
            SoundPriority priority,
            HapticCueConfig cue,
            float intensityOverride = -1f,
            float sharpnessOverride = -1f,
            int durationOverrideMs = -1,
            HapticPulseStep[] patternOverride = null)
        {
            if (!_enabled || cue == null || !cue.enabled) return;

            var steps = patternOverride != null && patternOverride.Length > 0 ? patternOverride : cue.pattern;
            if (steps != null && steps.Length > 0)
            {
                SchedulePattern(sourceId, priority, cue.fallbackKind, steps);
                return;
            }

            float intensity = intensityOverride >= 0f ? intensityOverride : cue.intensity;
            float sharpness = sharpnessOverride >= 0f ? sharpnessOverride : cue.sharpness;
            int durationMs = durationOverrideMs > 0 ? durationOverrideMs : cue.durationMs;
            TryFireSingleTransient(priority, intensity, sharpness, durationMs, cue.fallbackKind);
        }

        public void TriggerLegacyPreset(HapticKind kind, FeedbackRuntimeData runtimeData)
        {
            if (!_enabled) return;

            if (runtimeData != null && runtimeData.TryGetLegacyHaptic(kind, out var preset))
            {
                SoundPriority prio = kind is HapticKind.Heavy or HapticKind.Success or HapticKind.Failure or HapticKind.Warning
                    ? SoundPriority.P2_High
                    : SoundPriority.P4_Low;

                if (preset.pattern != null && preset.pattern.Length > 0)
                    SchedulePattern(FeedbackId.None, prio, kind, preset.pattern);
                else
                    TryFireSingleTransient(prio, preset.intensity, preset.sharpness, preset.durationMs, kind);
                return;
            }

            TryFireSingleTransient(SoundPriority.P4_Low, 0.35f, 0.6f, 15, kind);
        }

        private void TryFireSingleTransient(SoundPriority priority, float intensity, float sharpness, int durationMs, HapticKind fallbackKind)
        {
            if (intensity <= 0.01f) return;

            float now = Time.unscaledTime;
            float score = ComputePriorityScore(priority, intensity);

            // 1. Anti-mud coalescing window (< 45ms): only preempt if meaningfully stronger
            if (now - _lastPulseTime < _settings.coalesceWindowSec)
            {
                if (score <= _lastPulseScore + _settings.preemptScoreMargin)
                    return;
            }

            // 2. Rolling saturation guard: thin out P3-P5 micro-pulses when actuator queue is dense
            PruneRollingWindow(now);
            if (_ringCount >= _settings.maxPulsesPerRollingWindow && priority >= SoundPriority.P3_Medium)
                return;

            RecordPulse(now, score);
            _driver.PlayTransient(intensity, sharpness, durationMs, fallbackKind);
        }

        private void SchedulePattern(FeedbackId sourceId, SoundPriority priority, HapticKind fallbackKind, HapticPulseStep[] steps)
        {
            float now = Time.unscaledTime;
            PruneRollingWindow(now);
            if (_ringCount >= _settings.maxPulsesPerRollingWindow && priority >= SoundPriority.P4_Low)
                return;

            int slotIdx = AcquirePatternSlot(priority, now);
            if (slotIdx < 0) return;

            int maxEndMs = 0;
            for (int i = 0; i < steps.Length; i++)
            {
                var st = steps[i];
                if (st == null) continue;
                int stepEnd = st.delayMs + Mathf.Max(10, st.durationMs);
                if (stepEnd > maxEndMs) maxEndMs = stepEnd;
            }

            _patternSlots[slotIdx] = new PatternSlot
            {
                Active = true,
                SourceId = sourceId,
                Priority = priority,
                FallbackKind = fallbackKind,
                Steps = steps,
                NextStepIndex = 0,
                StartUnscaledTime = now,
                EndUnscaledTime = now + maxEndMs * 0.001f + 0.02f,
                ContinuousRunning = false,
            };

            // Advance immediately so 0ms steps fire on frame 0 with zero latency
            TickSlot(ref _patternSlots[slotIdx], now);
        }

        private int AcquirePatternSlot(SoundPriority incomingPriority, float now)
        {
            for (int i = 0; i < _patternSlots.Length; i++)
            {
                if (!_patternSlots[i].Active || now >= _patternSlots[i].EndUnscaledTime)
                    return i;
            }

            // Pool full: preempt lowest-priority (largest enum int) slot if incoming is at least as important
            int candidate = -1;
            int worstPrio = (int)incomingPriority;
            float oldestStart = float.MaxValue;

            for (int i = 0; i < _patternSlots.Length; i++)
            {
                int slotPrio = (int)_patternSlots[i].Priority;
                if (slotPrio > worstPrio || (slotPrio == worstPrio && _patternSlots[i].StartUnscaledTime < oldestStart))
                {
                    worstPrio = slotPrio;
                    oldestStart = _patternSlots[i].StartUnscaledTime;
                    candidate = i;
                }
            }

            if (candidate >= 0)
            {
                _driver.StopAll();
                _patternSlots[candidate].Active = false;
            }

            return candidate;
        }

        public void Tick(float nowUnscaled)
        {
            if (!_enabled) return;

            for (int i = 0; i < _patternSlots.Length; i++)
            {
                if (!_patternSlots[i].Active) continue;
                TickSlot(ref _patternSlots[i], nowUnscaled);
            }
        }

        private void TickSlot(ref PatternSlot slot, float now)
        {
            float elapsedMs = (now - slot.StartUnscaledTime) * 1000f;
            var steps = slot.Steps;

            while (slot.NextStepIndex < steps.Length)
            {
                var step = steps[slot.NextStepIndex];
                if (step == null)
                {
                    slot.NextStepIndex++;
                    continue;
                }

                if (elapsedMs < step.delayMs) break;

                slot.NextStepIndex++;
                float score = ComputePriorityScore(slot.Priority, Mathf.Max(step.intensity, step.endIntensity));
                RecordPulse(now, score);

                if (step.mode == HapticStepMode.Continuous)
                {
                    slot.ContinuousRunning = true;
                    slot.ContStartTime = now;
                    slot.ContEndTime = now + Mathf.Max(0.02f, step.durationMs * 0.001f);
                    slot.ContStartIntensity = step.intensity;
                    slot.ContEndIntensity = step.endIntensity;
                    slot.ContSharpness = step.sharpness;
                    _driver.PlayContinuous(step.intensity, step.endIntensity, step.sharpness, step.durationMs, slot.FallbackKind, _host);
                }
                else
                {
                    slot.ContinuousRunning = false;
                    _driver.PlayTransient(step.intensity, step.sharpness, step.durationMs, slot.FallbackKind);
                }
            }

            if (slot.ContinuousRunning)
            {
                if (now < slot.ContEndTime)
                {
                    float t = Mathf.InverseLerp(slot.ContStartTime, slot.ContEndTime, now);
                    float curIntensity = Mathf.Lerp(slot.ContStartIntensity, slot.ContEndIntensity, t);
                    _driver.UpdateContinuous(curIntensity, slot.ContSharpness);
                }
                else
                {
                    slot.ContinuousRunning = false;
                }
            }

            if (slot.NextStepIndex >= steps.Length && !slot.ContinuousRunning && now >= slot.EndUnscaledTime)
            {
                slot.Active = false;
            }
        }

        private void PruneRollingWindow(float now)
        {
            float window = _settings.rollingWindowSec;
            while (_ringCount > 0)
            {
                int tail = (_ringHead - _ringCount + _pulseRingTimestamps.Length) % _pulseRingTimestamps.Length;
                if (now - _pulseRingTimestamps[tail] > window)
                    _ringCount--;
                else
                    break;
            }
        }

        private void RecordPulse(float now, float score)
        {
            _lastPulseTime = now;
            _lastPulseScore = score;

            _pulseRingTimestamps[_ringHead] = now;
            _ringHead = (_ringHead + 1) % _pulseRingTimestamps.Length;
            if (_ringCount < _pulseRingTimestamps.Length)
                _ringCount++;
        }

        private static float ComputePriorityScore(SoundPriority priority, float intensity)
        {
            int tierWeight = Mathf.Clamp(6 - (int)priority, 1, 5);
            return tierWeight * 0.25f + Mathf.Clamp01(intensity);
        }
    }
}

