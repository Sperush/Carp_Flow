namespace CarpFlow.Core
{
    /// <summary>
    /// Backward-compatible static facade delegating all haptic requests through <see cref="FeedbackService"/>
    /// (preserving anti-congestion coalescing, user setting checks, and proper <see cref="HapticKind.Warning"/> mapping).
    /// </summary>
    public static class Haptics
    {
        public static void Play(HapticKind kind) => Services.Get<FeedbackService>()?.PlayLegacyHaptic(kind);
        public static void StopAll() => Services.Get<FeedbackService>()?.StopAllHaptics();
    }
}
