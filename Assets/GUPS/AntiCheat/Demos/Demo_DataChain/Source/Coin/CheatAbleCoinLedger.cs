// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_DataChain
{
    /// <summary>
    /// Coin score kept in a plain <see cref="int"/>, so the Tamper button can change the number the game uses.
    /// </summary>
    /// <seealso cref="ProtectedCoinLedger"/>
    /// <seealso cref="CoinManager"/>
    public class CheatAbleCoinLedger : MonoBehaviour, ICoinLedger
    {
        /// <summary>
        /// Plain point total.
        /// </summary>
        private int sum;

        /// <summary>
        /// How many values have been added. Used to tell an empty score from a real zero.
        /// </summary>
        private int entries;

        /// <inheritdoc/>
        public bool HasEntries => this.entries > 0;

        /// <inheritdoc/>
        public int Sum => this.sum;

        /// <inheritdoc/>
        public void Add(int value)
        {
            this.sum += value;
            this.entries++;

            if (this.sum < 0)
            {
                this.sum = 0;
            }
        }

        /// <inheritdoc/>
        public void Tamper()
        {
            this.sum = Random.Range(100, 200);
        }

        /// <inheritdoc/>
        public bool CheckIntegrity()
        {
            return true;
        }
    }
}
