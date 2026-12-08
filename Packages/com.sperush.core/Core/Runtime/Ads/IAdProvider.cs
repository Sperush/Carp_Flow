using System;

namespace Sperush
{
    internal interface IAdProvider
    {
        void Init();

        bool IsInterstitialReady { get; }
        bool ShowInterstitial(Action onClose);

        bool IsRewardedVideoReady { get; }
        void ShowRewardedVideo(Action onReceive);
        void ShowRewardedCompare(Action onReceive);

        bool IsBannerShowing { get; }
        float BannerHeight { get; }
        void ShowBanner();
        void HideBanner();
        void DestroyBanner();
    }
}