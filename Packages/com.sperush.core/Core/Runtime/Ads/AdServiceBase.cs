using System;
using UnityEngine;

namespace Sperush
{
    internal abstract class AdServiceBase : MonoBehaviour, IAdService
    {
        protected abstract IAdProvider Provider { get; }

        private float _interstitialInterval = 0f;
        private float _lastInterstitialShowTime = float.MinValue;
        private float _firstSessionDelay = 0f;
        private float _sessionStartTime = 0f;
        private bool _isInterRewardEnabled = false;
        private bool _isInterRewardLoaded = false;

        /// <summary>
        /// Không gọi <see cref="IAdService.Set"/> ở đây: chỉ một entry (ví dụ <c>SperushAd_AdmobMaxFighter</c> hoặc prefab MAX/AdMob đơn) được đăng ký làm <see cref="IAdService"/> toàn cục.
        /// </summary>
        protected virtual void Awake()
        {
            _sessionStartTime = Time.time;
            AdDebugger.Log($"AdServiceBase Awake | sessionStartTime={_sessionStartTime}");
        }

        public abstract void Init(Action<AdsInitializeCallback> callback);

        public bool IsInterstitialReady => Provider != null && Provider.IsInterstitialReady && IsInterstitialIntervalValid() && IsFirstSessionDelayPassed();

        public bool ShowInterstitial(string placement, Action onClose)
        {
            AdDebugger.Log($"ShowInterstitial called | placement={placement} | IsInterstitialReady={IsInterstitialReady}");

            if (!IsInterstitialIntervalValid())
            {
                AdDebugger.LogWarning($"ShowInterstitial blocked | placement={placement} | reason=interval not valid");
                return false;
            }

            if (!IsFirstSessionDelayPassed())
            {
                AdDebugger.LogWarning($"ShowInterstitial blocked | placement={placement} | reason=first session delay not passed");
                return false;
            }

            AdStatic.SetCurrentAdPosition(placement, EAdFormat.Interstitial);
            bool result = Provider.ShowInterstitial(onClose);

            if (result)
            {
                _lastInterstitialShowTime = Time.time;
                AdDebugger.Log($"ShowInterstitial success | placement={placement}");
            }
            else
            {
                AdDebugger.LogWarning($"ShowInterstitial failed | placement={placement} | Provider returned false");
            }

            return result;
        }

        private bool IsInterstitialIntervalValid()
        {
            if (_interstitialInterval <= 0)
            {
                LoadInterstitialInterval();
            }

            float timeSinceLastShow = Time.time - _lastInterstitialShowTime;
            bool valid = timeSinceLastShow >= _interstitialInterval;
            AdDebugger.LogSilly($"IsInterstitialIntervalValid | valid={valid} | timeSinceLastShow={timeSinceLastShow:F1}s | interval={_interstitialInterval}s");
            return valid;
        }

        private void LoadInterstitialInterval()
        {
            string intervalStr = string.Empty;

            if (IAdjustService.Instance.GetCampaignTypeV2() == ECampaignType.Mintegral)
            {
                intervalStr = RemoteConfigUtility.GetRemoteConfigData("sperush_sdk_ad_interval_mintegral", "20");
            }
            else
            {
                intervalStr = RemoteConfigUtility.GetRemoteConfigData("sperush_sdk_ad_interval", "30");
            }
            if (float.TryParse(intervalStr, out float interval))
            {
                _interstitialInterval = interval;
            }
            else
            {
                _interstitialInterval = 30f;
            }
            AdDebugger.LogSilly($"LoadInterstitialInterval | interval={_interstitialInterval}s | configValue={intervalStr}");
        }

        private bool IsFirstSessionDelayPassed()
        {
            if (_firstSessionDelay <= 0)
            {
                LoadFirstSessionDelay();
            }

            float timeSinceSessionStart = Time.time - _sessionStartTime;
            bool passed = timeSinceSessionStart >= _firstSessionDelay;
            AdDebugger.LogSilly($"IsFirstSessionDelayPassed | passed={passed} | timeSinceSessionStart={timeSinceSessionStart:F1}s | requiredDelay={_firstSessionDelay}s");
            return passed;
        }

        private void LoadFirstSessionDelay()
        {
            string delayStr = string.Empty;

            if (IAdjustService.Instance.GetCampaignTypeV2() == ECampaignType.Mintegral)
            {
                delayStr = RemoteConfigUtility.GetRemoteConfigData("sperush_sdk_ad_first_session_mintegral", "20");
            }
            else
            {
                delayStr = RemoteConfigUtility.GetRemoteConfigData("sperush_sdk_ad_first_session", "60");
            }

            if (float.TryParse(delayStr, out float delay))
            {
                _firstSessionDelay = delay;
            }
            else
            {
                _firstSessionDelay = 60f;
            }
            AdDebugger.LogSilly($"LoadFirstSessionDelay | delay={_firstSessionDelay}s | configValue={delayStr}");
        }


        public bool IsRewardedVideoReady => Provider != null && Provider.IsRewardedVideoReady;

        public void ShowRewardedVideo(string placement, Action onReceive)
        {
            bool interRewardEnabled = IsInterRewardCompareEnabled();
            AdDebugger.Log($"ShowRewardedVideo called | placement={placement} | IsRewardedVideoReady={IsRewardedVideoReady} | IsInterRewardCompareEnabled={interRewardEnabled}");

            AdStatic.SetCurrentAdPosition(placement, EAdFormat.RewardedVideo);

            if (interRewardEnabled)
            {
                AdDebugger.LogSilly($"ShowRewardedVideo | using ShowRewardedCompare");
                Provider.ShowRewardedCompare(onReceive);
            }
            else
            {
                AdDebugger.LogSilly($"ShowRewardedVideo | using ShowRewardedVideo");
                Provider.ShowRewardedVideo(onReceive);
            }
        }

        private bool IsInterRewardCompareEnabled()
        {
            if (!_isInterRewardLoaded)
            {
                LoadInterRewardConfig();
            }

            AdDebugger.LogSilly($"IsInterRewardCompareEnabled | enabled={_isInterRewardEnabled}");
            return _isInterRewardEnabled;
        }

        private void LoadInterRewardConfig()
        {
            string enabledStr = RemoteConfigUtility.GetRemoteConfigData("sperush_sdk_ad_inter_reward", "false");
            _isInterRewardEnabled = enabledStr.Equals("true", System.StringComparison.OrdinalIgnoreCase);
            _isInterRewardLoaded = true;
            AdDebugger.LogSilly($"LoadInterRewardConfig | enabled={_isInterRewardEnabled} | configValue={enabledStr}");
        }

        public bool IsBannerShowing => Provider != null && Provider.IsBannerShowing;
        public float BannerHeight => Provider != null ? Provider.BannerHeight : 0f;

        public void ShowBanner()
        {
            AdDebugger.Log($"ShowBanner called | IsBannerShowing={IsBannerShowing} | Provider={(Provider != null ? "ok" : "null")}");
            if (Provider == null)
            {
                AdDebugger.LogWarning("ShowBanner blocked | Ad provider is not initialized.");
                return;
            }

            Provider.ShowBanner();
        }

        public void HideBanner()
        {
            AdDebugger.Log($"HideBanner called | IsBannerShowing={IsBannerShowing} | Provider={(Provider != null ? "ok" : "null")}");
            if (Provider == null)
            {
                AdDebugger.LogWarning("HideBanner blocked | Ad provider is not initialized.");
                return;
            }

            Provider.HideBanner();
        }

        public void DestroyBanner()
        {
            AdDebugger.Log($"DestroyBanner called | IsBannerShowing={IsBannerShowing} | Provider={(Provider != null ? "ok" : "null")}");
            if (Provider == null)
            {
                AdDebugger.LogWarning("DestroyBanner blocked | Ad provider is not initialized.");
                return;
            }

            Provider.DestroyBanner();
        }
    }
}