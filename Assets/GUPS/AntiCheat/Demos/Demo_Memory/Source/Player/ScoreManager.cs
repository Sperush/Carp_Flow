// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Protected
{
    /// <summary>
    /// Scene host for the score. After <see cref="DemoSession.HasChosen"/>, adds either <see cref="ProtectedScoreStore"/> or <see cref="CheatAbleScoreStore"/> and forwards calls to it.
    /// </summary>
    /// <seealso cref="ProtectedScoreStore"/>
    /// <seealso cref="CheatAbleScoreStore"/>
    /// <seealso cref="DemoSession"/>
    public class ScoreManager : MonoBehaviour
    {
        /// <summary>
        /// UI text displaying the score.
        /// </summary>
        public UnityEngine.UI.Text scoreText;

        /// <summary>
        /// Store added once the player leaves the intro dialog.
        /// </summary>
        private IScoreStore active;

        private void LateUpdate()
        {
            if (this.active != null || !DemoSession.HasChosen)
            {
                return;
            }

            if (DemoSession.WithAntiCheat)
            {
                this.active = this.gameObject.AddComponent<ProtectedScoreStore>();
            }
            else
            {
                this.active = this.gameObject.AddComponent<CheatAbleScoreStore>();
            }

            this.active.Bind(this.scoreText);
        }

        /// <summary>
        /// Increases the score by 10 and refreshes the UI.
        /// </summary>
        public void IncreaseScore()
        {
            if (this.active != null)
            {
                this.active.IncreaseScore();
            }
        }

        /// <summary>
        /// Decreases the score by 10, clamping at 0, and refreshes the UI.
        /// </summary>
        public void DecreaseScore()
        {
            if (this.active != null)
            {
                this.active.DecreaseScore();
            }
        }
    }
}
