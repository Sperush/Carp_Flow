#if SPERUSH_ADMOB_FIREBASE_ANALYTICS
using Firebase.Analytics;
#endif
using GoogleMobileAds.Api;
using AdjustSdk;
using Sperush;

namespace Sperush.Advertisement.Admob
{
    partial class AdAdmobDefault
    {
#if SPERUSH_ADMOB_FIREBASE_ANALYTICS
        private Parameter[] _parameters =
        {
            new("ad_platform", "APPLOVIN"),
            new("currency", "usd"),
            new("value", 0d),
            new("ad_unit_name", ""),
            new("ad_network", ""),
            new("ad_format", ""),
            new("placement", "")
        };
#endif

        private void ImpressionSuccessEvent(AdValue adInfo, EAdFormat adFormat, string ad_unit_id, string adNetwork)
        {
            AdDebugger.Log($"Impression Success: {adInfo.Value} {adFormat} {ad_unit_id}");

            if (adInfo == null)
            {
                return;
            }

            float revenue = adInfo.Value / 1000000f;

#if SPERUSH_ADMOB_FIREBASE_ANALYTICS
            _parameters = new Parameter[]
            {
                new("ad_platform", "admob"),
                new("currency", "usd"),
                new("value", revenue),
                new("ad_unit_name", ad_unit_id),
                new("ad_network", adNetwork),
                new("ad_format", adFormat.ToString()),
                new("placement", AdStatic.GetAdsPosition(adFormat))
            };

            FirebaseAnalytics.LogEvent("paid_ad_impression", _parameters);
#endif

            AdjustAdRevenue adRevenue = new("admob_sdk");
            adRevenue.SetRevenue(revenue, "USD");
            adRevenue.AdRevenueNetwork = adNetwork;
            adRevenue.AdRevenueUnit = ad_unit_id;
            adRevenue.AdRevenuePlacement = AdStatic.GetAdsPosition(adFormat);
            Adjust.TrackAdRevenue(adRevenue);

            AdDebugger.Log($"Track Event Revenue Paid: {revenue} USD");
            OnAdRevenuePaid(adFormat, revenue);
        }
    }
}
