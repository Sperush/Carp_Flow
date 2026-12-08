using System.Collections.Generic;
using Firebase.Analytics;
using UnityEngine;

namespace Sperush
{
    public class TrackingScript_AdTrack : TrackingScriptBase
    {
        const string EVENT_NAME = "ad_track";

        public enum ACTION_NAME
        {
            opportunity,
            request,
            load_fail,
            sdk_success,
            load_success,
            show,
            show_fail,
            show_success,
            show_end,
            click
        }

        public ACTION_NAME action_name;
        public EAdFormat ad_format;
        public EAdPlatform ad_platform;
        public string ad_unit_id;
        public string ad_network;
        public string placement;
        public string opportunity_id;
        public string network_error_info;
        public string mediation_error_info;

        public double value;
        double bid_price;
        string waterfall_name;
        private Dictionary<string, string> additional_info = new Dictionary<string, string>();

        internal void AddAdInfo(
            EAdFormat adFormat,
            string adUnitId,
            string placement,
            EAdPlatform adPlatform,
            string adNetwork)
        {
            this.ad_format = adFormat;
            this.ad_unit_id = adUnitId;
            this.placement = placement;
            this.ad_platform = adPlatform;
            this.ad_network = adNetwork;
        }

        public TrackingScript_AdTrack AddAdditionalInfo(string key, string value)
        {
            if (additional_info == null)
            {
                additional_info = new Dictionary<string, string>();
            }
            if (additional_info.ContainsKey(key))
            {
                Debugger.LogError($"Additional info already contains key: {key}");
                additional_info[key] = value;
            }
            else
            {
                additional_info.Add(key, value);
            }
            return this;
        }

        public TrackingScript_AdTrack AddBidPrice(double bidPrice)
        {
            this.bid_price = bidPrice;
            return this;
        }

        public TrackingScript_AdTrack AddWaterfallName(string waterfallName)
        {
            this.waterfall_name = waterfallName;
            return this;
        }

        public override string EventName => EVENT_NAME;

        public override Parameter[] Parameters
        {
            get
            {
                var parameters = new List<Parameter>();

                // Thêm các field không null vào danh sách parameters
                parameters.Add(new Parameter("action_name", action_name.ToString()));
                parameters.Add(new Parameter("ad_format", ad_format.ToTrackingString()));

                if (ad_platform != default(EAdPlatform))
                    parameters.Add(new Parameter("ad_platform", ad_platform.ToString()));

                if (!string.IsNullOrEmpty(ad_unit_id)) parameters.Add(new Parameter("ad_unit_id", ad_unit_id));

                if (!string.IsNullOrEmpty(ad_network)) parameters.Add(new Parameter("ad_network", ad_network));

                if (!string.IsNullOrEmpty(placement)) parameters.Add(new Parameter("placement", placement));

                if (!string.IsNullOrEmpty(opportunity_id))
                    parameters.Add(new Parameter("opportunity_id", opportunity_id));

                if (!string.IsNullOrEmpty(network_error_info))
                    parameters.Add(new Parameter("network_error_info", network_error_info));

                if (!string.IsNullOrEmpty(mediation_error_info))
                    parameters.Add(new Parameter("mediation_error_info", mediation_error_info));

                parameters.Add(new Parameter("status_internet", CheckInternet));

                if (value > 0)
                    parameters.Add(new Parameter("value", value));

                if (bid_price > 0)
                    parameters.Add(new Parameter("bid_price", bid_price));

                if (!string.IsNullOrEmpty(waterfall_name))
                    parameters.Add(new Parameter("waterfall_name", waterfall_name));

                if (additional_info != null)
                {
                    foreach (var item in additional_info)
                    {
                        parameters.Add(new Parameter(item.Key, item.Value));
                    }
                }

                return parameters.ToArray();
            }
        }

        string CheckInternet => Application.internetReachability != NetworkReachability.NotReachable ? "1" : "0";
    }
}