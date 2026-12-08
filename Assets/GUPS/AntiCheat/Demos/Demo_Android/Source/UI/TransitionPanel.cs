// Unity
using UnityEngine;
using UnityEngine.UI;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Full-screen transition overlay showing either the level intro or the game-over screen.
	/// </summary>
	public class TransitionPanel : MonoBehaviour 
	{
		/// <summary>
		/// Container shown during the level-start transition.
		/// </summary>
		public GameObject IntroContainer;

		/// <summary>
		/// Container shown during the game-over transition.
		/// </summary>
		public GameObject GameOverContainer;

		/// <summary>
		/// Label receiving the level number (e.g. "Level 3").
		/// </summary>
		public Text LevelValue;

		/// <summary>
		/// Label receiving the quoted level name.
		/// </summary>
		public Text LevelNameValue;

		/// <summary>
		/// Label receiving the remaining lives count.
		/// </summary>
		public Text LivesValue;

		/// <summary>
		/// Shows or hides <see cref="IntroContainer"/>.
		/// </summary>
		/// <param name="enabled"><c>true</c> to show the intro container.</param>
		public void DisplayIntro(bool enabled) {
			IntroContainer.SetActive (enabled);
		}

		/// <summary>
		/// Shows or hides <see cref="GameOverContainer"/>.
		/// </summary>
		/// <param name="enabled"><c>true</c> to show the game-over container.</param>
		public void DisplayGameOver(bool enabled) {
			GameOverContainer.SetActive (enabled);
		}

		/// <summary>
		/// Populates the intro labels.
		/// </summary>
		/// <param name="levelId">1-based level number.</param>
		/// <param name="levelName">Display name of the level.</param>
		/// <param name="lives">Remaining lives.</param>
		public void SetIntro(int levelId, string levelName, int lives) {
			LevelValue.text = "Level " + levelId;
			LevelNameValue.text = "\"" + levelName + "\"";
			LivesValue.text = lives.ToString();
		}
	}
}
