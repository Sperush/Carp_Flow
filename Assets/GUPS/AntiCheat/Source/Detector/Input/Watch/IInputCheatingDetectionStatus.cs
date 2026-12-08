#if ENABLE_INPUT_SYSTEM

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Detector;
using GUPS.AntiCheat.Core.Input;

namespace GUPS.AntiCheat.Detector.Input
{
    /// <summary>
    /// <see cref="IDetectorStatus"/> with the offending input and its measured rate.
    /// </summary>
    public interface IInputCheatingDetectionStatus : IDetectorStatus
    {
        /// <summary>
        /// Gets the input that triggered the detection.
        /// </summary>
        InputId Input { get; }

        /// <summary>
        /// Gets the measured presses per second (see <see cref="RateMode"/>).
        /// </summary>
        float PressesPerSecond { get; }

        /// <summary>
        /// Gets the configured cheating threshold in presses per second.
        /// </summary>
        uint CheatingPressesPerSecond { get; }

        /// <summary>
        /// Gets the configured presses per second allowed through <c>ProtectedInput</c>.
        /// </summary>
        uint MaxPressesPerSecond { get; }

        /// <summary>
        /// Gets how <see cref="PressesPerSecond"/> was derived.
        /// </summary>
        EInputRateMode RateMode { get; }
    }
}

#endif
