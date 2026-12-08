// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Hint sign; raises <see cref="StartInteractionEvent"/> with <see cref="Message"/> while the player overlaps the trigger and <see cref="StopInteractionEvent"/> when they leave.
	/// </summary>
	public class InteractiveSignController : LevelPiece 
	{
		/// <summary>
		/// Hint text shown by the UI while the player stands near this sign.
		/// </summary>
		public string Message;

		/// <summary>
		/// Signature for <see cref="StartInteractionEvent"/>.
		/// </summary>
		/// <param name="message">The hint text to display.</param>
		public delegate void StartInteractionDelegate(string message);

		/// <summary>
		/// Raised when the player enters the sign's trigger.
		/// </summary>
		public static event StartInteractionDelegate StartInteractionEvent;

		/// <summary>
		/// Signature for <see cref="StopInteractionEvent"/>.
		/// </summary>
		public delegate void StopInteractionDelegate();

		/// <summary>
		/// Raised when the player leaves the sign's trigger.
		/// </summary>
		public static event StopInteractionDelegate StopInteractionEvent;

		private void OnTriggerEnter2D(Collider2D col) {
			if(StartInteractionEvent != null) {
				StartInteractionEvent(Message);
			}
		}

		private void OnTriggerExit2D(Collider2D col) {
			if(StopInteractionEvent != null) {
				StopInteractionEvent();
			}
		}
	}
}