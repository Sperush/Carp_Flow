using System;
using UnityEngine;

namespace Sperush
{
    /// <summary>
    /// Defines the global advertising service interface for the game/app.
    /// Provides initialization and ad presentation APIs for Interstitial, Rewarded, and Banner formats.
    /// </summary>
    public interface IAdService : IGlobalService<IAdService>
    {
        /// <summary>
        /// Initializes the ad SDK.
        /// </summary>
        /// <param name="callback">Callback that returns the initialization result via <see cref="AdsInitializeCallback"/>.</param>
        void Init(Action<AdsInitializeCallback> callback);

        #region Interstitial

        /// <summary>
        /// Indicates whether an interstitial ad is ready to show.
        /// </summary>
        bool IsInterstitialReady { get; }
        /// <summary>
        /// Shows an interstitial ad if available.
        /// </summary>
        /// <param name="placement">The placement name for routing/tracking.</param>
        /// <param name="onClose">Callback invoked when the user closes the ad.</param>
        /// <returns>Returns <c>true</c> if show call was issued successfully, otherwise <c>false</c>.</returns>
        bool ShowInterstitial(string placement, Action onClose);

        #endregion


        #region Rewarded Ads

        /// <summary>
        /// Indicates whether a rewarded video is ready to show.
        /// </summary>
        bool IsRewardedVideoReady { get; }
        /// <summary>
        /// Shows a rewarded video if available.
        /// </summary>
        /// <param name="placement">The placement name for routing/tracking.</param>
        /// <param name="onReceive">Callback invoked when the user legitimately earns the reward.</param>
        void ShowRewardedVideo(string placement, Action onReceive);

        #endregion


        #region Banner

        /// <summary>
        /// Whether a banner is currently being displayed.
        /// </summary>
        bool IsBannerShowing { get; }
        /// <summary>
        /// Banner height in device-independent pixels (or pixels depending on platform).
        /// Use to adjust UI layout to avoid overlap.
        /// </summary>
        float BannerHeight { get; }
        /// <summary>
        /// Shows a banner at the configured default position.
        /// </summary>
        void ShowBanner();
        /// <summary>
        /// Hides the banner if it is currently shown.
        /// </summary>
        void HideBanner();
        /// <summary>
        /// Destroys the current banner and releases related resources.
        /// </summary>
        void DestroyBanner();

        #endregion
    }

    /// <summary>
    /// Configures the strictness level when validating the presence/implementation of <see cref="IAdService"/>.
    /// </summary>
    class AdServiceValidator : IValidatorService<IAdService>
    {
        /// <summary>
        /// The severity level raised by the validator when issues are found.
        /// </summary>
        public EValidatorLevel Level => EValidatorLevel.Error;
    }

    /// <summary>
    /// Result payload returned after initializing the ad SDK.
    /// </summary>
    public struct AdsInitializeCallback
    {
        /// <summary>
        /// Initialization result.
        /// </summary>
        public EAdsInitializeResult Result;
        /// <summary>
        /// Descriptive message (for errors or warnings when applicable).
        /// </summary>
        public string Message;
    }

    /// <summary>
    /// Initialization result for the ad SDK.
    /// </summary>
    public enum EAdsInitializeResult
    {
        /// <summary>
        /// Initialization succeeded.
        /// </summary>
        Success,
        /// <summary>
        /// Initialization failed.
        /// </summary>
        Fail
    }
}