using System.Collections.Generic;

namespace Sperush.Advertisement
{
    internal static class AdTrackMax
    {
        private static Dictionary<EAdFormat, OptData> OptMap => AdTrack.OptMap;

        static TrackingScript_AdTrack CreateNew(EAdFormat format, TrackingScript_AdTrack.ACTION_NAME actionName)
        {
            var script = new TrackingScript_AdTrack();
            script.ad_platform = EAdPlatform.Applovin;
            script.ad_format = format;
            script.action_name = actionName;
            return script;
        }

        internal static void TrackAdShowFailEvent(EAdFormat adFormat, MaxSdk.ErrorInfo errorInfo)
        {
            var evt = CreateNew(
                adFormat,
                TrackingScript_AdTrack.ACTION_NAME.show_fail);
            if (OptMap.TryGetValue(adFormat, out var data))
            {
                evt.opportunity_id = data.ID;
            }

            evt.ad_format = adFormat;
            evt.network_error_info = errorInfo.Message;
            evt.mediation_error_info = errorInfo.MediatedNetworkErrorMessage;
            evt.Track();
        }

        internal static void TrackAdRequestEvent(EAdFormat adFormat, string adUnitId)
        {
            var evt = CreateNew(adFormat,
                TrackingScript_AdTrack.ACTION_NAME.request);
            if (OptMap.TryGetValue(adFormat, out var data))
            {
                evt.opportunity_id = data.ID;
            }

            evt.ad_unit_id = adUnitId;
            evt.Track();
        }

        internal static void TrackAdLoadSuccessEvent(EAdFormat adFormat, MaxSdk.AdInfo adInfo, double bidPrice)
        {
            var evt = CreateNew(adFormat,
                TrackingScript_AdTrack.ACTION_NAME.load_success);
            if (OptMap.TryGetValue(adFormat, out var data))
            {
                evt.opportunity_id = data.ID;
            }

            evt.AddAdInfo(adInfo);
            evt.AddBidPrice(bidPrice);
            evt.Track();
        }

        internal static void TrackAdLoadFailEvent(EAdFormat adFormat, string adUnitId, MaxSdk.ErrorInfo errorInfo)
        {
            var evt = CreateNew(adFormat,
                TrackingScript_AdTrack.ACTION_NAME.load_fail);
            if (OptMap.TryGetValue(adFormat, out var data))
            {
                evt.opportunity_id = data.ID;
            }

            evt.ad_unit_id = adUnitId;
            if (errorInfo != null)
            {
                evt.network_error_info = errorInfo.Message;
                evt.mediation_error_info = errorInfo.MediatedNetworkErrorMessage;
            }

            evt.Track();
        }

        internal static void TrackAdShowEvent(EAdFormat format, MaxSdk.AdInfo adInfo)
        {
            var evt = CreateNew(format,
                TrackingScript_AdTrack.ACTION_NAME.show);
            if (OptMap.TryGetValue(format, out var data))
            {
                evt.opportunity_id = data.ID;
            }

            evt.placement = AdStatic.GetAdsPosition(format);
            evt.AddAdInfo(adInfo);

            evt.Track();
        }

        internal static void TrackShowSuccessEvent(EAdFormat adFormat, MaxSdk.AdInfo adInfo)
        {
            var evt = CreateNew(adFormat,
                TrackingScript_AdTrack.ACTION_NAME.show_success);
            if (OptMap.TryGetValue(adFormat, out var data))
            {
                evt.opportunity_id = data.ID;
            }

            evt.placement = AdStatic.GetAdsPosition(adFormat);
            evt.AddAdInfo(adInfo);
            evt.Track();
        }

        internal static void TrackAdClickEvent(EAdFormat adFormat, MaxSdk.AdInfo adInfo)
        {
            var evt = CreateNew(adFormat,
                TrackingScript_AdTrack.ACTION_NAME.click);
            evt.AddAdInfo(adInfo);
            evt.Track();
        }

        internal static void TrackAdShowEndEvent(EAdFormat adFormat, MaxSdk.AdInfo adInfo)
        {
            var evt = CreateNew(adFormat, TrackingScript_AdTrack.ACTION_NAME.show_end);
            evt.AddAdInfo(adInfo);
            evt.Track();
        }

        static void AddAdInfo(this TrackingScript_AdTrack input, MaxSdk.AdInfo adInfo)
        {
            if (adInfo != null)
            {
                input.ad_unit_id = adInfo.AdUnitIdentifier;
                input.ad_network = adInfo.NetworkName;
                input.value = adInfo.Revenue;
                input.AddWaterfallName(adInfo.WaterfallInfo.Name);
            }
        }
    }
}