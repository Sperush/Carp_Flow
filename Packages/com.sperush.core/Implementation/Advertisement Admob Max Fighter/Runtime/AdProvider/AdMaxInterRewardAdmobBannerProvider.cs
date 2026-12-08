using System;
using Sperush;
using Sperush.Advertisement;
using Sperush.Advertisement.Admob;

namespace Sperush.Advertisement.AdmobMaxFighter
{
    /// <summary>
    /// Interstitial + rewarded: AppLovin MAX. Banner: luôn AdMob (anchored thường qua <see cref="IAdService.ShowBanner"/>).
    /// Collapsible chỉ khi gọi <see cref="AdAdmobDefault.ShowCollapsibleBanner"/> (debugger / game khi win).
    /// </summary>
    sealed class AdMaxInterRewardAdmobBannerProvider : IAdProvider
    {
        readonly AdMaxDefault _max = new AdMaxDefault();
        readonly AdAdmobDefault _admob = new AdAdmobDefault();

        Action<AdsInitializeCallback> _userCallback;
        bool _finished;
        bool _maxReady;
        bool _admobReady;

        internal AdMaxInterRewardAdmobBannerProvider()
        {
            _max.Configure(SperushSetting.Instance.AdData);
            _max.SetSkipBannerOnInit(true);
            _max.SetCallback(OnMaxInitialized);

            _admob.Configure(SperushSetting.Instance.AdmobAdData);
            _admob.SetBannerOnlyMode(true);
            _admob.SetCallback(OnAdmobInitialized);
        }

        public void SetCallback(Action<AdsInitializeCallback> callback) => _userCallback = callback;

        public void Init()
        {
            _admob.Init();
            _max.Init();
        }

        void OnMaxInitialized(AdsInitializeCallback result)
        {
            if (_finished)
                return;
            if (result.Result != EAdsInitializeResult.Success)
            {
                FinishFailed(result.Message ?? "MAX init failed");
                return;
            }

            _maxReady = true;
            TryFinishSuccess();
        }

        void OnAdmobInitialized(AdsInitializeCallback result)
        {
            if (_finished)
                return;
            if (result.Result != EAdsInitializeResult.Success)
            {
                AdAdmobDefault.ClearInstanceForDebug();
                AdDebugger.LogWarning(
                    $"AdMob (banner) init failed — không có banner. {result.Message}");
            }

            _admobReady = true;
            TryFinishSuccess();
        }

        void TryFinishSuccess()
        {
            if (!_maxReady || !_admobReady || _finished)
                return;
            _finished = true;
            AdStatic.SetAdProvider(EAdProvider.MaxDefault);
            AdDebugger.Log(
                "MaxAdmobBanner: inter/reward = MAX; banner = AdMob (thường). Collapsible = ShowCollapsibleBannerOnWin.");
            _userCallback?.Invoke(new AdsInitializeCallback { Result = EAdsInitializeResult.Success });
            _userCallback = null;
        }

        void FinishFailed(string message)
        {
            if (_finished)
                return;
            _finished = true;
            AdAdmobDefault.ClearInstanceForDebug();
            AdDebugger.LogWarning($"AdMaxInterRewardAdmobBannerProvider: {message}");
            _userCallback?.Invoke(new AdsInitializeCallback
            {
                Result = EAdsInitializeResult.Fail,
                Message = message,
            });
            _userCallback = null;
        }

        public bool IsInterstitialReady => _max.IsInterstitialReady;

        public bool ShowInterstitial(Action onClose) => _max.ShowInterstitial(onClose);

        public bool IsRewardedVideoReady => _max.IsRewardedVideoReady;

        public void ShowRewardedVideo(Action onReceive) => _max.ShowRewardedVideo(onReceive);

        public void ShowRewardedCompare(Action onReceive) => _max.ShowRewardedCompare(onReceive);

        public bool IsBannerShowing => _admob.IsBannerShowing;

        public float BannerHeight => _admob.BannerHeight;

        public void ShowBanner() => _admob.ShowBanner();

        public void HideBanner() => _admob.HideBanner();

        public void DestroyBanner() => _admob.DestroyBanner();
    }
}
