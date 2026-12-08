using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CarpFlow.Analytics
{
    public enum LevelAction
    {
        Start,
        Win,
        Lose,
        Quit,
    }

    /// <summary>Everything a level_track event may carry (start = header of the attempt, end = summary + action log).</summary>
    public struct LevelInfo
    {
        // shared
        public int level;
        public string mode;           // difficulty
        public string playType;       // "adventure" | "challenge"
        public int challengeStage;    // 1..5 when playType == "challenge"
        public int seasonId;          // weekly challenge season id
        public string sid;            // attempt id, links level_track start / end / action_log overflow parts

        // start only (sent once per attempt, never repeated)
        public string curve;
        public int seed;
        public string hash;
        public int speed;             // 1 / 2 at attempt start

        // end only
        public int durationSec;
        public int progress;          // 0..100 (% tasks done)
        public int stars;             // 1..3 on Win
        public string reason;         // lose / quit reason
        public bool usedBooster;
        public bool viewedAds;
        public int revives;
        public int boosters;
        public int part;              // index of this event in the attempt's action-log parts
        public IReadOnlyList<string> log; // action-log chunks (<= 100 chars each)
    }

    public readonly struct TrackParam
    {
        public readonly string key;
        public readonly object value;
        public TrackParam(string key, object value) { this.key = key; this.value = value; }
        public static implicit operator TrackParam((string key, object value) t) => new TrackParam(t.key, t.value);
    }

    /// <summary>
    /// Single definition of the level_track / action_log parameter layout, so every backend sends exactly the same thing.
    /// Firebase limit: 25 params per event, 100 chars per string param.
    /// </summary>
    public static class LevelTrackSchema
    {
        public const string LevelEvent = "level_track";
        public const string OverflowEvent = "action_log";

        /// <summary>Max action-log chunks that fit in the level_track end event next to its summary params.</summary>
        public const int MaxEndChunks = 11;
        /// <summary>Max chunks in one overflow action_log event (sid + part + chunks &lt;= 25).</summary>
        public const int MaxOverflowChunks = 22;

        public static TrackParam[] Build(LevelAction action, in LevelInfo i)
        {
            var p = new List<TrackParam>(25);
            bool start = action == LevelAction.Start;
            p.Add(("action_type", start ? "_start" : "_end"));
            p.Add(("action_name", action switch
            {
                LevelAction.Start => "_start",
                LevelAction.Quit => "_surrender",
                _ => "_end",
            }));
            p.Add(("level", i.level.ToString()));
            if (!string.IsNullOrEmpty(i.mode)) p.Add(("mode", i.mode));
            p.Add(("sid", i.sid ?? ""));

            if (start)
            {
                p.Add(("play_type", string.IsNullOrEmpty(i.playType) ? "adventure" : i.playType));
                if (i.challengeStage > 0)
                {
                    p.Add(("stage", i.challengeStage));
                    p.Add(("season_id", i.seasonId));
                }
                p.Add(("v", ActionLogFormat.Version));
                p.Add(("curve", i.curve ?? "default"));
                p.Add(("seed", i.seed));
                p.Add(("hash", i.hash ?? "0"));
                p.Add(("spd", i.speed));
                return p.ToArray();
            }

            if (action != LevelAction.Quit) p.Add(("result", action == LevelAction.Win ? "_win" : "_lose"));
            p.Add(("duration", i.durationSec.ToString()));
            p.Add(("progress", (action == LevelAction.Win ? 100 : i.progress).ToString()));
            if (action == LevelAction.Win) p.Add(("stars", i.stars));
            if (!string.IsNullOrEmpty(i.reason)) p.Add(("lose_reason", i.reason));
            p.Add(("is_use_booster", i.usedBooster ? "_1" : "_0"));
            p.Add(("is_view_ads", i.viewedAds ? "_1" : "_0"));
            p.Add(("revive_count", i.revives));
            p.Add(("booster_count", i.boosters));
            p.Add(("part", i.part));
            AddChunks(p, i.log, MaxEndChunks);
            return p.ToArray();
        }

        public static TrackParam[] BuildOverflow(string sid, int part, IReadOnlyList<string> chunks)
        {
            var p = new List<TrackParam>(25) { ("sid", sid ?? ""), ("part", part) };
            AddChunks(p, chunks, MaxOverflowChunks);
            return p.ToArray();
        }

        private static void AddChunks(List<TrackParam> p, IReadOnlyList<string> chunks, int max)
        {
            if (chunks == null) return;
            for (int k = 0; k < chunks.Count && k < max; k++) p.Add(("d" + k, chunks[k]));
        }
    }

    /// <summary>
    /// Global switch: when <see cref="Muted"/> is true nothing is sent (used while watching a replay, QA tools...).
    /// </summary>
    public static class TrackingControl
    {
        public static bool Muted { get; set; }
        public static bool InActiveLevel { get; set; }
    }

    /// <summary>
    /// Decorator in front of every backend: drops everything while <see cref="TrackingControl.Muted"/> is on,
    /// drops events listed in <see cref="AnalyticsConfig.disabledEvents"/>,
    /// and deduplicates redundant UI clicks, screen views, and unchanged user properties.
    /// </summary>
    public sealed class GatedTrackingBackend : ITrackingBackend
    {
        private readonly ITrackingBackend _inner;
        private readonly AnalyticsConfig _cfg;
        private readonly Dictionary<string, string> _lastUserProps = new(System.StringComparer.Ordinal);
        private readonly Dictionary<string, float> _lastUiClickAt = new(System.StringComparer.Ordinal);
        private readonly Dictionary<string, float> _lastScreenAt = new(System.StringComparer.Ordinal);

        public GatedTrackingBackend(ITrackingBackend inner, AnalyticsConfig cfg = null)
        {
            _inner = inner;
            _cfg = cfg;
        }

        private bool Off(string eventName) => TrackingControl.Muted || (_cfg != null && !_cfg.IsEventEnabled(eventName));

        public void Level(LevelAction action, in LevelInfo info) { if (!Off(LevelTrackSchema.LevelEvent)) _inner.Level(action, info); }
        public void Currency(string c, int d, string p) { if (!Off("soft_currency")) _inner.Currency(c, d, p); }
        public void Booster(string n, int d, string p) { if (!Off("booster_track")) _inner.Booster(n, d, p); }

        public void UiClick(string n, string p)
        {
            if (Off("ui_track")) return;
            bool skipInLevel = _cfg == null || _cfg.skipUiTrackDuringLevel;
            if (skipInLevel && TrackingControl.InActiveLevel) return;

            float cooldown = _cfg != null ? _cfg.uiClickCooldownSeconds : 1.5f;
            if (cooldown > 0f)
            {
                string key = (p ?? string.Empty) + "\n" + (n ?? string.Empty);
                float now = Time.realtimeSinceStartup;
                if (_lastUiClickAt.TryGetValue(key, out float prev) && (now - prev) < cooldown) return;
                _lastUiClickAt[key] = now;
            }
            _inner.UiClick(n, p);
        }

        public void Custom(string e, params TrackParam[] p)
        {
            if (Off(e)) return;
            if (e == "screen_view" && p != null)
            {
                string screen = null;
                for (int k = 0; k < p.Length; k++)
                {
                    if (p[k].key == "screen_name") { screen = p[k].value?.ToString(); break; }
                }
                if (screen == "AdBreaker" || screen == "Toast") return;

                float cooldown = _cfg != null ? _cfg.screenViewCooldownSeconds : 1.5f;
                if (cooldown > 0f && !string.IsNullOrEmpty(screen))
                {
                    float now = Time.realtimeSinceStartup;
                    if (_lastScreenAt.TryGetValue(screen, out float prev) && (now - prev) < cooldown) return;
                    _lastScreenAt[screen] = now;
                }
            }
            _inner.Custom(e, p);
        }

        public void SetUserProperty(string n, string v)
        {
            if (Off("user_property") || string.IsNullOrEmpty(n)) return;
            string safe = v ?? string.Empty;
            if (_lastUserProps.TryGetValue(n, out string prev) && string.Equals(prev, safe, System.StringComparison.Ordinal))
                return;
            _lastUserProps[n] = safe;
            _inner.SetUserProperty(n, safe);
        }
    }

    /// <summary>
    /// The ONLY contract gameplay code knows about. Swap / combine SDKs by implementing this interface;
    /// nothing else in the game references SDK tracking types.
    /// </summary>
    public interface ITrackingBackend
    {
        void Level(LevelAction action, in LevelInfo info);
        void Currency(string currency, int delta, string placement);
        void Booster(string booster, int delta, string placement);
        void UiClick(string button, string placement);
        void Custom(string eventName, params TrackParam[] parameters);
        void SetUserProperty(string name, string value);
    }

    /// <summary>Editor / debug backend: prints every event to the Console (same params as sent to Firebase).</summary>
    public sealed class ConsoleTrackingBackend : ITrackingBackend
    {
        private static void Log(string evt, params TrackParam[] p)
        {
            var sb = new StringBuilder("[Track] ").Append(evt);
            foreach (var x in p) sb.Append(" | ").Append(x.key).Append('=').Append(x.value);
            Debug.Log(sb.ToString());
        }

        public void Level(LevelAction action, in LevelInfo i) => Log(LevelTrackSchema.LevelEvent, LevelTrackSchema.Build(action, i));

        public void Currency(string currency, int delta, string placement) =>
            Log("currency", ("currency", currency), ("delta", delta), ("placement", placement));

        public void Booster(string booster, int delta, string placement) =>
            Log("booster_track", ("booster", booster), ("delta", delta), ("placement", placement));

        public void UiClick(string button, string placement) =>
            Log("ui_track", ("button", button), ("placement", placement));

        public void Custom(string eventName, params TrackParam[] parameters) => Log(eventName, parameters);

        public void SetUserProperty(string name, string value) => Log("user_property", (name, value));
    }

    /// <summary>Fans an event out to several backends (e.g. Firebase + Console in debug builds).</summary>
    public sealed class CompositeTrackingBackend : ITrackingBackend
    {
        private readonly ITrackingBackend[] _all;
        public CompositeTrackingBackend(params ITrackingBackend[] all) => _all = all;

        public void Level(LevelAction action, in LevelInfo info) { foreach (var b in _all) b.Level(action, info); }
        public void Currency(string c, int d, string p) { foreach (var b in _all) b.Currency(c, d, p); }
        public void Booster(string n, int d, string p) { foreach (var b in _all) b.Booster(n, d, p); }
        public void UiClick(string n, string p) { foreach (var b in _all) b.UiClick(n, p); }
        public void Custom(string e, params TrackParam[] p) { foreach (var b in _all) b.Custom(e, p); }
        public void SetUserProperty(string n, string v) { foreach (var b in _all) b.SetUserProperty(n, v); }
    }
}
