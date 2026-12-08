using Firebase.Analytics;

namespace Sperush
{
    internal class Event_ADJUST_CALLBACK : TrackingScriptBase
    {
        public enum EVENT_NAME
        {
            adjust_callback_track
        }

        public EVENT_NAME eventName { get; set; }
        public string traffic_source_name { get; set; }
        public string adid { get; set; }
        public string trafic_source_medium { get; set; }
        public string ad_group { get; set; }

        public static void TrackEventAdjustCallback(string traffic_source_name, string adid, string trafic_source_medium, string ad_group)
        {
            var eventAdjustCallback = new Event_ADJUST_CALLBACK
            {
                eventName = EVENT_NAME.adjust_callback_track,
                traffic_source_name = traffic_source_name,
                adid = adid,
                trafic_source_medium = trafic_source_medium,
                ad_group = ad_group
            };
            eventAdjustCallback.Track();
        }

        public override string EventName { get; }
        public override Parameter[] Parameters { get; }
    }
}