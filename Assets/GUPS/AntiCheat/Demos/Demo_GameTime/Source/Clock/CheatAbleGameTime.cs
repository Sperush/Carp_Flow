// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_GameTime
{
    /// <summary>
    /// Game clock that adds <see cref="UnityEngine.Time.deltaTime"/> each frame, so a speed hack keeps it spinning fast.
    /// </summary>
    /// <seealso cref="ProtectedGameTime"/>
    /// <seealso cref="ClockHands"/>
    public class CheatAbleGameTime : MonoBehaviour, IGameClock
    {
        /// <inheritdoc/>
        public string SourceName => "Unity delta time";

        /// <inheritdoc/>
        public float Elapsed { get; private set; }

        private void Update()
        {
            this.Elapsed += UnityEngine.Time.deltaTime;
        }
    }
}
