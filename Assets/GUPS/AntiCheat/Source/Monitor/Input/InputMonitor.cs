#if ENABLE_INPUT_SYSTEM

// System
using System;
using System.Collections.Generic;

// Unity
using UnityEngine;

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Input;

namespace GUPS.AntiCheat.Monitor.Input
{
    /// <summary>
    /// Monitors all player inputs (keys, mouse buttons, gamepad buttons, touches, button actions) separately per input
    /// and device within a sliding window (Default: 5 seconds) and notifies observers with an <see cref="InputStatus"/>
    /// on every press.
    /// </summary>
    /// <remarks>
    /// Presses are read sub-frame accurately from the raw input events and stamped with the event time (see
    /// <see cref="InputSystemInputSource"/>). The same button on two gamepads is two inputs, so local multiplayer does
    /// not add up to an inhuman rate. Notifications are raised from <c>Update</c>, at most once per input and frame.
    /// Pair with the <c>InputCheatingDetector</c> on the same <see cref="GameObject"/>.
    /// </remarks>
    /// <seealso cref="GUPS.AntiCheat.Detector.Input.InputCheatingDetector"/>
    /// <seealso cref="GUPS.AntiCheat.Protected.Input.ProtectedInput"/>
    public class InputMonitor : AMonitor
    {
        // Name
        #region Name

        /// <inheritdoc/>
        public override String Name => "Input Monitor";

        #endregion

        // Window
        #region Window

        /// <summary>
        /// The window length in seconds (Default: 5).
        /// </summary>
        [SerializeField]
        [Range(1f, 60f)]
        [Header("Input Window - Settings")]
        [Tooltip("The length of the sliding window in seconds within which presses are counted per input (Recommended: 5).")]
        private float windowSeconds = 5f;

        /// <summary>
        /// Gets or sets the window length in seconds (1 - 60).
        /// </summary>
        public float WindowSeconds
        {
            get => this.windowSeconds;
            set
            {
                this.windowSeconds = Mathf.Clamp(value, 1f, 60f);

                if (this.tracker != null)
                {
                    this.tracker.WindowSeconds = this.windowSeconds;
                }
            }
        }

        #endregion

        // Tracker
        #region Tracker

        /// <summary>
        /// The tracker collecting the raw presses.
        /// </summary>
        private InputPressTracker tracker;

        /// <summary>
        /// Inputs pressed since the last <see cref="OnUpdate"/>, awaiting notification.
        /// </summary>
        private readonly List<InputPressHistory> pendingNotifications = new List<InputPressHistory>();

        /// <summary>
        /// Gets the tracker. Created on first access, so <c>ProtectedInput</c> can use it before the monitor started.
        /// </summary>
        public InputPressTracker Tracker
        {
            get
            {
                if (this.tracker == null)
                {
                    this.tracker = new InputPressTracker(this.windowSeconds);
                    this.tracker.PressRecorded += this.OnPressRecorded;
                }

                return this.tracker;
            }
        }

        /// <summary>
        /// Gets whether presses are observed sub-frame accurately.
        /// </summary>
        public bool SubFrameAccurate => this.Tracker.SupportsSubFramePresses;

        /// <summary>
        /// Gets all inputs pressed since the monitor was created.
        /// </summary>
        public Dictionary<InputId, InputPressHistory>.KeyCollection MonitoredInputs => this.Tracker.TrackedInputs;

        /// <summary>
        /// Polls the source for this frame if not done yet. Called every <c>Update</c>; call it for up to date
        /// statistics earlier in the frame (e.g. <c>FixedUpdate</c>).
        /// </summary>
        public void Poll()
        {
            this.Tracker.Poll();
        }

        /// <summary>
        /// Returns the history of an input, <c>null</c> if never pressed.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The history or <c>null</c>.</returns>
        public InputPressHistory GetHistory(InputId _Input)
        {
            return this.Tracker.GetHistory(_Input);
        }

        /// <summary>
        /// Returns the presses of an input within the window.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The number of presses within the window.</returns>
        public int GetPressCount(InputId _Input)
        {
            return this.Tracker.GetPressCount(_Input);
        }

        /// <summary>
        /// Returns the peak presses per second of an input within the window.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The peak presses per second.</returns>
        public int GetPeakPressesPerSecond(InputId _Input)
        {
            return this.Tracker.GetPeakPressesPerSecond(_Input);
        }

        /// <summary>
        /// Returns the average presses per second of an input over the window.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The average presses per second.</returns>
        public float GetAveragePressesPerSecond(InputId _Input)
        {
            return this.Tracker.GetAveragePressesPerSecond(_Input);
        }

        /// <summary>
        /// Returns the current status of an input.
        /// </summary>
        /// <param name="_Input">The input to describe.</param>
        /// <returns>The status snapshot; all counts are zero if the input was never pressed.</returns>
        public InputStatus GetStatus(InputId _Input)
        {
            InputPressHistory var_History = this.Tracker.GetHistory(_Input);

            if (var_History == null)
            {
                return new InputStatus(_Input, 0, this.windowSeconds, 0, 0f, double.NegativeInfinity, this.SubFrameAccurate);
            }

            return this.BuildStatus(var_History, InputPressTracker.Now());
        }

        /// <summary>
        /// Builds a status from a history.
        /// </summary>
        /// <param name="_History">The history to describe.</param>
        /// <param name="_Now">The current real time in seconds.</param>
        /// <returns>The status snapshot.</returns>
        private InputStatus BuildStatus(InputPressHistory _History, double _Now)
        {
            double var_Window = this.Tracker.WindowSeconds;

            int var_Count = _History.Prune(_Now, var_Window);
            int var_Peak = _History.GetPeakPressesPerSecond(_Now, var_Window);
            float var_Average = (float)(var_Count / var_Window);

            return new InputStatus(_History.Input, var_Count, (float)var_Window, var_Peak, var_Average, _History.LastPressTime, this.SubFrameAccurate);
        }

        /// <summary>
        /// Queues a notification; flushed in <see cref="OnUpdate"/> so observers run in the update loop, at most once
        /// per input and frame.
        /// </summary>
        /// <param name="_History">The history of the pressed input.</param>
        private void OnPressRecorded(InputPressHistory _History)
        {
            if (!this.pendingNotifications.Contains(_History))
            {
                this.pendingNotifications.Add(_History);
            }
        }

        #endregion

        // Lifecycle
        #region Lifecycle

        /// <inheritdoc/>
        protected override void OnStart()
        {
            // Attach the source as soon as the monitor runs.
            this.Tracker.WindowSeconds = this.windowSeconds;
        }

        /// <inheritdoc/>
        protected override void OnResume()
        {
            // Presses made while paused are tracked but not reported retroactively.
            this.pendingNotifications.Clear();
        }

        /// <summary>
        /// Polls the source and notifies observers about every input pressed since the last update.
        /// </summary>
        protected override void OnUpdate()
        {
            InputPressTracker var_Tracker = this.Tracker;

            var_Tracker.Poll();

            if (this.pendingNotifications.Count == 0)
            {
                return;
            }

            double var_Now = InputPressTracker.Now();

            for (int i = 0; i < this.pendingNotifications.Count; i++)
            {
                this.Notify(this.BuildStatus(this.pendingNotifications[i], var_Now));
            }

            this.pendingNotifications.Clear();
        }

        /// <summary>
        /// Detaches from the source.
        /// </summary>
        protected override void OnDestroy()
        {
            base.OnDestroy();

            if (this.tracker != null)
            {
                this.tracker.PressRecorded -= this.OnPressRecorded;
                this.tracker.Dispose();
                this.tracker = null;
            }

            this.pendingNotifications.Clear();
        }

        /// <summary>
        /// Syncs the tracker window with inspector edits.
        /// </summary>
        protected virtual void OnValidate()
        {
            this.windowSeconds = Mathf.Clamp(this.windowSeconds, 1f, 60f);

            if (this.tracker != null)
            {
                this.tracker.WindowSeconds = this.windowSeconds;
            }
        }

        #endregion
    }
}

#endif
