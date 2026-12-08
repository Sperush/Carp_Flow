using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.RemoteConfig;
using Sperush;
using UnityEngine;

namespace CarpFlow.RemoteConfig
{
    /// <summary>Reads values fetched by the Firebase Remote Config module. The only gameplay-side file touching the Remote Config SDK.</summary>
    public sealed class FirebaseRemoteConfigSource : IRefreshableRemoteConfigSource
    {
        private static IRemoteConfig Sdk
        {
            get
            {
                if (!Application.isPlaying || ServiceLocator.Global == null)
                    return null;
                return IRemoteConfig.TryGet(out var s) ? s : null;
            }
        }

        private Dictionary<string, string> _directValues;
        private bool _directReady;
        private float _lastFetchRealtime;
        private Task<bool> _inFlightRefresh;

        public bool IsReady
        {
            get
            {
                if (_directReady) return true;
                var sdk = Sdk;
                return sdk != null && sdk.IsDataFetched;
            }
        }

        public bool TryGet(string key, out string raw)
        {
            if (_directReady && _directValues != null && _directValues.TryGetValue(key, out raw))
                return !string.IsNullOrEmpty(raw);

            var sdk = Sdk;
            if (sdk == null)
            {
                raw = null;
                return false;
            }
            if (sdk.CachedRemoteConfigValues != null && sdk.CachedRemoteConfigValues.TryGetValue(key, out raw))
                return true;
            raw = sdk.GetRemoteConfigData(key, null);
            return !string.IsNullOrEmpty(raw);
        }

        public Task<bool> RefreshAsync(bool force = false)
        {
            if (!Application.isPlaying || Application.internetReachability == NetworkReachability.NotReachable)
                return Task.FromResult(IsReady);

            if (!force && _directReady && (Time.realtimeSinceStartup - _lastFetchRealtime) < 60f)
                return Task.FromResult(true);

            if (_inFlightRefresh != null && !_inFlightRefresh.IsCompleted)
                return _inFlightRefresh;

            _inFlightRefresh = RefreshCoreAsync(force);
            return _inFlightRefresh;
        }

        private async Task<bool> RefreshCoreAsync(bool force)
        {
            try
            {
                var status = await FirebaseApp.CheckAndFixDependenciesAsync();
                if (status != DependencyStatus.Available)
                    return IsReady;

                var rc = FirebaseRemoteConfig.DefaultInstance;
                TimeSpan minInterval = (!_directReady || force || Debug.isDebugBuild || Application.isEditor)
                    ? TimeSpan.Zero
                    : TimeSpan.FromMinutes(5);

                await rc.FetchAsync(minInterval);
                await rc.ActivateAsync();

                var snapshot = new Dictionary<string, string>();
                foreach (var kvp in rc.AllValues)
                    snapshot[kvp.Key] = kvp.Value.StringValue;

                _directValues = snapshot;
                _directReady = true;
                _lastFetchRealtime = Time.realtimeSinceStartup;
                Remote.Invalidate();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RemoteConfig] RefreshAsync failed: {ex.Message}");
                return IsReady;
            }
        }
    }
}
