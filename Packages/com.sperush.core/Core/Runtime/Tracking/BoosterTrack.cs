using System.Collections.Generic;
using Firebase.Analytics;
using UnityEngine;

namespace Sperush.Tracking
{
    
    public static class BoosterTrack
    {
        public static BoosterTrackScript CreateBoosterInEvent(
            string boosterName,
            int value,
            string placement = null)
        {
            var newEvent = new BoosterTrackScript();
            newEvent.SetBoosterName(boosterName)
                .SetActionType(BoosterTrackScript.ACTION_TYPE._action)
                .SetActionName(BoosterTrackScript.ACTION_NAME._in)
                .SetValue(Mathf.Abs(value));
            if (placement != null) newEvent.SetPlacement(placement);
            return newEvent;
        }

        public static BoosterTrackScript CreateUseBoosterEvent(
            string boosterName,
            string placement = null)
        {
            var newEvent = new BoosterTrackScript();
            newEvent.SetBoosterName(boosterName)
                .SetActionType(BoosterTrackScript.ACTION_TYPE._action)
                .SetActionName(BoosterTrackScript.ACTION_NAME._out);
            if (placement != null) newEvent.SetPlacement(placement);
            return newEvent;
        }
    }
    public class BoosterTrackScript : TrackingScriptBase
    {
        public override string EventName => "booster_track";

        public override Parameter[] Parameters
        {
            get
            {
                var parameters = new List<Parameter>();

                // Thêm các field không null vào danh sách parameters
                parameters.Add(new Parameter("action_type", action_type.ToString()));
                parameters.Add(new Parameter("action_name", action_name.ToString()));
                parameters.Add(new Parameter("booster_name", booster_name));
                if (placement != null) parameters.Add(new Parameter("placement", placement.ToString()));
                if (value != 0) parameters.Add(new Parameter("value", value.ToString()));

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
            _in,
            _out
        }

        ACTION_TYPE action_type { get; set; }
        ACTION_NAME action_name { get; set; }
        string booster_name { get; set; }
        string placement { get; set; }
        int value { get; set; }

        public BoosterTrackScript SetActionType(ACTION_TYPE actionType)
        {
            this.action_type = actionType;
            return this;
        }

        public BoosterTrackScript SetActionName(ACTION_NAME actionName)
        {
            this.action_name = actionName;
            return this;
        }

        public BoosterTrackScript SetBoosterName(string boosterName)
        {
            this.booster_name = boosterName;
            return this;
        }

        public BoosterTrackScript SetPlacement(string placement)
        {
            this.placement = placement;
            return this;
        }

        public BoosterTrackScript SetValue(int value)
        {
            this.value = value;
            return this;
        }
    }

}