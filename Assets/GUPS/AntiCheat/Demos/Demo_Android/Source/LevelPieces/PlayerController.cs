// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Side-scrolling player character; reads input via <see cref="InputWrapper"/>, supports an optional double-jump, and raises <see cref="PlayerDeathEvent"/> when killed by a hazard or enemy.
	/// </summary>
	/// <seealso cref="InputWrapper"/>
	/// <seealso cref="DisableDoubleJumping"/>
	public class PlayerController : LevelPiece 
	{
		/// <summary>
		/// Maximum horizontal speed in units per second.
		/// </summary>
		public float MaxSpeed = 6f;

		/// <summary>
		/// Initial upward velocity applied on jump.
		/// </summary>
		public float JumpSpeed = 14f;

		/// <summary>
		/// Master switch toggled by <see cref="DisableDoubleJumping"/> to disable mid-air jumps as a cheating reaction.
		/// </summary>
		public static bool CanDoubleJump = true;

		/// <summary>
		/// Layers treated as ground for the ground-overlap test.
		/// </summary>
		public LayerMask WhatIsGround;

		/// <summary>
		/// Transform from which the ground-overlap circle is cast.
		/// </summary>
		public Transform GroundCheck;

		/// <summary>
		/// Signature for <see cref="PlayerDeathEvent"/>.
		/// </summary>
		public delegate void PlayerDeathDelegate();

		/// <summary>
		/// Raised once when the player dies.
		/// </summary>
		public static event PlayerDeathDelegate PlayerDeathEvent;

		private const float GROUND_CHECK_RADIUS = 0.02f;

		private bool _grounded = false;
		private bool _jumping = false;
		private bool _facingRight = true;
		private bool _doubleJump = true;
		private float _xVel;
		private float _yVel;
		private Collider2D _collider;
		private Rigidbody2D _groundRigidBody;
		private Animator _anim;
		private bool _playerDied = false;

		private void Awake () {
			_anim = GetComponent<Animator> ();
		}

		private void Update () {
			if (InputWrapper.Instance.GetUp ()) {
				_jumping = true;
			}
		}

		/// <summary>
		/// Marks the player as dead and raises <see cref="PlayerDeathEvent"/> exactly once.
		/// </summary>
		public void StartPlayerDeath() {
			Debug.Log("StartPlayerDeath called...");
			if(!_playerDied){
				_playerDied = true;
				if(PlayerDeathEvent != null) {
					PlayerDeathEvent();
				}

			}
		}

		private void FixedUpdate () {
			_xVel = GetComponent<Rigidbody2D>().linearVelocity.x;
			_yVel = GetComponent<Rigidbody2D>().linearVelocity.y;

			_grounded = IsGrounded ();

			if (_groundRigidBody != null && !_grounded) {
				_groundRigidBody = null;
			}
			// Process Horizontal
			if (InputWrapper.Instance.GetRight ()) {
				_xVel = 1 * MaxSpeed;
			} else if (InputWrapper.Instance.GetLeft ()) {
				_xVel = -1 * MaxSpeed;
			} else {
				_xVel = 0;
			}
			if ((_xVel > 0 && !_facingRight) || (_xVel < 0 && _facingRight)) {
				Flip ();
			}	
			_xVel += PlatformVelocity ().x;

			// Process Vertical
			if (_grounded) {
				_yVel = PlatformVelocity ().y - 0.01f; // maintain velocity of platform, with slight downward pressure to keep the collision.
				_doubleJump = true;
			}
			if (_jumping && _grounded) {
				_yVel = JumpSpeed;
			} else if (_jumping && _doubleJump && CanDoubleJump) {
				_yVel = JumpSpeed;
				_doubleJump = false;
			}
			_jumping = false;

			GetComponent<Rigidbody2D>().linearVelocity = new Vector2 (_xVel, _yVel);		
			UpdateAnimationParams();
		}

		private bool IsGrounded () {
			_collider = Physics2D.OverlapCircle (GroundCheck.position, GROUND_CHECK_RADIUS, WhatIsGround);
			if (_collider != null) {
				_groundRigidBody = _collider.gameObject.GetComponent<Rigidbody2D> ();
				return true;
			} else {
				return false;
			}
		}

		private Vector2 RelativeVelocity () {
			return GetComponent<Rigidbody2D>().linearVelocity - PlatformVelocity ();
		}

		private Vector2 PlatformVelocity () {
			return (_groundRigidBody == null) ? Vector2.zero : _groundRigidBody.linearVelocity;
		}

		private void Flip () {
			_facingRight = !_facingRight;
			Vector3 scale = transform.localScale;
			scale.x *= -1;
			transform.localScale = scale;
		}

		private void UpdateAnimationParams() {
			_anim.SetFloat ("HorizontalSpeed", Mathf.Abs (RelativeVelocity ().x));
			_anim.SetFloat ("VerticalSpeed", RelativeVelocity ().y);
			_anim.SetBool ("Ground", _grounded);
		}
	}
}
