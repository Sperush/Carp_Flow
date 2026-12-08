#if ENABLE_INPUT_SYSTEM

// System
using System;

namespace GUPS.AntiCheat.Core.Input
{
    /// <summary>
    /// Supplies raw presses to an <see cref="IInputPressSink"/>. Implemented by <see cref="InputSystemInputSource"/>;
    /// the abstraction allows scripted presses in tests.
    /// </summary>
    /// <remarks>
    /// A source either polls (reports in <see cref="Poll(IInputPressSink)"/>) or is event driven (reports at any time
    /// to the sink from <see cref="Attach(IInputPressSink)"/>).
    /// </remarks>
    public interface IInputSource : IDisposable
    {
        /// <summary>
        /// Gets whether several presses of one input within a single frame are observed.
        /// </summary>
        bool SupportsSubFramePresses { get; }

        /// <summary>
        /// Attaches the sink. Event driven sources report to it from now on.
        /// </summary>
        /// <param name="_Sink">The sink receiving press events.</param>
        void Attach(IInputPressSink _Sink);

        /// <summary>
        /// Called once per frame. Polling sources report the presses of this frame.
        /// </summary>
        /// <param name="_Sink">The sink receiving press events.</param>
        void Poll(IInputPressSink _Sink);

        /// <summary>
        /// Returns whether the input is currently held; <c>false</c> if it cannot be resolved.
        /// </summary>
        /// <param name="_Input">The input to query.</param>
        /// <returns><c>true</c> if the input is held down.</returns>
        bool IsPressed(InputId _Input);
    }
}

#endif
