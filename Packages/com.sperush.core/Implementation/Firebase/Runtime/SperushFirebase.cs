using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Firebase;
using Firebase.Analytics;
using Firebase.Extensions;
using Firebase.RemoteConfig;
using UnityEngine;

namespace Sperush.Firebase
{
    class SperushFirebase : MonoBehaviour, IRemoteConfig, IFirebaseTracking
    {
        bool _isFirebaseReady = false;
        bool _isDataFetched = false;

        FirebaseApp _app;
        FirebaseRemoteConfig _remoteConfig;
        Dictionary<string, string> _remoteConfigData = new Dictionary<string, string>();

        private void Awake()
        {
            IRemoteConfig.Set(this);
            IFirebaseTracking.Set(this);
        }

        private void Start()
        {
            FirebaseDebugger.LogInfo("[State] Initializing Firebase...");
            FirebaseDebugger.LogInfo($"[State] Initial state - IsFirebaseReady: {_isFirebaseReady}, IsDataFetched: {_isDataFetched}");

            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                var dependencyStatus = task.Result;
                FirebaseDebugger.LogInfo($"[State] Dependency check completed - Status: {dependencyStatus}");

                if (dependencyStatus == DependencyStatus.Available)
                {
                    _isFirebaseReady = true;
                    FirebaseDebugger.LogInfo($"[State] Firebase ready state changed - IsFirebaseReady: {_isFirebaseReady}");

                    _app = FirebaseApp.DefaultInstance;
                    FirebaseDebugger.LogInfo($"[State] FirebaseApp instance obtained - Name: {_app?.Name ?? "null"}");

                    _remoteConfig = FirebaseRemoteConfig.DefaultInstance;
                    FirebaseDebugger.LogInfo("[State] RemoteConfig instance obtained - Starting fetch...");

                    _remoteConfig.FetchAsync(TimeSpan.Zero).ContinueWithOnMainThread(FetchComplete);
                }
                else
                {
                    FirebaseDebugger.LogError($"[State] Could not resolve all Firebase dependencies: {dependencyStatus}");
                    FirebaseDebugger.LogError($"[State] Firebase initialization failed - IsFirebaseReady: {_isFirebaseReady}");
                    // Firebase Unity SDK is not safe to use here.
                }
            });
        }

        public void LogEvent(string eventName, Parameter[] parameters)
        {
            FirebaseDebugger.LogInfo($"[Operation] LogEvent called - Event: '{eventName}', Parameters count: {parameters?.Length ?? 0}");

            if (!_isFirebaseReady)
            {
                FirebaseDebugger.LogWarning($"[State] Cannot log event '{eventName}' - Firebase not ready (IsFirebaseReady: {_isFirebaseReady})");
                return;
            }

            FirebaseAnalytics.LogEvent(eventName, parameters);
            FirebaseDebugger.LogInfo($"[Operation] Event '{eventName}' logged successfully");
            //DebugLogEvent(eventName, parameters);
        }

        void DebugLogEvent(string eventName, Parameter[] parameters)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.AppendLine($"[Firebase] LogEvent: {eventName}");
            sb.AppendLine("Parameters:");

            foreach (var parameter in parameters)
            {
                string name = (string)typeof(Parameter)
                    .GetProperty("Name", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(parameter);
                object value = typeof(Parameter)
                    .GetProperty("Value", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(parameter);

                sb.AppendLine($"  {name} : {FormatValue(value)}");
            }

            Debug.Log(sb.ToString());

            string FormatValue(object value)
            {
                if (value == null) return "null";

                // Format dictionaries and collections in a readable way
                if (value is IDictionary<string, object> dict)
                {
                    System.Text.StringBuilder dictStr = new System.Text.StringBuilder();
                    dictStr.Append("{ ");
                    bool first = true;
                    foreach (var kvp in dict)
                    {
                        if (!first) dictStr.Append(", ");
                        dictStr.Append($"{kvp.Key}: {FormatValue(kvp.Value)}");
                        first = false;
                    }

                    dictStr.Append(" }");
                    return dictStr.ToString();
                }
                else if (value is IEnumerable<IDictionary<string, object>> dictList)
                {
                    System.Text.StringBuilder listStr = new System.Text.StringBuilder();
                    listStr.Append("[ ");
                    bool first = true;
                    foreach (var item in dictList)
                    {
                        if (!first) listStr.Append(", ");
                        listStr.Append(FormatValue(item));
                        first = false;
                    }

                    listStr.Append(" ]");
                    return listStr.ToString();
                }

                return value.ToString();
            }
        }

        public void SetUserProperty(string propertyName, string propertyValue)
        {
            FirebaseDebugger.LogInfo($"[Operation] SetUserProperty called - Property: '{propertyName}', Value: '{propertyValue}'");

            if (!_isFirebaseReady)
            {
                FirebaseDebugger.LogWarning($"[State] Cannot set user property '{propertyName}' - Firebase not ready (IsFirebaseReady: {_isFirebaseReady})");
                return;
            }

            FirebaseAnalytics.SetUserProperty(propertyName, propertyValue);
            FirebaseDebugger.LogInfo($"[Operation] User property '{propertyName}' set successfully");
        }

        #region Remote Config

        void FetchComplete(Task fetchTask)
        {
            FirebaseDebugger.LogInfo($"[State] FetchComplete callback triggered - Task status: {fetchTask.Status}");

            if (fetchTask.IsCanceled)
            {
                FirebaseDebugger.LogError("[State] Remote Config fetch canceled");
                FirebaseDebugger.LogInfo($"[State] Current state - IsDataFetched: {_isDataFetched}");
            }
            else if (fetchTask.IsFaulted)
            {
                FirebaseDebugger.LogError($"[State] Remote Config fetch encountered an error: {fetchTask.Exception?.Message}");
                FirebaseDebugger.LogInfo($"[State] Current state - IsDataFetched: {_isDataFetched}");
            }
            else if (fetchTask.IsCompleted)
            {
                FirebaseDebugger.LogInfo("[State] Remote Config fetch completed successfully");
            }

            var remoteConfig = FirebaseRemoteConfig.DefaultInstance;
            FirebaseDebugger.LogInfo("[State] Starting Remote Config activation...");

            remoteConfig.ActivateAsync().ContinueWithOnMainThread((task =>
            {
                FirebaseDebugger.LogInfo($"[State] Activation callback triggered - Task status: {task.Status}");

                if (task.IsCompleted)
                {
                    _isDataFetched = true;
                    FirebaseDebugger.LogInfo($"[State] Remote Config activated successfully - IsDataFetched: {_isDataFetched}");
                    FirebaseDebugger.LogInfo("[State] Firebase fully initialized and ready for use");
                }
                else if (task.IsFaulted)
                {
                    FirebaseDebugger.LogError($"[State] Remote Config activation failed: {task.Exception?.Message}");
                    FirebaseDebugger.LogInfo($"[State] Current state - IsDataFetched: {_isDataFetched}");
                }
                else if (task.IsCanceled)
                {
                    FirebaseDebugger.LogError("[State] Remote Config activation canceled");
                    FirebaseDebugger.LogInfo($"[State] Current state - IsDataFetched: {_isDataFetched}");
                }

                // Cache in dictionary
                _remoteConfigData = new Dictionary<string, string>();
                foreach (var keyValuePair in remoteConfig.AllValues)
                {
                    _remoteConfigData[keyValuePair.Key] = keyValuePair.Value.StringValue;
                    PlayerPrefs.SetString($"RemoteConfig_{keyValuePair.Key}", keyValuePair.Value.StringValue);
                }
            }));
        }

        string GetRemoteConfigData(string key, string defaultValue)
        {
            FirebaseDebugger.LogInfo($"[Operation] GetRemoteConfigData called - Key: '{key}', DefaultValue: '{defaultValue}'");

            if (!_isDataFetched)
            {
                FirebaseDebugger.LogWarning($"[State] Cannot get remote config data for key '{key}' - Data not fetched yet (IsDataFetched: {_isDataFetched})");
                FirebaseDebugger.LogInfo($"[Operation] Returning default value: '{defaultValue}'");
                if (PlayerPrefs.HasKey($"RemoteConfig_{key}"))
                    return PlayerPrefs.GetString($"RemoteConfig_{key}");
                else
                    return defaultValue;
            }

            if (!_remoteConfigData.TryGetValue(key, out var data))
            {
                FirebaseDebugger.LogInfo($"[State] Cannot get remote config data for key '{key}' - Data not found in cache");
                FirebaseDebugger.LogInfo($"[Operation] Returning default value: '{defaultValue}'");
                if (PlayerPrefs.HasKey($"RemoteConfig_{key}"))
                    return PlayerPrefs.GetString($"RemoteConfig_{key}");
                else
                    return defaultValue;
            }

            return data;
        }

        #endregion


        bool IRemoteConfig.IsDataFetched => _isDataFetched;

        IReadOnlyDictionary<string, string> IRemoteConfig.CachedRemoteConfigValues => _remoteConfigData;

        string IRemoteConfig.GetRemoteConfigData(string key, string defaultValue)
        {
            return GetRemoteConfigData(key, defaultValue);
        }
    }
}