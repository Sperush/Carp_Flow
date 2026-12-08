// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_GameTime
{
    /// <summary>
    /// Timer attached to <see cref="ClockHands"/> after the intro dialog choice.
    /// </summary>
    public interface IGameClock
    {
        /// <summary>
        /// Short name shown under the clock.
        /// </summary>
        string SourceName { get; }

        /// <summary>
        /// Seconds accumulated from this timer.
        /// </summary>
        float Elapsed { get; }
    }
}
