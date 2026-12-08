using System;
using System.Collections;
using GUPS.AntiCheat;
using GUPS.AntiCheat.Detector;
using UnityEngine;

#if UNITY_ANDROID
using GUPS.AntiCheat.Detector.Android;
using GUPS.AntiCheat.Detector.Mobile;
using GUPS.AntiCheat.Monitor.Android;
#endif

#if UNITY_STANDALONE
using GUPS.AntiCheat.Detector.Desktop;
#endif

using GUPS.AntiCheat.Monitor.Time;

namespace CarpFlow.Core
{
    /// <summary>
    /// Low-overhead runtime protection coordinator. Initializes GUPS detectors once on boot,
    /// strips player debug logs in release builds, and runs a 3.5s periodic integrity check with zero per-frame Update() cost.
    /// </summary>
    internal sealed class SecurityRuntimeShield : MonoBehaviour
    {
        internal static SecurityRuntimeShield Instance { get; private set; }
        internal static bool HasTamperSignal { get; private set; }
        internal static bool DelayedPenaltyTriggered { get; private set; }

        private static float _penaltyArmTime = -1f;
        private static int _tamperCount;

        private SaveService _save;
        private long _lastSessionUtcTicks;
        private float _lastSessionRealtime;

        internal static void AttachToHost(GameObject host, SaveService save)
        {
            if (host == null) return;

#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            Debug.unityLogger.logEnabled = false;
#endif

            EnsureAntiCheatMonitor();

            var shield = host.GetComponent<SecurityRuntimeShield>();
            if (shield == null) shield = host.AddComponent<SecurityRuntimeShield>();
            shield._save = save;
            shield._lastSessionUtcTicks = DateTime.UtcNow.Ticks;
            shield._lastSessionRealtime = Time.realtimeSinceStartup;
            Instance = shield;
        }

        private static void EnsureAntiCheatMonitor()
        {
            if (AntiCheatMonitor.Exists) return;

#if UNITY_2023_1_OR_NEWER
            var existing = FindObjectsByType<AntiCheatMonitor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (existing != null && existing.Length > 0) return;
#endif

            // Build inactive hierarchy so AntiCheatMonitor.Awake() discovers all children on activation
            var root = new GameObject("AntiCheat-Monitor");
            root.SetActive(false);

            var primitiveNode = new GameObject("PrimitiveDetector");
            primitiveNode.transform.SetParent(root.transform, false);
            primitiveNode.AddComponent<PrimitiveCheatingDetector>();

            var timeNode = new GameObject("TimeDetectors");
            timeNode.transform.SetParent(root.transform, false);
            timeNode.AddComponent<DeviceTimeMonitor>();
            timeNode.AddComponent<DeviceTimeCheatingDetector>();
            timeNode.AddComponent<GameTimeMonitor>();
            timeNode.AddComponent<GameTimeCheatingDetector>();

#if UNITY_ANDROID
            var mobileNode = new GameObject("AndroidDetectors");
            mobileNode.transform.SetParent(root.transform, false);
            mobileNode.AddComponent<MobileGenuineDetector>();
            mobileNode.AddComponent<AndroidPackageSourceMonitor>();
            mobileNode.AddComponent<AndroidPackageHashMonitor>();
            mobileNode.AddComponent<AndroidPackageFingerprintMonitor>();
            mobileNode.AddComponent<AndroidPackageLibraryMonitor>();
            mobileNode.AddComponent<AndroidPackageTamperingDetector>();
            mobileNode.AddComponent<AndroidInstalledApplicationMonitor>();
            mobileNode.AddComponent<AndroidDeviceCheatingDetector>();
#endif

#if UNITY_STANDALONE
            var desktopNode = new GameObject("DesktopDetectors");
            desktopNode.transform.SetParent(root.transform, false);
            desktopNode.AddComponent<ModLoaderDetector>();
            desktopNode.AddComponent<DebuggerDetector>();
#endif

            root.AddComponent<AntiCheatMonitor>();
            root.SetActive(true);
        }

        private void Start()
        {
            StartCoroutine(PeriodicIntegrityRoutine());
        }

        private IEnumerator PeriodicIntegrityRoutine()
        {
            var wait = new WaitForSecondsRealtime(3.5f);
            while (true)
            {
                yield return wait;

                if (_save != null)
                {
                    _save.VerifyIntegrity();
                }

                CheckClockDrift();
                EvaluateDelayedCanary();
            }
        }

        private void CheckClockDrift()
        {
            long nowUtc = DateTime.UtcNow.Ticks;
            float nowRt = Time.realtimeSinceStartup;

            double utcDeltaSec = TimeSpan.FromTicks(nowUtc - _lastSessionUtcTicks).TotalSeconds;
            double rtDeltaSec = nowRt - _lastSessionRealtime;

            // Only flag significant backward jumps or multi-hour leaps during an active session
            if (utcDeltaSec < -120.0 || Math.Abs(utcDeltaSec - rtDeltaSec) > 3600.0)
            {
                ReportTamper("clock_jump");
            }

            _lastSessionUtcTicks = nowUtc;
            _lastSessionRealtime = nowRt;
        }

        internal static void ReportTamper(string reason)
        {
            HasTamperSignal = true;
            _tamperCount++;
            ArmDelayedCanaryPenalty(reason);
        }

        internal static void ArmDelayedCanaryPenalty(string source)
        {
            HasTamperSignal = true;
            _tamperCount++;

            if (_penaltyArmTime < 0f && Application.isPlaying)
            {
                float delay = 45f + (Math.Abs(source?.GetHashCode() ?? 17) % 45);
                _penaltyArmTime = Time.realtimeSinceStartup + delay;
            }
        }

        private void EvaluateDelayedCanary()
        {
            if (_penaltyArmTime < 0f || DelayedPenaltyTriggered) return;
            if (Time.realtimeSinceStartup < _penaltyArmTime) return;

            DelayedPenaltyTriggered = true;

            if (_save != null && _save.Data != null)
            {
                // Non-local delayed response: resets unauthorized flags and forces clean save reconciliation
                _save.Data._vipReceiptOverride = false;
                _save.Data._debugUnlimitedWallet = 0;
                _save.VerifyIntegrity();
            }
        }

        internal static int TamperCount => _tamperCount;
    }
}
