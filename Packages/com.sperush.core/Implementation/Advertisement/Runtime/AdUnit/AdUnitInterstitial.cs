using System;
#if SPERUSH_AMAZON_APS
using AmazonAds;
#endif

namespace Sperush.Advertisement
{
    [Serializable]
    class AdUnitInterstitial : AdUnit
    {
        protected override EAdFormat Format => EAdFormat.Interstitial;
        protected override bool IsReadyInternal => MaxSdk.IsInterstitialReady(AdId);
#pragma warning disable CS0414 // Field is assigned but its value is never used
        private bool _isFirstLoad = true;
#pragma warning restore CS0414 // Field is assigned but its value is never used

        protected override void InternalLoad()
        {
#if SPERUSH_AMAZON_APS && UNITY_ANDROID && !UNITY_EDITOR
            if (_isFirstLoad)
            {
                var interstitialAd = new APSVideoAdRequest(320, 480, AmazonApsSetting.Instance.AmazonInterSlotID, new AdNetworkInfo(ApsAdNetwork.MAX));
                interstitialAd.onSuccess += (adResponse) =>
                {
                    _isFirstLoad = false;
                    MaxSdk.SetInterstitialLocalExtraParameter(AdId, "amazon_ad_response", adResponse.GetResponse());
                    MaxSdk.LoadInterstitial(AdId);

                    interstitialAd.Dispose();
                };
                interstitialAd.onFailedWithError += (adError) =>
                {
                    MaxSdk.SetInterstitialLocalExtraParameter(AdId, "amazon_ad_error", adError.GetAdError());
                    MaxSdk.LoadInterstitial(AdId);

                    interstitialAd.Dispose();
                };
                interstitialAd.LoadAd();
                return;
            }
#endif

            MaxSdk.LoadInterstitial(AdId);
        }

        protected override void InternalShow()
        {
            MaxSdk.ShowInterstitial(AdId);
        }

        protected override float ShowDelay => 0f;
    }
}