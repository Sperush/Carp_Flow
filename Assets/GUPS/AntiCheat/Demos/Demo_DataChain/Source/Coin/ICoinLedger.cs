namespace GUPS.AntiCheat.Demo.Demo_DataChain
{
    /// <summary>
    /// Coin score attached to <see cref="CoinManager"/> after the intro dialog choice.
    /// </summary>
    public interface ICoinLedger
    {
        /// <summary>
        /// <c>true</c> after at least one coin value has been stored.
        /// </summary>
        bool HasEntries { get; }

        /// <summary>
        /// Current point total.
        /// </summary>
        int Sum { get; }

        /// <summary>
        /// Adds <paramref name="value"/> to the score.
        /// </summary>
        /// <param name="value">Points to add. Negative values subtract.</param>
        void Add(int value);

        /// <summary>
        /// Rewrites the stored score the way an outside edit would.
        /// </summary>
        void Tamper();

        /// <summary>
        /// Checks whether the stored score still matches what the game wrote.
        /// </summary>
        /// <returns><c>true</c> when the score was not tampered with.</returns>
        bool CheckIntegrity();
    }
}
