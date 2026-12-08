#if ENABLE_INPUT_SYSTEM

// System
using System;
using System.Collections.Generic;

namespace GUPS.AntiCheat.Core.Input
{
    /// <summary>
    /// Collects raw presses from an <see cref="IInputSource"/> and keeps an <see cref="InputPressHistory"/> per
    /// <see cref="InputId"/> (i.e. per input and device). Single source of truth for the <c>InputMonitor</c>,
    /// <c>InputCheatingDetector</c> and <c>ProtectedInput</c>.
    /// </summary>
    /// <remarks>
    /// <see cref="Poll"/> runs once per frame (further calls are no-ops) and samples <see cref="FrameTime"/>.
    /// Timestamps are on the <see cref="Now"/> timeline, a real time clock unaffected by <c>Time.timeScale</c>; the
    /// source supplies the raw input event time where available.
    /// </remarks>
    /// <seealso cref="InputPressHistory"/>
    /// <seealso cref="InputPressGuard"/>
    public sealed class InputPressTracker : IInputPressSink, IDisposable
    {
        // Constants
        #region Constants

        /// <summary>
        /// The default window length in seconds.
        /// </summary>
        public const double DefaultWindowSeconds = 5.0;

        /// <summary>
        /// The minimum window length in seconds.
        /// </summary>
        public const double MinWindowSeconds = 0.1;

        #endregion

        // Fields
        #region Fields

        /// <summary>
        /// Press history per input.
        /// </summary>
        private readonly Dictionary<InputId, InputPressHistory> histories = new Dictionary<InputId, InputPressHistory>();

        /// <summary>
        /// The attached input source, or <c>null</c>.
        /// </summary>
        private IInputSource source;

        /// <summary>
        /// Backing field for <see cref="WindowSeconds"/>.
        /// </summary>
        private double windowSeconds = DefaultWindowSeconds;

        /// <summary>
        /// The frame of the last <see cref="Poll"/>.
        /// </summary>
        private int lastPolledFrame = -1;

        /// <summary>
        /// The time sampled by the last <see cref="Poll"/>.
        /// </summary>
        private double frameTime;

        /// <summary>
        /// Whether <see cref="Dispose"/> was called.
        /// </summary>
        private bool disposed;

        /// <summary>
        /// Gets or sets the window length in seconds, at least <see cref="MinWindowSeconds"/> (Default: 5).
        /// </summary>
        public double WindowSeconds
        {
            get => this.windowSeconds;
            set => this.windowSeconds = Math.Max(MinWindowSeconds, value);
        }

        /// <summary>
        /// Gets the real time sampled by the last <see cref="Poll"/>; constant within a frame.
        /// </summary>
        public double FrameTime => this.frameTime;

        /// <summary>
        /// Gets the frame of the last <see cref="Poll"/>, <c>-1</c> if never polled.
        /// </summary>
        public int LastPolledFrame => this.lastPolledFrame;

        /// <summary>
        /// Gets the source, or <c>null</c> if presses only arrive through <see cref="RecordPress"/>.
        /// </summary>
        public IInputSource Source => this.source;

        /// <summary>
        /// Gets whether the source observes several presses of one input per frame.
        /// </summary>
        public bool SupportsSubFramePresses => this.source != null && this.source.SupportsSubFramePresses;

        /// <summary>
        /// Gets all inputs pressed since creation or the last <see cref="Clear"/>.
        /// </summary>
        public Dictionary<InputId, InputPressHistory>.KeyCollection TrackedInputs => this.histories.Keys;

        /// <summary>
        /// Raised after a press was recorded, with the pruned history of the input.
        /// </summary>
        public event Action<InputPressHistory> PressRecorded;

        #endregion

        // Constructor
        #region Constructor

        /// <summary>
        /// Creates a tracker with the default window and the <see cref="InputSystemInputSource"/>.
        /// </summary>
        public InputPressTracker()
            : this(DefaultWindowSeconds, new InputSystemInputSource())
        {
        }

        /// <summary>
        /// Creates a tracker with the <see cref="InputSystemInputSource"/>.
        /// </summary>
        /// <param name="_WindowSeconds">The window length in seconds.</param>
        public InputPressTracker(double _WindowSeconds)
            : this(_WindowSeconds, new InputSystemInputSource())
        {
        }

        /// <summary>
        /// Creates a tracker with a custom source.
        /// </summary>
        /// <param name="_WindowSeconds">The window length in seconds.</param>
        /// <param name="_Source">The source, or <c>null</c> to only accept <see cref="RecordPress"/> (tests).</param>
        public InputPressTracker(double _WindowSeconds, IInputSource _Source)
        {
            this.WindowSeconds = _WindowSeconds;
            this.source = _Source;

            _Source?.Attach(this);
        }

        #endregion

        // Time
        #region Time

        /// <summary>
        /// Returns the real time since startup in seconds, unaffected by <c>Time.timeScale</c>.
        /// </summary>
        /// <returns>The real time in seconds.</returns>
        public static double Now()
        {
            return UnityEngine.Time.realtimeSinceStartupAsDouble;
        }

        #endregion

        // Record
        #region Record

        /// <summary>
        /// Polls the source and samples <see cref="FrameTime"/> once per frame. Safe to call from <c>Update</c> and
        /// <c>FixedUpdate</c>.
        /// </summary>
        public void Poll()
        {
            if (this.disposed)
            {
                return;
            }

            int var_Frame = UnityEngine.Time.frameCount;

            if (var_Frame == this.lastPolledFrame)
            {
                return;
            }

            this.lastPolledFrame = var_Frame;
            this.frameTime = Now();

            this.source?.Poll(this);
        }

        /// <inheritdoc/>
        public void RecordPress(InputId _Input)
        {
            this.RecordPress(_Input, Now());
        }

        /// <inheritdoc/>
        /// <remarks>
        /// Times ahead of <see cref="Now"/> are clamped to it; older times are kept as they are (the history keeps
        /// its order non-decreasing itself), so raw event timestamps give sub-frame accurate rates.
        /// </remarks>
        public void RecordPress(InputId _Input, double _Time)
        {
            if (this.disposed || !_Input.IsValid)
            {
                return;
            }

            if (!this.histories.TryGetValue(_Input, out InputPressHistory var_History))
            {
                var_History = new InputPressHistory(_Input);

                this.histories.Add(_Input, var_History);
            }

            double var_Now = Now();

            if (double.IsNaN(_Time) || _Time > var_Now)
            {
                _Time = var_Now;
            }

            var_History.Record(_Time, UnityEngine.Time.frameCount);
            var_History.Prune(var_Now, this.windowSeconds);

            this.PressRecorded?.Invoke(var_History);
        }

        #endregion

        // Query
        #region Query

        /// <summary>
        /// Returns the history of the input, <c>null</c> if never pressed.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The history or <c>null</c>.</returns>
        public InputPressHistory GetHistory(InputId _Input)
        {
            this.histories.TryGetValue(_Input, out InputPressHistory var_History);

            return var_History;
        }

        /// <summary>
        /// Returns the presses of the input within the window.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The press count.</returns>
        public int GetPressCount(InputId _Input)
        {
            InputPressHistory var_History = this.GetHistory(_Input);

            return var_History == null ? 0 : var_History.GetPressCount(Now(), this.windowSeconds);
        }

        /// <summary>
        /// Returns the peak presses per second of the input within the window.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The peak presses per second.</returns>
        public int GetPeakPressesPerSecond(InputId _Input)
        {
            InputPressHistory var_History = this.GetHistory(_Input);

            return var_History == null ? 0 : var_History.GetPeakPressesPerSecond(Now(), this.windowSeconds);
        }

        /// <summary>
        /// Returns the average presses per second of the input over the window.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The average presses per second.</returns>
        public float GetAveragePressesPerSecond(InputId _Input)
        {
            InputPressHistory var_History = this.GetHistory(_Input);

            return var_History == null ? 0f : var_History.GetAveragePressesPerSecond(Now(), this.windowSeconds);
        }

        /// <summary>
        /// Returns whether the input is currently held according to the source.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns><c>true</c> if held.</returns>
        public bool IsPressed(InputId _Input)
        {
            return this.source != null && this.source.IsPressed(_Input);
        }

        /// <summary>
        /// Prunes the window of every tracked input.
        /// </summary>
        public void Prune()
        {
            double var_Now = Now();

            foreach (var var_History in this.histories.Values)
            {
                var_History.Prune(var_Now, this.windowSeconds);
            }
        }

        /// <summary>
        /// Forgets all recorded presses.
        /// </summary>
        public void Clear()
        {
            this.histories.Clear();
        }

        #endregion

        // Dispose
        #region Dispose

        /// <summary>
        /// Detaches the source and forgets all recorded presses.
        /// </summary>
        public void Dispose()
        {
            if (this.disposed)
            {
                return;
            }

            this.disposed = true;

            this.source?.Dispose();
            this.source = null;

            this.histories.Clear();

            this.PressRecorded = null;
        }

        #endregion
    }
}

#endif
