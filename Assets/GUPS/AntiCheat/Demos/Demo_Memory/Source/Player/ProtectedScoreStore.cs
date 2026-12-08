// Unity
using UnityEngine;

// GUPS
using GUPS.AntiCheat.Demo;
using GUPS.AntiCheat.Protected;

namespace GUPS.AntiCheat.Demo.Demo_Protected
{
    /// <summary>
    /// Tracks the player's score with a <see cref="ProtectedInt32"/>.
    /// </summary>
    /// <remarks>
    /// The game only reads and writes the protected value. A memory editor can still find the decoy, but that edit does not change the score. Reading the value lets the primitive detector notice the edit.
    /// </remarks>
    /// <seealso cref="ProtectedInt32"/>
    /// <seealso cref="ScoreManager"/>
    public class ProtectedScoreStore : MonoBehaviour, IScoreStore
    {
        /// <summary>
        /// Encrypted backing score.
        /// </summary>
        private ProtectedInt32 score = 0;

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
