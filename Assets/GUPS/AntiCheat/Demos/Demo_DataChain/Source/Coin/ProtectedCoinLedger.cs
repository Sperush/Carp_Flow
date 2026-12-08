// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_DataChain
{
    /// <summary>
    /// Coin score kept in a <see cref="SummedDataChain"/>. Rewriting a chain value does not change the sum the game uses.
    /// </summary>
    /// <seealso cref="CheatAbleCoinLedger"/>
    /// <seealso cref="CoinManager"/>
    public class ProtectedCoinLedger : MonoBehaviour, ICoinLedger
    {
        /// <summary>
        /// Protected chain of collected coin values.
        /// </summary>
        private SummedDataChain coins = new SummedDataChain();

        /// <inheritdoc/>
        public bool HasEntries => this.coins.Chain != null && this.coins.Chain.Count > 0;

        /// <inheritdoc/>
        public int Sum => this.coins.Sum;

        /// <inheritdoc/>
        public void Add(int value)
        {
            this.coins.Add(value);

            if (this.coins.HasIntegrity)
            {
                return;
            }

            int kept = this.coins.Sum;
            this.coins = new SummedDataChain();
            this.coins.Add(kept);
        }

        /// <inheritdoc/>
        public void Tamper()
        {
            if (this.coins.Chain.Last != null)
            {
                this.coins.Chain.Last.Value = Random.Range(100, 200);
            }
        }

        /// <inheritdoc/>
        public bool CheckIntegrity()
        {
            return this.coins.CheckIntegrity();
        }
    }
}
