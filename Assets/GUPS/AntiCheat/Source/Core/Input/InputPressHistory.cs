#if ENABLE_INPUT_SYSTEM

// System
using System;
using System.Collections.Generic;

namespace GUPS.AntiCheat.Core.Input
{
    /// <summary>
    /// Sliding window of press timestamps for one <see cref="InputId"/>: press count, peak presses per second and
    /// average presses per second within the window.
    /// </summary>
    /// <remarks>
    /// Engine independent; times are seconds on a monotonic clock supplied by the caller. Old entries are pruned
    /// lazily by every window based query.
    /// </remarks>
    /// <seealso cref="InputPressTracker"/>
    public sealed class InputPressHistory
    {
        // Fields
        #region Fields

        /// <summary>
        /// Gets the input this history belongs to.
        /// </summary>
        public InputId Input { get; }

        /// <summary>
        /// Press timestamps in seconds, oldest first.
        /// </summary>
        private readonly List<double> timestamps = new List<double>(64);

        /// <summary>
        /// Gets the total number of presses ever recorded (including pruned). Lets <see cref="InputPressGuard"/>
        /// detect new presses cheaply.
        /// </summary>
        public long TotalPressCount { get; private set; }

        /// <summary>
        /// Gets the time of the last press, <see cref="double.NegativeInfinity"/> if none.
        /// </summary>
        public double LastPressTime { get; private set; } = double.NegativeInfinity;

        /// <summary>
        /// Gets the frame of the last press, <c>-1</c> if none.
        /// </summary>
        public int LastPressFrame { get; private set; } = -1;

        /// <summary>
        /// Gets the number of presses recorded in <see cref="LastPressFrame"/> (above one only with sub-frame presses).
        /// </summary>
        public int PressesInLastFrame { get; private set; }

        /// <summary>
        /// Gets the number of presses in the window as of the last prune.
        /// </summary>
        public int Count => this.timestamps.Count;

        #endregion

        // Constructor
        #region Constructor

        /// <summary>
        /// Creates an empty history.
        /// </summary>
        /// <param name="_Input">The input.</param>
        public InputPressHistory(InputId _Input)
        {
            this.Input = _Input;
        }

        #endregion

        // Record
        #region Record

        /// <summary>
        /// Records a press.
        /// </summary>
        /// <param name="_Time">The press time in seconds.</param>
        /// <param name="_Frame">The frame the press was observed in.</param>
        public void Record(double _Time, int _Frame)
        {
            // The window logic relies on non-decreasing order.
            if (this.timestamps.Count > 0 && _Time < this.timestamps[this.timestamps.Count - 1])
            {
                _Time = this.timestamps[this.timestamps.Count - 1];
            }

            this.timestamps.Add(_Time);

            this.TotalPressCount++;
            this.LastPressTime = _Time;

            if (this.LastPressFrame == _Frame)
            {
                this.PressesInLastFrame++;
            }
            else
            {
                this.LastPressFrame = _Frame;
                this.PressesInLastFrame = 1;
            }
        }

        /// <summary>
        /// Drops presses older than the window.
        /// </summary>
        /// <param name="_Now">The current time in seconds.</param>
        /// <param name="_WindowSeconds">The window length in seconds.</param>
        /// <returns>The number of presses remaining in the window.</returns>
        public int Prune(double _Now, double _WindowSeconds)
        {
            double var_Cutoff = _Now - _WindowSeconds;

            int var_Remove = 0;

            while (var_Remove < this.timestamps.Count && this.timestamps[var_Remove] < var_Cutoff)
            {
                var_Remove++;
            }

            if (var_Remove > 0)
            {
                this.timestamps.RemoveRange(0, var_Remove);
            }

            return this.timestamps.Count;
        }

        /// <summary>
        /// Clears the window. <see cref="TotalPressCount"/> is kept.
        /// </summary>
        public void Clear()
        {
            this.timestamps.Clear();
        }

        #endregion

        // Query
        #region Query

        /// <summary>
        /// Returns the number of presses within the window.
        /// </summary>
        /// <param name="_Now">The current time in seconds.</param>
        /// <param name="_WindowSeconds">The window length in seconds.</param>
        /// <returns>The number of presses within the window.</returns>
        public int GetPressCount(double _Now, double _WindowSeconds)
        {
            return this.Prune(_Now, _WindowSeconds);
        }

        /// <summary>
        /// Returns the number of presses within the last <paramref name="_Seconds"/> seconds.
        /// </summary>
        /// <param name="_Now">The current time in seconds.</param>
        /// <param name="_Seconds">The span in seconds, at most the window length.</param>
        /// <returns>The number of presses within the span.</returns>
        public int GetPressCountWithin(double _Now, double _Seconds)
        {
            double var_Cutoff = _Now - _Seconds;

            int var_Count = 0;

            for (int i = this.timestamps.Count - 1; i >= 0; i--)
            {
                if (this.timestamps[i] < var_Cutoff)
                {
                    break;
                }

                var_Count++;
            }

            return var_Count;
        }

        /// <summary>
        /// Returns the average presses per second over the window.
        /// </summary>
        /// <param name="_Now">The current time in seconds.</param>
        /// <param name="_WindowSeconds">The window length in seconds.</param>
        /// <returns>The average presses per second.</returns>
        public float GetAveragePressesPerSecond(double _Now, double _WindowSeconds)
        {
            if (_WindowSeconds <= 0.0)
            {
                return 0f;
            }

            return (float)(this.Prune(_Now, _WindowSeconds) / _WindowSeconds);
        }

        /// <summary>
        /// Returns the highest number of presses within any one second of the window. Bursts cannot hide behind pauses.
        /// </summary>
        /// <param name="_Now">The current time in seconds.</param>
        /// <param name="_WindowSeconds">The window length in seconds.</param>
        /// <returns>The peak presses per second within the window.</returns>
        public int GetPeakPressesPerSecond(double _Now, double _WindowSeconds)
        {
            return this.GetPeakPressesWithin(_Now, _WindowSeconds, 1.0);
        }

        /// <summary>
        /// Returns the highest number of presses within any span of <paramref name="_SpanSeconds"/> in the window.
        /// </summary>
        /// <param name="_Now">The current time in seconds.</param>
        /// <param name="_WindowSeconds">The window length in seconds.</param>
        /// <param name="_SpanSeconds">The span length in seconds (e.g. <c>1.0</c> for presses per second).</param>
        /// <returns>The peak number of presses within any span.</returns>
        public int GetPeakPressesWithin(double _Now, double _WindowSeconds, double _SpanSeconds)
        {
            int var_Count = this.Prune(_Now, _WindowSeconds);

            if (var_Count == 0)
            {
                return 0;
            }

            // Two pointer sweep: presses in [start, end) share one span; end only moves forward, so this is linear.
            int var_Peak = 0;
            int var_End = 0;

            for (int var_Start = 0; var_Start < var_Count; var_Start++)
            {
                double var_Limit = this.timestamps[var_Start] + _SpanSeconds;

                if (var_End < var_Start)
                {
                    var_End = var_Start;
                }

                while (var_End < var_Count && this.timestamps[var_End] < var_Limit)
                {
                    var_End++;
                }

                int var_InSpan = var_End - var_Start;

                if (var_InSpan > var_Peak)
                {
                    var_Peak = var_InSpan;
                }
            }

            return var_Peak;
        }

        /// <summary>
        /// Copies the timestamps in the window (oldest first) into <paramref name="_Target"/>, clearing it first.
        /// </summary>
        /// <param name="_Target">The target list.</param>
        public void CopyTimestamps(List<double> _Target)
        {
            if (_Target == null)
            {
                throw new ArgumentNullException(nameof(_Target));
            }

            _Target.Clear();
            _Target.AddRange(this.timestamps);
        }

        #endregion
    }
}

#endif
