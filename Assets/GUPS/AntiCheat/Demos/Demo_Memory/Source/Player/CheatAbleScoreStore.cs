// Unity
using UnityEngine;

// GUPS
using GUPS.AntiCheat.Demo;

namespace GUPS.AntiCheat.Demo.Demo_Protected
{
    /// <summary>
    /// Tracks the player's score with a plain <see cref="int"/>, so a memory editor can change the value the game uses.
    /// </summary>
    /// <seealso cref="ScoreManager"/>
    public class CheatAbleScoreStore : MonoBehaviour, IScoreStore
    {
        /// <summary>
        /// Plain score a memory editor can overwrite.
        /// </summary>
        private int score;

        /// <summary>
        /// UI text displaying the score.
        /// </summary>
        private UnityEngine.UI.Text scoreText;

        /// <inheritdoc/>
        public void Bind(UnityEngine.UI.Text scoreText)
        {
            this.scoreText = scoreText;
            this.RefreshScore();
        }

        /// <inheritdoc/>
        public void IncreaseScore()
        {
            this.score += 10;

            this.RefreshScore();
        }

        /// <inheritdoc/>
        public void DecreaseScore()
        {
            this.score -= 10;

            if (this.score < 0)
            {
                this.score = 0;
            }

            this.RefreshScore();
        }

        /// <inheritdoc/>
        public void RefreshScore()
        {
            if (this.scoreText != null)
            {
                this.scoreText.text = this.score.ToString();
            }
        }

        private void OnEnable()
        {
            UiPauseContinue.Resumed += this.RefreshScore;
        }

        private void OnDisable()
        {
            UiPauseContinue.Resumed -= this.RefreshScore;
        }
    }
}
