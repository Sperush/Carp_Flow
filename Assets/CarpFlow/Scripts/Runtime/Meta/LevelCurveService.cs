using System;
using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.RemoteConfig;

namespace CarpFlow.Meta
{
    /// <summary>
    /// Chooses which level curve (<see cref="LevelDatabase"/>) the player plays, for A/B testing difficulty curves.
    /// Rules:
    /// <list type="bullet">
    /// <item>Override from the RemoteConfig Inspector always wins (testing, never saved).</item>
    /// <item>Otherwise the first curve assigned from the server is saved and kept (sticky), so players never jump between curves mid-progress. Set <c>level_curve_sticky = false</c> to follow the server every session.</item>
    /// <item>Unknown ids fall back to the default curve (<see cref="GameConfig.levels"/>).</item>
    /// </list>
    /// Add a curve: create a LevelDatabase asset and add it to GameConfig &gt; Level Curves with a unique id.
    /// </summary>
    public class LevelCurveService
    {
        public const string DefaultId = "default";

        private readonly SaveService _save;
        private readonly GameConfig _cfg;
        private string _lastId;

        public LevelCurveService(SaveService save, GameConfig cfg)
        {
            _save = save;
            _cfg = cfg;
        }

        /// <summary>Id of the curve currently in use.</summary>
        public string CurrentId
        {
            get
            {
                string id = Resolve();
                if (id != _lastId)
                {
                    string from = _lastId;
                    _lastId = id;
                    EventBus<LevelCurveChangedEvent>.Raise(new LevelCurveChangedEvent { from = from, to = id });
                }
                return id;
            }
        }

        public LevelDatabase Current => Find(CurrentId) ?? _cfg.levels;

        public LevelDefinition Get(int levelNumber)
        {
            if (LevelCodeRemoteResolver.TryGetLevelOverride(levelNumber, out var remoteDef))
                return remoteDef;
            return Current.Get(levelNumber);
        }

        /// <summary>All selectable curve ids (default first).</summary>
        public IEnumerable<string> Ids
        {
            get
            {
                yield return DefaultId;
                if (_cfg.levelCurves == null) yield break;
                foreach (var c in _cfg.levelCurves)
                    if (c != null && !string.IsNullOrEmpty(c.id) && c.id != DefaultId) yield return c.id;
            }
        }

        private string Resolve()
        {
            var key = RemoteKeys.LevelCurve;
            string requested = Normalize(key.Value);

            if (key.Source == RemoteSource.Override) return requested;

            string saved = Normalize(_save.Data.levelCurve);
            bool sticky = RemoteKeys.LevelCurveSticky.Value;
            if (sticky && !string.IsNullOrEmpty(_save.Data.levelCurve)) return saved;

            // Persist only once a real decision exists (server value or Inspector local value),
            // so players are not locked into the default just because the fetch was late.
            if (key.Source is RemoteSource.Server or RemoteSource.Local || Remote.IsReady)
            {
                if (_save.Data.levelCurve != requested)
                {
                    _save.Data.levelCurve = requested;
                    _save.Save();
                }
            }
            return requested;
        }

        private string Normalize(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return DefaultId;
            id = id.Trim();
            return id == DefaultId || Find(id) != null ? id : DefaultId;
        }

        private LevelDatabase Find(string id)
        {
            if (string.IsNullOrEmpty(id) || id == DefaultId || _cfg.levelCurves == null) return null;
            foreach (var c in _cfg.levelCurves)
                if (c != null && string.Equals(c.id, id, StringComparison.Ordinal)) return c.database;
            return null;
        }
    }
}

