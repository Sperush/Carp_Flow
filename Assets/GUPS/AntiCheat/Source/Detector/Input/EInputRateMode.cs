#if ENABLE_INPUT_SYSTEM

namespace GUPS.AntiCheat.Detector.Input
{
    /// <summary>
    /// How the <see cref="InputCheatingDetector"/> derives the presses per second of an input from the window.
    /// </summary>
    public enum EInputRateMode : byte
    {
        /// <summary>
        /// The highest number of presses within any one second of the window. Reacts to bursts within a second (Recommended).
        /// </summary>
        Peak = 0,

        /// <summary>
        /// Presses in the window divided by the window length. Needs a sustained rate; fewer false positives.
        /// </summary>
        Average = 1
    }
}

#endif
