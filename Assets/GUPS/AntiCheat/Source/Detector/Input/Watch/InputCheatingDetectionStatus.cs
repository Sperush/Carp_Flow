#if ENABLE_INPUT_SYSTEM

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Input;

namespace GUPS.AntiCheat.Detector.Input
{
    /// <summary>
    /// Default <see cref="IInputCheatingDetectionStatus"/> implementation.
    /// </summary>
    public struct InputCheatingDetectionStatus : IInputCheatingDetectionStatus
    {
        /// <summary>
        /// Gets the false-positive probability in <c>[0.0, 1.0]</c>.
        /// </summary>
        public float PossibilityOfFalsePositive { get; private set; }

        /// <summary>
        /// Gets the threat rating of this detection.
        /// </summary>
        public uint ThreatRating { get; private set; }

        /// <inheritdoc/>
        public InputId Input { get; private set; }

        /// <inheritdoc/>
        public float PressesPerSecond { get; private set; }

        /// <inheritdoc/>
        public uint CheatingPressesPerSecond { get; private set; }

        /// <inheritdoc/>
        public uint MaxPressesPerSecond { get; private set; }

        /// <inheritdoc/>
        public EInputRateMode RateMode { get; private set; }

        /// <summary>
        /// Creates a status.
        /// </summary>
        /// <param name="_PossibilityOfFalsePositive">The false-positive likelihood in the range <c>[0.0, 1.0]</c>.</param>
        /// <param name="_ThreatRating">The threat rating reported with the detection.</param>
        /// <param name="_Input">The input that triggered the detection.</param>
        /// <param name="_PressesPerSecond">The measured presses per second.</param>
        /// <param name="_CheatingPressesPerSecond">The configured cheating threshold in presses per second.</param>
        /// <param name="_MaxPressesPerSecond">The configured allowed presses per second.</param>
        /// <param name="_RateMode">How the rate was derived.</param>
        public InputCheatingDetectionStatus(float _PossibilityOfFalsePositive, uint _ThreatRating, InputId _Input, float _PressesPerSecond, uint _CheatingPressesPerSecond, uint _MaxPressesPerSecond, EInputRateMode _RateMode)
        {
            this.PossibilityOfFalsePositive = _PossibilityOfFalsePositive;
            this.ThreatRating = _ThreatRating;
            this.Input = _Input;
            this.PressesPerSecond = _PressesPerSecond;
            this.CheatingPressesPerSecond = _CheatingPressesPerSecond;
            this.MaxPressesPerSecond = _MaxPressesPerSecond;
            this.RateMode = _RateMode;
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            return string.Format("{0} pressed {1:0.#} times per second ({2}), cheating threshold {3}/s, allowed {4}/s", this.Input, this.PressesPerSecond, this.RateMode, this.CheatingPressesPerSecond, this.MaxPressesPerSecond);
        }
    }
}

#endif
