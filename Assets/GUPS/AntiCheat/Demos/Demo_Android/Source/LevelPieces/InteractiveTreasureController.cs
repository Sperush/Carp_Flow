// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{	
	/// <summary>
	/// Hidden treasure pickup; raises <see cref="StartInteractionEvent"/> and self-destructs when the player enters its trigger.
	/// </summary>
	public class InteractiveTreasureController : LevelPiece 
	{
		/// <summary>
		/// Signature for <see cref="StartInteractionEvent"/>.
		/// </summary>
		public delegate void StartInteractionDelegate();

		/// <summary>
		/// Raised when the player collects the treasure.
		/// </summary>
		public static event StartInteractionDelegate StartInteractionEvent;
		
		private void OnTriggerEnter2D(Collider2D col) {
			if(StartInteractionEvent != null) {
				StartInteractionEvent();
			}
			Destroy (gameObject);
		}
	}
}