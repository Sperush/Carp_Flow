using System;
using Firebase.Analytics;

namespace Sperush
{
    internal class EventTracking_AdsTrack : ITrackingScript
    {
        public enum ACTION_NAME
        {
            request,
            load,
            load_fail,
            show,
            show_fail,
            click
        }

        public enum Event_Name
        {
            ad_track
        }

        public enum Ad_Format
        {
            inter,
            reward_ads,
            banner,
            open_ads
        }

        public enum Ad_Platform
        {
            ironSource,
            admob,
            AppLovin
        }

        public Event_Name eventName { get; set; }
        public ACTION_NAME action_name { get; set; }
        public Ad_Format ad_format { get; set; }
        public Ad_Platform ad_platform { get; set; }
        public string ad_source { get; set; }
        public string placement { get; set; }
        public string status_internet { get; set; }
        public string ad_unit_name { get; set; }
        public string mediation_error_info { get; set; }
        public string network_error_info { get; set; }
        public string request_attempts { get; set; }


        public string EventName => eventName.ToString();
        public Parameter[] Parameters
        {
            get
            {
                var parameters = new Parameter[10]; // Maximum possible parameters
                int index = 0;

                // Add enum properties (always present)
                parameters[index++] = new Parameter("action_name", action_name.ToString());
                parameters[index++] = new Parameter("ad_format", ad_format.ToString());
                parameters[index++] = new Parameter("ad_platform", ad_platform.ToString());

                // Add non-null string properties
                if (ad_source != null) parameters[index++] = new Parameter("ad_source", ad_source);
                if (placement != null) parameters[index++] = new Parameter("placement", placement);
                if (status_internet != null) parameters[index++] = new Parameter("status_internet", status_internet);
                if (ad_unit_name != null) parameters[index++] = new Parameter("ad_unit_name", ad_unit_name);
                if (mediation_error_info != null) parameters[index++] = new Parameter("mediation_error_info", mediation_error_info);
                if (network_error_info != null) parameters[index++] = new Parameter("network_error_info", network_error_info);
                if (request_attempts != null) parameters[index++] = new Parameter("request_attempts", request_attempts);

                // Resize array to actual size
                if (index < parameters.Length)
                {
                    var result = new Parameter[index];
                    Array.Copy(parameters, result, index);
                    return result;
                }

                return parameters;
            }
        }
    }
}