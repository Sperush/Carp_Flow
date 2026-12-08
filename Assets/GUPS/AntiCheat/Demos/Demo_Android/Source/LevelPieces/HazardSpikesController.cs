// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Spike hazard; kills the player on collision by triggering <see cref="PlayerController.StartPlayerDeath"/>.
	/// </summary>
	public class HazardSpikesController : LevelPiece 
	{
		private void OnCollisionEnter2D(Collision2D coll) 
		{
			if (coll.gameObject.name == "Player") 
			{
				PlayerController player = coll.gameObject.GetComponent<PlayerController>();
				player.StartPlayerDeath();
			}
		}
	}
}
