// Unity
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.UI;

// GUPS
using GUPS.AntiCheat.Detector.Input;
using GUPS.AntiCheat.Protected.Input;
#endif

namespace GUPS.AntiCheat.Demo.Demo_AutoClick
{
    /// <summary>
    /// Writes the live anti cheat statistics of one <see cref="ShootingTarget"/> into the HUD: presses seen by the
    /// monitor, scored hits, peak presses per second, the rate-limit cooldown bar and the flagged state.
    /// </summary>
    public class UiTargetPanel : MonoBehaviour
    {
#if ENABLE_INPUT_SYSTEM
        /// <summary>
        /// The target whose statistics are shown.
        /// </summary>
        [SerializeField]
        [Tooltip("The target whose statistics are shown.")]
        private ShootingTarget target;

        /// <summary>
        /// Player name and binding.
        /// </summary>
        [SerializeField]
        private Text headerText;

        /// <summary>
        /// Presses recorded by the monitor and scored hits.
        /// </summary>
        [SerializeField]
        private Text countsText;

        /// <summary>
        /// Peak presses per second versus the allowed and cheating thresholds.
        /// </summary>
        [SerializeField]
        private Text rateText;

        /// <summary>
        /// Clean / pending / flagged status.
        /// </summary>
        [SerializeField]
        private Text statusText;

        /// <summary>
        /// Sliced image visualizing the rate limit like a stamina bar: full when the input may fire, empty right
        /// after a press and refilling over the minimum press interval. Anchored to the left edge of its parent
        /// bar; its width is set to the ready fraction of the parent's width.
        /// </summary>
        [SerializeField]
        private Image cooldownFill;

        /// <summary>
        /// Color of the cooldown bar and status while the input is clean.
        /// </summary>
        [SerializeField]
        private Color cleanColor = new Color(0.35f, 0.75f, 0.35f);

        /// <summary>
        /// Color of the cooldown bar while a press is waiting for the cooldown.
        /// </summary>
        [SerializeField]
        private Color pendingColor = new Color(0.95f, 0.75f, 0.2f);

        /// <summary>
        /// Color of the status while the input is flagged.
        /// </summary>
        [SerializeField]
        private Color flaggedColor = new Color(0.9f, 0.25f, 0.2f);

        private void Update()
        {
            if (this.target == null)
            {
                return;
            }

            InputCheatingDetector var_Detector = ProtectedInput.Detector;
            uint var_Max = ProtectedInput.MaxPressesPerSecond;
            uint var_Cheating = var_Detector != null ? var_Detector.CheatingPressesPerSecond : 0;

            if (this.headerText != null)
            {
                this.headerText.text = this.target.PlayerName + "  (" + this.target.BindingLabel + ")";
            }

            if (this.countsText != null)
            {
                this.countsText.text = "Presses " + this.target.Presses + "   Hits " + this.target.Hits + (this.target.BlockedHits > 0 ? "   Blocked " + this.target.BlockedHits : "");
            }

            if (this.rateText != null)
            {
                this.rateText.text = "Peak " + this.target.PeakPressesPerSecond + "/s   (limit " + var_Max + "/s, cheat " + var_Cheating + "/s)";
            }

            bool var_Flagged = this.target.IsFlagged;
            bool var_Pending = this.target.IsPending;

            if (this.statusText != null)
            {
                this.statusText.text = var_Flagged ? "FLAGGED AS CHEATING" : var_Pending ? "press kept, waiting for cooldown" : "clean";
                this.statusText.color = var_Flagged ? this.flaggedColor : var_Pending ? this.pendingColor : this.cleanColor;
            }

            if (this.cooldownFill != null)
            {
                // Full bar = ready to fire, empty = just fired, refills over the minimum press interval (100 ms at
                // 10/s). A sliced sprite keeps its rounded corners, but cannot be "filled", so resize it instead.
                RectTransform var_Fill = this.cooldownFill.rectTransform;
                RectTransform var_Bar = var_Fill.parent as RectTransform;
                float var_Width = var_Bar != null ? var_Bar.rect.width : var_Fill.rect.width;
                float var_Ready = 1f - Mathf.Clamp01(this.target.Cooldown);

                var_Fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, var_Width * var_Ready);

                this.cooldownFill.color = var_Flagged ? this.flaggedColor : var_Pending ? this.pendingColor : this.cleanColor;
            }
        }
#endif
    }
}
