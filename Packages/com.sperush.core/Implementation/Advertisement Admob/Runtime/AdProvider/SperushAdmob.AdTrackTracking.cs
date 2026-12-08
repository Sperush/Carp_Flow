using System.Collections.Generic;
using GoogleMobileAds.Api;

namespace Sperush.Advertisement.Admob
{
    partial class AdAdmobDefault
    {
        private static Dictionary<EAdFormat, OptData> OptMap => AdTrack.OptMap;

        void StartOpportunity(EAdFormat adFormat)
        {
            AdTrack.StartOpportunity(adFormat);
        }

        void OpportunitySuccess(EAdFormat adFormat)
        {
            AdTrack.OpportunitySuccess(adFormat);
        }

        void TrackAdShowFailEvent(string adId, EAdFormat adFormat, AdError errorInfo)
        {
            if (!OptMap.TryGetValue(adFormat, out var data)) return;

            var evt = new TrackingScript_AdTrack();
            evt.action_name = TrackingScript_AdTrack.ACTION_NAME.show_fail;
            evt.opportunity_id = data.ID;

            evt.ad_unit_id = adId;
            evt.ad_format = adFormat;

            if (errorInfo != null)
            {
                var message = errorInfo.GetMessage();
                evt.network_error_info = message;
                evt.network_error_info = message;
            }

            evt.Track();
        }

        void TrackShowSuccessEvent(string adId, EAdFormat adFormat, AdapterResponseInfo adInfo)
        {
            if (!OptMap.TryGetValue(adFormat, out var data)) return;

            var evt = new TrackingScript_AdTrack();
            evt.ad_unit_id = adId;
            evt.ad_format = adFormat;
            evt.action_name = TrackingScript_AdTrack.ACTION_NAME.show_success;
            evt.opportunity_id = data.ID;

            AddAdInfo(evt, adFormat, adInfo);
            evt.Track();
        }

        void TrackAdLoadSuccessEvent(string adId, EAdFormat adFormat, AdapterResponseInfo adInfo)
        {
            if (!OptMap.TryGetValue(adFormat, out var data)) return;

            var evt = new TrackingScript_AdTrack();
            evt.ad_unit_id = adId;
            evt.ad_format = adFormat;
            evt.action_name = TrackingScript_AdTrack.ACTION_NAME.load_success;
            evt.opportunity_id = data.ID;

            AddAdInfo(evt, adFormat, adInfo);
            evt.Track();
        }

        void TrackAdClickEvent(string adId, EAdFormat adFormat, AdapterResponseInfo adInfo)
        {
            var evt = new TrackingScript_AdTrack();
            evt.ad_unit_id = adId;
            evt.ad_format = adFormat;
            evt.action_name = TrackingScript_AdTrack.ACTION_NAME.click;
            AddAdInfo(evt, adFormat, adInfo);
            evt.Track();
        }

        void TrackAdShowEndEvent(string adId, EAdFormat adFormat, AdapterResponseInfo adInfo)
        {
            //if (!OptMap.TryGetValue(adFormat, out var data)) return;

            var evt = new TrackingScript_AdTrack();
            evt.ad_unit_id = adId;
            evt.ad_format = adFormat;
            evt.action_name = TrackingScript_AdTrack.ACTION_NAME.show_end;
            //evt.opportunity_id = data.ID;

            AddAdInfo(evt, adFormat, adInfo);
            evt.Track();
        }

        void AddAdInfo(TrackingScript_AdTrack input, EAdFormat adFormat, AdapterResponseInfo adInfo)
        {
            input.placement = AdStatic.GetAdsPosition(adFormat);
            input.ad_platform = EAdPlatform.Applovin;
            if (adInfo != null)
            {
                input.ad_network = adInfo.AdSourceName;
            }
        }
    }
}
