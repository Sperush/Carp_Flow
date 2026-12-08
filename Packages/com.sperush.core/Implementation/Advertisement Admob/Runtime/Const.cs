namespace Sperush.Advertisement.Admob
{
    static class Const
    {
        internal const string AdmobBannerRefreshRateRemoteConfigKey = "admob_banner_refresh_rate";
        internal const string InterstitialPreloadBufferSizeRemoteConfigKey = "interstitial_preload_buffer_size";
        internal const string RewardedVideoPreloadBufferSizeRemoteConfigKey = "rewarded_video_preload_buffer_size";

        /// <summary>
        /// Remote config key bật/tắt FsnAd Native Advanced sau inter/reward của Admob.
        /// Giá trị "1" → bật; bất kỳ giá trị khác → tắt.
        /// </summary>
        internal const string FsnAdEnableRemoteConfigKey = "sperush_sdk_fsn_ad_enable";

        internal const string FsnAdEnabledRemoteConfigValue = "1";
    }
}