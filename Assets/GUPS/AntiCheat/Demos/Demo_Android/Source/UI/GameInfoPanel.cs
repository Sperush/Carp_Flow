// Unity
using UnityEngine;
using UnityEngine.UI;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// In-game HUD displaying remaining lives, score, and time.
	/// </summary>
	public class GameInfoPanel : MonoBehaviour 
	{
		/// <summary>
		/// Label for the remaining lives count.
		/// </summary>
		public Text LivesValue;

		/// <summary>
		/// Label for the current score.
		/// </summary>
		public Text ScoreValue;

		/// <summary>
		/// Label for the remaining time.
		/// </summary>
		public Text TimeValue;

		/// <summary>
		/// Writes the lives count to <see cref="LivesValue"/>.
		/// </summary>
		/// <param name="lives">Remaining lives.</param>
		public void SetLives(int lives) {
			LivesValue.text = lives.ToString();
		}

		/// <summary>
		/// Writes a thousands-grouped score to <see cref="ScoreValue"/>.
		/// </summary>
		/// <param name="score">Current score.</param>
		public void SetScore(int score) {
			ScoreValue.text = score.ToString("#,##0");
		}

		/// <summary>
		/// Writes a formatted mm:ss time to <see cref="TimeValue"/>.
		/// </summary>
		/// <param name="seconds">Remaining seconds.</param>
		public void SetTime(int seconds) {
			TimeValue.text =  GameUtils.TimeFormat(seconds);
		}
	}
}