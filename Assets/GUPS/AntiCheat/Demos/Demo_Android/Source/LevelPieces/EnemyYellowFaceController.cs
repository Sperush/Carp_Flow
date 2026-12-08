// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Patrolling enemy that walks back and forth on a platform and kills the player on contact via <see cref="PlayerController.StartPlayerDeath"/>.
	/// </summary>
	public class EnemyYellowFaceController : LevelPiece 
	{
		/// <summary>
		/// Transform from which the ground-overlap circle is cast; the enemy flips when it falls off a ledge.
		/// </summary>
		public Transform GroundCheck;

		/// <summary>
		/// Layers treated as ground for the ledge check.
		/// </summary>
		public LayerMask WhatIsGround;

		/// <summary>
		/// Transform from which the obstacle-overlap circle is cast; the enemy flips when it bumps into something.
		/// </summary>
		public Transform ObstacleCheck;

		/// <summary>
		/// Layers treated as obstacles for the wall check.
		/// </summary>
		public LayerMask WhatIsObstacle;

		private const float VELOCITY = 2f;
		private const float GROUND_CHECK_RADIUS = 0.02f;
		private const float OBSTACLE_CHECK_RADIUS = 0.02f;

		private bool _facingRight = true;
		private Collider2D _groundCollider;
		private Collider2D _obstacleCollider;
		private Rigidbody2D _groundRigidBody;
		
		private void FixedUpdate () {
			_groundCollider = Physics2D.OverlapCircle (GroundCheck.position, GROUND_CHECK_RADIUS, WhatIsGround);
			_obstacleCollider = Physics2D.OverlapCircle (ObstacleCheck.position, OBSTACLE_CHECK_RADIUS, WhatIsObstacle);
			if (_groundCollider == null || _obstacleCollider != null) {
				Flip ();
			}
			GetComponent<Rigidbody2D>().linearVelocity = new Vector2 (VELOCITY * (_facingRight ? 1: -1), 0);
		}

		private void Flip () {
			_facingRight = !_facingRight;
			Vector3 scale = transform.localScale;
			scale.x *= -1;
			transform.localScale = scale;
		}

		private void OnCollisionEnter2D(Collision2D coll) {
			if (coll.gameObject.name == "Player") {
				PlayerController player = coll.gameObject.GetComponent<PlayerController>();
				player.StartPlayerDeath();
			}
		}

	}
}
