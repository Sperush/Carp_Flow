// Unity
using UnityEngine;
using UnityEngine.UI;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Level-complete overlay summarizing time, score, and treasures collected, with an optional next-level button.
	/// </summary>
	public class GoalMenuPanel : MonoBehaviour 
	{
		/// <summary>
		/// Label for the completion time.
		/// </summary>
		public Text TimeValue;

		/// <summary>
		/// Label for the final score.
		/// </summary>
		public Text ScoreValue;

		/// <summary>
		/// Label for the number of treasures collected.
		/// </summary>
		public Text TreasuresValue;

		/// <summary>
		/// Next-level button, hidden when no further levels exist.
		/// </summary>
		public GameObject NextButton;

		/// <summary>
		/// Writes a thousands-grouped score to <see cref="ScoreValue"/>.
		/// </summary>
		/// <param name="score">Final score.</param>
		public void SetScore(int score) {
			ScoreValue.text = score.ToString("#,##0");
		}

		/// <summary>
		/// Writes a formatted mm:ss time to <see cref="TimeValue"/>.
		/// </summary>
		/// <param name="seconds">Total seconds spent.</param>
		public void SetTime(int seconds) {
			TimeValue.text =  GameUtils.TimeFormat(seconds);
		}

		/// <summary>
		/// Writes the treasure count to <see cref="TreasuresValue"/>.
		/// </summary>
		/// <param name="totalTreasures">Number of treasures collected.</param>
		public void SetTreasures(int totalTreasures) {
			TreasuresValue.text = totalTreasures.ToString();
		}

		/// <summary>
		/// Shows or hides <see cref="NextButton"/>.
		/// </summary>
		/// <param name="enabled"><c>true</c> to show the next-level button.</param>
		public void EnableNext(bool enabled) {
			NextButton.SetActive(enabled);
		}
	}
}
