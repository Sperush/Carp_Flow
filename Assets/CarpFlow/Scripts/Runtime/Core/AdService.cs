using System;
using Sperush;
using UnityEngine;

namespace CarpFlow.Core
{
    /// <summary>Decoupled visual ad-break overlay contract used by <see cref="AdService"/> when simulating rewarded or interstitial ads.</summary>
    public interface IAdBreaker
    {
        bool IsPlaying { get; }
        void Play(string placement, Action onComplete);
    }

    /// <summary>
    /// Thin wrapper over the ads SDK. In the Editor (or when the SDK is missing) rewarded ads succeed instantly
    /// so every flow can be tested without a device.
    /// </summary>
    public class AdService
    {
        private const float AppOpenResumeCooldownSeconds = 30f;
        private readonly SaveService _save;
        private float _lastInterstitialRealtime = float.NegativeInfinity;
        private float _lastAppOpenRealtime = float.NegativeInfinity;
        private bool _bannerDesired;
        private float _nextBannerRetryRealtime;
        private float _cachedBannerHeightPx = -1f;
        private float _nextBannerHeightQueryRealtime;
        private int _cachedBannerScreenW;
        private int _cachedBannerScreenH;

        private static System.Type _aoaType;
        private static System.Reflection.PropertyInfo _aoaInstanceProp;
        private static System.Reflection.MethodInfo _aoaShowMethod;
        private static bool _aoaLookupDone;

        public AdService(SaveService save) => _save = save;

        private static IAdService Sdk => IGlobalService<IAdService>.TryGet(out var s) ? s : null;

        public void TryShowAppOpenOnResume()
        {
            if (NoAds) return;
            if (Time.realtimeSinceStartup - _lastAppOpenRealtime < AppOpenResumeCooldownSeconds) return;
            if (AdStatic.IsFullScreenAdShowing())
            {
                AdStatic.ClearFullScreenAdShowingFlag();
                return;
            }
#if !UNITY_EDITOR
            if (!_aoaLookupDone)
            {
                _aoaLookupDone = true;
                _aoaType = System.Type.GetType("Sperush.Advertisement.AdmobAoa.SperushAdsAoa, Sperush.Advertisement.AdmobAoa");
                if (_aoaType != null)
                {
                    _aoaInstanceProp = _aoaType.GetProperty("Instance", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
                    _aoaShowMethod = _aoaType.GetMethod("ShowAoaIfReady", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                }
            }

            object aoa = _aoaInstanceProp != null ? _aoaInstanceProp.GetValue(null) : null;
            if (aoa != null && _aoaShowMethod != null)
            {
                _lastAppOpenRealtime = Time.realtimeSinceStartup;
                _aoaShowMethod.Invoke(aoa, null);
                Debug.Log("[Ads] AOA ShowAoaIfReady invoked on resume");
            }
            else
            {
                Debug.LogWarning("[Ads] AOA instance not found on resume");
            }
#endif
        }

        public bool NoAds => _save.Data.noAds;

        public float InterstitialCooldownSeconds => Mathf.Max(0f, RemoteConfig.RemoteKeys.InterstitialCooldownSeconds.Value);

        private void InvalidateBannerHeightCache()
        {
            _cachedBannerHeightPx = -1f;
            _nextBannerHeightQueryRealtime = 0f;
        }

        public float BannerHeightPx
        {
            get
            {
                if (NoAds || !RemoteConfig.RemoteKeys.BannerEnabled.Value) return 0f;
                var sdk = Sdk;
                if (sdk == null || !sdk.IsBannerShowing)
                {
                    _cachedBannerHeightPx = -1f;
                    return 0f;
                }

                if (Screen.width != _cachedBannerScreenW || Screen.height != _cachedBannerScreenH)
                {
                    _cachedBannerScreenW = Screen.width;
                    _cachedBannerScreenH = Screen.height;
                    _cachedBannerHeightPx = -1f;
                    _nextBannerHeightQueryRealtime = 0f;
                }

                if (_cachedBannerHeightPx > 0f)
                    return _cachedBannerHeightPx;

                float now = Time.realtimeSinceStartup;
                if (now >= _nextBannerHeightQueryRealtime)
                {
                    _nextBannerHeightQueryRealtime = now + 1.5f;
                    float reported = sdk.BannerHeight;
                    if (reported > 0f)
                    {
                        _cachedBannerHeightPx = reported;
                        return reported;
                    }
                }

                float density = Screen.dpi > 0f ? Mathf.Clamp(Screen.dpi / 160f, 1f, 4f) : Mathf.Max(1f, Screen.width / 360f);
                float widthDp = Screen.width / density;
                float fallbackDp = Mathf.Clamp(widthDp * 0.15f, 60f, 90f);
                return Mathf.Round(fallbackDp * density);
            }
        }

        private bool IsInterstitialCooldownElapsed =>
            Time.realtimeSinceStartup - _lastInterstitialRealtime >= InterstitialCooldownSeconds;

        private bool HasPassFreeAd =>
            (_save?.Data != null
             && _save.Data.passActive
             && _save.Data.passExpiresUtcTicks > DateTime.UtcNow.Ticks
             && _save.Data.passFreeAdsLeft > 0)
            || (_save?.Data != null && _save.Data.freeAdSkipsLeft > 0);

        private bool TryConsumePassFreeAd()
        {
            if (_save?.Data == null) return false;
            if (_save.Data.passActive
                && _save.Data.passExpiresUtcTicks > DateTime.UtcNow.Ticks
                && _save.Data.passFreeAdsLeft > 0)
            {
                _save.Data.passFreeAdsLeft--;
                _save.Save();
                return true;
            }
            if (_save.Data.freeAdSkipsLeft > 0)
            {
                _save.Data.freeAdSkipsLeft--;
                _save.Save();
                return true;
            }
            return false;
        }

        public bool IsRewardedReady
        {
            get
            {
                if (HasPassFreeAd) return true;
#if UNITY_EDITOR
                return true;
#else
                return Sdk != null && Sdk.IsRewardedVideoReady;
#endif
            }
        }

        public bool IsInterstitialReady
        {
            get
            {
                if (NoAds || HasPassFreeAd) return false;
                if (!IsInterstitialCooldownElapsed) return false;
#if UNITY_EDITOR
                return Services.TryGet<IAdBreaker>(out _);
#else
                return Sdk != null && Sdk.IsInterstitialReady;
#endif
            }
        }

        public void ShowRewarded(string placement, Action onReward, Action onFail = null)
        {
            void GrantReward(bool viaPassSkip)
            {
                onReward?.Invoke();
                EventBus<RewardedAdWatchedEvent>.Raise(new RewardedAdWatchedEvent { placement = placement, viaPassSkip = viaPassSkip });
            }

            if (TryConsumePassFreeAd())
            {
                GrantReward(true);
                return;
            }
#if !UNITY_EDITOR
            var sdk = Sdk;
            if (sdk != null && sdk.IsRewardedVideoReady)
            {
                sdk.ShowRewardedVideo(placement, () => GrantReward(false));
                return;
            }
            Debug.Log($"[Ads] rewarded '{placement}' not ready (sdkType={sdk?.GetType().Name ?? "null"}, rewReady={sdk != null && sdk.IsRewardedVideoReady}, interReady={sdk != null && sdk.IsInterstitialReady}, bannerShowing={sdk != null && sdk.IsBannerShowing})");
            EventBus<AdNotReadyEvent>.Raise(new AdNotReadyEvent { format = "rewarded", placement = placement });
            onFail?.Invoke();
            return;
#else
            if (Services.TryGet<IAdBreaker>(out var breaker))
            {
                if (!breaker.IsPlaying)
                {
                    breaker.Play(placement, () => GrantReward(false));
                }
                return;
            }
            Debug.Log($"[Ads] (editor) rewarded '{placement}' granted");
            GrantReward(false);
#endif
        }

        public void ShowInterstitial(string placement, Action onDone)
        {
            if (NoAds)
            {
                EventBus<AdInterstitialEvent>.Raise(new AdInterstitialEvent { placement = placement, shown = false, reason = "no_ads" });
                onDone?.Invoke();
                return;
            }
            if (TryConsumePassFreeAd())
            {
                EventBus<AdInterstitialEvent>.Raise(new AdInterstitialEvent { placement = placement, shown = false, reason = "pass_skip" });
                onDone?.Invoke();
                return;
            }
            if (!IsInterstitialCooldownElapsed)
            {
                EventBus<AdInterstitialEvent>.Raise(new AdInterstitialEvent { placement = placement, shown = false, reason = "cooldown" });
                onDone?.Invoke();
                return;
            }
#if !UNITY_EDITOR
            var sdk = Sdk;
            if (sdk == null || !sdk.IsInterstitialReady)
            {
                Debug.Log($"[Ads] interstitial '{placement}' not ready (sdkType={sdk?.GetType().Name ?? "null"}, rewReady={sdk != null && sdk.IsRewardedVideoReady}, interReady={sdk != null && sdk.IsInterstitialReady}, bannerShowing={sdk != null && sdk.IsBannerShowing})");
                EventBus<AdInterstitialEvent>.Raise(new AdInterstitialEvent { placement = placement, shown = false, reason = "not_ready" });
                EventBus<AdNotReadyEvent>.Raise(new AdNotReadyEvent { format = "interstitial", placement = placement });
                onDone?.Invoke();
                return;
            }
            bool shown = sdk.ShowInterstitial(placement, onDone);
            if (shown)
            {
                _lastInterstitialRealtime = Time.realtimeSinceStartup;
                EventBus<AdInterstitialEvent>.Raise(new AdInterstitialEvent { placement = placement, shown = true, reason = "shown" });
            }
            else
            {
                EventBus<AdInterstitialEvent>.Raise(new AdInterstitialEvent { placement = placement, shown = false, reason = "show_failed" });
                EventBus<AdNotReadyEvent>.Raise(new AdNotReadyEvent { format = "interstitial", placement = placement });
                onDone?.Invoke();
            }
            return;
#else
            if (Services.TryGet<IAdBreaker>(out var breaker) && !breaker.IsPlaying)
            {
                _lastInterstitialRealtime = Time.realtimeSinceStartup;
                EventBus<AdInterstitialEvent>.Raise(new AdInterstitialEvent { placement = placement, shown = true, reason = "breaker" });
                breaker.Play(placement, onDone);
                return;
            }
            Debug.Log($"[Ads] (editor) interstitial '{placement}' skipped (no active IAdBreaker)");
            EventBus<AdInterstitialEvent>.Raise(new AdInterstitialEvent { placement = placement, shown = false, reason = "editor_skip" });
            onDone?.Invoke();
#endif
        }

        public void ShowBanner()
        {
            _bannerDesired = true;
            _nextBannerRetryRealtime = Time.realtimeSinceStartup + 3f;
            InvalidateBannerHeightCache();
            if (NoAds || !RemoteConfig.RemoteKeys.BannerEnabled.Value)
            {
                Sdk?.HideBanner();
                return;
            }
#if !UNITY_EDITOR
            var sdk = Sdk;
            if (sdk == null)
            {
                Debug.Log("[Ads] ShowBanner called while IAdService is null; will retry");
                return;
            }
            sdk.ShowBanner();
#else
            Sdk?.ShowBanner();
#endif
        }

        public void HideBanner()
        {
            _bannerDesired = false;
            InvalidateBannerHeightCache();
            Sdk?.HideBanner();
        }

        public void TickBanner()
        {
            if (!_bannerDesired) return;
            if (NoAds || !RemoteConfig.RemoteKeys.BannerEnabled.Value)
            {
                Sdk?.HideBanner();
                return;
            }
#if !UNITY_EDITOR
            var sdk = Sdk;
            if (sdk == null || sdk.IsBannerShowing) return;
            if (Time.realtimeSinceStartup < _nextBannerRetryRealtime) return;
            _nextBannerRetryRealtime = Time.realtimeSinceStartup + 3f;
            sdk.ShowBanner();
#endif
        }

        public void SetNoAds()
        {
            _save.VerifyIntegrity();
            _save.Data.noAds = true;
            _save.CommitAuthorizedMutation();
            HideBanner();
            EventBus<NoAdsChangedEvent>.Raise(new NoAdsChangedEvent { noAds = true });
        }

        public void OpenMediationDebugger()
        {
#if !UNITY_EDITOR
            var maxType = System.Type.GetType("MaxSdkAndroid, MaxSdk.Scripts")
                ?? System.Type.GetType("MaxSdk, MaxSdk.Scripts");
            var method = maxType?.GetMethod(
                "ShowMediationDebugger",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.FlattenHierarchy,
                null,
                Type.EmptyTypes,
                null);
            if (method != null)
            {
                method.Invoke(null, null);
                Debug.Log("[Ads] ShowMediationDebugger invoked");
            }
            else
            {
                Debug.LogWarning("[Ads] MaxSdk.ShowMediationDebugger not found");
            }
#else
            Debug.Log("[Ads] (editor) MaxSdk.ShowMediationDebugger() only runs on device");
#endif
        }
    }
}
