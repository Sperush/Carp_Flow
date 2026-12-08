using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.RemoteConfig
{
    /// <summary>
    /// Inspector-editable Remote Config layer. One entry per key declared in <see cref="RemoteKeys"/>
    /// (the custom Inspector keeps the list in sync automatically).
    /// <list type="bullet">
    /// <item><b>Local</b>: value used when the server has none (replaces the code / ScriptableObject default).</item>
    /// <item><b>Override</b>: forces a value over the server, for testing. Editor + development builds only unless allowed below.</item>
    /// </list>
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Remote Config", fileName = "RemoteConfig")]
    public class RemoteConfigAsset : ScriptableObject, IRemoteConfigLayer
    {
        [Serializable]
        public class Entry
        {
            public string key;
            public bool useLocal;
            public string localValue;
            public bool useOverride;
            public string overrideValue;
        }

        [Tooltip("Allow Override values in release builds too. Keep OFF for shipping builds.")]
        public bool overridesInReleaseBuilds;

        public List<Entry> entries = new();

        private Dictionary<string, Entry> _map;

        private bool OverridesAllowed => Application.isEditor || Debug.isDebugBuild || overridesInReleaseBuilds;

        public Entry Find(string key)
        {
            if (_map == null)
            {
                _map = new Dictionary<string, Entry>(entries.Count);
                foreach (var e in entries)
                    if (e != null && !string.IsNullOrEmpty(e.key)) _map[e.key] = e;
            }
            return _map.TryGetValue(key, out var entry) ? entry : null;
        }

        public bool TryGetOverride(string key, out string raw)
        {
            var e = OverridesAllowed ? Find(key) : null;
            raw = e != null && e.useOverride ? e.overrideValue : null;
            return raw != null;
        }

        public bool TryGetLocal(string key, out string raw)
        {
            var e = Find(key);
            raw = e != null && e.useLocal ? e.localValue : null;
            return raw != null;
        }

        /// <summary>Call after editing entries from code / editor so the game re-reads values (works live in Play Mode).</summary>
        public void MarkChanged()
        {
            _map = null;
            Remote.Invalidate();
        }

        private void OnValidate() => MarkChanged();
        private void OnEnable() => _map = null;
    }
}

