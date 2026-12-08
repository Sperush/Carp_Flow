// System
using System;

// Unity
using UnityEngine;
using UnityEngine.SceneManagement;

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Watch;

// GUPS - AntiCheat
using GUPS.AntiCheat.Monitor.Time;

namespace GUPS.AntiCheat.Detector
{
    /// <summary>
    /// Detects speed hacks and fixed-delta tampering, and keeps a corrected clock for ProtectedTime.
    /// </summary>
    /// <remarks>
    /// Listens to the <see cref="GameTimeMonitor"/> on the same <see cref="GameObject"/>. Every 25 reports (about 2.5 s)
    /// a strict majority confirms a speed hack, and one tampered physics step confirms fixed-delta cheating. A clean
    /// window clears the detection. From the first deviating report, protected time follows real time, stays within one
    /// reference tick of it, and does not snap back to Unity.
    /// </remarks>
    /// <seealso cref="GUPS.AntiCheat.AntiCheatMonitor"/>
    [DefaultExecutionOrder(-1000)]
    public class GameTimeCheatingDetector : ADetector
    {
        // Name
        #region Name

        /// <inheritdoc/>
        public override String Name => "Game Time Cheating Detector";

        #endregion

        // Platform
        #region Platform

        /// <inheritdoc/>
        public override bool IsSupported => true;

        #endregion

        // Threat Rating
        #region Threat Rating

        /// <summary>
        /// False-positive likelihood sent with each detection. Hitches and scene loads do not move the reference clock, so this stays moderate.
        /// </summary>
        public float PossibilityOfFalsePositive { get; private set; } = 0.25f;

        /// <summary>
        /// The threat rating reported for every window of monitor reports that confirms cheating (Recommended: 25).
        /// </summary>
        [SerializeField]
        [Header("Threat Rating - Settings")]
        [Tooltip("The threat rating of this detector. It is reported for every window of monitor reports (about 2.5 seconds) that confirms cheating, so a hack that stays active keeps adding to the threat level (Recommended: 25).")]
        private uint threatRating = 25;

        /// <inheritdoc/>
        public override uint ThreatRating { get => this.threatRating; protected set => this.threatRating = value; }

        /// <summary>
        /// Gets whether the most recent evaluated window confirmed cheating of any kind. Cleared again by a clean window.
        /// </summary>
        public override bool PossibleCheatingDetected { get; protected set; } = false;

        /// <summary>
        /// Gets whether the most recent evaluated window confirmed clock speed manipulation.
        /// </summary>
        public bool DeltaTimeCheatingDetected { get; private set; } = false;

        /// <summary>
        /// Latest clock deviation. <see cref="ETimeDeviation.None"/> when the last window did not confirm a speed hack.
        /// </summary>
        public ETimeDeviation TimeDeviation { get; private set; } = ETimeDeviation.None;

        /// <summary>
        /// Gets whether the most recent evaluated window contained fixed delta time manipulation.
        /// </summary>
        public bool FixedDeltaTimeCheatingDetected { get; private set; } = false;

        #endregion

        // Detection
        #region Detection

        /// <summary>
        /// Whether to react to clock speed cheating (commonly used to speed up or slow down the game) (Recommended: true).
        /// </summary>
        [SerializeField]
        [Header("Detection - Settings")]
        [Tooltip("Enable if the detector should react on possible detected delta time cheating and notify listeners. Delta time cheating is commonly used to speed up or slow down your game (Recommended: true).")]
        private bool detectDeltaTimeCheating = true;

        /// <summary>
        /// Whether to react to fixed delta time cheating (used to skip physics updates, e.g. to walk through walls).
        /// Requires using the <c>ProtectedTime.fixedDeltaTime</c> setter to change the physics step (Recommended: true).
        /// </summary>
        [SerializeField]
        [Tooltip("Enable if the detector should react on possible detected fixed delta time cheating and notify listeners. Fixed delta time is responsible for physics updates. Cheaters set it to a very high value to skip physics, allowing them for example to walk through walls. A tampered value is written back immediately. Note: When enabled you have to use the ProtectedTime.fixedDeltaTime setter to change the fixed delta time (Recommended: true).")]
        private bool detectFixedDeltaTimeCheating = false;

        #endregion

        // Observable
        #region Observable

        /// <summary>
        /// Raised for every window that confirms cheating. Wire a reaction in the inspector without writing an observer.
        /// </summary>
        [Header("Observable - Settings")]
        [Tooltip("A unity event that is used to subscribe to the cheating detection events. It is useful if you do not want to write custom observers to subscribe to the detectors and simply attach a callback to the detector event through the inspector.")]
        public CheatingDetectionEvent<CheatingDetectionStatus> OnCheatingDetectionEvent = new CheatingDetectionEvent<CheatingDetectionStatus>();

        #endregion

        // Observer
        #region Observer

        /// <summary>
        /// Stores one monitor report and evaluates the window once it is full.
        /// </summary>
        /// <param name="_Subject">The status published by the game time monitor.</param>
        public override void OnNext(IWatchedSubject _Subject)
        {
            if (!this.IsActive)
            {
                return;
            }

            if (!(_Subject is GameTimeStatus var_GameTimeStatus))
            {
                return;
            }

            this.RecordDeltaTime(var_GameTimeStatus);

            this.RecordFixedDeltaTime();

            this.windowSamples++;

            if (this.windowSamples >= WindowSize)
            {
                this.EvaluateWindow();
            }
        }

        /// <summary>
        /// Counts this report for the window vote and updates the protected clock. An honest report uses a correction of 1.
        /// A deviating report uses 1 / speed factor and keeps the clock within one reference tick of real time.
        /// </summary>
        /// <param name="_GameTimeStatus">The game time status reported by the monitor.</param>
        private void RecordDeltaTime(GameTimeStatus _GameTimeStatus)
        {
            if (!this.detectDeltaTimeCheating)
            {
                return;
            }

            switch (_GameTimeStatus.Deviation)
            {
                case ETimeDeviation.Stopped:
                    this.stoppedCount++;
                    break;
                case ETimeDeviation.SlowedDown:
                    this.slowedDownCount++;
                    break;
                case ETimeDeviation.SpeedUp:
                    this.speedUpCount++;
                    break;
            }

            if (_GameTimeStatus.Deviation == ETimeDeviation.None)
            {
                // Honest report: follow Unity at normal speed and lift the reference limit.
                this.correction = 1.0;
                this.referenceGuard = false;
                this.referenceElapsed = _GameTimeStatus.ReferenceElapsed;
                this.addedUnscaled = 0.0;
                this.addedRealtime = 0.0;
                return;
            }

            this.TimeDeviation = _GameTimeStatus.Deviation;

            // Stay on the corrected clock from here on, so a later clean window does not jump back to Unity.
            this.protectedClockEngaged = true;
            this.correction = ToCorrection(_GameTimeStatus.SpeedFactor);

            // No reference time on this report, for example the demo slider.
            if (_GameTimeStatus.ReferenceElapsed <= 0.0 && this.referenceElapsed <= 0.0)
            {
                this.addedUnscaled = 0.0;
                this.addedRealtime = 0.0;
                return;
            }

            double var_RealAdvance = _GameTimeStatus.ReferenceElapsed - this.referenceElapsed;

            if (var_RealAdvance < 0.0)
            {
                var_RealAdvance = 0.0;
            }

            if (!this.referenceGuard)
            {
                // First deviating report: give back any time the last interval gained ahead of the reference.
                this.ReconcileInterval(var_RealAdvance);
                this.referenceGuard = true;
            }
            else
            {
                double var_Behind = this.syncedUnscaled + var_RealAdvance - this.unscaledTime;

                if (var_Behind > 0.0)
                {
                    // Behind the reference: catch up by at most one frame, so a hitch stays small.
                    double var_Step = Math.Min(var_Behind, UnityEngine.Time.maximumDeltaTime);
                    this.AddScaledClocks(var_Step);
                    this.AddRealtime(var_Step);
                    this.unscaledDeltaTime += (float)var_Step;
                    this.deltaTime = this.unscaledDeltaTime * this.TimeScale;
                }
            }

            this.syncedUnscaled = this.unscaledTime;
            this.referenceElapsed = _GameTimeStatus.ReferenceElapsed;
            this.addedUnscaled = 0.0;
            this.addedRealtime = 0.0;
        }

        /// <summary>
        /// Aligns the last interval with the reference. Extra time is given back; a shortfall is caught up.
        /// </summary>
        /// <param name="_RealAdvance">Real seconds the reference advanced during the interval.</param>
        private void ReconcileInterval(double _RealAdvance)
        {
            double var_ExcessUnscaled = this.addedUnscaled - _RealAdvance;
            double var_ExcessRealtime = this.addedRealtime - _RealAdvance;

            if (var_ExcessUnscaled > 0.0)
            {
                this.AddScaledClocks(-var_ExcessUnscaled);
                this.unscaledDeltaTime = 0.0f;
                this.deltaTime = 0.0f;
            }
            else if (var_ExcessUnscaled < 0.0)
            {
                double var_Step = Math.Min(-var_ExcessUnscaled, UnityEngine.Time.maximumDeltaTime);
                this.AddScaledClocks(var_Step);
                this.unscaledDeltaTime += (float)var_Step;
                this.deltaTime = this.unscaledDeltaTime * this.TimeScale;
            }

            if (var_ExcessRealtime > 0.0)
            {
                this.AddRealtime(-var_ExcessRealtime);
            }
            else if (var_ExcessRealtime < 0.0)
            {
                this.AddRealtime(Math.Min(-var_ExcessRealtime, UnityEngine.Time.maximumDeltaTime));
            }
        }

        /// <summary>
        /// Restores <see cref="UnityEngine.Time.fixedDeltaTime"/> when it no longer matches the sanctioned value.
        /// </summary>
        private void RecordFixedDeltaTime()
        {
            if (!this.detectFixedDeltaTimeCheating)
            {
                return;
            }

            if (Math.Abs(UnityEngine.Time.fixedDeltaTime - this.fixedDeltaTime) <= FixedDeltaTimeEpsilon)
            {
                return;
            }

            this.fixedTamperCount++;

            // Put the sanctioned physics step back.
            UnityEngine.Time.fixedDeltaTime = this.fixedDeltaTime;
        }

        /// <summary>
        /// Closes the current window, updates the detection flags and notifies when cheating was confirmed.
        /// </summary>
        private void EvaluateWindow()
        {
            const int var_Required = WindowSize / 2 + 1;

            bool var_DeltaCheating = this.detectDeltaTimeCheating
                && (this.stoppedCount >= var_Required || this.slowedDownCount >= var_Required || this.speedUpCount >= var_Required);

            bool var_FixedCheating = this.detectFixedDeltaTimeCheating && this.fixedTamperCount > 0;

            this.DeltaTimeCheatingDetected = var_DeltaCheating;
            this.FixedDeltaTimeCheatingDetected = var_FixedCheating;
            this.PossibleCheatingDetected = var_DeltaCheating || var_FixedCheating;

            if (!var_DeltaCheating)
            {
                this.TimeDeviation = ETimeDeviation.None;
            }

            this.windowSamples = 0;
            this.stoppedCount = 0;
            this.slowedDownCount = 0;
            this.speedUpCount = 0;
            this.fixedTamperCount = 0;

            if (!this.PossibleCheatingDetected)
            {
                return;
            }

            CheatingDetectionStatus var_Status = new CheatingDetectionStatus(this.PossibilityOfFalsePositive, this.ThreatRating);

            this.Notify(var_Status);

            this.OnCheatingDetectionEvent?.Invoke(var_Status);
        }

        /// <inheritdoc/>
        public override void OnError(Exception _Error)
        {
            // Does nothing.
        }

        /// <inheritdoc/>
        public override void OnCompleted()
        {
            // Does nothing.
        }

        #endregion

        // Game Time Monitor
        #region Game Time Monitor

        /// <summary>
        /// The game time monitor this detector observes, if any.
        /// </summary>
        private GameTimeMonitor gameTimeMonitor;

        /// <summary>
        /// Subscription to the monitor. Disposed on destroy.
        /// </summary>
        private IDisposable subscription;

        #endregion

        // Lifecycle
        #region Lifecycle

        /// <summary>
        /// Subscribes to the <see cref="GameTimeMonitor"/> on this <see cref="GameObject"/> and hooks scene loading.
        /// </summary>
        protected override void Awake()
        {
            base.Awake();

            this.previousRealtime = UnityEngine.Time.realtimeSinceStartupAsDouble;
            this.fixedDeltaTime = UnityEngine.Time.fixedDeltaTime;

            SceneManager.sceneLoaded += this.OnLevelFinishedLoading;

            this.gameTimeMonitor = this.GetComponent<GameTimeMonitor>();

            if (this.gameTimeMonitor == null)
            {
                UnityEngine.Debug.LogWarning("GameTimeCheatingDetector requires a GameTimeMonitor to be present on the same game object.");
                return;
            }

            this.subscription = this.gameTimeMonitor.Subscribe(this);
        }

        /// <summary>
        /// Advances the protected clock. Runs early so ProtectedTime stays constant for the rest of the frame, like <see cref="UnityEngine.Time"/>.
        /// </summary>
        protected virtual void Update()
        {
            this.UpdateTime();
        }

        /// <summary>
        /// Unsubscribes from the monitor and unhooks scene loading.
        /// </summary>
        protected virtual void OnDestroy()
        {
            if (this.subscription != null)
            {
                this.subscription.Dispose();
                this.subscription = null;
            }

            SceneManager.sceneLoaded -= this.OnLevelFinishedLoading;
        }

        /// <summary>
        /// Resets the protected time since level load when a new scene is loaded.
        /// </summary>
        /// <param name="_Scene">The loaded scene.</param>
        /// <param name="_Mode">The scene loading mode.</param>
        protected virtual void OnLevelFinishedLoading(Scene _Scene, LoadSceneMode _Mode)
        {
            this.timeSinceLevelLoad = 0.0;
        }

        #endregion

        // Confirmation
        #region Confirmation

        /// <summary>
        /// Reports per evaluation window. About 2.5 seconds. A strict majority confirms a speed hack.
        /// </summary>
        private const int WindowSize = 25;

        /// <summary>
        /// Allowed difference between the live and the sanctioned fixed delta time before it counts as tampering.
        /// </summary>
        private const float FixedDeltaTimeEpsilon = 0.0001f;

        /// <summary>
        /// Reports received in the current window.
        /// </summary>
        private int windowSamples = 0;

        /// <summary>
        /// Reports in the current window that classified as <see cref="ETimeDeviation.Stopped"/>.
        /// </summary>
        private int stoppedCount = 0;

        /// <summary>
        /// Reports in the current window that classified as <see cref="ETimeDeviation.SlowedDown"/>.
        /// </summary>
        private int slowedDownCount = 0;

        /// <summary>
        /// Reports in the current window that classified as <see cref="ETimeDeviation.SpeedUp"/>.
        /// </summary>
        private int speedUpCount = 0;

        /// <summary>
        /// Reports in the current window at which the fixed delta time had been tampered with.
        /// </summary>
        private int fixedTamperCount = 0;

        /// <summary>
        /// Smallest speed factor used for the correction. Stops a stopped clock from dividing by zero.
        /// </summary>
        private const double MinSpeedFactor = 0.01;

        /// <summary>
        /// Largest speed factor used for the correction. Only a frozen reference, reported as infinity, reaches it.
        /// </summary>
        private const double MaxSpeedFactor = 1000000.0;

        /// <summary>
        /// Turns a measured speed factor into the scale applied to Unity's real frame time.
        /// </summary>
        /// <param name="_SpeedFactor">Unity elapsed divided by real elapsed.</param>
        /// <returns>1 / speed factor, clamped to a finite range.</returns>
        private static double ToCorrection(float _SpeedFactor)
        {
            double var_Factor = _SpeedFactor;

            if (double.IsNaN(var_Factor) || var_Factor < MinSpeedFactor)
            {
                var_Factor = MinSpeedFactor;
            }
            else if (double.IsInfinity(var_Factor) || var_Factor > MaxSpeedFactor)
            {
                var_Factor = MaxSpeedFactor;
            }

            return 1.0 / var_Factor;
        }

        #endregion

        // Time
        #region Time

        /// <summary>
        /// True after the first deviating report. The protected clock then runs on its own and no longer copies Unity.
        /// </summary>
        private bool protectedClockEngaged = false;

        /// <summary>
        /// Scale applied to Unity's real frame time. 1 when the clock looks honest, otherwise 1 / speed factor.
        /// </summary>
        private double correction = 1.0;

        /// <summary>
        /// True while the latest report shows a hack and includes a reference time. The clock then cannot run more than one tick ahead.
        /// </summary>
        private bool referenceGuard = false;

        /// <summary>
        /// Reference elapsed seconds at the latest report.
        /// </summary>
        private double referenceElapsed = 0.0;

        /// <summary>
        /// Protected unscaled time at the last report. The clock may run at most one reference tick past this.
        /// </summary>
        private double syncedUnscaled = 0.0;

        /// <summary>
        /// Protected unscaled time added since the previous report.
        /// </summary>
        private double addedUnscaled = 0.0;

        /// <summary>
        /// Protected realtime added since the previous report.
        /// </summary>
        private double addedRealtime = 0.0;

        /// <summary>
        /// <see cref="UnityEngine.Time.realtimeSinceStartupAsDouble"/> at the previous frame.
        /// </summary>
        private double previousRealtime;

        // Protected clock state. Accumulated in double so long sessions do not drift.
        private double time;
        private double unscaledTime;
        private double realtimeSinceStartup;
        private double timeSinceLevelLoad;
        private float deltaTime;
        private float unscaledDeltaTime;

        /// <summary>
        /// Sanctioned fixed delta time, set through <see cref="FixedDeltaTime"/>.
        /// </summary>
        private float fixedDeltaTime;

        internal float Time { get { return this.protectedClockEngaged ? (float)this.time : UnityEngine.Time.time; } }
        internal float DeltaTime { get { return this.protectedClockEngaged ? this.deltaTime : UnityEngine.Time.deltaTime; } }
        internal float UnscaledTime { get { return this.protectedClockEngaged ? (float)this.unscaledTime : UnityEngine.Time.unscaledTime; } }
        internal float UnscaledDeltaTime { get { return this.protectedClockEngaged ? this.unscaledDeltaTime : UnityEngine.Time.unscaledDeltaTime; } }
        internal float RealtimeSinceStartup { get { return this.protectedClockEngaged ? (float)this.realtimeSinceStartup : UnityEngine.Time.realtimeSinceStartup; } }
        internal float TimeSinceLevelLoad { get { return this.protectedClockEngaged ? (float)this.timeSinceLevelLoad : UnityEngine.Time.timeSinceLevelLoad; } }
        internal float TimeScale { get { return UnityEngine.Time.timeScale; } }

        /// <summary>
        /// Sanctioned fixed delta time. While detection is on, the getter returns this value and the setter is the way to change it.
        /// </summary>
        internal float FixedDeltaTime
        {
            get { return this.detectFixedDeltaTimeCheating ? this.fixedDeltaTime : UnityEngine.Time.fixedDeltaTime; }
            set { this.fixedDeltaTime = value; UnityEngine.Time.fixedDeltaTime = value; }
        }

        /// <summary>
        /// Advances the protected clock by one frame. Before the first hack report it copies Unity. After that it adds
        /// corrected real time, and while a hack is active it will not run more than one reference tick ahead.
        /// </summary>
        private void UpdateTime()
        {
            double var_RealtimeNow = UnityEngine.Time.realtimeSinceStartupAsDouble;
            double var_UnityRealDelta = var_RealtimeNow - this.previousRealtime;

            this.previousRealtime = var_RealtimeNow;

            if (var_UnityRealDelta < 0.0)
            {
                var_UnityRealDelta = 0.0;
            }

            if (!this.protectedClockEngaged)
            {
                double var_UnscaledStep = UnityEngine.Time.unscaledTimeAsDouble - this.unscaledTime;

                if (var_UnscaledStep > 0.0)
                {
                    this.addedUnscaled += var_UnscaledStep;
                }

                this.addedRealtime += var_UnityRealDelta;

                this.time = UnityEngine.Time.timeAsDouble;
                this.unscaledTime = UnityEngine.Time.unscaledTimeAsDouble;
                this.deltaTime = UnityEngine.Time.deltaTime;
                this.unscaledDeltaTime = UnityEngine.Time.unscaledDeltaTime;
                this.realtimeSinceStartup = var_RealtimeNow;
                this.timeSinceLevelLoad = UnityEngine.Time.timeSinceLevelLoadAsDouble;
                return;
            }

            // Unity's real frame time, scaled back toward real time.
            double var_CorrectedDelta = var_UnityRealDelta * this.correction;

            if (this.referenceGuard)
            {
                // Do not run more than one reference tick ahead. Extra time is dropped.
                double var_Room = this.syncedUnscaled + RealTimeReference.IntervalSeconds - this.unscaledTime;

                if (var_Room < 0.0)
                {
                    var_Room = 0.0;
                }

                if (var_CorrectedDelta > var_Room)
                {
                    var_CorrectedDelta = var_Room;
                }
            }

            double var_ClampedDelta = Math.Min(var_CorrectedDelta, UnityEngine.Time.maximumDeltaTime);
            double var_RealtimeDelta = this.referenceGuard ? var_ClampedDelta : var_CorrectedDelta;

            this.unscaledDeltaTime = (float)var_ClampedDelta;
            this.deltaTime = this.unscaledDeltaTime * this.TimeScale;

            this.unscaledTime += this.unscaledDeltaTime;
            this.time += this.deltaTime;
            this.timeSinceLevelLoad += this.deltaTime;
            this.realtimeSinceStartup += var_RealtimeDelta;

            this.addedUnscaled += var_ClampedDelta;
            this.addedRealtime += var_RealtimeDelta;
        }

        /// <summary>
        /// Adds unscaled seconds to the gameplay clocks. A negative step gives time back. Scaled clocks also apply <see cref="TimeScale"/>.
        /// </summary>
        /// <param name="_UnscaledDelta">Unscaled seconds to add.</param>
        private void AddScaledClocks(double _UnscaledDelta)
        {
            double var_Scaled = _UnscaledDelta * this.TimeScale;

            this.unscaledTime = Math.Max(0.0, this.unscaledTime + _UnscaledDelta);
            this.time = Math.Max(0.0, this.time + var_Scaled);
            this.timeSinceLevelLoad = Math.Max(0.0, this.timeSinceLevelLoad + var_Scaled);
        }

        /// <summary>
        /// Adds a step to <see cref="realtimeSinceStartup"/>. The step may be negative.
        /// </summary>
        /// <param name="_Delta">Seconds to add.</param>
        private void AddRealtime(double _Delta)
        {
            this.realtimeSinceStartup = Math.Max(0.0, this.realtimeSinceStartup + _Delta);
        }

        #endregion
    }
}
