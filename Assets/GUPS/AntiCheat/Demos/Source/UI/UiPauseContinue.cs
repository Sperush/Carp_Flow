// System
using System;

// Unity
using UnityEngine;
using UnityEngine.UI;

namespace GUPS.AntiCheat.Demo
{
    /// <summary>
    /// Button that freezes <see cref="Time.timeScale"/> and later restores it. The label switches between Pause and Continue.
    /// </summary>
    /// <remarks>
    /// <see cref="Resumed"/> fires when play continues, so a demo can refresh values that were edited in memory while time was stopped.
    /// </remarks>
    public class UiPauseContinue : MonoBehaviour
    {
        /// <summary>
        /// Raised after Continue restores time.
        /// </summary>
        public static event Action Resumed;

        /// <summary>
        /// Button that toggles pause.
        /// </summary>
        [SerializeField]
        private Button button;

        /// <summary>
        /// Label that reads Pause or Continue.
        /// </summary>
        [SerializeField]
        private Text label;

        /// <summary>
        /// <see cref="Time.timeScale"/> saved when Pause is pressed.
        /// </summary>
        private float capturedTimeScale = 1f;

        /// <summary>
        /// <c>true</c> while this button is holding time at zero.
        /// </summary>
        private bool paused;

        private void Awake()
        {
            if (this.button != null)
            {
                this.button.onClick.AddListener(this.Toggle);
            }

            this.RefreshLabel();
        }

        /// <summary>
        /// Pauses when running, and continues when paused.
        /// </summary>
        public void Toggle()
        {
            if (this.paused)
            {
                Time.timeScale = this.capturedTimeScale <= 0f ? 1f : this.capturedTimeScale;
                this.paused = false;
                this.RefreshLabel();

                if (Resumed != null)
                {
                    Resumed.Invoke();
                }
            }
            else
            {
                this.capturedTimeScale = Time.timeScale <= 0f ? 1f : Time.timeScale;
                Time.timeScale = 0f;
                this.paused = true;
                this.RefreshLabel();
            }
        }

        /// <summary>
        /// Writes Pause or Continue onto <see cref="label"/>.
        /// </summary>
        private void RefreshLabel()
        {
            if (this.label != null)
            {
                this.label.text = this.paused ? "Continue" : "Pause";
            }
        }
    }
}
