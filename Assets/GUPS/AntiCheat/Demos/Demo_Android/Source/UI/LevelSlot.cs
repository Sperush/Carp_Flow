// Unity
using UnityEngine;
using UnityEngine.UI;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Single slot in the level-select grid; renders an enabled or disabled state and forwards clicks to a supplied callback.
	/// </summary>
	[RequireComponent(typeof(Button))]
	[RequireComponent(typeof(Image))]
	public class LevelSlot : MonoBehaviour 
	{
		/// <summary>
		/// Sprite used when the slot is unlocked.
		/// </summary>
		public Sprite OnStateSprite;

		/// <summary>
		/// Sprite used when the slot is locked.
		/// </summary>
		public Sprite OffStateSprite;

		/// <summary>
		/// Label showing the level number.
		/// </summary>
		public Text Label;

		private Button _button;
		private Image _image;

		private void Awake() {
			_button = GetComponent<Button> ();
			_image = GetComponent<Image> ();
		}

		/// <summary>
		/// Configures the slot for a level and wires up its click handler.
		/// </summary>
		/// <param name="isOn"><c>true</c> if the level is unlocked.</param>
		/// <param name="levelId">1-based level number shown on the label.</param>
		/// <param name="cb">Click callback receiving the level id.</param>
		public void Init(bool isOn, int levelId, System.Action<int> cb) {
			if(isOn) {
				_button.enabled = true;
				_image.sprite = OnStateSprite;
			} else {
				_button.enabled = false;
				_image.sprite = OffStateSprite;
				Label.color = Color.grey;
			}
			Label.text = levelId.ToString();

			if (cb != null) {
				_button.onClick.AddListener (() => {
					cb (levelId);
				});
			}
		}
	}

}
