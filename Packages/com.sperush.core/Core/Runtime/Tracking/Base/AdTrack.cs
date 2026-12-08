using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sperush
{
    public static class AdTrack
    {
        internal static readonly Dictionary<EAdFormat, OptData> OptMap = new();

        internal static void StartOpportunity(EAdFormat adFormat)
        {
            var evt = new TrackingScript_AdTrack();
            evt.action_name = TrackingScript_AdTrack.ACTION_NAME.opportunity;
            evt.ad_format = adFormat;
            var optId = evt.opportunity_id = Guid.NewGuid().ToString();

            OptMap[adFormat] = new OptData() { ID = optId, Status = EOptStatus.Loading };
            evt.Track();
        }

        internal static void OpportunitySuccess(EAdFormat adFormat)
        {
            if (!OptMap.TryGetValue(adFormat, out var data)) return;
            if (data.Status == EOptStatus.LoadSuccess) return;
            data.Status = EOptStatus.LoadSuccess;
            var evt = new TrackingScript_AdTrack();
            evt.action_name = TrackingScript_AdTrack.ACTION_NAME.sdk_success;
            evt.opportunity_id = data.ID;
            evt.ad_format = adFormat;

            evt.Track();
        }

        internal static void TrackAdShowFailNotReadyEvent(string position, EAdFormat adFormat)
        {
            if (!OptMap.TryGetValue(adFormat, out var data)) return;

            var evt = new TrackingScript_AdTrack();
            evt.action_name = TrackingScript_AdTrack.ACTION_NAME.show_fail;
            evt.opportunity_id = data.ID;
            evt.ad_format = adFormat;

            evt.placement = position;
            evt.network_error_info = "not_ready";
            evt.mediation_error_info = "not_ready";
            evt.Track();
        }

        static float _lastTimeRaiseAdShowFailNotReady = 0;

        public static void TrackEventAdOptMissing(string position, EAdFormat format)
        {
            if (Time.unscaledTime - _lastTimeRaiseAdShowFailNotReady < 5) return;
            _lastTimeRaiseAdShowFailNotReady = Time.unscaledTime;

            TrackAdShowFailNotReadyEvent(position, format);
            StartOpportunity(format);
        }
    }

    internal class OptData
    {
        internal string ID;
        internal EOptStatus Status;
    }

    internal enum EOptStatus
    {
        Loading,
        LoadSuccess,
        ShowSuccess,
        ShowFail,
    }
}