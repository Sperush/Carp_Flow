using System;
using System.Collections;
using Sperush;
using UnityEngine;

#if SPERUSH_AMAZON_APS
using AmazonAds;
#endif

namespace Sperush.Advertisement
{
    [Serializable]
    class AdMaxDefault : IAdProvider
    {
#if SPERUSH_AMAZON_APS
        AmazonApsSetting AmazonApsSetting => AmazonApsSetting.Instance;
#endif
        AdUnitData ADUnitData { get; set; }
        string BannerId => ADUnitData.bannerId;
        EBannerPlacement BannerPlacement => ADUnitData.bannerPlacement;

        BannerMax _bannerMax;
        Action<AdsInitializeCallback> _adInitializeCallback;
        bool _skipBannerOnInit;

        /// <summary>Khi true: chỉ init inter + rewarded (dùng chung với banner AdMob).</summary>
        internal void SetSkipBannerOnInit(bool skip) => _skipBannerOnInit = skip;

        internal void Configure(AdUnitData data)
        {
            ADUnitData = data;
        }

        public void SetCallback(Action<AdsInitializeCallback> callback)
        {
            _adInitializeCallback = callback;
        }

        public void Init()
        {
            AdStatic.SetAdProvider(EAdProvider.MaxDefault);

#if SPERUSH_AMAZON_APS && UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                Amazon.Initialize(AmazonApsSetting.Instance.AmazonAppID);
                //Amazon.SetAdNetworkInfo(new AdNetworkInfo(DTBAdNetwork.MAX));
            }
            catch (Exception e)
            {
                // ignored
                AdDebugger.LogWarning(e.Message);
            }
#endif

            MaxSdkCallbacks.OnSdkInitializedEvent += OnMaxSdkInitialized;
            ApplovinMaxConsent.ApplyBeforeMaxInitialize(false, true, false);
            //MaxSdk.SetTestDeviceAdvertisingIdentifiers(AdsTestDevicesProvider.TestDevices);
            MaxSdk.InitializeSdk();
        }

        void OnMaxSdkInitialized(MaxSdkBase.SdkConfiguration sdkConfiguration)
        {
            AdDebugger.Log("MAX SDK Initialized");
            SperushGo.Instance.StartCoroutine(StaggeredInitMediationUnits());
        }

        IEnumerator StaggeredInitMediationUnits()
        {
            InitInterstitial();
            yield return null;
            InitRewardedVideo();
            yield return null;
            if (!_skipBannerOnInit)
                InitBanner();

            _adInitializeCallback?.Invoke(new AdsInitializeCallback
            {
                Result = EAdsInitializeResult.Success,
            });

            EventBus<MaxInitializedEvent>.Raise(new MaxInitializedEvent());
        }

        #region ============================================ Interstitial ============================================

        private InterstitialDefault _interstitial;

        void InitInterstitial()
        {
            if (string.IsNullOrEmpty(ADUnitData.interstitialId))
            {
                AdDebugger.LogError("Interstitial ID is not set");
                return;
            }

            // Không chờ RC: dùng default ngay; RC/PlayerPrefs chỉ override khi GetRemoteConfigData đã có dữ liệu.
            var interstitialId = IRemoteConfig.Instance.GetRemoteConfigData("interstitial_id", ADUnitData.interstitialId);
            AdDebugger.Log("Initializing Interstitial");
            AdDebugger.Log($"interstitialId : {interstitialId}");
            _interstitial = new InterstitialDefault(interstitialId);
        }
        public bool IsInterstitialReady
        {
            get
            {
                if (_interstitial == null) return false;
                return _interstitial.IsReady;
            }
        }

        public bool ShowInterstitial(Action onClose)
        {
            if (!IsInterstitialReady)
            {
                AdDebugger.Log("Interstitial is not ready");
                onClose?.Invoke();
                return false;
            }

            return _interstitial.Show(onClose);
        }

        #endregion

        #region ============================================ Rewarded Video ============================================

        private RewardVideoDefault _rewardedVideo;

        void InitRewardedVideo()
        {
            if (string.IsNullOrEmpty(ADUnitData.rewardedVideoId))
            {
                AdDebugger.LogError("Rewarded Video ID is not set");
                return;
            }
            AdDebugger.Log("Initializing Rewarded Video");
            _rewardedVideo = new RewardVideoDefault(ADUnitData.rewardedVideoId);
        }

        public bool IsRewardedVideoReady
        {
            get
            {
                if (_rewardedVideo == null) return false;
                return _rewardedVideo.IsReady;
            }
        }

        public void ShowRewardedVideo(Action onReceive)
        {
            ShowRewardedVideoNormal();

            void ShowRewardedVideoNormal()
            {
                if (!IsRewardedVideoReady)
                {
                    AdDebugger.Log("Rewarded video is not ready");
                    return;
                }

                _rewardedVideo.Show(onReceive);
            }
        }

        public void ShowRewardedCompare(Action onReceive)
        {
            IAdsUnitProvider targetAdUnit = null;
            var eCpm = double.MinValue;
            if (_rewardedVideo.IsReady)
            {
                eCpm = _rewardedVideo.Ecpm;
                targetAdUnit = _rewardedVideo;
            }

            if (_interstitial.IsReady)
            {
                var interstitialEcpm = _interstitial.Ecpm;
                if (interstitialEcpm > eCpm)
                {
                    eCpm = interstitialEcpm;
                    targetAdUnit = _interstitial;
                }
            }

            if (targetAdUnit == null)
            {
                AdDebugger.Log("No ad unit is ready for compare");
                return;
            }

            if (targetAdUnit is RewardVideoDefault rewardedAd)
            {
                rewardedAd.Show(onReceive);
            }
            else if (targetAdUnit is InterstitialDefault interstitialAd)
            {
                interstitialAd.Show(onReceive);
            }
        }

        #endregion

        #region ============================================ Banner ============================================

        public bool IsBannerShowing
        {
            get
            {
                if (_bannerMax == null) return false;
                return _bannerMax.IsBannerShowing;
            }
        }

        public float BannerHeight => _bannerMax != null ? _bannerMax.GetHeigh : 0f;

        void InitBanner()
        {
            if (string.IsNullOrEmpty(BannerId))
            {
                AdDebugger.LogError("Banner ID is not set");
                return;
            }
            AdDebugger.Log("Initializing Banner");
            _bannerMax = new BannerMax();
            _bannerMax.Init(BannerId,BannerPlacement);
        }

        public void ShowBanner()
        {
            if (_bannerMax == null) return;
            _bannerMax.Show();
        }

        public void HideBanner()
        {
            if (_bannerMax == null) return;
            _bannerMax.Hide();
        }

        public void DestroyBanner()
        {
            if (_bannerMax == null) return;
            _bannerMax.DestroyBanner();
        }

        #endregion
    }
}