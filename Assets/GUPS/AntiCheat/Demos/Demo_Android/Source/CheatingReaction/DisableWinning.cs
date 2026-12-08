// System
using System;

// Unity
using UnityEngine;

// GUPS - AntiCheat
using GUPS.AntiCheat.Detector.Android;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
    /// <summary>
    /// Reaction that disables the player's ability to reach the goal flag when the Android package hash does not match the expected value (app was repackaged or modified).
    /// </summary>
    /// <remarks>
    /// Wire this component's <see cref="ReactOnCheating"/> handler to the <c>OnCheatingDetected</c> event of an <see cref="AndroidPackageTamperingDetector"/> in the Inspector.
    /// </remarks>
    /// <seealso cref="AndroidPackageTamperingDetector"/>
    /// <seealso cref="InteractiveGoalFlagController"/>
    public class DisableWinning : MonoBehaviour
    {
        /// <summary>
        /// Cheating type this reaction listens for. Defaults to <see cref="EAndroidCheatingType.PACKAGE_HASH"/>.
        /// </summary>
        public EAndroidCheatingType ReactTo = EAndroidCheatingType.PACKAGE_HASH;

        /// <summary>
        /// UI image swapped to <see cref="CrossTexture"/> when the reaction triggers.
        /// </summary>
        public UnityEngine.UI.Image Image;

        /// <summary>
        /// Sprite shown on <see cref="Image"/> to indicate that the reaction triggered.
        /// </summary>
        public Sprite CrossTexture;

        /// <summary>
        /// UI text receiving <see cref="Message"/> when the reaction triggers.
        /// </summary>
        public UnityEngine.UI.Text Text;

        /// <summary>
        /// Message written to <see cref="Text"/> when the reaction triggers.
        /// </summary>
        public String Message = "Invalid Hash: Deactivated Winning";

        /// <summary>
        /// Handler invoked by an <see cref="AndroidPackageTamperingDetector"/>. Disables goal-flag interaction and updates the UI when <paramref name="detectionStatus"/> matches <see cref="ReactTo"/>.
        /// </summary>
        /// <param name="detectionStatus">Detection status reported by the detector.</param>
        public void ReactOnCheating(AndroidCheatingDetectionStatus detectionStatus)
        {
            if (detectionStatus.AndroidCheatingType == this.ReactTo)
            {
                InteractiveGoalFlagController.IsInteractAble = false;

                this.Image.sprite = this.CrossTexture;

                this.Text.text = this.Message;
            }
        }
    }
}