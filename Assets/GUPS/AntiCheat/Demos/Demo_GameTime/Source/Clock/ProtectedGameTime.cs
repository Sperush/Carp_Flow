// Unity
using UnityEngine;

// GUPS
using GUPS.AntiCheat.Protected.Time;

namespace GUPS.AntiCheat.Demo.Demo_GameTime
{
    /// <summary>
    /// Game clock that adds <see cref="ProtectedTime.deltaTime"/> each frame.
    /// </summary>
    /// <remarks>
    /// Protected delta time follows Unity time until the game-time detector flags a speed hack, then it is corrected by the speed factor measured against the kernel reference clock.
    /// </remarks>
    /// <seealso cref="CheatAbleGameTime"/>
    /// <seealso cref="ClockHands"/>
    public class ProtectedGameTime : MonoBehaviour, IGameClock
    {
        /// <inheritdoc/>
        public string SourceName => "Protected delta time";

        /// <inheritdoc/>
        public float Elapsed { get; private set; }

        private void Update()
        {
            this.Elapsed += ProtectedTime.deltaTime;
        }
    }
}
