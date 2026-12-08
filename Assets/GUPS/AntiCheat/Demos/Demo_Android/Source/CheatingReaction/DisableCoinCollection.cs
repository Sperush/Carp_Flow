// System
using System;

// Unity
using UnityEngine;

// GUPS - AntiCheat
using GUPS.AntiCheat.Detector.Android;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
    /// <summary>
    /// Reaction that disables player coin collection when the Android device reports a configured cheating type (default: unallowed installed apps).
    /// </summary>
    /// <remarks>
    /// Wire this component's <see cref="ReactOnCheating"/> handler to the <c>OnCheatingDetected</c> event of an <see cref="AndroidDeviceCheatingDetector"/> in the Inspector.
    /// </remarks>
    /// <seealso cref="AndroidDeviceCheatingDetector"/>
    /// <seealso cref="InteractiveCoinController"/>
    public class DisableCoinCollection : MonoBehaviour
    {
        /// <summary>
        /// Cheating type this reaction listens for. Defaults to <see cref="EAndroidCheatingType.DEVICE_INSTALLED_APPS"/>.
        /// </summary>
        public EAndroidCheatingType ReactTo = EAndroidCheatingType.DEVICE_INSTALLED_APPS;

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
        public String Message = "Unallowed Apps: Deactivated Coin collection";

        /// <summary>
        /// Handler invoked by an <see cref="AndroidDeviceCheatingDetector"/>. Disables coin collection and updates the UI when <paramref name="detectionStatus"/> matches <see cref="ReactTo"/>.
        /// </summary>
        /// <param name="detectionStatus">Detection status reported by the detector.</param>
        public void ReactOnCheating(AndroidCheatingDetectionStatus detectionStatus)
        {
            if (detectionStatus.AndroidCheatingType == this.ReactTo)
            {
                InteractiveCoinController.IsInteractAble = false;

                this.Image.sprite = this.CrossTexture;

                this.Text.text = this.Message;
            }
        }
    }
}