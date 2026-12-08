using System;
using System.Collections;
using System.Globalization;
using Sperush;
using Sperush.Advertisement;
using Sperush.Advertisement.Admob;
using UnityEngine;

namespace Sperush.Advertisement.AdmobMaxFighter
{
    class SperushAd_AdmobMaxFighter : MonoBehaviour, IAdService
    {
        private EAdPlatformProvider AdPlatformProvider { get; set; } = EAdPlatformProvider.None;

        IRemoteConfig RemoteConfig => IRemoteConfig.Instance;

        IFirebaseTracking FirebaseTracking => IFirebaseTracking.Instance;

        private IAdProvider _provider;

        private bool _initStarted;
        private bool _initCompleted;
        private Action<AdsInitializeCallback> _initCallback;

        private static bool IsRemoveAds => false;

        private void Awake()
        {
            IAdService.Set(this);
        }
        private void Start()
        {
            Init(null);
        }
        public void Init(Action<AdsInitializeCallback> callback)
        {
            if (_initCompleted)
            {
                callback?.Invoke(new AdsInitializeCallback { Result = EAdsInitializeResult.Success });
                return;
            }

            if (_initStarted)
            {
                return;
            }

            _initStarted = true;
            _initCallback = callback;
            StartCoroutine(InitCoroutine());
        }

        private IEnumerator InitCoroutine()
        {
            // WaitForSeconds bị kẹt vĩnh viễn khi Time.timeScale == 0 (splash / pause) trong khi RC vẫn fetch xong.
            yield return new WaitForSecondsRealtime(1f);
            AdDebugger.Log("Wait For Remote Config");

            var startTime = Time.realtimeSinceStartup;
            var timeout = startTime + 20f;

            var wait = new WaitForSecondsRealtime(1f);
            while (!RemoteConfig.IsDataFetched)
            {
                if (Time.realtimeSinceStartup > timeout)
                {
                    AdDebugger.Log("Time out");
                    break;
                }

                yield return wait;
            }

            AdPlatformProvider = ReadAdPlatformProviderFromRemoteConfig();

            AdDebugger.Log("Ad Platform Provider: " + AdPlatformProvider);

            void OnProviderInitialized(AdsInitializeCallback result)
            {
                if (_initCompleted)
                {
                    return;
                }

                _initCompleted = true;
                _initCallback?.Invoke(result);
                _initCallback = null;
            }

            Action<AdsInitializeCallback> WrapAdmobInitWithMaxFallback(Action<AdsInitializeCallback> complete)
            {
                return result =>
                {
                    if (_initCompleted)
                        return;
                    if (result.Result == EAdsInitializeResult.Fail)
                    {
                        AdAdmobDefault.ClearInstanceForDebug();
                        AdDebugger.LogWarning(
                            $"AdMob init failed ({result.Message}); falling back to AppLovin MAX.");
                        var maxFb = new AdMaxDefault();
                        maxFb.Configure(SperushSetting.Instance.AdData);
                        maxFb.SetCallback(complete);
                        _provider = maxFb;
                        maxFb.Init();
                        return;
                    }

                    complete(result);
                };
            }

            switch (AdPlatformProvider)
            {
                case EAdPlatformProvider.Max:
                    var max = new AdMaxDefault();
                    max.Configure(SperushSetting.Instance.AdData);
                    max.SetCallback(OnProviderInitialized);
                    _provider = max;
                    break;
                case EAdPlatformProvider.MaxAdmobBanner:
                    var hybrid = new AdMaxInterRewardAdmobBannerProvider();
                    hybrid.SetCallback(OnProviderInitialized);
                    _provider = hybrid;
                    break;
                case EAdPlatformProvider.Admob:
                    var admob = new AdAdmobDefault();
                    admob.Configure(SperushSetting.Instance.AdmobAdData);
                    admob.SetCallback(WrapAdmobInitWithMaxFallback(OnProviderInitialized));
                    _provider = admob;
                    break;
                case EAdPlatformProvider.None:
                    var maxFallback = new AdMaxDefault();
                    maxFallback.Configure(SperushSetting.Instance.AdData);
                    maxFallback.SetCallback(OnProviderInitialized);
                    _provider = maxFallback;
                    break;
                default:
                    AdDebugger.LogWarning($"AdMobMaxFighter: Unknown AdPlatformProvider value {AdPlatformProvider}, using Max fallback.");
                    {
                        var maxFallbackUnknown = new AdMaxDefault();
                        maxFallbackUnknown.Configure(SperushSetting.Instance.AdData);
                        maxFallbackUnknown.SetCallback(OnProviderInitialized);
                        _provider = maxFallbackUnknown;
                    }

                    break;
            }

            if (IFirebaseTracking.Exist)
            {
                FirebaseTracking.SetUserProperty(Const.AdPlatformProviderPropertyName,
                    AdPlatformProvider.ToString().ToLower());
            }

            _provider.Init();
        }

        /// <summary>
        /// Đọc <see cref="Const.AdPlatformProviderRemoteConfigKey"/> sau khi RC đã fetch:
        /// <c>-1</c> none, <c>0</c> max, <c>1</c> admob, <c>2</c> max inter/reward + admob banner.
        /// </summary>
        static EAdPlatformProvider ReadAdPlatformProviderFromRemoteConfig()
        {
            if (!IRemoteConfig.Exist)
            {
                return EAdPlatformProvider.None;
            }

            var raw = IRemoteConfig.Instance.GetRemoteConfigData(Const.AdPlatformProviderRemoteConfigKey, "");
            var data = raw.Trim();

            if (string.IsNullOrEmpty(data))
            {
                return EAdPlatformProvider.None;
            }

            if (double.TryParse(data, NumberStyles.Any, CultureInfo.InvariantCulture, out var dbl))
            {
                var numeric = (int)Math.Round(dbl);
                if (Enum.IsDefined(typeof(EAdPlatformProvider), numeric))
                    return (EAdPlatformProvider)numeric;
            }

            AdDebugger.LogWarning(
                $"AdMobMaxFighter: ad_platform_provider \"{raw}\" không phải -1/0/1/2 hợp lệ. Dùng None (Max fallback).");
            return EAdPlatformProvider.None;
        }

        public bool IsInterstitialReady => _provider != null && _provider.IsInterstitialReady;

        public bool ShowInterstitial(string placement, Action onClose)
        {
            if (IsRemoveAds)
            {
                onClose?.Invoke();
                return false;
            }

            AdStatic.SetCurrentAdPosition(placement, EAdFormat.Interstitial);
            return _provider.ShowInterstitial(onClose);
        }

        public bool IsRewardedVideoReady => _provider != null && _provider.IsRewardedVideoReady;

        public void ShowRewardedVideo(string placement, Action onReceive)
        {
            AdStatic.SetCurrentAdPosition(placement, EAdFormat.RewardedVideo);
            if (_provider == null)
            {
                return;
            }

            if (ShouldUseRewardedCompare())
            {
                _provider.ShowRewardedCompare(onReceive);
            }
            else
            {
                _provider.ShowRewardedVideo(onReceive);
            }
        }

        static bool ShouldUseRewardedCompare()
        {
            var enabledStr = RemoteConfigUtility.GetRemoteConfigData("sperush_sdk_ad_inter_reward", "false");
            return enabledStr.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        public bool IsBannerShowing => _provider != null && _provider.IsBannerShowing;

        public float BannerHeight => _provider != null ? _provider.BannerHeight : 0f;

        public void ShowBanner()
        {
            if (_provider == null)
            {
                Debug.LogWarning("Ad provider is not initialized.");
                return;
            }

            _provider.ShowBanner();
        }

        public void HideBanner()
        {
            if (_provider == null)
            {
                Debug.LogWarning("Ad provider is not initialized.");
                return;
            }

            _provider.HideBanner();
        }

        public void DestroyBanner()
        {
            if (_provider == null)
            {
                Debug.LogWarning("Ad provider is not initialized.");
                return;
            }

            _provider.DestroyBanner();
        }
    }
}
