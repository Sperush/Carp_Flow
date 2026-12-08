// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_DataChain
{
    /// <summary>
    /// Buttons that validate or tamper with the score <see cref="CoinManager"/> is using.
    /// </summary>
    /// <seealso cref="CoinManager"/>
    public class UiActions : MonoBehaviour
    {
        /// <summary>
        /// Coin manager whose score is validated or tampered with.
        /// </summary>
        private CoinManager coinManager;

        private void Start()
        {
#if UNITY_2023_1_OR_NEWER
            this.coinManager = FindFirstObjectByType<CoinManager>(FindObjectsInactive.Include);
#else
            this.coinManager = GameObject.FindObjectOfType<CoinManager>();
#endif
        }

        /// <summary>
        /// Runs an integrity check and writes the outcome to the console.
        /// </summary>
        public void ValidatePressed()
        {
            if (this.coinManager == null || !this.coinManager.HasCoins)
            {
                Debug.Log("Nothing to validate yet. Catch a coin first.");
                return;
            }

            if (this.coinManager.CheckIntegrity())
            {
                Debug.Log("The score still matches what the game wrote.");
            }
            else
            {
                Debug.LogWarning("The score was tampered with.");
            }
        }

        /// <summary>
        /// Rewrites the stored score, then checks it.
        /// </summary>
        public void TamperPressed()
        {
            if (this.coinManager == null || !this.coinManager.HasCoins)
            {
                Debug.Log("Nothing to tamper with yet. Catch a coin first.");
                return;
            }

            this.coinManager.Tamper();
            this.ValidatePressed();
        }
    }
}
