// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Protected
{
    /// <summary>
    /// Score storage attached to <see cref="ScoreManager"/> after the intro dialog choice.
    /// </summary>
    public interface IScoreStore
    {
        /// <summary>
        /// Receives the score label the host already references.
        /// </summary>
        /// <param name="scoreText">Label for the score.</param>
        void Bind(UnityEngine.UI.Text scoreText);

        /// <summary>
        /// Increases the score by 10 and refreshes the UI.
        /// </summary>
        void IncreaseScore();

        /// <summary>
        /// Decreases the score by 10, clamping at 0, and refreshes the UI.
        /// </summary>
        void DecreaseScore();

        /// <summary>
        /// Writes the current score into the label.
        /// </summary>
        void RefreshScore();
    }
}
