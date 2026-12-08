using System;
using GoogleMobileAds.Api;
using Sperush;
using UnityEngine;

namespace Sperush.Advertisement.AdmobAoa
{
    public class AppOpenAdClient
    {
        const float AutoShowMaxSecondsSinceLoadStart = 4f;

        private AppOpenAd _appOpenAd;
        private DateTime _loadTime;
        private bool _isShowingAd;
        private string _adId;
        /// <summary>
        /// Lần mở app thứ 2 trở đi: sau khi load AOA xong, tự show nếu vẫn trong cửa sổ vài giây (giống hành vi cũ).
        /// Lần đầu cài / cold start đầu tiên: chỉ load, không tự show (tránh chồng privacy / gameplay).
        /// </summary>
        readonly bool _allowAutoShowOnLoadSuccess;
        float _loadAdStartRealtime;
        bool showStartAOA = false;
        public AppOpenAdClient(string adId, bool allowAutoShowOnLoadSuccess = false)
        {
            _adId = adId;
            _allowAutoShowOnLoadSuccess = allowAutoShowOnLoadSuccess;
        }

        public bool IsAdAvailable => _appOpenAd != null && IsAdAvailableFn();

        private bool IsAdAvailableFn()
        {
            return (DateTime.Now - _loadTime).TotalHours < 4;
        }

        public void LoadAd()
        {
            if (IsAdAvailable || _isShowingAd)
            {
                return;
            }
            _loadAdStartRealtime = Time.realtimeSinceStartup;
            Debug.Log("Start loading App Open Ad.");
            AdRequest request = new AdRequest();
            AppOpenAd.Load(_adId, request, (AppOpenAd ad, LoadAdError error) =>
            {
                if (error != null)
                {
                    Debug.LogError("App Open Ad failed to load with error: " + error);
                    return;
                }

                if (ad == null)
                {
                    Debug.LogError("App Open Ad loaded with null ad.");
                    return;
                }

                Debug.Log("App Open Ad loaded. " + ad.GetResponseInfo());
                _appOpenAd = ad;
                _loadTime = DateTime.Now;

                if (_allowAutoShowOnLoadSuccess &&
                    Time.realtimeSinceStartup - _loadAdStartRealtime < AutoShowMaxSecondsSinceLoadStart && !showStartAOA)
                {
                    ShowAdIfAvailable();
                }
            });
        }

        public void ShowAdIfAvailable()
        {
            if (!IsAdAvailable || _isShowingAd)
            {
                Debug.Log("App Open Ad is not ready or already showing.");
                return;
            }

            Debug.Log("Showing App Open Ad.");
            showStartAOA = true;
            AdStatic.SetFullScreenAdShowingFlag();
            _appOpenAd.OnAdFullScreenContentClosed += HandleAdDidDismissFullScreenContent;
            _appOpenAd.OnAdFullScreenContentFailed += HandleAdFailedToPresentFullScreenContent;
            _appOpenAd.OnAdFullScreenContentOpened += HandleAdDidPresentFullScreenContent;
            _appOpenAd.OnAdImpressionRecorded += HandleAdImpressionRecorded;
            _appOpenAd.OnAdPaid += HandlePaidEvent;

            _appOpenAd.Show();
        }

        private void HandleAdDidDismissFullScreenContent()
        {
            Debug.Log("App Open Ad dismissed.");
            AdStatic.ClearFullScreenAdShowingFlag();
            _appOpenAd = null;
            _isShowingAd = false;
            // Optionally load the next ad here
        }

        private void HandleAdFailedToPresentFullScreenContent(AdError error)
        {
            Debug.LogError("App Open Ad failed to present: " + error.GetMessage());
            AdStatic.ClearFullScreenAdShowingFlag();
            _appOpenAd = null;
            _isShowingAd = false;
        }

        private void HandleAdDidPresentFullScreenContent()
        {
            Debug.Log("App Open Ad presented.");
            _isShowingAd = true;
        }

        private void HandleAdImpressionRecorded()
        {
            Debug.Log("App Open Ad recorded an impression.");
        }

        private void HandlePaidEvent(AdValue adValue)
        {
            Debug.LogFormat("Received App Open Ad paid event. (currency: {0}, value: {1}",
                adValue.CurrencyCode, adValue.Value);
            AdRevenueTrackingAdmob.ImpressionSuccessEvent(adValue, EAdFormat.AppOpen, _adId, "AdMob");
        }
    }
}