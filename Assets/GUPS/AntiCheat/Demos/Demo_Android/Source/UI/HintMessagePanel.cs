// Unity
using UnityEngine;
using UnityEngine.UI;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Hint tooltip shown while the player overlaps an <see cref="InteractiveSignController"/>.
	/// </summary>
	public class HintMessagePanel : MonoBehaviour 
	{
		/// <summary>
		/// Root GameObject toggled by <see cref="Show"/>/<see cref="Hide"/>.
		/// </summary>
		public GameObject Container;

		/// <summary>
		/// Label receiving the hint text.
		/// </summary>
		public Text MessageValue;

		private void Awake() {
			Container.SetActive(false);
		}

		/// <summary>
		/// Updates the hint text shown by the panel.
		/// </summary>
		/// <param name="message">The hint text.</param>
		public void SetMessage(string message) {
			MessageValue.text = message;
		}

		/// <summary>
		/// Activates the hint container.
		/// </summary>
		public void Show() {
			Container.SetActive(true);
		}

		/// <summary>
		/// Deactivates the hint container.
		/// </summary>
		public void Hide() {
			Container.SetActive(false);
		}
	}
}
