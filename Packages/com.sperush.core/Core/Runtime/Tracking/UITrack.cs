using System.Collections.Generic;
using Firebase.Analytics;

namespace Sperush.Tracking
{
    public static class UITrack
    {
        public static UITrackScript CreateClickButtonEvent(string buttonName)
        {
            var newEvent = new UITrackScript();
            newEvent.SetButtonName(buttonName);
            return newEvent;
        }
    }

    public class UITrackScript : TrackingScriptBase
    {
        public override string EventName => "ui_track";

        public override Parameter[] Parameters
        {
            get
            {
                var parameters = new List<Parameter>();
                parameters.Add(new Parameter("action_type", action_type.ToString()));
                parameters.Add(new Parameter("action_name", action_name.ToString()));
                if (button_name != null) parameters.Add(new Parameter("button_name", button_name));
                if (placement != null) parameters.Add(new Parameter("placement", placement));

                return parameters.ToArray();
            }
        }


        public enum ACTION_TYPE
        {
            NONE,
            _action
        }

        public enum ACTION_NAME
        {
            NONE,
            _click,
        }

        private ACTION_TYPE action_type = ACTION_TYPE._action;
        private ACTION_NAME action_name = ACTION_NAME._click;
        string button_name { get; set; }
        string placement { get; set; }

        public UITrackScript SetButtonName(string name)
        {
            button_name = name;
            return this;
        }

        public UITrackScript SetPlacement(string place)
        {
            placement = place;
            return this;
        }
    }
}