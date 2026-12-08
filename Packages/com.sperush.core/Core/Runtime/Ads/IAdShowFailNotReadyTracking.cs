namespace Sperush
{
    /// <summary>
    /// Provides functionality to track ad show failures due to not being ready.
    /// </summary>
    internal interface IAdShowFailNotReadyTracking : IGlobalService<IAdShowFailNotReadyTracking>
    {
        /// <summary>
        /// Tracks an ad show failure with the specified position and ad format.
        /// </summary>
        /// <param name="position">The position where the ad was attempted to be shown.</param>
        /// <param name="adFormat">The format of the ad.</param>
        void Track(string position, EAdFormat adFormat);
    }
}
