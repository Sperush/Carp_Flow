using System;
using System.Collections.Generic;

namespace Sperush.Advertisement
{
    internal static class AdCallback
    {
        #region Constants
        internal const string ANY_ID = "*";
        #endregion

        #region Static Constructor
        static AdCallback()
        {
            InitializeInterstitialCallbacks();
            InitializeRewardedCallbacks();
            InitializeBannerCallbacks();
        }
        #endregion

        #region Callback Initialization
        private static void InitializeInterstitialCallbacks()
        {
            MaxSdkCallbacks.Interstitial.OnAdLoadedEvent += (id, info) => InvokeCallback(EAdFormat.Interstitial, id, info, _onAdLoadedEvent);
            MaxSdkCallbacks.Interstitial.OnAdLoadFailedEvent += (id, info) => InvokeCallback(EAdFormat.Interstitial, id, info, _onAdLoadFailedEvent);
            MaxSdkCallbacks.Interstitial.OnAdDisplayedEvent += (id, info) => InvokeCallback(EAdFormat.Interstitial, id, info, _onAdDisplayedEvent);
            MaxSdkCallbacks.Interstitial.OnAdDisplayFailedEvent += (id, info, arg3) => InvokeCallback(EAdFormat.Interstitial, id, info, arg3, _onAdDisplayFailedEvent);
            MaxSdkCallbacks.Interstitial.OnAdHiddenEvent += (id, info) => InvokeCallback(EAdFormat.Interstitial, id, info, _onAdHiddenEvent);
            MaxSdkCallbacks.Interstitial.OnAdClickedEvent += (id, info) => InvokeCallback(EAdFormat.Interstitial, id, info, _onAdClickedEvent);
            MaxSdkCallbacks.Interstitial.OnAdRevenuePaidEvent += (id, info) => InvokeCallback(EAdFormat.Interstitial, id, info, _onAdRevenuePaidEvent);
        }

        private static void InitializeRewardedCallbacks()
        {
            MaxSdkCallbacks.Rewarded.OnAdLoadedEvent += (id, info) => InvokeCallback(EAdFormat.RewardedVideo, id, info, _onAdLoadedEvent);
            MaxSdkCallbacks.Rewarded.OnAdLoadFailedEvent += (id, info) => InvokeCallback(EAdFormat.RewardedVideo, id, info, _onAdLoadFailedEvent);
            MaxSdkCallbacks.Rewarded.OnAdDisplayedEvent += (id, info) => InvokeCallback(EAdFormat.RewardedVideo, id, info, _onAdDisplayedEvent);
            MaxSdkCallbacks.Rewarded.OnAdDisplayFailedEvent += (id, info, arg3) => InvokeCallback(EAdFormat.RewardedVideo, id, info, arg3, _onAdDisplayFailedEvent);
            MaxSdkCallbacks.Rewarded.OnAdHiddenEvent += (id, info) => InvokeCallback(EAdFormat.RewardedVideo, id, info, _onAdHiddenEvent);
            MaxSdkCallbacks.Rewarded.OnAdClickedEvent += (id, info) => InvokeCallback(EAdFormat.RewardedVideo, id, info, _onAdClickedEvent);
            MaxSdkCallbacks.Rewarded.OnAdRevenuePaidEvent += (id, info) => InvokeCallback(EAdFormat.RewardedVideo, id, info, _onAdRevenuePaidEvent);
            MaxSdkCallbacks.Rewarded.OnAdReceivedRewardEvent += (id, reward, info) => InvokeCallback(EAdFormat.RewardedVideo, id, reward, info, _onAdReceivedRewardEvent);
        }

        private static void InitializeBannerCallbacks()
        {
            MaxSdkCallbacks.Banner.OnAdLoadedEvent += (id, info) => InvokeCallback(EAdFormat.Banner, id, info, _onAdLoadedEvent);
            MaxSdkCallbacks.Banner.OnAdLoadFailedEvent += (id, info) => InvokeCallback(EAdFormat.Banner, id, info, _onAdLoadFailedEvent);
            MaxSdkCallbacks.Banner.OnAdClickedEvent += (id, info) => InvokeCallback(EAdFormat.Banner, id, info, _onAdClickedEvent);
            MaxSdkCallbacks.Banner.OnAdExpandedEvent += (id, info) => InvokeCallback(EAdFormat.Banner, id, info, _onAdDisplayedEvent);
            MaxSdkCallbacks.Banner.OnAdCollapsedEvent += (id, info) => InvokeCallback(EAdFormat.Banner, id, info, _onAdHiddenEvent);
            MaxSdkCallbacks.Banner.OnAdRevenuePaidEvent += (id, info) => InvokeCallback(EAdFormat.Banner, id, info, _onAdRevenuePaidEvent);
        }
        #endregion

        #region Generic Callback Invocation
        private static void InvokeCallback<T>(EAdFormat format, string id, T data, Dictionary<string, Action<EAdFormat, T>> callbackDictionary)
        {
            InvokeCallbackInternal(format, id, data, callbackDictionary);
        }

        private static void InvokeCallback<T1, T2>(EAdFormat format, string id, T1 data1, T2 data2, Dictionary<string, Action<EAdFormat, T1, T2>> callbackDictionary)
        {
            InvokeCallbackInternal(format, id, data1, data2, callbackDictionary);
        }

        private static void InvokeCallbackInternal<T>(EAdFormat format, string id, T data, Dictionary<string, Action<EAdFormat, T>> callbackDictionary)
        {
            // Invoke specific callback
            if (callbackDictionary.TryGetValue(id, out var action))
            {
                action?.Invoke(format, data);
            }
            
            // Invoke wildcard callback
            if (callbackDictionary.TryGetValue(ANY_ID, out var anyAction))
            {
                anyAction?.Invoke(format, data);
            }
        }

        private static void InvokeCallbackInternal<T1, T2>(EAdFormat format, string id, T1 data1, T2 data2, Dictionary<string, Action<EAdFormat, T1, T2>> callbackDictionary)
        {
            // Invoke specific callback
            if (callbackDictionary.TryGetValue(id, out var action))
            {
                action?.Invoke(format, data1, data2);
            }
            
            // Invoke wildcard callback
            if (callbackDictionary.TryGetValue(ANY_ID, out var anyAction))
            {
                anyAction?.Invoke(format, data1, data2);
            }
        }

        // Internal method for external fake ad load fail
        internal static void OnAdLoadFailedEvent(EAdFormat format, string id, MaxSdkBase.ErrorInfo info)
        {
            InvokeCallback(format, id, info, _onAdLoadFailedEvent);
        }
        #endregion

        #region Callback Dictionaries
        private static readonly Dictionary<string, Action<EAdFormat, MaxSdkBase.AdInfo>> _onAdLoadedEvent = new();
        private static readonly Dictionary<string, Action<EAdFormat, MaxSdkBase.ErrorInfo>> _onAdLoadFailedEvent = new();
        private static readonly Dictionary<string, Action<EAdFormat, MaxSdkBase.AdInfo>> _onAdDisplayedEvent = new();
        private static readonly Dictionary<string, Action<EAdFormat, MaxSdkBase.ErrorInfo, MaxSdkBase.AdInfo>> _onAdDisplayFailedEvent = new();
        private static readonly Dictionary<string, Action<EAdFormat, MaxSdkBase.AdInfo>> _onAdClickedEvent = new();
        private static readonly Dictionary<string, Action<EAdFormat, MaxSdkBase.AdInfo>> _onAdRevenuePaidEvent = new();
        private static readonly Dictionary<string, Action<EAdFormat, MaxSdkBase.Reward, MaxSdkBase.AdInfo>> _onAdReceivedRewardEvent = new();
        private static readonly Dictionary<string, Action<EAdFormat, MaxSdkBase.AdInfo>> _onAdHiddenEvent = new();
        #endregion


        #region Registration Methods
        internal static void RegisterOnAdLoadedEvent(string id, Action<EAdFormat, MaxSdkBase.AdInfo> callback)
        {
            RegisterCallback(id, callback, _onAdLoadedEvent);
        }

        internal static void RegisterOnAdLoadFailedEvent(string id, Action<EAdFormat, MaxSdkBase.ErrorInfo> callback)
        {
            RegisterCallback(id, callback, _onAdLoadFailedEvent);
        }

        internal static void RegisterOnAdDisplayedEvent(string id, Action<EAdFormat, MaxSdkBase.AdInfo> callback)
        {
            RegisterCallback(id, callback, _onAdDisplayedEvent);
        }

        internal static void RegisterOnAdDisplayFailedEvent(string id, Action<EAdFormat, MaxSdkBase.ErrorInfo, MaxSdkBase.AdInfo> callback)
        {
            RegisterCallback(id, callback, _onAdDisplayFailedEvent);
        }

        internal static void RegisterOnAdClickedEvent(string id, Action<EAdFormat, MaxSdkBase.AdInfo> callback)
        {
            RegisterCallback(id, callback, _onAdClickedEvent);
        }

        internal static void RegisterOnAdRevenuePaidEvent(string id, Action<EAdFormat, MaxSdkBase.AdInfo> callback)
        {
            RegisterCallback(id, callback, _onAdRevenuePaidEvent);
        }

        internal static void RegisterOnAdReceivedRewardEvent(string id, Action<EAdFormat, MaxSdkBase.Reward, MaxSdkBase.AdInfo> callback)
        {
            RegisterCallback(id, callback, _onAdReceivedRewardEvent);
        }

        internal static void RegisterOnAdHiddenEvent(string id, Action<EAdFormat, MaxSdkBase.AdInfo> callback)
        {
            RegisterCallback(id, callback, _onAdHiddenEvent);
        }

        private static void RegisterCallback<T>(string id, Action<EAdFormat, T> callback, Dictionary<string, Action<EAdFormat, T>> dictionary)
        {
            if (!dictionary.TryAdd(id, callback))
            {
                dictionary[id] += callback;
            }
        }

        private static void RegisterCallback<T1, T2>(string id, Action<EAdFormat, T1, T2> callback, Dictionary<string, Action<EAdFormat, T1, T2>> dictionary)
        {
            if (!dictionary.TryAdd(id, callback))
            {
                dictionary[id] += callback;
            }
        }
        #endregion
    }
}