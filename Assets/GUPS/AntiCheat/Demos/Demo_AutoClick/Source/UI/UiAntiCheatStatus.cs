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
    /// Shows the <see cref="AntiCheatMonitor"/> threat level and what the <see cref="InputCheatingDetector"/> last
    /// reported: how many inputs are flagged, which input it was and at which rate.
    /// </summary>
    public class UiAntiCheatStatus : MonoBehaviour
    {
#if ENABLE_INPUT_SYSTEM
        /// <summary>
        /// Threat level of the monitor.
        /// </summary>
        [SerializeField]
        private Text threatText;

        /// <summary>
        /// Flagged input count and last detection.
        /// </summary>
        [SerializeField]
        private Text detectionText;

        private void Update()
        {
            AntiCheatMonitor var_Monitor = AntiCheatMonitor.Instance;
            InputCheatingDetector var_Detector = ProtectedInput.Detector;

            if (this.threatText != null)
            {
                this.threatText.text = var_Monitor != null ? "Threat level: " + var_Monitor.ThreatLevel.ToString("0") : "Threat level: no monitor";
            }

            if (this.detectionText != null)
            {
                if (var_Detector == null)
                {
                    this.detectionText.text = "Detections: no Input Cheating Detector in scene";
                }
                else if (var_Detector.LastDetectedInput.IsValid)
                {
                    this.detectionText.text = "Flagged inputs: " + var_Detector.FlaggedInputCount + "   Last: " + var_Detector.LastDetectedInput + " at " + var_Detector.LastDetectedPressesPerSecond.ToString("0") + "/s";
                }
                else
                {
                    this.detectionText.text = "Flagged inputs: 0   Last: none";
                }
            }
        }
#endif
    }
}
