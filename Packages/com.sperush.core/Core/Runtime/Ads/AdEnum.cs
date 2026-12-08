namespace Sperush
{
    public enum EAdFormat
    {
        None = -1,
        Interstitial = 0,
        RewardedVideo = 1,
        Banner = 2,
        AppOpen = 3,
    }

    public enum EAdPlatform
    {
        Applovin,
        Admob
    }

    public enum EAdProvider
    {
        Default,
        MaxDefault,
        MaxBidfloor,
        Admob,
        MaxBidfloorSuper,
    }
    
    public static class EAdFormatExtension
    {
        public static string ToTrackingString(this EAdFormat adFormat)
        {
            switch (adFormat)
            {
                case EAdFormat.Interstitial:
                    return "interstitial";
                case EAdFormat.RewardedVideo:
                    return "rewarded_video";
                case EAdFormat.Banner:
                    return "banner";
                case EAdFormat.AppOpen:
                    return "open_ad";
                default:
                    return "unknown";
            }
        }
    }
}