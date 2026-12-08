using System;
using Sperush;
using Sperush.Tracking;
using UnityEngine;
using Parameter = Firebase.Analytics.Parameter;

namespace CarpFlow.Analytics
{
    /// <summary>
    /// Adapter to the Firebase Analytics event schema (level_track, booster_track, soft_currency, ui_track).
    /// This is the ONLY gameplay-side file that references the analytics SDK types — replace it to change SDK.
    /// </summary>
    public sealed class FirebaseTrackingBackend : ITrackingBackend
    {
        private static IFirebaseTracking _fb;

        private static IFirebaseTracking Fb
        {
            get
            {
                if (_fb == null) IFirebaseTracking.TryGet(out _fb);
                return _fb;
            }
        }

        private static void Send(TrackingScriptBase script)
        {
            if (Fb == null) return; // SDK not in scene (e.g. editor without bootstrap) – silently skip.
            script.Track();
        }

        // level_track is built from LevelTrackSchema (shared with the Console backend) so it can carry the action log.
        public void Level(LevelAction action, in LevelInfo i) =>
            Custom(LevelTrackSchema.LevelEvent, LevelTrackSchema.Build(action, i));

        public void Currency(string currency, int delta, string placement)
        {
            if (delta == 0) return;
            Send(SoftCurrencyTrack.CreateSoftCurrencyEvent(delta, currency, placement));
        }

        public void Booster(string booster, int delta, string placement)
        {
            if (delta == 0) return;
            Send(delta > 0
                ? BoosterTrack.CreateBoosterInEvent(booster, delta, placement)
                : BoosterTrack.CreateUseBoosterEvent(booster, placement).SetValue(-delta));
        }

        public void UiClick(string button, string placement) =>
            Send(UITrack.CreateClickButtonEvent(button).SetPlacement(placement));

        public void Custom(string eventName, params TrackParam[] parameters)
        {
            var fb = Fb;
            if (fb == null) return;
            var arr = new Parameter[parameters?.Length ?? 0];
            for (int k = 0; k < arr.Length; k++) arr[k] = ToParameter(parameters[k]);
            fb.LogEvent(eventName, arr);
        }

        public void SetUserProperty(string name, string value) => Fb?.SetUserProperty(name, value);

        private static Parameter ToParameter(TrackParam p) => p.value switch
        {
            int v => new Parameter(p.key, v),
            long v => new Parameter(p.key, v),
            bool v => new Parameter(p.key, v ? 1L : 0L),
            float v => new Parameter(p.key, v),
            double v => new Parameter(p.key, v),
            Enum v => new Parameter(p.key, v.ToString()),
            null => new Parameter(p.key, string.Empty),
            _ => new Parameter(p.key, Truncate(p.value.ToString())),
        };

        // Firebase rejects string params longer than 100 characters.
        private static string Truncate(string s) => s.Length <= 100 ? s : s.Substring(0, 100);
    }
}

