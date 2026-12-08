#if ENABLE_INPUT_SYSTEM

namespace GUPS.AntiCheat.Core.Input
{
    /// <summary>
    /// Receives raw press events from an <see cref="IInputSource"/>.
    /// </summary>
    public interface IInputPressSink
    {
        /// <summary>
        /// Records that the given input transitioned from released to pressed, stamped with the current time.
        /// </summary>
        /// <param name="_Input">The pressed input.</param>
        void RecordPress(InputId _Input);

        /// <summary>
        /// Records that the given input transitioned from released to pressed at the given time.
        /// </summary>
        /// <param name="_Input">The pressed input.</param>
        /// <param name="_Time">The press time in seconds on the <c>Time.realtimeSinceStartup</c> timeline (e.g. the input event time).</param>
        void RecordPress(InputId _Input, double _Time);
    }
}

#endif
