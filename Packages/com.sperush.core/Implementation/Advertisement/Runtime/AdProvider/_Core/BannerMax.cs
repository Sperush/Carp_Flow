#if SPERUSH_AMAZON_APS
using AmazonAds;
#endif
using System.Collections;
using Sperush;
using UnityEngine;

namespace Sperush.Advertisement
{
    class BannerMax
    {
        const float AmazonBannerFallbackSeconds = 12f;
        EBannerPlacement BannerPlacement { get; set; }
        string BannerId { get; set; }
        public bool IsBannerShowing => _isBannerShowing.HasValue && _isBannerShowing.Value;
        bool? _isBannerShowing;
        bool? _flagBannerShow;
        bool _initialized;
        /// <summary>True after <see cref="CreateBannerNormal"/> has run (success, APS fail, or timeout).</summary>
        bool _maxBannerCreateInvoked;

#if SPERUSH_AMAZON_APS && UNITY_ANDROID && !UNITY_EDITOR
        Coroutine _amazonBannerFallbackRoutine;
#endif
#if SPERUSH_AMAZON_APS
        AmazonApsSetting AmazonApsSetting => AmazonApsSetting.Instance;
#endif
        float _cachedHeightPx;
        int _cachedScreenW;
        int _cachedScreenH;

        public float GetHeigh
        {
            get
            {
                if (!IsBannerShowing) return 0;
#if UNITY_EDITOR
                return 168;
#endif

#pragma warning disable CS0162 // Unreachable code detected
                if (_cachedHeightPx > 0f && Screen.width == _cachedScreenW && Screen.height == _cachedScreenH)
                    return _cachedHeightPx;

                var heightDp = MaxSdkUtils.GetAdaptiveBannerHeight();
                var density = MaxSdkUtils.GetScreenDensity();
                var heightPx = heightDp * density;
                if (heightPx > 0f)
                {
                    _cachedHeightPx = heightPx;
                    _cachedScreenW = Screen.width;
                    _cachedScreenH = Screen.height;
                }

                return heightPx;
#pragma warning restore CS0162 // Unreachable code detected
            }
        }

        public void Init(string bannerId, EBannerPlacement eBannerPlacement)
        {
            BannerId = bannerId;
            BannerPlacement = eBannerPlacement;
            MaxSdkCallbacks.Banner.OnAdRevenuePaidEvent += OnBannerDisplayed;
            MaxSdkCallbacks.Banner.OnAdLoadedEvent += OnBannerLoaded;
        }

        void CreateBanner()
        {
            if (_initialized) return;
            _initialized = true;
            AdDebugger.Log("Initializing Banner");

#if SPERUSH_AMAZON_APS && UNITY_ANDROID && !UNITY_EDITOR
            CreateBannerWithAmazon();
#else
            CreateBannerNormal();
#endif
        }

        void CreateBannerNormal()
        {
            if (_maxBannerCreateInvoked)
                return;
            _maxBannerCreateInvoked = true;

            Debug.Log("CreateBannerNormal");
            var adviewPosition = MaxSdkBase.AdViewPosition.BottomCenter;
            switch (BannerPlacement)
            {
                default:
                case EBannerPlacement.BottomCenter:
                    adviewPosition = MaxSdkBase.AdViewPosition.BottomCenter;
                    break;
                case EBannerPlacement.BottomLeft:
                    adviewPosition = MaxSdkBase.AdViewPosition.BottomLeft;
                    break;
                case EBannerPlacement.BottomRight:
                    adviewPosition = MaxSdkBase.AdViewPosition.BottomRight;
                    break;
                case EBannerPlacement.TopCenter:
                    adviewPosition = MaxSdkBase.AdViewPosition.TopCenter;
                    break;
                case EBannerPlacement.TopLeft:
                    adviewPosition = MaxSdkBase.AdViewPosition.TopLeft;
                    break;
                case EBannerPlacement.TopRight:
                    adviewPosition = MaxSdkBase.AdViewPosition.TopRight;
                    break;
            }
            var config = new MaxSdk.AdViewConfiguration(adviewPosition);
            config.IsAdaptive = adviewPosition == MaxSdkBase.AdViewPosition.TopCenter || adviewPosition == MaxSdkBase.AdViewPosition.BottomCenter;
            MaxSdk.CreateBanner(BannerId, config);
            MaxSdk.SetBannerBackgroundColor(BannerId, Color.clear);
        }

#if SPERUSH_AMAZON_APS && UNITY_ANDROID && !UNITY_EDITOR
        void CreateBannerWithAmazon()
        {
            int width, height;
            string slotId;
            if (MaxSdkUtils.IsTablet())
            {
                width = 728;
                height = 90;
                slotId = AmazonApsSetting.AmazonBannerSlotID;
            }
            else
            {
                width = 320;
                height = 50;
                slotId = AmazonApsSetting.AmazonBannerSlotID;
            }
            var apsBanner = new APSBannerAdRequest(width, height, slotId,new AdNetworkInfo(ApsAdNetwork.MAX));
            apsBanner.onSuccess += (adResponse) =>
            {
                MaxSdk.SetBannerLocalExtraParameter(BannerId, "amazon_ad_response", adResponse.GetResponse());
                CreateBannerNormal();
                apsBanner.Dispose();
                CheckBannerByFlag();
            };
            apsBanner.onFailedWithError += (adError) =>
            {
                MaxSdk.SetBannerLocalExtraParameter(BannerId, "amazon_ad_error", adError.GetAdError());
                AdDebugger.LogWarning($"[Banner] Amazon APS failed, loading MAX-only banner. {adError.GetAdError()}");
                CreateBannerNormal();
                apsBanner.Dispose();
                CheckBannerByFlag();
            };
            apsBanner.LoadAd();
            if (_amazonBannerFallbackRoutine != null)
                SperushGo.Instance.StopCoroutine(_amazonBannerFallbackRoutine);
            _amazonBannerFallbackRoutine =
                SperushGo.Instance.StartCoroutine(AmazonBannerFallbackAfterTimeout(apsBanner));
        }

        IEnumerator AmazonBannerFallbackAfterTimeout(APSBannerAdRequest apsBanner)
        {
            yield return new WaitForSeconds(AmazonBannerFallbackSeconds);
            _amazonBannerFallbackRoutine = null;
            if (_maxBannerCreateInvoked)
                yield break;

            AdDebugger.LogWarning("[Banner] Amazon APS timed out — loading MAX-only banner.");
            try
            {
                apsBanner.Dispose();
            }
            catch
            {
                // ignored
            }

            CreateBannerNormal();
            CheckBannerByFlag();
        }

#endif

        private void OnBannerDisplayed(string id, MaxSdkBase.AdInfo arg2)
        {
            if (id != BannerId) return;
            Debug.Log("OnBannerDisplayed");
            _isBannerShowing = true;
        }

        private void OnBannerLoaded(string id, MaxSdkBase.AdInfo arg2)
        {
            if (id != BannerId) return;
            Debug.Log("OnBannerLoaded");
            CheckBannerByFlag();
        }

        internal void Show()
        {
            _flagBannerShow = true;
            CheckBannerByFlag();
        }

        internal void Hide()
        {
            _flagBannerShow = false;
            CheckBannerByFlag();
        }

        void CheckBannerByFlag()
        {
            if (_flagBannerShow.HasValue && _flagBannerShow.Value)
            {
                RealShowBanner();
            }
            else
            {
                RealHideBanner();
            }
        }

        void RealShowBanner()
        {
            if (!_initialized) CreateBanner();

            AdDebugger.Log("Showing Banner");
            MaxSdk.ShowBanner(BannerId);

            if (_isBannerShowing != null) _isBannerShowing = true;
#if UNITY_EDITOR
            _isBannerShowing = true;
#endif
        }

        void RealHideBanner()
        {
            AdDebugger.Log("Hiding Banner");
            MaxSdk.HideBanner(BannerId);
            if (_isBannerShowing != null) _isBannerShowing = false;
        }

        public void DestroyBanner()
        {
            AdDebugger.Log("Destroying Banner");
#if SPERUSH_AMAZON_APS && UNITY_ANDROID && !UNITY_EDITOR
            if (_amazonBannerFallbackRoutine != null)
            {
                SperushGo.Instance.StopCoroutine(_amazonBannerFallbackRoutine);
                _amazonBannerFallbackRoutine = null;
            }
#endif
            MaxSdk.DestroyBanner(BannerId);
            _isBannerShowing = null;
            _initialized = false;
            _maxBannerCreateInvoked = false;
        }
    }
}