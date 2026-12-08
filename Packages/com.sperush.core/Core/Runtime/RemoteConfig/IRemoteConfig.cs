using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Sperush
{
    public interface IRemoteConfig : IGlobalService<IRemoteConfig>
    {
        bool IsDataFetched { get; }
        string GetRemoteConfigData(string key, string defaultValue = "");

        /// <summary>Key/value snapshot sau lần activate Remote Config gần nhất (có thể rỗng trước khi activate xong).</summary>
        IReadOnlyDictionary<string, string> CachedRemoteConfigValues { get; }
    }

    internal static class RemoteConfigUtility
    {
        internal static bool Exist => IRemoteConfig.Exist;

        internal static IEnumerator WaitForRemoteConfig()
        {
            if (!IRemoteConfig.Exist)
            {
                Debugger.LogError("RemoteConfig is not exist, please check if you have implemented IRemoteConfig.");
                yield break;
            }

            var timeExpression = Time.realtimeSinceStartup + 20f;
            var wait = new WaitForSecondsRealtime(1f);
            while (!IRemoteConfig.Instance.IsDataFetched)
            {
                if (Time.realtimeSinceStartup > timeExpression)
                {
                    Debugger.LogError("RemoteConfig data fetch timeout.");
                    yield break;
                }

                yield return wait;
            }
        }
        
        internal static string GetRemoteConfigData(string key, string defaultValue = "")
        {
            if (!IRemoteConfig.Exist)
            {
                Debugger.LogError("RemoteConfig is not exist, please check if you have implemented IRemoteConfig.");
                return defaultValue;
            }

            return IRemoteConfig.Instance.GetRemoteConfigData(key, defaultValue);
        }
    }

    class RemoteConfigValidator : IValidatorService<IRemoteConfig>
    {
        public EValidatorLevel Level => EValidatorLevel.Error;
    }
}