using AdjustSdk;
using Firebase.Analytics;
using GoogleMobileAds.Api;

namespace Sperush.Advertisement.AdmobAoa
{
    class AdRevenueTrackingAdmob
    {
        private static Parameter[] _parameters =
        {
            new("ad_platform", "admob"),
            new("currency", "usd"),
            new("value", 0d),
            new("ad_unit_name", ""),
            new("ad_network", ""),
            new("ad_format", ""),
            new("placement", "")
        };

        // private static bool IsCheater => AntiCheat.IsCheater;

        public static void ImpressionSuccessEvent(AdValue adInfo, EAdFormat adFormat, string adUnitId, string adNetwork)
        {
            AdDebugger.Log($"Impression Success: {adInfo.Value} {adFormat} {adUnitId}");
            //  if (IsCheater) return;

            if (adInfo != null)
            {
                float revenue = adInfo.Value / 1000000f;

                _parameters = new Parameter[]
                {
                    new("ad_platform", "admob"),
                    new("currency", "usd"),
                    new("value", revenue),
                    new("ad_unit_name", adUnitId),
                    new("ad_network", adNetwork),
                    new("ad_format", adFormat.ToTrackingString()),
                    new("placement", AdStatic.GetAdsPosition(adFormat))
                };

                if (IFirebaseTracking.TryGet(out var firebaseTracking))
                {
                    firebaseTracking.LogEvent("paid_ad_impression", _parameters);
                }

                // adjust
                AdjustAdRevenue adRevenue = new("admob_sdk");
                adRevenue.SetRevenue(revenue, "USD");
                adRevenue.AdRevenueNetwork = adNetwork;
                adRevenue.AdRevenueUnit = adUnitId;
                adRevenue.AdRevenuePlacement = AdStatic.GetAdsPosition(adFormat);
                Adjust.TrackAdRevenue(adRevenue);

                AdDebugger.Log($"Track Event Revenue Paid: {revenue} USD");

                // EventBus<AdmobAdImpressionEvent>.Raise(new AdmobAdImpressionEvent()
                // {
                //     adInfo = adInfo,
                //     adFormat = adFormat,
                //     ad_unit_id = adUnitId,
                //     adNetwork = adNetwork,
                // });
            }
        }
    }
}