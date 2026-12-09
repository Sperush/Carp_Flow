using System;
#if SPERUSH_AMAZON_APS
using AmazonAds;
#endif

namespace Sperush.Advertisement
{
    [Serializable]
    class AdUnitRewarded : AdUnit
    {
        protected override EAdFormat Format => EAdFormat.RewardedVideo;
        protected override bool IsReadyInternal => MaxSdk.IsRewardedAdReady(AdId);
        private Action _onReceived;
        private bool _rewardEarned;
        private bool _adHidden;
        
#pragma warning disable CS0414 // Field is assigned but its value is never used
        private bool _isFirstLoad = true;
#pragma warning restore CS0414 // Field is assigned but its value is never used

        protected override void RegisterCallback()
        {
            base.RegisterCallback();
            AdCallback.RegisterOnAdReceivedRewardEvent(AdId, OnReceived);
        }

        protected override void InternalLoad()
        {
#if SPERUSH_AMAZON_APS && UNITY_ANDROID && !UNITY_EDITOR
            if (_isFirstLoad)
            {
                var rewardedVideoAd = new APSVideoAdRequest(320, 480, AmazonApsSetting.Instance.AmazonRewardedSlotID, new AdNetworkInfo(ApsAdNetwork.MAX));
                rewardedVideoAd.onSuccess += (adResponse) =>
                {
                    _isFirstLoad = false;
                    MaxSdk.SetRewardedAdLocalExtraParameter(AdId, "amazon_ad_response", adResponse.GetResponse());
                    MaxSdk.LoadRewardedAd(AdId);
                    rewardedVideoAd.Dispose();
                };
                rewardedVideoAd.onFailedWithError += (adError) =>
                {
                    MaxSdk.SetRewardedAdLocalExtraParameter(AdId, "amazon_ad_error", adError.GetAdError());
                    MaxSdk.LoadRewardedAd(AdId);
                    rewardedVideoAd.Dispose();
                };

                rewardedVideoAd.LoadAd();
                return;
            }
#endif

            MaxSdk.LoadRewardedAd(AdId);
        }

        protected override void InternalShow()
        {
            MaxSdk.ShowRewardedAd(AdId);
        }

        protected override float ShowDelay => 0f;

        internal void SetOnReceived(Action onReceived)
        {
            _rewardEarned = false;
            _adHidden = false;
            _onReceived = onReceived;
        }

        private void OnReceived(EAdFormat arg1, MaxSdkBase.Reward rewarded, MaxSdkBase.AdInfo adInfo)
        {
            AdDebugger.LogSilly("OnReceived: " + Identifier + "_" + AdId);
            _rewardEarned = true;
            if (_adHidden) DispatchReward();
        }

        protected override void OnAdHidden()
        {
            _adHidden = true;
            if (_rewardEarned) DispatchReward();
        }

        protected override void OnAdDisplayFailed()
        {
            _rewardEarned = false;
            _adHidden = false;
            _onReceived = null;
        }

        private void DispatchReward()
        {
            var cb = _onReceived;
            _onReceived = null;
            _rewardEarned = false;
            _adHidden = false;
            cb?.Invoke();
        }
    }
}