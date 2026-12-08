using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CarpFlow.Core;
using CarpFlow.Gameplay;
using CarpFlow.RemoteConfig;
using UnityEngine;

namespace CarpFlow.Analytics
{
    /// <summary>
    /// Owns one level attempt from start to end and sends it as compactly as possible:
    /// <list type="bullet">
    /// <item><b>level_track _start</b>: attempt header, sent once (level, mode, sid, v, curve, seed, hash, spd).</item>
    /// <item><b>level_track _end</b> (win / lose / surrender): summary (result, duration, progress, revive_count,
    /// booster_count...) + the action log in d0..d10. Header fields are NOT repeated (join on sid).</item>
    /// <item><b>action_log</b>: only for overflow (very long attempts, app sent to background): sid, part, d0..d21.</item>
    /// </list>
    /// Revive / booster use are inside the log (R / B tokens) and counted on the end event, so they no longer
    /// need separate events. Rebuild a full log: concatenate d* of every event with the same sid, ordered by part.
    /// Toggle the log remotely with <c>action_log_enabled</c> (level_track is always sent).
    /// </summary>
    public sealed class LevelSessionTracker
    {
        private const int MaxParamChars = 100;

        private readonly ITrackingBackend _backend;
        private readonly AnalyticsConfig _cfg;
        private readonly List<string> _tokens = new();
        private readonly StringBuilder _full = new();
        private readonly string _install = System.Guid.NewGuid().ToString("N").Substring(0, 6);

        private bool _open;     // attempt exists (may be waiting on the fail screen for a revive)
        private bool _active;   // attempt is being played (accepting actions)
        private int _attempt;
        private int _part;
        private LevelInfo _info;
        private float _lastGameTime;
        private float _startReal;
        private float _pausedAtReal = -1f;

        /// <summary>Full token string of the last attempt (debug / replay tool).</summary>
        public string LastAttemptLog { get; private set; } = "";

        public LevelSessionTracker(ITrackingBackend backend, AnalyticsConfig cfg = null)
        {
            _backend = backend;
            _cfg = cfg;

            EventBus<LevelStartedEvent>.Subscribe(OnLevelStarted);
            EventBus<GameStateChangedEvent>.Subscribe(OnStateChanged);
            EventBus<LevelRevivedEvent>.Subscribe(OnRevived);
            EventBus<RewardedAdWatchedEvent>.Subscribe(_ => { if (_open) _info.viewedAds = true; });
            EventBus<BoosterUsedEvent>.Subscribe(_ => { if (_open) { _info.boosters++; _info.usedBooster = true; } });

            // Action log tokens
            EventBus<LaneTappedEvent>.Subscribe(OnLaneTapped);
            EventBus<BoosterActivatedEvent>.Subscribe(e => Add('B', Num((int)e.id)));
            EventBus<BoosterTargetEvent>.Subscribe(e => Add('T', e.target));
            EventBus<BoosterFinishedEvent>.Subscribe(e => Add(e.applied ? 'A' : 'C', Num((int)e.id)));
            EventBus<GameSpeedChangedEvent>.Subscribe(e => Add('S', e.fast ? "2" : "1"));
            EventBus<UiButtonClickedEvent>.Subscribe(e =>
                Add('U', ActionLogFormat.SafeName(e.screen, 16) + "." + ActionLogFormat.SafeName(e.button, 24)));
            EventBus<AppPausedEvent>.Subscribe(e =>
            {
                int minTokens = _cfg != null ? Mathf.Max(1, _cfg.minPauseOverflowTokens) : 16;
                if (e.paused && _open && _tokens.Count >= minTokens) FlushOverflow();
            });
        }

        private static bool LogEnabled => RemoteKeys.ActionLogEnabled.Value;
        private static string Num(int v) => v.ToString(CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------ attempt lifecycle
        private void OnLevelStarted(LevelStartedEvent e)
        {
            if (_open) CloseAttempt(); // never mix two attempts
            if (TrackingControl.Muted) return; // replay / tools: track nothing for this attempt

            var ctrl = Services.Get<GameController>();
            _attempt++;
            _part = 0;
            _tokens.Clear();
            _full.Clear();
            _info = new LevelInfo
            {
                level = e.level,
                mode = ctrl != null && ctrl.Level != null ? ctrl.Level.difficulty.ToString().ToLowerInvariant() : null,
                playType = e.isChallenge ? "challenge" : "adventure",
                challengeStage = e.challengeStage,
                seasonId = e.seasonId,
                sid = $"{_install}-{_attempt}",
                curve = Services.Get<Meta.LevelCurveService>()?.CurrentId ?? "default",
                seed = ctrl != null ? ctrl.Seed : 0,
                hash = ActionLogFormat.LevelHash(ctrl != null ? ctrl.Level : null),
                speed = ctrl != null && ctrl.IsFast ? 2 : 1,
            };
            _lastGameTime = Time.time;
            _startReal = Time.realtimeSinceStartup;
            _pausedAtReal = -1f;
            _open = _active = true;
            TrackingControl.InActiveLevel = true;

            int advLevel = Services.Get<SaveService>()?.Data?.level ?? e.level;
            _backend.SetUserProperty("level", Num(advLevel));
            _backend.Level(LevelAction.Start, _info);
        }

        private void OnStateChanged(GameStateChangedEvent e)
        {
            if (!_open) return;

            // Pause / resume (settings or any pausing popup). Game time is frozen while paused,
            // so the resume token carries the real seconds spent paused.
            if (e.state == GameState.Paused)
            {
                Add('P');
                _pausedAtReal = Time.realtimeSinceStartup;
                return;
            }
            if (_pausedAtReal >= 0f && e.state is GameState.Playing or GameState.Targeting)
            {
                Add('G', Num(Mathf.RoundToInt(Time.realtimeSinceStartup - _pausedAtReal)));
                _pausedAtReal = -1f;
            }

            switch (e.state)
            {
                case GameState.Won:
                    Add('W');
                    var winCtrl = Services.Get<GameController>();
                    _info.stars = winCtrl != null ? winCtrl.CurrentStars : 0;
                    Finish(LevelAction.Win, null);
                    break;
                case GameState.Lost:
                    // Not sent yet: a revive continues the same log (…F,R,…).
                    Add('F');
                    _active = false;
                    break;
                case GameState.Idle:
                    CloseAttempt();
                    break;
            }
        }

        private void OnRevived(LevelRevivedEvent e)
        {
            if (!_open) return;
            _active = true;
            _info.revives++;
            _info.viewedAds = true;
            Add('R');
        }

        /// <summary>Board cleared / new level: quit if still playing, lose if it was waiting on the fail screen.</summary>
        private void CloseAttempt()
        {
            if (!_open) return;
            if (_active)
            {
                Add('Q');
                Finish(LevelAction.Quit, "quit");
            }
            else Finish(LevelAction.Lose, "pond_full");
        }

        private void Finish(LevelAction action, string reason)
        {
            var chunks = Pack(_tokens);
            int idx = 0;
            // Very long attempt: send the head as overflow parts so the end event stays within 25 params.
            while (chunks.Count - idx > LevelTrackSchema.MaxEndChunks)
            {
                int take = Mathf.Min(LevelTrackSchema.MaxOverflowChunks, chunks.Count - idx);
                _backend.Custom(LevelTrackSchema.OverflowEvent, LevelTrackSchema.BuildOverflow(_info.sid, _part++, chunks.GetRange(idx, take)));
                idx += take;
            }

            _info.durationSec = Mathf.RoundToInt(Time.realtimeSinceStartup - _startReal);
            _info.progress = Progress();
            _info.reason = reason;
            _info.part = _part;
            _info.log = chunks.GetRange(idx, chunks.Count - idx);
            _backend.Level(action, _info);

            LastAttemptLog = _full.ToString();
            _tokens.Clear();
            _open = _active = false;
            TrackingControl.InActiveLevel = false;
        }

        // ------------------------------------------------------------------ action log
        private void OnLaneTapped(LaneTappedEvent e)
        {
            string lane = Num(e.lane);
            switch (e.result)
            {
                case LaneTapResult.Released: Add('L', lane); break;
                case LaneTapResult.Locked: Add('X', lane + "k"); break;
                case LaneTapResult.PondFull: Add('X', lane + "f"); break;
                default: Add('X', lane + "e"); break;
            }
        }

        private void Add(char code, string arg = null)
        {
            if (!_active || !LogEnabled) return;
            float now = Time.time;
            int dt = Mathf.Max(0, Mathf.RoundToInt((now - _lastGameTime) * 100f));
            _lastGameTime = now;
            string token = ActionLogFormat.Token(dt, code, arg);
            _tokens.Add(token);
            if (_full.Length > 0) _full.Append(',');
            _full.Append(token);

            // Keep the in-memory buffer bounded: ship a full overflow part when it is reached.
            if (EstimateChunks() > LevelTrackSchema.MaxOverflowChunks) FlushOverflow();
        }

        private void FlushOverflow()
        {
            if (_tokens.Count == 0) return;
            var chunks = Pack(_tokens);
            for (int idx = 0; idx < chunks.Count; idx += LevelTrackSchema.MaxOverflowChunks)
            {
                int take = Mathf.Min(LevelTrackSchema.MaxOverflowChunks, chunks.Count - idx);
                _backend.Custom(LevelTrackSchema.OverflowEvent, LevelTrackSchema.BuildOverflow(_info.sid, _part++, chunks.GetRange(idx, take)));
            }
            _tokens.Clear();
        }

        private int EstimateChunks()
        {
            int chars = 0;
            foreach (var t in _tokens) chars += t.Length + 1;
            return chars / (MaxParamChars - 10) + 1;
        }

        /// <summary>Packs tokens into strings of &lt;= 100 chars, never splitting a token.</summary>
        private static List<string> Pack(List<string> tokens)
        {
            var list = new List<string>();
            var sb = new StringBuilder();
            foreach (var t in tokens)
            {
                if (sb.Length > 0 && sb.Length + 1 + t.Length > MaxParamChars)
                {
                    list.Add(sb.ToString());
                    sb.Clear();
                }
                if (sb.Length > 0) sb.Append(',');
                sb.Append(t);
            }
            if (sb.Length > 0) list.Add(sb.ToString());
            return list;
        }

        private static int Progress()
        {
            var tasks = Services.Get<GameController>()?.Tasks;
            if (tasks == null || tasks.TaskCount == 0) return 0;
            return Mathf.RoundToInt(100f * tasks.CompletedCount / tasks.TaskCount);
        }
    }
}

