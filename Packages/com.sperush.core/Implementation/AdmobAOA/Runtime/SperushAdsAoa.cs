using System.Collections;
using GoogleMobileAds.Api;
using Sperush;
using UnityEngine;

namespace Sperush.Advertisement.AdmobAoa
{
    public class SperushAdsAoa : MonoBehaviour
    {
        const string ColdStartCountPrefsKey = "sperush_aoa_cold_start_count";

        public static SperushAdsAoa Instance { get; private set; }

        AdMobAoaConfig _config;
        private AppOpenAdClient _appOpenAdClient;
        private bool _isPaused;

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
            _config = AdMobAoaConfig.Instance;
            if (_config.IsAoaEnabled)
            {
                int coldStarts = PlayerPrefs.GetInt(ColdStartCountPrefsKey, 0);
                // 0 = lần mở app đầu tiên (sau cài): không auto-show sau load. Từ lần 2 trở đi: auto-show như cũ.
                bool allowAutoShowAfterLoad = coldStarts >= 1;
                PlayerPrefs.SetInt(ColdStartCountPrefsKey, coldStarts + 1);
                PlayerPrefs.Save();

                _appOpenAdClient = new AppOpenAdClient(_config.AdUnitId, allowAutoShowAfterLoad);
                EventBus<MaxInitializedEvent>.Register(new EventBinding<MaxInitializedEvent>(OnMaxInitialized));
            }
        }

        private void OnMaxInitialized()
        {
            if (_config == null || !_config.IsAoaEnabled || _appOpenAdClient == null)
                return;
            // Tránh dồn native cùng frame với MAX; GMA vẫn chỉ chạy sau khi MAX đã báo init (qua MaxInitializedEvent).
            StartCoroutine(InitializeGoogleMobileAdsNextFrames());
        }

        IEnumerator InitializeGoogleMobileAdsNextFrames()
        {
            yield return null;
            yield return null;
            MobileAds.Initialize((InitializationStatus initStatus) =>
            {
                if (initStatus == null) return;
                if (AdMobAoaConfig.Instance == null || !AdMobAoaConfig.Instance.IsAoaEnabled || _appOpenAdClient == null)
                    return;
                Debug.Log("Google Mobile Ads SDK initialized.");
                LoadAndShowAoa();
            });
        }
        private void LoadAndShowAoa()
        {
            if (_config == null || !_config.IsAoaEnabled || _appOpenAdClient == null) return;
            _appOpenAdClient.LoadAd();
        }
        private void LoadAoa()
        {
            if (_config == null || !_config.IsAoaEnabled || _appOpenAdClient == null) return;
            _appOpenAdClient.LoadAd();
        }

        public void ShowAoaIfReady()
        {
            if (_config == null || !_config.IsAoaEnabled || _appOpenAdClient == null) return;
            if (_appOpenAdClient.IsAdAvailable)
            {
                _appOpenAdClient.ShowAdIfAvailable();
            }
            else
            {
                LoadAoa();
            }
        }

        // private void OnApplicationPause(bool pauseStatus)
        // {
        //     _isPaused = pauseStatus;
        //     if (_config == null || !_config.IsAoaEnabled || _appOpenAdClient == null)
        //         return;
        //     if (!_isPaused)
        //     {
        //        StartCoroutine(CheckShowAoaAsync());
        //     }
        // }

        // IEnumerator CheckShowAoaAsync()
        // {
        //     yield return new WaitForSeconds(0.1f);
        //     if (_config == null || !_config.IsAoaEnabled || _appOpenAdClient == null)
        //         yield break;
        //     // Đang có fullscreen (MAX inter/reward hoặc chính AOA): không show AOA thứ hai; không xóa cờ — quảng cáo khác sẽ clear khi đóng.
        //     if (AdStatic.IsFullScreenAdShowing())
        //     {
        //         AdStatic.ClearFullScreenAdShowingFlag();
        //         yield break;
        //     }
        //     Debug.Log("Application Resumed - Attempting to show AOA");
        //     ShowAoaIfReady();
        // }
    }
}