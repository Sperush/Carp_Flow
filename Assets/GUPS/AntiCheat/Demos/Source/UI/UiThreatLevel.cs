// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo
{
    /// <summary>
    /// Debug UI that mirrors the current <see cref="AntiCheatMonitor.ThreatLevel"/> and <see cref="AntiCheatMonitor.SensitiveLevel"/> into two text labels.
    /// </summary>
    /// <seealso cref="AntiCheatMonitor"/>
    public class UiThreatLevel : MonoBehaviour
    {
        /// <summary>
        /// Monitor whose state is displayed.
        /// </summary>
        public AntiCheatMonitor antiCheatMonitor;

        /// <summary>
        /// Label receiving the formatted <see cref="AntiCheatMonitor.ThreatLevel"/>.
        /// </summary>
        public UnityEngine.UI.Text threatLevelText;

        /// <summary>
        /// Label receiving the current <see cref="AntiCheatMonitor.SensitiveLevel"/>.
        /// </summary>
        public UnityEngine.UI.Text sensitivityLevelText;

        private void Update()
        {
            if (this.antiCheatMonitor != null)
            {
                this.threatLevelText.text = this.antiCheatMonitor.ThreatLevel.ToString("0.00");

                this.sensitivityLevelText.text = this.antiCheatMonitor.SensitiveLevel.ToString();
            }
        }
    }
}