using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GoogleMobileAds.Api;
using GoogleMobileAds.Api.Mediation.IronSource;
using GoogleMobileAds.Api.Mediation.LiftoffMonetize;
using GoogleMobileAds.Api.Mediation.Pangle;
using GoogleMobileAds.Api.Mediation.UnityAds;
using GoogleMobileAds.BannerRefresh;
using GoogleMobileAds.Common;
using GoogleMobileAds.Mediation.Amazon.Api;
using GoogleMobileAds.Ump.Api;
using Sperush;
using UnityEngine;

namespace Sperush.Advertisement.Admob
{
    partial class AdAdmobDefault : IAdProvider, IAdFullScreenShowingState
    {
        private static bool? _isInitialized;

        /// <summary>Instance AdMob hiện tại cho SDK debugger (CanvasSdkDebugger). Xóa khi fallback sang MAX.</summary>
        internal static AdAdmobDefault InstanceForDebug { get; private set; }

        internal static void ClearInstanceForDebug() => InstanceForDebug = null;

        Action<AdsInitializeCallback> _adInitializeCallback;

        internal void SetCallback(Action<AdsInitializeCallback> callback) => _adInitializeCallback = callback;

        private IRemoteConfig RemoteConfig => IRemoteConfig.Instance;

        private string _interstitialId;
        private string _rewardedVideoId;
        private string _bannerId;
        private EBannerPlacement _bannerPlacement = EBannerPlacement.BottomCenter;
        private string _appOpenAdId;

        private GoogleMobileAdsConsentController _consentController;

        /// <summary>Chỉ init + preload banner; inter/reward không dùng (MAX hybrid).</summary>
        bool _bannerOnlyMode;

        internal void SetBannerOnlyMode(bool bannerOnly) => _bannerOnlyMode = bannerOnly;

        /// <summary>Khi UMP <see cref="GoogleMobileAdsConsentController.GatherConsent"/> không callback (treo mạng/SDK), sau khoảng thời gian này vẫn gọi <see cref="InitAdmob"/>.</summary>
        const float ConsentGatherTimeoutSeconds = 25f;

        /// <summary>Khi <see cref="MobileAds.Initialize"/> không gọi lại sau khoảng thời gian này, báo <see cref="EAdsInitializeResult.Fail"/> để tầng trên fallback MAX.</summary>
        const float MobileAdsSdkInitTimeoutSeconds = 45f;
        const string ExtraAdmobTestDeviceId = "AF9A4503730B9B6F14377025A3EA295E";

        bool _adsInitLifecycleFinished;

        bool TryConsumeAdsInitLifecycleSlot()
        {
            if (_adsInitLifecycleFinished)
                return false;
            _adsInitLifecycleFinished = true;
            return true;
        }

        int GetInterstitialBufferSize()
        {
            var defaultBufferSize = 1;
            var remoteConfigValue = RemoteConfig.GetRemoteConfigData(
                Const.InterstitialPreloadBufferSizeRemoteConfigKey,
                defaultBufferSize.ToString());
            if (int.TryParse(remoteConfigValue, out var remoteConfigBufferSize))
            {
                return Mathf.Clamp(remoteConfigBufferSize, 1, 2);
            }

            return defaultBufferSize;
        }

        int GetRewardedVideoBufferSize()
        {
            var defaultBufferSize = 1;
            var remoteConfigValue = RemoteConfig.GetRemoteConfigData(
                Const.RewardedVideoPreloadBufferSizeRemoteConfigKey,
                defaultBufferSize.ToString());
            if (int.TryParse(remoteConfigValue, out var remoteConfigBufferSize))
            {
                return Mathf.Clamp(remoteConfigBufferSize, 1, 2);
            }

            return defaultBufferSize;
        }

        static bool IsAdaptiveBannerPlacement(EBannerPlacement placement) =>
            placement is EBannerPlacement.TopCenter or EBannerPlacement.BottomCenter;

        static AdPosition BannerPlacementToAdPosition(EBannerPlacement placement) => placement switch
        {
            EBannerPlacement.TopLeft => AdPosition.TopLeft,
            EBannerPlacement.TopCenter => AdPosition.Top,
            EBannerPlacement.TopRight => AdPosition.TopRight,
            EBannerPlacement.BottomLeft => AdPosition.BottomLeft,
            EBannerPlacement.BottomCenter => AdPosition.Bottom,
            EBannerPlacement.BottomRight => AdPosition.BottomRight,
            _ => AdPosition.Bottom,
        };

        /// <summary>Banner anchored thường (không collapsible). Collapsible chỉ qua <see cref="ShowCollapsibleBanner"/>.</summary>
        static AdRequest BuildStandardBannerAdRequest() => new AdRequest();

        static AdRequest BuildCollapsibleBannerAdRequest()
        {
            var request = new AdRequest();
            request.Extras.Add("collapsible", "bottom");
            return request;
        }

        AdUnitData _adUnitData;

        public void Configure(AdUnitData data)
        {
            _adUnitData = data;
            _interstitialId = data.interstitialId;
            _rewardedVideoId = data.rewardedVideoId;
            _bannerId = data.bannerId;
            _bannerPlacement = data.bannerPlacement;
        }

        public void Init()
        {
            InstanceForDebug = this;
            AdDebugger.Log(_bannerOnlyMode
                ? "Initializing Admob (banner only)..."
                : "Initializing Admob...");
            if (!_bannerOnlyMode)
                AdStatic.SetAdProvider(EAdProvider.Admob);
            ServiceLocator.Global.Register<IAdFullScreenShowingState>(this);

            MobileAds.SetiOSAppPauseOnBackground(true);
            MobileAds.RaiseAdEventsOnUnityMainThread = true;

            _consentController = new GoogleMobileAdsConsentController();

            if (_consentController.CanRequestAds)
            {
                InitAdmob();
            }

            SperushGo.SStartCoroutine(ConsentGatherTimeoutRoutine());
            InitializeGoogleMobileAdsConsent();
        }

        IEnumerator ConsentGatherTimeoutRoutine()
        {
            yield return new WaitForSecondsRealtime(ConsentGatherTimeoutSeconds);
            if (_isInitialized.HasValue)
                yield break;

            AdDebugger.LogWarning(
                $"UMP consent gather exceeded {ConsentGatherTimeoutSeconds}s; starting MobileAds init.");
            InitAdmob();
        }

        /// <summary>
        /// Ensures that privacy and consent information is up to date.
        /// </summary>
        void InitializeGoogleMobileAdsConsent()
        {
            Debug.Log("Google Mobile Ads gathering consent.");

            _consentController.GatherConsent((string error) =>
            {
                if (error != null)
                {
                    Debug.LogError("Failed to gather consent with error: " +
                                   error);
                }
                else
                {
                    Debug.Log("Google Mobile Ads consent updated: " + ConsentInformation.ConsentStatus);
                }

                InitAdmob();

                // if (_consentController.CanRequestAds)
                // {
                // }
            });
        }

        void InitAdmob()
        {
            if (_isInitialized.HasValue)
            {
                return;
            }

            _isInitialized = false;

            // set test devices
            RequestConfiguration requestConfiguration = new RequestConfiguration();
            var testDeviceIds = AdsTestDevicesProvider.TestDevices.ToList();
            if (!testDeviceIds.Contains(ExtraAdmobTestDeviceId))
                testDeviceIds.Add(ExtraAdmobTestDeviceId);
            requestConfiguration.TestDeviceIds = testDeviceIds;
            MobileAds.SetRequestConfiguration(requestConfiguration);

            // amazon DSA Transparency
            // var dsaDict = new Dictionary<string, object>
            // {
            //     { "dsarequired", 3 },
            //     { "pubrender", 0 },
            //     { "datatopub", 2 },
            //     {
            //         "transparency", new Dictionary<string, object>
            //         {
            //             { "platform1domain.com", new List<int> { 1 } },
            //             { "SSP2domain.com", new List<int> { 1, 2 } }
            //         }
            //     }
            // };

            // inmobi
            // Dictionary<string, string> consentObject = new Dictionary<string, string>();
            // consentObject.Add("gdpr_consent_available", "true");
            // consentObject.Add("gdpr", "1");
            // InMobi.UpdateGDPRConsent(consentObject);

            // iron sources
            //IronSource.SetConsent(true);
            //IronSource.SetMetaData("do_not_sell", "true");

            // liftoff
            //LiftoffMonetize.SetGDPRStatus(true, "v1.0.0");
#if UNITY_IPHONE
            //LiftoffMonetize.SetGDPRMessageVersion("v1.0.0");
#endif
            // pangle
            //Pangle.SetGDPRConsent(1);

            // unity ads
            //UnityAds.SetConsentMetaData("gdpr.consent", true);

            // amazon
            //Amazon.SetDsaTransparency(dsaDict);

            // Initialize the Google Mobile Ads SDK.
            SperushGo.SStartCoroutine(MobileAdsSdkInitTimeoutRoutine());
            SperushGo.SStartCoroutine(EnsureMobileAdsInitWatchdogCoroutine());
            MobileAds.Initialize(initStatus =>
            {
                Dictionary<string, AdapterStatus> map = initStatus.getAdapterStatusMap();
                foreach (KeyValuePair<string, AdapterStatus> keyValuePair in map)
                {
                    string className = keyValuePair.Key;
                    AdapterStatus status = keyValuePair.Value;
                    switch (status.InitializationState)
                    {
                        case AdapterState.NotReady:
                            // The adapter initialization did not complete.
                            AdDebugger.Log("Adapter: " + className + " not ready.");
                            break;
                        case AdapterState.Ready:
                            // The adapter was successfully initialized.
                            AdDebugger.Log("Adapter: " + className + " is initialized.");
                            break;
                    }
                }

                MobileAdsEventExecutor.ExecuteInUpdate(OnAdsInitialized);

                _isInitialized = true;

                new AdmobInitializedEvent().Raise();
            });
        }

        /// <summary>
        /// AOA / lần gọi <see cref="MobileAds.Initialize"/> đầu tiên có thể hoàn tất trước callback của instance này,
        /// khiến pipeline banner không chạy. Watchdog ép chạy khi callback Success vẫn chưa tới.
        /// </summary>
        IEnumerator EnsureMobileAdsInitWatchdogCoroutine()
        {
            yield return new WaitForSecondsRealtime(2f);
            var step = new WaitForSecondsRealtime(0.5f);
            for (var i = 0; i < 40; i++)
            {
                if (_adInitializeCallback == null)
                    yield break;
                yield return step;
            }

            if (_adInitializeCallback == null)
                yield break;

            AdDebugger.LogWarning(
                "[AdAdmobDefault] MobileAds.Initialize chưa gọi callback (SDK có thể đã init từ AOA/lần gọi khác); ép load banner.");
            MobileAdsEventExecutor.ExecuteInUpdate(() =>
            {
                if (_adInitializeCallback == null)
                    return;
                if (!TryConsumeAdsInitLifecycleSlot())
                    return;
                _isInitialized = true;
                AdDebugger.Log("Google Mobile Ads SDK initialized (watchdog).");
                InitBanner();
                if (!_bannerOnlyMode)
                    PreLoad();
                _adInitializeCallback?.Invoke(new AdsInitializeCallback
                {
                    Result = EAdsInitializeResult.Success,
                });
                _adInitializeCallback = null;
            });
        }

        IEnumerator MobileAdsSdkInitTimeoutRoutine()
        {
            yield return new WaitForSecondsRealtime(MobileAdsSdkInitTimeoutSeconds);
            if (!TryConsumeAdsInitLifecycleSlot())
                yield break;

            AdDebugger.LogError(
                $"MobileAds.Initialize did not complete within {MobileAdsSdkInitTimeoutSeconds}s.");
            _adInitializeCallback?.Invoke(new AdsInitializeCallback
            {
                Result = EAdsInitializeResult.Fail,
                Message = "MobileAds.Initialize timeout",
            });
            _adInitializeCallback = null;
        }

        void OnAdsInitialized()
        {
            if (!TryConsumeAdsInitLifecycleSlot())
                return;

            AdDebugger.Log("Google Mobile Ads SDK initialized.");

            InitBanner();
            if (!_bannerOnlyMode)
                PreLoad();

            _adInitializeCallback?.Invoke(new AdsInitializeCallback
            {
                Result = EAdsInitializeResult.Success,
            });
            _adInitializeCallback = null;
        }

        void PreLoad()
        {
            AdDebugger.Log("Preloading ads...");
            List<PreloadConfiguration> preloadConfigs = new List<PreloadConfiguration>
            {
                // Android Admob test ad unit IDs.
                //new() { Format = AdFormat.APP_OPEN_AD, AdUnitId = _appOpenAdId },
                new()
                {
                    Format = AdFormat.INTERSTITIAL, AdUnitId = _interstitialId,
                    BufferSize = (uint)GetInterstitialBufferSize()
                },
                new()
                {
                    Format = AdFormat.REWARDED, AdUnitId = _rewardedVideoId,
                    BufferSize = (uint)GetRewardedVideoBufferSize()
                },
            };
            MobileAds.Preload(preloadConfigs, OnAdsAvailable, OnAdExhausted);

            StartOpportunity(EAdFormat.Interstitial);
            StartOpportunity(EAdFormat.RewardedVideo);
        }

        void OnAdsAvailable(PreloadConfiguration preloadConfig)
        {
            AdDebugger.Log($"Preload ad for configuration {preloadConfig.Format} is available.");
            // ...
            switch (preloadConfig.Format)
            {
                case AdFormat.BANNER:
                    break;
                case AdFormat.INTERSTITIAL:
                    OnAdLoaded(EAdFormat.Interstitial, preloadConfig.AdUnitId);
                    OpportunitySuccess(EAdFormat.Interstitial);
                    TrackAdLoadSuccessEvent(preloadConfig.AdUnitId, EAdFormat.Interstitial, null);
                    break;
                case AdFormat.REWARDED:
                    OnAdLoaded(EAdFormat.RewardedVideo, preloadConfig.AdUnitId);
                    OpportunitySuccess(EAdFormat.RewardedVideo);
                    TrackAdLoadSuccessEvent(preloadConfig.AdUnitId, EAdFormat.RewardedVideo, null);
                    break;
                case AdFormat.REWARDED_INTERSTITIAL:
                    break;
                case AdFormat.NATIVE:
                    break;
                case AdFormat.APP_OPEN_AD:
                    OnAdLoaded(EAdFormat.AppOpen, preloadConfig.AdUnitId);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        void OnAdExhausted(PreloadConfiguration preloadConfig)
        {
            AdDebugger.Log($"Preload ad for configuration {preloadConfig.Format} is exhausted.");
            // ...
        }

        #region INTERSTITIAL

        private InterstitialAd _interstitialAd;
        ResponseInfo _interstitialResponseInfo;

        public bool IsInterstitialReady =>
            !_bannerOnlyMode && InterstitialAd.IsAdAvailable(_interstitialId);

        Action _onInterstitialClosed;

        public bool ShowInterstitial(Action onClose)
        {
            if (_bannerOnlyMode)
            {
                AdDebugger.LogWarning(
                    "[AdAdmobDefault] ShowInterstitial trong banner-only — inter phải dùng MAX (MaxAdmobBanner).");
                onClose?.Invoke();
                return false;
            }

            if (Application.isEditor)
            {
                AdDebugger.Log("Show interstitial: Admob");
                onClose?.Invoke();
                return false;
            }

            if (!IsInterstitialReady)
            {
                AdDebugger.LogWarning("Interstitial ad is not ready.");
                onClose?.Invoke();
                return false;
            }

            _interstitialAd = InterstitialAd.PollAd(_interstitialId);
            _interstitialResponseInfo = _interstitialAd.GetResponseInfo();

            if (_interstitialAd == null)
            {
                AdDebugger.LogWarning("No interstitial ad available to show.");
                onClose?.Invoke();
                return false;
            }

            AdDebugger.Log("Calling ShowInterstitial for Admob");
            _onInterstitialClosed = onClose;
            // TODO: register ad event listeners for interstitial ad
            _interstitialAd.OnAdPaid += OnInterstitialPaid;
            _interstitialAd.OnAdClicked += OnInterstitialClicked;
            _interstitialAd.OnAdFullScreenContentOpened += OnInterstitialOpen;
            _interstitialAd.OnAdFullScreenContentClosed += OnInterstitialClosed;
            _interstitialAd.OnAdFullScreenContentFailed += OnInterstitialShowFailed;
            _interstitialAd.Show();

            return true;
        }

        private void OnInterstitialShowFailed(AdError obj)
        {
            AdStatic.ClearFullScreenAdShowingFlag();
            _onInterstitialClosed?.Invoke();

            TrackAdShowFailEvent(
                _interstitialId,
                EAdFormat.Interstitial,
                obj
            );

            StartOpportunity(EAdFormat.Interstitial);
        }

        private void OnInterstitialClosed()
        {
            _isFullScreenAdShowing = false;
            AdStatic.ClearFullScreenAdShowingFlag();

            var pendingClose = _onInterstitialClosed;
            _onInterstitialClosed = null;

            TrackAdShowEndEvent(
                _interstitialId,
                EAdFormat.Interstitial,
                _interstitialAd.GetResponseInfo().GetLoadedAdapterResponseInfo());

            pendingClose?.Invoke();
        }

        private void OnInterstitialClicked()
        {
            OnAdClicked(EAdFormat.Interstitial);
            TrackAdClickEvent(
                _interstitialId,
                EAdFormat.Interstitial,
                _interstitialAd.GetResponseInfo().GetLoadedAdapterResponseInfo());
        }

        void OnInterstitialOpen()
        {
            OnAdDisplayed(EAdFormat.Interstitial, _interstitialId);
            _isFullScreenAdShowing = true;
            AdStatic.SetFullScreenAdShowingFlag();
            TrackShowSuccessEvent(
                _interstitialId,
                EAdFormat.Interstitial,
                _interstitialAd.GetResponseInfo().GetLoadedAdapterResponseInfo());


            StartOpportunity(EAdFormat.Interstitial);
            if (IsInterstitialReady) OpportunitySuccess(EAdFormat.Interstitial);
        }

        void OnInterstitialPaid(AdValue adValue)
        {
            var adNetwork = "";
            if (_interstitialResponseInfo != null)
                adNetwork = _interstitialResponseInfo.GetLoadedAdapterResponseInfo().AdSourceName;
            ImpressionSuccessEvent(adValue, EAdFormat.Interstitial, _interstitialId, adNetwork);
        }

        #endregion

        #region REWARDED

        private RewardedAd _rewardedAd;
        ResponseInfo _rewardedResponseInfo;

        public bool IsRewardedVideoReady =>
            !_bannerOnlyMode && RewardedAd.IsAdAvailable(_rewardedVideoId);

        Action _onRewardedClaimed;
        bool _rewardedEarned;
        bool _rewardedAdClosed;

        public void ShowRewardedVideo(Action onReceive)
        {
            if (_bannerOnlyMode)
            {
                AdDebugger.LogWarning(
                    "[AdAdmobDefault] ShowRewardedVideo trong banner-only — reward phải dùng MAX (MaxAdmobBanner).");
                return;
            }

            if (Application.isEditor)
            {
                AdDebugger.Log("Show rewarded video: Admob");
                onReceive?.Invoke();
                return;
            }

            if (!IsRewardedVideoReady)
            {
                AdDebugger.LogWarning("Rewarded video ad is not ready.");
                return;
            }

            _rewardedAd = RewardedAd.PollAd(_rewardedVideoId);
            _rewardedResponseInfo = _rewardedAd.GetResponseInfo();

            if (_rewardedAd == null)
            {
                AdDebugger.LogWarning("No rewarded video ad available to show.");
                return;
            }

            _onRewardedClaimed = onReceive;
            _rewardedEarned = false;
            _rewardedAdClosed = false;
            AdDebugger.Log("Calling ShowRewardedVideo for Admob");
            _rewardedAd.OnAdPaid += OnRewardedPaid;
            _rewardedAd.OnAdClicked += OnRewardedClicked;
            _rewardedAd.OnAdFullScreenContentFailed += OnRewardedShowFailed;
            _rewardedAd.OnAdFullScreenContentOpened += OnRewardedDisplay;
            _rewardedAd.OnAdFullScreenContentClosed += OnRewardedClosed;
            _rewardedAd.Show(OnRewardedClaim);
        }

        private void OnRewardedShowFailed(AdError errorInfo)
        {
            _isFullScreenAdShowing = false;
            _rewardedEarned = false;
            _rewardedAdClosed = false;
            _onRewardedClaimed = null;
            AdStatic.ClearFullScreenAdShowingFlag();
            TrackAdShowFailEvent(
                _rewardedVideoId,
                EAdFormat.RewardedVideo,
                errorInfo);

            StartOpportunity(EAdFormat.RewardedVideo);
        }

        private void OnRewardedClosed()
        {
            _isFullScreenAdShowing = false;
            AdStatic.ClearFullScreenAdShowingFlag();
            TrackAdShowEndEvent(
                _rewardedVideoId,
                EAdFormat.RewardedVideo,
                _rewardedAd.GetResponseInfo().GetLoadedAdapterResponseInfo());
            _rewardedAdClosed = true;
            if (_rewardedEarned) DispatchRewardedClaim();
        }

        private void OnRewardedClicked()
        {
            OnAdClicked(EAdFormat.RewardedVideo);
            TrackAdClickEvent(
                _rewardedVideoId,
                EAdFormat.RewardedVideo,
                _rewardedAd.GetResponseInfo().GetLoadedAdapterResponseInfo());
        }

        void OnRewardedDisplay()
        {
            OnAdDisplayed(EAdFormat.RewardedVideo, _rewardedVideoId);
            _isFullScreenAdShowing = true;
            AdStatic.SetFullScreenAdShowingFlag();
            TrackShowSuccessEvent(
                _rewardedVideoId,
                EAdFormat.RewardedVideo,
                _rewardedAd.GetResponseInfo().GetLoadedAdapterResponseInfo());
            StartOpportunity(EAdFormat.RewardedVideo);
            if (IsRewardedVideoReady) OpportunitySuccess(EAdFormat.RewardedVideo);
        }

        void OnRewardedPaid(AdValue adValue)
        {
            var adNetwork = "";
            if (_rewardedResponseInfo != null)
                adNetwork = _rewardedResponseInfo.GetLoadedAdapterResponseInfo().AdSourceName;
            ImpressionSuccessEvent(adValue, EAdFormat.RewardedVideo, _rewardedVideoId, adNetwork);
        }

        void OnRewardedClaim(Reward reward)
        {
            AdDebugger.Log($"User rewarded with {reward.Amount} {reward.Type}");
            _rewardedEarned = true;
            if (_rewardedAdClosed) DispatchRewardedClaim();
            // Handle the reward logic here
        }

        void DispatchRewardedClaim()
        {
            var cb = _onRewardedClaimed;
            _onRewardedClaimed = null;
            _rewardedEarned = false;
            _rewardedAdClosed = false;
            cb?.Invoke();
        }

        #endregion

        #region BANNER

        void InitBanner()
        {
            CreateBannerRefreshConfiguration();

            // create an instance of a banner view first.
            if (_bannerView == null)
            {
                CreateBannerView();
            }

            AdDebugger.Log("Loading banner ad.");
            _bannerView.LoadAd(BuildStandardBannerAdRequest());
        }

        Vector2 _bannerSize = Vector2.zero;
        private BannerRefreshConfiguration _configuration;
        private BannerRefreshView _bannerView;
        private BannerRefreshView _loadingBannerView;
        void CreateBannerRefreshConfiguration()
        {
            var bannerRefreshTimeStr =
                RemoteConfig.GetRemoteConfigData(Const.AdmobBannerRefreshRateRemoteConfigKey, "30");
            int bannerRefreshRate = 30;
            if (int.TryParse(bannerRefreshTimeStr, out var remoteConfigBannerRefreshTime))
            {
                bannerRefreshRate = Mathf.Clamp(remoteConfigBannerRefreshTime, 15, 150);
            }

            _configuration = new BannerRefreshConfiguration
            {
                // Customize the ads buffer size. 
                AdsBufferSize = 1,
                // Set a default refresh rate. 
                DefaultRefreshRateInSeconds = bannerRefreshRate,
            };
        }

        /// <summary>
        /// Creates a 320x50 banner view at top of the screen.
        /// </summary>
        void CreateBannerView()
        {
            AdDebugger.Log("Creating banner view");

            // If we already have a banner, destroy the old one.
            if (_bannerView != null)
            {
                DestroyBanner();
            }


            var adPosition = BannerPlacementToAdPosition(_bannerPlacement);
            AdSize adSize = IsAdaptiveBannerPlacement(_bannerPlacement)
                ? AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth)
                : AdSize.Banner;
            _bannerView = new BannerRefreshView(_bannerId, adSize, adPosition, _configuration);
            OnStandardBannerLoaded();

            _bannerView.OnBannerAdLoaded += OnStandardBannerLoaded;
            _bannerView.OnAdFullScreenContentOpened += OnBannerFullScreenContentOpened;
            _bannerView.OnAdFullScreenContentClosed += OnBannerFullScreenContentClosed;
            _bannerView.OnAdClicked += BannerOnAdClick;
            _bannerView.OnAdPaid += BannerOnAdPaid;

            HideBanner();
        }
        public void ShowCollapsibleBanner()
        {
            if (!IsAdaptiveBannerPlacement(_bannerPlacement))
                return;
            AdDebugger.Log("Requesting new Collapsible Banner Safely...");
            if (_loadingBannerView != null)
            {
                _loadingBannerView.OnBannerAdLoaded -= OnCollapsibleBannerLoaded;
                _loadingBannerView.OnBannerAdLoadFailed -= OnCollapsibleBannerFailed;
                _loadingBannerView.Destroy();
                _loadingBannerView = null;
            }

            CreateBannerRefreshConfiguration();
            var adPosition = BannerPlacementToAdPosition(_bannerPlacement);
            AdSize adSize = AdSize.GetCurrentOrientationAnchoredAdaptiveBannerAdSizeWithWidth(AdSize.FullWidth);
            _loadingBannerView = new BannerRefreshView(_bannerId, adSize, adPosition, _configuration);
            _loadingBannerView.OnBannerAdLoaded += OnCollapsibleBannerLoaded;
            _loadingBannerView.OnBannerAdLoadFailed += OnCollapsibleBannerFailed;

            _loadingBannerView.OnAdFullScreenContentOpened += OnBannerFullScreenContentOpened;
            _loadingBannerView.OnAdFullScreenContentClosed += OnBannerFullScreenContentClosed;
            _loadingBannerView.OnAdClicked += BannerOnAdClick;
            _loadingBannerView.OnAdPaid += BannerOnAdPaid;
            _loadingBannerView.LoadAd(BuildCollapsibleBannerAdRequest());
        }
        private void OnCollapsibleBannerLoaded()
        {
            AdDebugger.Log("Collapsible Banner loaded successfully! Swapping...");
            if (_bannerView != null)
            {
                _bannerView.Destroy();
            }
            _bannerView = _loadingBannerView;
            _loadingBannerView = null;

            _bannerSize = new Vector2(_bannerView.GetWidthInPixels(), _bannerView.GetHeightInPixels());
            _bannerView.OnBannerAdLoaded -= OnCollapsibleBannerLoaded;
            _bannerView.OnBannerAdLoadFailed -= OnCollapsibleBannerFailed;
            _bannerView.Show();
            IsBannerShowing = true;
        }

        private void OnCollapsibleBannerFailed(LoadAdError error)
        {
            AdDebugger.LogWarning("Failed to load Collapsible Banner: " + error.GetMessage());
            if (_loadingBannerView != null)
            {
                _loadingBannerView.Destroy();
                _loadingBannerView = null;
            }
        }
        private void OnBannerFullScreenContentClosed()
        {
            _isFullScreenAdShowing = false;
            AdStatic.ClearFullScreenAdShowingFlag();
        }

        private void OnBannerFullScreenContentOpened()
        {
            _isFullScreenAdShowing = true;
            AdStatic.SetFullScreenAdShowingFlag();
        }

        private void BannerOnAdClick()
        {
            OnAdClicked(EAdFormat.Banner);
        }

        void OnBannerDisplay()
        {
            AdDebugger.Log("Banner ad displayed.");
            IsBannerShowing = true;
            OnAdDisplayed(EAdFormat.Banner, _bannerId);
        }

        private void BannerOnAdPaid(AdValue obj)
        {
            ImpressionSuccessEvent(obj, EAdFormat.Banner, _bannerId, "");
        }

        public bool IsBannerShowing { get; private set; }

        public void ShowBanner()
        {
            if (_bannerView != null)
            {
                _bannerView.Show();
                IsBannerShowing = true;
            }
        }

        public void HideBanner()
        {
            if (_bannerView != null)
            {
                _bannerView.Hide();
            }

            IsBannerShowing = false;
        }

        public void DestroyBanner()
        {
            IsBannerShowing = false;
            if (_loadingBannerView != null)
            {
                _loadingBannerView.OnBannerAdLoaded -= OnCollapsibleBannerLoaded;
                _loadingBannerView.OnBannerAdLoadFailed -= OnCollapsibleBannerFailed;
                _loadingBannerView.Destroy();
                _loadingBannerView = null;
            }

            if (_bannerView != null)
            {
                _bannerView.OnBannerAdLoaded -= OnStandardBannerLoaded;
                _bannerView.Destroy();
                _bannerView = null;
            }
            _bannerSize = Vector2.zero;
        }

        private void OnStandardBannerLoaded()
        {
            if (_bannerView == null) return;
            float w = _bannerView.GetWidthInPixels();
            float h = _bannerView.GetHeightInPixels();
            if (h > 0f)
            {
                _bannerSize = new Vector2(w > 0f ? w : _bannerSize.x, h);
                AdDebugger.Log($"Banner size updated: {_bannerSize.x}x{_bannerSize.y}px");
            }
        }

        #endregion


        private bool _isFullScreenAdShowing = false;

        bool IAdFullScreenShowingState.IsShowing => _isFullScreenAdShowing;

        public float BannerHeight
        {
            get
            {
                if (_bannerSize.y > 0f) return _bannerSize.y;
                if (_bannerView != null && !_bannerView.IsDestroyed)
                {
                    try
                    {
                        float h = _bannerView.GetHeightInPixels();
                        if (h > 0f)
                        {
                            _bannerSize.y = h;
                            return h;
                        }
                    }
                    catch (MissingReferenceException)
                    {
                    }
                }
                return _bannerSize.y;
            }
        }

        public void ShowRewardedCompare(Action onReceive)
        {
            ShowRewardedVideo(onReceive);
        }
    }
}