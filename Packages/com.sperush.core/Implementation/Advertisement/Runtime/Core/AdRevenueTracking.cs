using AdjustSdk;
using Firebase.Analytics;
using UnityEngine;

namespace Sperush.Advertisement
{
    static class AdRevenueTracking
    {
        static readonly string[] NetworkAdmob =
        {
            "Google AdMob",
            "Google AdMob Native",
            "AdMob Native",
            "AdMob",
            "Google Ad Manager"
        };

        static Parameter[] _parameters =
        {
            new("ad_platform", "APPLOVIN"),
            new("currency", "usd"),
            new("value", 0d),
            new("ad_unit_name", ""),
            new("ad_network", ""),
            new("ad_format", ""),
            new("placement", "")
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent += OnInterstitialPaid;
            MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent += OnRewardedPaid;
            MaxSdkCallbacks.Banner.OnAdRevenuePaidEvent += OnBannerPaid;
        }

        // private static bool IsCheater => AntiCheat.IsCheater;

        static void OnBannerPaid(string adId, MaxSdkBase.AdInfo adInfo)
        {
            ImpressionSuccessEvent(adInfo, EAdFormat.Banner);
        }

        static void OnRewardedPaid(string adId, MaxSdkBase.AdInfo adInfo)
        {
            ImpressionSuccessEvent(adInfo, EAdFormat.RewardedVideo);
        }

        static void OnInterstitialPaid(string adId, MaxSdkBase.AdInfo adInfo)
        {
            ImpressionSuccessEvent(adInfo, EAdFormat.Interstitial);
        }

        internal static void ImpressionSuccessEvent(MaxSdkBase.AdInfo adInfo, EAdFormat adFormat)
        {
            // if (IsCheater) return;

            if (adInfo != null)
            {
                // paid_ad_impression
                var revenue = adInfo.Revenue;
                var adPosition = AdStatic.GetAdsPosition(adFormat);

                _parameters = new Parameter[]
                {
                    new("ad_platform", "APPLOVIN"),
                    new("currency", "usd"),
                    new("value", revenue),
                    new("ad_unit_name", adInfo.AdUnitIdentifier),
                    new("ad_network", adInfo.NetworkName),
                    new("ad_format", adFormat.ToTrackingString()),
                    new("placement", adPosition),
                    new("ad_unit_network_id", adInfo.NetworkPlacement)
                };

                if (IFirebaseTracking.TryGet(out var firebaseTracking))
                {
                    firebaseTracking.LogEvent("paid_ad_impression", _parameters);
                    firebaseTracking.LogEvent("ad_impression", _parameters);
                }
                
                AdjustAdRevenue adRevenue = new("applovin_max_sdk");
                adRevenue.SetRevenue(revenue, "USD");
                adRevenue.AdRevenueNetwork = adInfo.NetworkName;
                adRevenue.AdRevenueUnit = adInfo.AdUnitIdentifier;
                adRevenue.AdRevenuePlacement = adFormat.ToTrackingString();
                Adjust.TrackAdRevenue(adRevenue);

                AdDebugger.Log($"Track Event Revenue Paid: {revenue} USD");

                EventBus<MaxAdImpressionEvent>.Raise(new MaxAdImpressionEvent()
                {
                    AdInfo = adInfo,
                    AdFormat = adFormat,
                });
            }
        }
    }
}