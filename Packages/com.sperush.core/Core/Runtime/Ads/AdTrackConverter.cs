using System;

namespace Sperush
{
    internal static class AdTrackConverter
    {
        internal static EventTracking_AdsTrack.Ad_Format ToAdFormat(this EAdFormat format)
        {
            switch (format)
            {
                case EAdFormat.Interstitial:
                    return EventTracking_AdsTrack.Ad_Format.inter;
                case EAdFormat.RewardedVideo:
                    return EventTracking_AdsTrack.Ad_Format.reward_ads;
                case EAdFormat.Banner:
                    return EventTracking_AdsTrack.Ad_Format.banner;
                default:
                    throw new ArgumentOutOfRangeException(nameof(format), format, null);
            }
        }
    }
}