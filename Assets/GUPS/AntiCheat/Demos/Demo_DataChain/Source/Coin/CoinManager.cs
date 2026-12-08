// Unity
using UnityEngine;

using DemoSession = GUPS.AntiCheat.Demo.DemoSession;

namespace GUPS.AntiCheat.Demo.Demo_DataChain
{
    /// <summary>
    /// Scene host for the coin score. After the intro dialog, adds either <see cref="ProtectedCoinLedger"/> or <see cref="CheatAbleCoinLedger"/> and forwards calls to it.
    /// </summary>
    /// <seealso cref="ProtectedCoinLedger"/>
    /// <seealso cref="CheatAbleCoinLedger"/>
    /// <seealso cref="GUPS.AntiCheat.Demo.DemoSession"/>
    public class CoinManager : MonoBehaviour
    {
        /// <summary>
        /// Label displaying the current score.
        /// </summary>
        public UnityEngine.UI.Text coinSumText;

        /// <summary>
        /// Ledger added once the player leaves the intro dialog.
        /// </summary>
        private ICoinLedger active;

        /// <summary>
        /// <c>true</c> after at least one coin value has been stored.
        /// </summary>
        public bool HasCoins => this.active != null && this.active.HasEntries;

        private void LateUpdate()
        {
            if (this.active != null || !DemoSession.HasChosen)
            {
                return;
            }

            if (DemoSession.WithAntiCheat)
            {
                this.active = this.gameObject.AddComponent<ProtectedCoinLedger>();
            }
            else
            {
                this.active = this.gameObject.AddComponent<CheatAbleCoinLedger>();
            }

            this.RefreshLabel();
        }

        /// <summary>
        /// Adds 10 points and refreshes the label.
        /// </summary>
        public void AddCoin()
        {
            if (this.active == null)
            {
                return;
            }

            this.active.Add(10);
            this.RefreshLabel();
        }

        /// <summary>
        /// Subtracts 10 points and refreshes the label.
        /// </summary>
        public void RemoveCoin()
        {
            if (this.active == null)
            {
                return;
            }

            this.active.Add(-10);
            this.RefreshLabel();
        }

        /// <summary>
        /// Returns the current point sum.
        /// </summary>
        /// <returns>The coin sum, or 0 before the dialog choice.</returns>
        public int GetCoinSum()
        {
            return this.active != null ? this.active.Sum : 0;
        }

        /// <summary>
        /// Rewrites the stored score and refreshes the label.
        /// </summary>
        public void Tamper()
        {
            if (this.active == null)
            {
                return;
            }

            this.active.Tamper();
            this.RefreshLabel();
        }

        /// <summary>
        /// Checks whether the stored score still matches what the game wrote.
        /// </summary>
        /// <returns><c>true</c> when the score was not tampered with.</returns>
        public bool CheckIntegrity()
        {
            return this.active == null || this.active.CheckIntegrity();
        }

        /// <summary>
        /// Writes the current sum into <see cref="coinSumText"/>.
        /// </summary>
        private void RefreshLabel()
        {
            if (this.coinSumText != null && this.active != null)
            {
                this.coinSumText.text = this.active.Sum.ToString();
            }
        }
    }
}
