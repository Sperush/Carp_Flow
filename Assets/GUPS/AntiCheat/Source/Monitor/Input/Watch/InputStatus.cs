#if ENABLE_INPUT_SYSTEM

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Input;
using GUPS.AntiCheat.Core.Watch;

namespace GUPS.AntiCheat.Monitor.Input
{
    /// <summary>
    /// Status published by the <see cref="InputMonitor"/> after an input was pressed, with the window statistics of
    /// that input on that device (see <see cref="InputId.DeviceId"/>).
    /// </summary>
    public struct InputStatus : IWatchedSubject
    {
        /// <summary>
        /// Gets the input that was pressed, including the device it was pressed on.
        /// </summary>
        public InputId Input { get; private set; }

        /// <summary>
        /// Gets the presses within the window.
        /// </summary>
        public int PressCount { get; private set; }

        /// <summary>
        /// Gets the window length in seconds.
        /// </summary>
        public float WindowSeconds { get; private set; }

        /// <summary>
        /// Gets the peak presses within any one second of the window.
        /// </summary>
        public int PeakPressesPerSecond { get; private set; }

        /// <summary>
        /// Gets the average presses per second over the window.
        /// </summary>
        public float AveragePressesPerSecond { get; private set; }

        /// <summary>
        /// Gets the real time of the last press in seconds since startup.
        /// </summary>
        public double LastPressTime { get; private set; }

        /// <summary>
        /// Gets whether presses are observed sub-frame accurately. If <c>false</c>, the peak rate is bounded by the frame rate.
        /// </summary>
        public bool SubFrameAccurate { get; private set; }

        /// <summary>
        /// Creates a status.
        /// </summary>
        /// <param name="_Input">The input that was pressed.</param>
        /// <param name="_PressCount">The number of presses within the window.</param>
        /// <param name="_WindowSeconds">The window length in seconds.</param>
        /// <param name="_PeakPressesPerSecond">The peak presses within any one second of the window.</param>
        /// <param name="_AveragePressesPerSecond">The average presses per second over the window.</param>
        /// <param name="_LastPressTime">The real time of the most recent press.</param>
        /// <param name="_SubFrameAccurate">Whether presses are observed with sub-frame accuracy.</param>
        public InputStatus(InputId _Input, int _PressCount, float _WindowSeconds, int _PeakPressesPerSecond, float _AveragePressesPerSecond, double _LastPressTime, bool _SubFrameAccurate)
        {
            this.Input = _Input;
            this.PressCount = _PressCount;
            this.WindowSeconds = _WindowSeconds;
            this.PeakPressesPerSecond = _PeakPressesPerSecond;
            this.AveragePressesPerSecond = _AveragePressesPerSecond;
            this.LastPressTime = _LastPressTime;
            this.SubFrameAccurate = _SubFrameAccurate;
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            return string.Format("{0}: {1} presses / {2:0.#}s, peak {3}/s, avg {4:0.##}/s", this.Input, this.PressCount, this.WindowSeconds, this.PeakPressesPerSecond, this.AveragePressesPerSecond);
        }
    }
}

#endif
