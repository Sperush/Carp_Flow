// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Collectible coin pickup; raises <see cref="StartInteractionEvent"/> and self-destructs when the player enters its trigger, provided <see cref="IsInteractAble"/> is <c>true</c>.
	/// </summary>
	/// <seealso cref="DisableCoinCollection"/>
	public class InteractiveCoinController : LevelPiece 
	{
		/// <summary>
		/// Signature for <see cref="StartInteractionEvent"/>.
		/// </summary>
		public delegate void StartInteractionDelegate();

		/// <summary>
		/// Raised when the player picks up a coin.
		/// </summary>
		public static event StartInteractionDelegate StartInteractionEvent;

		/// <summary>
		/// Master switch toggled by <see cref="DisableCoinCollection"/> to deactivate coin pickup as a cheating reaction.
		/// </summary>
		public static bool IsInteractAble = true;

		private void OnTriggerEnter2D(Collider2D col) {
			if(StartInteractionEvent != null && IsInteractAble) {
				StartInteractionEvent();
			}
			Destroy (gameObject);
		}
	}
}
