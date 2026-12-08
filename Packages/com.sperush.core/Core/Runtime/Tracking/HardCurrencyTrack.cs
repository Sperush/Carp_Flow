using System.Collections.Generic;
using Firebase.Analytics;
using UnityEngine;

namespace Sperush.Tracking
{
    public static class HardCurrencyTrack
    {
        public static HardCurrencyTrackScript CreateHardCurrencyEvent(int value, string currencyName = null,
            string placement = null)
        {
            var newEvent = new HardCurrencyTrackScript();
            newEvent.SetValue(value);
            if (currencyName != null) newEvent.SetCurrency(currencyName);
            if (placement != null) newEvent.SetPlacement(placement);
            return newEvent;
        }
    }

    public class HardCurrencyTrackScript : TrackingScriptBase
    {
        public override string EventName => "hard_currency";

        public override Parameter[] Parameters
        {
            get
            {
                var parameters = new List<Parameter>();
                parameters.Add(new Parameter("action_type", action_type.ToString()));
                parameters.Add(new Parameter("action_name", action_name.ToString()));
                parameters.Add(new Parameter("value", value.ToString()));
                if (currency != null) parameters.Add(new Parameter("currency", currency));
                if (placement != null) parameters.Add(new Parameter("placement", placement));

                return parameters.ToArray();
            }
        }

        /// <summary>
        /// Enum for action types.
        /// </summary>
        public enum ACTION_TYPE
        {
            NONE,
            _action
        }

        /// <summary>
        /// Enum for action names.
        /// </summary>
        public enum ACTION_NAME
        {
            NONE,
            _in,
            _out
        }

        private ACTION_TYPE action_type { get; set; } = ACTION_TYPE._action;
        ACTION_NAME action_name { get; set; }
        string currency { get; set; }
        int value { get; set; }
        string placement { get; set; }

        public HardCurrencyTrackScript SetCurrency(string currency)
        {
            this.currency = currency;
            return this;
        }

        public HardCurrencyTrackScript SetValue(int value)
        {
            action_name = value > 0 ? ACTION_NAME._in : ACTION_NAME._out;
            this.value = Mathf.Abs(value);
            return this;
        }

        public HardCurrencyTrackScript SetPlacement(string placement)
        {
            this.placement = placement;
            return this;
        }
    }
}