// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Watch;

namespace GUPS.AntiCheat.Monitor.Time
{
    /// <summary>
    /// Status payload produced by <see cref="GameTimeMonitor"/> carrying the measured speed of Unity's clock relative to
    /// real time and its classification.
    /// </summary>
    public struct GameTimeStatus : IWatchedSubject
    {
        /// <summary>
        /// Gets the classified deviation of Unity's clock from real time.
        /// </summary>
        public ETimeDeviation Deviation { get; private set; }

        /// <summary>
        /// Gets the measured speed factor of Unity's clock: elapsed Unity time divided by elapsed real time over the
        /// monitor window. <c>1.0</c> means Unity runs at real speed, <c>2.0</c> means twice as fast, <c>0.5</c> half as fast.
        /// </summary>
        public float SpeedFactor { get; private set; }

        /// <summary>
        /// Gets the reference clock's elapsed seconds at the moment of this report. Zero when the report was not
        /// produced by a running reference clock.
        /// </summary>
        public double ReferenceElapsed { get; private set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="GameTimeStatus"/> struct.
        /// </summary>
        /// <param name="_Deviation">The classified deviation of Unity's clock from real time.</param>
        /// <param name="_SpeedFactor">Elapsed Unity time divided by elapsed real time (1.0 = real speed).</param>
        /// <param name="_ReferenceElapsed">Reference clock elapsed seconds at this report. Zero when there is no reference clock.</param>
        public GameTimeStatus(ETimeDeviation _Deviation, float _SpeedFactor, double _ReferenceElapsed = 0.0)
        {
            this.Deviation = _Deviation;
            this.SpeedFactor = _SpeedFactor;
            this.ReferenceElapsed = _ReferenceElapsed;
        }
    }
}
