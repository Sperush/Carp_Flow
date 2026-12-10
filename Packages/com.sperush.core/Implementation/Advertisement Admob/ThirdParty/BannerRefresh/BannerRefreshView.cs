//
//  Copyright 2025 Google LLC
//
//  Licensed under the Apache License, Version 2.0 (the "License");
//  you may not use this file except in compliance with the License.
//  You may obtain a copy of the License at
//
//      http://www.apache.org/licenses/LICENSE-2.0
//
//  Unless required by applicable law or agreed to in writing, software
//  distributed under the License is distributed on an "AS IS" BASIS,
//  WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//  See the License for the specific language governing permissions and
//  limitations under the License.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using GoogleMobileAds.Api;
using System.Linq;

[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("GoogleMobileAds.BannerRefresh.EditmodeTests")]
[assembly:System.Runtime.CompilerServices.InternalsVisibleTo("GoogleMobileAds.BannerRefresh.PlaymodeTests")]
namespace GoogleMobileAds.BannerRefresh
{
    /// <summary>
    /// A Google Mobile Ads Banner View with a
    /// configurable refresh rate which may be set per buyer.
    /// </summary>
    /// <remarks>
    /// Note: This component disables automatic refresh for your ad unit.
    /// </remarks>
    [Serializable]
    public class BannerRefreshView
    {
        internal const int BACKOFF_RATE_MIN = 1;

        /// <summary>
        /// Weither this BannerRefreshView released its resources.
        /// </summary>
        public bool IsDestroyed { get; private set; }

        /// <summary>
        /// Raised when a new banner is loaded on screen / refresh.
        /// </summary>
        public event Action OnBannerAdLoaded = delegate {};

        /// <summary>
        /// Raised when a banner fails to load.
        /// </summary>
        public event Action<LoadAdError> OnBannerAdLoadFailed = delegate {};

        /// <summary>
        /// Raised when the ad registers an impression and attributes an ad value.
        /// </summary>
        public event Action<AdValue> OnAdPaid = delegate {};

        /// <summary>
        /// Raised when a user clicks on the ad.
        /// </summary>
        public event Action OnAdClicked = delegate {};

        /// <summary>
        /// Raised when an impression is recorded for the ad.
        /// </summary>
        public event Action OnAdImpressionRecorded = delegate {};

        /// <summary>
        /// Raised when a full-screen content is opened from the ad.
        /// </summary>
        public event Action OnAdFullScreenContentOpened = delegate {};

        /// <summary>
        /// Raised when a full-screen content is closed from the ad.
        /// </summary>
        public event Action OnAdFullScreenContentClosed = delegate {};

        private string _adUnitId;
        private AdSize _adSize;
        private AdPosition? _adPosition;
        private Vector2Int? _adPositionXY;
        private CancellationTokenSource _failedToken;
        private CancellationTokenSource _rotateToken;
        internal BannerRefreshConfiguration _configuration;
        internal List<BannerView> _bannersAll = new List<BannerView>();
        internal Queue<BannerView> _bannersLoaded = new Queue<BannerView>();
        internal Queue<BannerView> _bannersFailed = new Queue<BannerView>();
        internal BannerView _currentBanner;
        internal bool _currentBannerExpired;
        internal bool _isFailedBannerLoading;
        internal AdRequest _adRequest;
        internal int _backoffTime = BACKOFF_RATE_MIN;
        internal bool _isBannerVisible = true;
        internal bool _loadAdCalled = false;
        internal bool _isTimerRunning = false;

        /// <summary>
        /// Initializes a new instance of the <see cref="BannerRefreshView"/>
        /// class with specified parameters.
        /// </summary>
        /// <param name="adUnitId">The AdMob ad unit ID.</param>
        /// <param name="adSize">The size of the banner ad.</param>
        /// <param name="position">The position of the banner ad on the screen.</param>
        /// <param name="configuration">Optional configuration for the refresh banner.</param>
        public BannerRefreshView(
            string adUnitId,
            AdSize adSize,
            AdPosition position,
            BannerRefreshConfiguration configuration = null)
        {
            _adSize = adSize;
            _adPosition = position;
            Init(adUnitId, configuration);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="BannerRefreshView"/>
        /// class with specified parameters.
        /// </summary>
        /// <param name="adUnitId">The AdMob ad unit ID.</param>
        /// <param name="adSize">The size of the banner ad.</param>
        /// <param name="x">The x-coordinate of the banner ad's top-left corner.</param>
        /// <param name="y">The y-coordinate of the banner ad's top-left corner.</param>
        /// <param name="configuration">Optional configuration for the refresh banner.</param>
        public BannerRefreshView(
            string adUnitId,
            AdSize adSize,
            int x,
            int y,
            BannerRefreshConfiguration configuration = null)
        {
            _adSize = adSize;
            _adPositionXY = new Vector2Int(x, y);
            Init(adUnitId, configuration);
        }

        /// <summary>
        /// Destroys the banner view, releasing all resources.
        /// </summary>
        public void Destroy()
        {
            IsDestroyed = true;
            _isTimerRunning = false;
            if(_failedToken != null)
            {
                _failedToken.Cancel();
                _failedToken.Dispose();
                _failedToken = null;
            }
            if(_rotateToken != null)
            {
                _rotateToken.Cancel();
                _rotateToken.Dispose();
                _rotateToken = null;
            }
            foreach(var banner in _bannersAll)
            {
                banner.Destroy();
            }
            _bannersAll.Clear();
            _bannersLoaded.Clear();
            _bannersFailed.Clear();
            _currentBanner = null;
        }

        /// <summary>
        /// Gets the AdMob ad unit ID associated with this banner view.
        /// </summary>
        /// <returns>The AdMob ad unit ID.</returns>
        public string GetAdUnitID()
        {
            return _currentBanner?.GetAdUnitID();
        }

        /// <summary>
        /// Gets the response information for the last ad request.
        /// </summary>
        /// <returns>The response information.</returns>
        public ResponseInfo GetResponseInfo()
        {
            return _currentBanner?.GetResponseInfo();
        }

        /// <summary>
        /// Gets the height of the banner view in pixels.
        /// </summary>
        /// <returns>The height in pixels.</returns>
        public float GetHeightInPixels()
        {
            if (IsDestroyed || _currentBanner == null)
            {
                return 0f;
            }
            try
            {
                return _currentBanner.GetHeightInPixels();
            }
            catch (MissingReferenceException)
            {
                return 0f;
            }
        }

        /// <summary>
        /// Gets the width of the banner view in pixels.
        /// </summary>
        /// <returns>The width in pixels.</returns>
        public float GetWidthInPixels()
        {
            if (IsDestroyed || _currentBanner == null)
            {
                return 0f;
            }
            try
            {
                return _currentBanner.GetWidthInPixels();
            }
            catch (MissingReferenceException)
            {
                return 0f;
            }
        }

        /// <summary>
        /// Loads an ad request into the banner view.
        /// </summary>
        /// <param name="request">The ad request to load.</param>
        public void LoadAd(AdRequest request)
        {
            _adRequest = request == null ? null : new AdRequest(request);

            // Add Extras.
            if (_adRequest != null)
            {
                _adRequest.Extras.Add("_noRefresh", "1");
                _adRequest.Extras.Add("google-banner-refresh", "1.0.0");
                _adRequest.CustomTargeting = new Dictionary<string, string>(request.CustomTargeting);
            }

            // Check if we should initialize banner loading.
            if (!_loadAdCalled)
            {
                _loadAdCalled = true;
                // Since the buffer size grows when we show the first banner,
                // we must ToList() to prevent crashes from modifing the list
                // from within the list.
                foreach (var banner in _bannersAll.ToList())
                {
                    banner.LoadAd(_adRequest);
                }
            }
        }

        /// <summary>
        /// Shows the banner view.
        /// </summary>
        public void Show()
        {
            if (_isBannerVisible)
            {
                return;
            }
            _isBannerVisible = true;
            if (_currentBanner != null)
            {
                _currentBanner.Show();
                // Start the rotation timer if it is not already running.
                TryStartRotateTimer();
            }
        }

        /// <summary>
        /// Hides the banner view.
        /// </summary>
        public void Hide()
        {
            _isBannerVisible = false;
            _isTimerRunning = false;
            if (_rotateToken != null)
            {
                _rotateToken.Cancel();
                _rotateToken.Dispose();
                _rotateToken = new CancellationTokenSource();
            }
            if (_currentBanner != null)
            {
                _currentBanner.Hide();
            }
        }

        /// <summary>
        /// Sets the position of the banner view using an <see cref="AdPosition"/> enum.
        /// </summary>
        /// <param name="adPosition">The new position of the banner view.</param>
        public void SetPosition(AdPosition adPosition)
        {
            foreach (var banner in _bannersAll)
            {
                banner.SetPosition(adPosition);
            }
            _adPosition = adPosition;
            _adPositionXY = null;
        }

        /// <summary>
        /// Sets the position of the banner view using explicit x and y coordinates.
        /// </summary>
        /// <param name="x">The x-coordinate of the banner view's top-left corner.</param>
        /// <param name="y">The y-coordinate of the banner view's top-left corner.</param>
        public void SetPosition(int x, int y)
        {
            foreach (var banner in _bannersAll)
            {
                banner.SetPosition(x, y);
            }
            _adPosition = null;
            _adPositionXY = new Vector2Int(x, y);
        }

        /// <summary>
        /// Helper for callback termination check.
        /// </summary>
        private bool IsDestroyedOrStopped()
        {
            return IsDestroyed || !Application.isPlaying;
        }

        /// <summary>
        /// Helper for code shared by the two constructors.
        /// </summary>
        private void Init(string adUnitId, BannerRefreshConfiguration configuration)
        {
            // RaiseAdEventsOnUnityMainThread must be set to true.
            MobileAds.RaiseAdEventsOnUnityMainThread = true;

            _adUnitId = adUnitId;
            _configuration = configuration == null
                ? new BannerRefreshConfiguration()
                : new BannerRefreshConfiguration(configuration);
            _backoffTime = BACKOFF_RATE_MIN;
            _rotateToken = new CancellationTokenSource();
            _failedToken = new CancellationTokenSource();

            // If ad sources includes ADMOB_NETWORK, add entry for ADMOB_NETWORK_WATERFALL.
            if (_configuration.AdSourceRefreshRatesInSeconds.ContainsKey(AdSource.ADMOB_NETWORK))
            {
                _configuration.AdSourceRefreshRatesInSeconds.Add(
                    AdSource.ADMOB_NETWORK_WATERFALL,
                    _configuration.AdSourceRefreshRatesInSeconds[AdSource.ADMOB_NETWORK]);
            }

            #if DEBUG
            Debug.LogWarning($"BannerRefreshView.StartPreload bufferSize: {_configuration.AdsBufferSize}");
            #endif

            // Preload the buffer.
            for(int i = 0; i < _configuration.AdsBufferSize; i++)
            {
                CreateBanner();
            }
        }

        private BannerView CreateBanner()
        {
            #if DEBUG
            Debug.LogWarning("BannerRefreshView.CreateBanner");
            #endif

            var banner = _adPosition.HasValue
                ? new BannerView(_adUnitId, _adSize, _adPosition.Value)
                : new BannerView(_adUnitId, _adSize, _adPositionXY.Value.x, _adPositionXY.Value.y);

            // Make sure the default visual state of the banner is hidden.
            banner.Hide();

            // Enqueue the banner for future loading.
            _bannersAll.Add(banner);

            banner.OnBannerAdLoaded += () =>
            {
                #if DEBUG
                Debug.LogWarning("BannerRefreshView.OnBannerAdLoaded");
                #endif

                if(IsDestroyedOrStopped())
                {
                    return;
                }

                // Reset failed banner loading with a minimal backoff rate on success load.
                _backoffTime = BACKOFF_RATE_MIN;
                TryLoadFailedBanner();

                // Mark banner as ready to show.
                _bannersLoaded.Enqueue(banner);

                // If no banner or expired banner, show one.
                Debug.LogWarning($"BannerRefreshView.OnBannerAdLoaded 5 {_currentBanner} {_currentBannerExpired}");
                if (_currentBanner == null || _currentBannerExpired)
                {
                    TryRotateBanner();
                }
            };

            banner.OnBannerAdLoadFailed += (LoadAdError error) =>
            {
                #if DEBUG
                Debug.LogWarning($"BannerRefreshView.OnBannerAdLoadFailed: {error.GetMessage()}");
                #endif

                if(IsDestroyedOrStopped())
                {
                    return;
                }

                _isFailedBannerLoading = false;

                // Mark banner as failed.
                _bannersFailed.Enqueue(banner);

                // Increment the backoff rate.
                _backoffTime = Mathf.Clamp(_backoffTime * 2,
                    BACKOFF_RATE_MIN,
                    _configuration.DefaultRefreshRateInSeconds);

                TryLoadFailedBanner();

                // Forward AdLoadError to the API.
                OnBannerAdLoadFailed(error);
            };

            return banner;
        }

        private void TryRotateBanner()
        {
            if (_bannersLoaded.Count == 0)
            {
                _currentBannerExpired = true;

                #if DEBUG
                Debug.LogWarning("BannerRefreshView.TryRotateBanner - Expired but no ad available.");
                #endif

                return;
            }

            #if DEBUG
            Debug.LogWarning("BannerRefreshView.TryRotateBanner");
            #endif

            // Switch banners.
            var nextBanner = _bannersLoaded.Dequeue();
            var lastBanner = _currentBanner;
            _currentBanner = nextBanner;
            _currentBannerExpired = false;

            // Reset last banner.
            if (lastBanner != null)
            {
                lastBanner.OnAdClicked -= OnAdClicked;
                lastBanner.OnAdFullScreenContentClosed -= OnAdFullScreenContentClosed;
                lastBanner.OnAdFullScreenContentOpened -= OnAdFullScreenContentOpened;
                lastBanner.OnAdImpressionRecorded -= OnAdImpressionRecorded;
                lastBanner.OnAdPaid -= OnAdPaid;

                try
                {
                    lastBanner.Hide();
                    lastBanner.LoadAd(_adRequest);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"b/412435056 {ex}");
                }
            }
            else
            {
                // Load 1 extra to fill buffer slot which is visible.
                var banner = CreateBanner();
                banner.LoadAd(_adRequest);
            }

            // Prepare the next banner.
            nextBanner.OnAdClicked += OnAdClicked;
            nextBanner.OnAdFullScreenContentClosed += OnAdFullScreenContentClosed;
            nextBanner.OnAdFullScreenContentOpened += OnAdFullScreenContentOpened;
            nextBanner.OnAdImpressionRecorded += OnAdImpressionRecorded;
            nextBanner.OnAdPaid += OnAdPaid;

            // Show the next banner if the refresh view is visible.
            if (_isBannerVisible)
            {
                nextBanner.Show();
                TryStartRotateTimer();
            }
        }

        private async void TryStartRotateTimer()
        {
            try
            {
                if (!_isBannerVisible || _currentBanner == null)
                {
                    #if DEBUG
                    Debug.LogWarning("BannerRefreshView.TryStartRotateTimer no banner visible.");
                    #endif
                    return;
                }
                if (_isTimerRunning)
                {
                    #if DEBUG
                    Debug.LogWarning("BannerRefreshView.TryStartRotateTimer timer is already running.");
                    #endif
                    return;
                }

                _isTimerRunning = true;
                string adSourceId = null;                
                var responseInfo = _currentBanner.GetResponseInfo();
                if (responseInfo != null)
                {
                    var adapterResponseInfo = responseInfo.GetLoadedAdapterResponseInfo();
                    if (adapterResponseInfo != null)
                    {
                        try
                        {
                            adSourceId = adapterResponseInfo.AdSourceInstanceId;
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError($"b/412443618 {ex}");
                        }
                    }
                }
            
                // Get the refresh rate for the ad source.
                var refreshRate = _configuration.GetRefreshRateInSecondsForAdSourceId(adSourceId);

                #if DEBUG
                Debug.LogWarning($"BannerRefreshView.TryStartRotateTimer adapter: {adSourceId} refreshRate: {refreshRate}");
                #endif
                
                var token = _rotateToken != null ? _rotateToken.Token : CancellationToken.None;
                await Task.Delay(TimeSpan.FromSeconds(refreshRate), token);
               
                if(IsDestroyedOrStopped() || !_isBannerVisible || token.IsCancellationRequested)
                {
                    _isTimerRunning = false;
                    return;
                }
                _isTimerRunning = false;
                TryRotateBanner();
            }
            catch (TaskCanceledException)
            {
                _isTimerRunning = false;
            }
            catch (Exception ex)
            {
                _isTimerRunning = false;
                Debug.LogError($"BannerRefreshView.TryStartRotateTimer error: {ex}");
            }
        }

        private async void TryLoadFailedBanner()
        {
            try
            {
                // Only load previously-failed banners one at a time.
                if (_isFailedBannerLoading || _bannersFailed.Count == 0)
                {
                    return;
                }

                #if DEBUG
                Debug.LogWarning($"BannerRefreshView.LoadFailedBanner backoff: {_backoffTime}");
                #endif

                _isFailedBannerLoading = true;

                var banner = _bannersFailed.Dequeue();

                await Task.Delay(TimeSpan.FromSeconds(_backoffTime), _failedToken.Token);
                if(IsDestroyedOrStopped())
                {
                    return;
                }
                banner.LoadAd(_adRequest);
            }
            catch (TaskCanceledException)
            {
            }
            catch (Exception ex)
            {
                Debug.LogError($"BannerRefreshView.LoadFailedBanner error: {ex}");
            }
        }
    }
}
