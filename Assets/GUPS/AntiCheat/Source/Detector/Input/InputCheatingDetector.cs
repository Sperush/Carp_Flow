#if ENABLE_INPUT_SYSTEM

// System
using System;
using System.Collections.Generic;

// Unity
using UnityEngine;

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Input;
using GUPS.AntiCheat.Core.Watch;

// GUPS - AntiCheat
using GUPS.AntiCheat.Monitor.Input;

namespace GUPS.AntiCheat.Detector.Input
{
    /// <summary>
    /// Detects auto clickers, macros and other inhuman input rates from the statistics published by the
    /// <see cref="InputMonitor"/>. Reports an input once it reaches <see cref="CheatingPressesPerSecond"/> (Default: 30).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Also holds <see cref="MaxPressesPerSecond"/> (Default: 10), the rate <c>ProtectedInput</c> lets through per
    /// input and device. An input is reported at most once per <see cref="ReportInterval"/>; inputs currently above
    /// the threshold can be queried with <see cref="IsFlagged(InputId)"/>. Rates are evaluated per device, so several
    /// players on separate controllers are judged individually.
    /// </para>
    /// <para>
    /// Subscribes on awake to the <see cref="InputMonitor"/> on the same <see cref="GameObject"/>.
    /// </para>
    /// </remarks>
    /// <seealso cref="GUPS.AntiCheat.AntiCheatMonitor"/>
    /// <seealso cref="InputMonitor"/>
    public class InputCheatingDetector : ADetector
    {
        // Name
        #region Name

        /// <inheritdoc/>
        public override String Name => "Input Cheating Detector";

        #endregion

        // Platform
        #region Platform

        /// <inheritdoc/>
        public override bool IsSupported => true;

        #endregion

        // Threat Rating
        #region Threat Rating

        /// <summary>
        /// The false-positive likelihood reported with each detection; fast legitimate techniques can briefly reach
        /// high rates (Recommended: 0.3).
        /// </summary>
        [SerializeField]
        [Header("Threat Rating - Settings")]
        [Tooltip("The possibility of a false positive when assessing an input rate detection. Very fast legitimate clicking techniques can briefly reach high rates (Recommended: 0.3).")]
        [Range(0f, 1f)]
        private float possibilityOfFalsePositive = 0.3f;

        /// <summary>
        /// Gets the false-positive likelihood reported with each detection.
        /// </summary>
        public float PossibilityOfFalsePositive => this.possibilityOfFalsePositive;

        /// <summary>
        /// The threat rating reported on every detection (Recommended: 100).
        /// </summary>
        [SerializeField]
        [Tooltip("The threat rating of this detector (Recommended: 100).")]
        private uint threatRating = 100;

        /// <inheritdoc/>
        public override uint ThreatRating { get => this.threatRating; protected set => this.threatRating = value; }

        /// <inheritdoc/>
        public override bool PossibleCheatingDetected { get; protected set; } = false;

        #endregion

        // Detection
        #region Detection

        /// <summary>
        /// The presses per second an input may fire through <c>ProtectedInput</c> (Default: 10).
        /// </summary>
        [SerializeField]
        [Min(1)]
        [Header("Detection - Settings")]
        [Tooltip("The presses per second allowed per input through ProtectedInput. With 10 an input fires at most every 100 ms; an earlier press is kept and fires once the interval has passed (Default: 10).")]
        private uint maxPressesPerSecond = 10;

        /// <summary>
        /// Gets or sets the presses per second allowed per input through <c>ProtectedInput</c> (at least 1).
        /// </summary>
        public uint MaxPressesPerSecond
        {
            get => this.maxPressesPerSecond;
            set => this.maxPressesPerSecond = Math.Max(1u, value);
        }

        /// <summary>
        /// Gets the minimum interval between two guarded presses in seconds (<c>1 / MaxPressesPerSecond</c>).
        /// </summary>
        public double MinPressInterval => 1.0 / Math.Max(1u, this.maxPressesPerSecond);

        /// <summary>
        /// The presses per second from which on an input is considered cheating (Default: 30).
        /// </summary>
        [SerializeField]
        [Min(1)]
        [Tooltip("The presses per second from which on an input is considered driven by an auto clicker or macro. Humans rarely exceed 10-15 (Default: 30).")]
        private uint cheatingPressesPerSecond = 30;

        /// <summary>
        /// Gets or sets the presses per second from which on an input is considered cheating (at least 1).
        /// </summary>
        public uint CheatingPressesPerSecond
        {
            get => this.cheatingPressesPerSecond;
            set => this.cheatingPressesPerSecond = Math.Max(1u, value);
        }

        /// <summary>
        /// How the presses per second are derived from the window (Default: Peak).
        /// </summary>
        [SerializeField]
        [Tooltip("Peak: most presses within any second of the window, reacts within a second. Average: presses divided by window length, needs a sustained rate (Recommended: Peak).")]
        private EInputRateMode rateMode = EInputRateMode.Peak;

        /// <summary>
        /// Gets or sets how the presses per second are derived from the window.
        /// </summary>
        public EInputRateMode RateMode { get => this.rateMode; set => this.rateMode = value; }

        /// <summary>
        /// Minimum seconds between two reports of the same input while it stays above the threshold (Default: 5).
        /// </summary>
        [SerializeField]
        [Range(0f, 60f)]
        [Tooltip("An input above the threshold is reported at most once per this many seconds, so a running auto clicker raises the threat level steadily instead of every frame (Recommended: 5).")]
        private float reportInterval = 5f;

        /// <summary>
        /// Gets or sets the minimum seconds between two reports of the same input.
        /// </summary>
        public float ReportInterval { get => this.reportInterval; set => this.reportInterval = Mathf.Max(0f, value); }

        /// <summary>
        /// The real time of the last report per input.
        /// </summary>
        private readonly Dictionary<InputId, double> lastReportTimes = new Dictionary<InputId, double>();

        /// <summary>
        /// Inputs currently at or above the cheating threshold.
        /// </summary>
        private readonly HashSet<InputId> flaggedInputs = new HashSet<InputId>();

        /// <summary>
        /// Scratch list for unflagging without allocation.
        /// </summary>
        private readonly List<InputId> unflagScratch = new List<InputId>();

        /// <summary>
        /// Gets the input of the last detection, <see cref="InputId.None"/> if none.
        /// </summary>
        public InputId LastDetectedInput { get; private set; } = InputId.None;

        /// <summary>
        /// Gets the presses per second of the last detection.
        /// </summary>
        public float LastDetectedPressesPerSecond { get; private set; }

        /// <summary>
        /// Gets the number of inputs currently at or above the cheating threshold.
        /// </summary>
        public int FlaggedInputCount => this.flaggedInputs.Count;

        /// <summary>
        /// Returns whether the input is currently at or above the cheating threshold.
        /// </summary>
        /// <param name="_Input">The input to check.</param>
        /// <returns><c>true</c> if the input is currently flagged as cheating.</returns>
        public bool IsFlagged(InputId _Input)
        {
            return this.flaggedInputs.Contains(_Input);
        }

        /// <summary>
        /// Returns the presses per second of a status according to the configured <see cref="RateMode"/>.
        /// </summary>
        /// <param name="_Status">The monitor status.</param>
        /// <returns>The presses per second.</returns>
        private float GetRate(InputStatus _Status)
        {
            return this.rateMode == EInputRateMode.Average ? _Status.AveragePressesPerSecond : _Status.PeakPressesPerSecond;
        }

        #endregion

        // Observable
        #region Observable

        /// <summary>
        /// Unity event raised on every detection, for reactions wired through the inspector.
        /// </summary>
        [Header("Observable - Settings")]
        [Tooltip("A unity event that is used to subscribe to the cheating detection events. It is useful if you do not want to write custom observers to subscribe to the detectors and simply attach a callback to the detector event through the inspector.")]
        public CheatingDetectionEvent<InputCheatingDetectionStatus> OnCheatingDetectionEvent = new CheatingDetectionEvent<InputCheatingDetectionStatus>();

        #endregion

        // Observer
        #region Observer

        /// <summary>
        /// Reports the input as cheating when its rate reaches <see cref="CheatingPressesPerSecond"/>.
        /// </summary>
        /// <param name="_Subject">The status published by the <see cref="InputMonitor"/>.</param>
        public override void OnNext(IWatchedSubject _Subject)
        {
            if (!this.IsActive)
            {
                return;
            }

            if (!(_Subject is InputStatus var_Status))
            {
                return;
            }

            float var_Rate = this.GetRate(var_Status);

            if (var_Rate < this.cheatingPressesPerSecond)
            {
                return;
            }

            this.PossibleCheatingDetected = true;
            this.LastDetectedInput = var_Status.Input;
            this.LastDetectedPressesPerSecond = var_Rate;

            this.flaggedInputs.Add(var_Status.Input);

            // One report per input and report interval.
            double var_Now = InputPressTracker.Now();

            if (this.lastReportTimes.TryGetValue(var_Status.Input, out double var_LastReport) && var_Now - var_LastReport < this.reportInterval)
            {
                return;
            }

            this.lastReportTimes[var_Status.Input] = var_Now;

            InputCheatingDetectionStatus var_Detection = new InputCheatingDetectionStatus(this.possibilityOfFalsePositive, this.threatRating, var_Status.Input, var_Rate, this.cheatingPressesPerSecond, this.maxPressesPerSecond, this.rateMode);

            UnityEngine.Debug.LogWarning(String.Format("[GUPS][AntiCheat] InputCheatingDetector detected inhuman input rate: {0}", var_Detection));

            this.Notify(var_Detection);

            this.OnCheatingDetectionEvent?.Invoke(var_Detection);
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

        // Input Monitor
        #region Input Monitor

        /// <summary>
        /// The observed input monitor.
        /// </summary>
        private InputMonitor inputMonitor;

        /// <summary>
        /// Gets the observed input monitor, <c>null</c> if none is on the same GameObject.
        /// </summary>
        public InputMonitor Monitor => this.inputMonitor;

        #endregion

        // Lifecycle
        #region Lifecycle

        /// <summary>
        /// Subscribes to the <see cref="InputMonitor"/> on the same <see cref="GameObject"/>.
        /// </summary>
        protected override void Awake()
        {
            base.Awake();

            this.inputMonitor = this.GetComponent<InputMonitor>();

            if (this.inputMonitor == null)
            {
                UnityEngine.Debug.LogWarning("[GUPS][AntiCheat] InputCheatingDetector requires an InputMonitor to be present on the same game object.");
                return;
            }

            this.inputMonitor.Subscribe(this);
        }

        /// <summary>
        /// Unflags inputs that dropped below the threshold.
        /// </summary>
        protected virtual void Update()
        {
            if (this.flaggedInputs.Count == 0 || this.inputMonitor == null)
            {
                return;
            }

            this.unflagScratch.Clear();

            foreach (InputId var_Input in this.flaggedInputs)
            {
                if (this.GetRate(this.inputMonitor.GetStatus(var_Input)) < this.cheatingPressesPerSecond)
                {
                    this.unflagScratch.Add(var_Input);
                }
            }

            for (int i = 0; i < this.unflagScratch.Count; i++)
            {
                this.flaggedInputs.Remove(this.unflagScratch[i]);
            }
        }

        /// <summary>
        /// Keeps the thresholds consistent when edited in the inspector.
        /// </summary>
        protected virtual void OnValidate()
        {
            this.maxPressesPerSecond = Math.Max(1u, this.maxPressesPerSecond);
            this.cheatingPressesPerSecond = Math.Max(Math.Max(1u, this.cheatingPressesPerSecond), this.maxPressesPerSecond);
            this.reportInterval = Mathf.Max(0f, this.reportInterval);
        }

        #endregion
    }
}

#endif
