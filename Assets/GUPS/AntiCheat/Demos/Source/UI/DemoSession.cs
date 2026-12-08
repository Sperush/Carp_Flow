namespace GUPS.AntiCheat.Demo
{
    /// <summary>
    /// Choice made on <see cref="DemoIntroDialog"/> for the current play session.
    /// </summary>
    public static class DemoSession
    {
        /// <summary>
        /// <c>true</c> after the player continues with anti-cheat. Meaningful once <see cref="HasChosen"/> is <c>true</c>.
        /// </summary>
        public static bool WithAntiCheat { get; private set; }

        /// <summary>
        /// <c>true</c> after the player has pressed one of the intro buttons.
        /// </summary>
        public static bool HasChosen { get; private set; }

        /// <summary>
        /// Clears the choice when a new intro dialog opens.
        /// </summary>
        internal static void Clear()
        {
            WithAntiCheat = false;
            HasChosen = false;
        }

        /// <summary>
        /// Records the button the player pressed.
        /// </summary>
        /// <param name="withAntiCheat"><c>true</c> for With Anti-Cheat.</param>
        internal static void Choose(bool withAntiCheat)
        {
            WithAntiCheat = withAntiCheat;
            HasChosen = true;
        }
    }
}
