// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{	
	/// <summary>
	/// Level-end goal flag; raises <see cref="StartInteractionEvent"/> when the player reaches it, provided <see cref="IsInteractAble"/> is <c>true</c>.
	/// </summary>
	/// <seealso cref="DisableWinning"/>
	public class InteractiveGoalFlagController : LevelPiece 
	{
		/// <summary>
		/// Signature for <see cref="StartInteractionEvent"/>.
		/// </summary>
		public delegate void StartInteractionDelegate();

		/// <summary>
		/// Raised when the player touches the goal flag.
		/// </summary>
		public static event StartInteractionDelegate StartInteractionEvent;

		/// <summary>
		/// Master switch toggled by <see cref="DisableWinning"/> to deactivate level completion as a cheating reaction.
		/// </summary>
        public static bool IsInteractAble = true;

        private void OnTriggerEnter2D(Collider2D col) {
			if(StartInteractionEvent != null && col.gameObject.name == "Player" && IsInteractAble) {
				StartInteractionEvent();
			}
		}
	}
}
