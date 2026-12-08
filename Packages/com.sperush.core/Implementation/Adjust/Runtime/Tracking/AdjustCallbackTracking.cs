using Firebase.Analytics;

namespace Sperush.Adjust
{
    internal class AdjustCallbackTracking : TrackingScriptBase
    {
        public string traffic_source_name { get; set; }
        public string adid { get; set; }
        public string trafic_source_medium { get; set; }
        public string ad_group { get; set; }

        public static void TrackEventAdjustCallback(string traffic_source_name, string adid, string trafic_source_medium, string ad_group)
        {
            var eventAdjustCallback = new AdjustCallbackTracking
            {
                traffic_source_name = traffic_source_name,
                adid = adid,
                trafic_source_medium = trafic_source_medium,
                ad_group = ad_group
            };
            eventAdjustCallback.Track();
        }

        public override string EventName => "adjust_callback_track";

        public override Parameter[] Parameters
        {
            get
            {
                return new[]
                {
                    new Parameter("traffic_source_name", traffic_source_name),
                    new Parameter("adid", adid),
                    new Parameter("trafic_source_medium", trafic_source_medium),
                    new Parameter("ad_group", ad_group)
                };
            }
        }
    }
}