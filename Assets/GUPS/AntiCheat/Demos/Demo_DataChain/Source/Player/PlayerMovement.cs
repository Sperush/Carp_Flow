// Unity
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GUPS.AntiCheat.Demo.Demo_DataChain
{
    /// <summary>
    /// Keyboard player controller. A and D move, W jumps. Uses the Input System when it is enabled, and the same keys on the old Input Manager.
    /// </summary>
    public class PlayerMovement : MonoBehaviour
    {
        /// <summary>
        /// Maximum horizontal speed in units per second.
        /// </summary>
        public float MaxSpeed = 5.0f;

        /// <summary>
        /// Initial upward force applied on jump.
        /// </summary>
        public float MaxJumpForce = 15.0f;

        /// <summary>
        /// <c>true</c> while a jump is in progress.
        /// </summary>
        private bool isJumping = false;

        /// <summary>
        /// Remaining upward force, decayed each frame while jumping.
        /// </summary>
        private float currentJumpForce = 0.0f;

#if ENABLE_INPUT_SYSTEM
        /// <summary>
        /// Horizontal movement input action (A/D).
        /// </summary>
        private InputAction moveAction;

        /// <summary>
        /// Jump input action (W).
        /// </summary>
        private InputAction jumpAction;

        private void Awake()
        {
            this.moveAction = new InputAction("Move", InputActionType.Value);
            this.moveAction.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/a")
                .With("Positive", "<Keyboard>/d");

            this.jumpAction = new InputAction("Jump", InputActionType.Button);
            this.jumpAction.AddBinding("<Keyboard>/w");
        }

        private void OnEnable()
        {
            this.moveAction.Enable();
            this.jumpAction.Enable();
        }

        private void OnDisable()
        {
            this.moveAction.Disable();
            this.jumpAction.Disable();
        }
#endif

        private void Update()
        {
            float direction = this.ReadDirection();

            Vector3 movement = new Vector3(direction, 0, 0) * this.MaxSpeed * UnityEngine.Time.deltaTime;

            if (this.transform.position.x < -10.0f && direction < 0.0f)
            {
                movement = Vector3.zero;
            }
            else if (this.transform.position.x > 10.0f && direction > 0.0f)
            {
                movement = Vector3.zero;
            }

            if (!Physics.Raycast(this.transform.position + Vector3.up / 2f, movement, 0.65f) && !Physics.Raycast(this.transform.position - Vector3.up / 2f, movement, 0.65f))
            {
                this.transform.position += movement;
            }

            if (Physics.Raycast(this.transform.position, Vector3.down, out RaycastHit hit, 1.05f))
            {
                if (hit.collider.isTrigger)
                {
                    this.transform.position += Vector3.down * 8f * UnityEngine.Time.deltaTime;
                }
                else
                {
                    this.isJumping = false;
                }
            }
            else
            {
                this.transform.position += Vector3.down * 8f * UnityEngine.Time.deltaTime;
            }

            if (this.JumpPressed() && !this.isJumping)
            {
                if (Physics.Raycast(this.transform.position, Vector3.down, 1.1f))
                {
                    this.isJumping = true;
                    this.currentJumpForce = this.MaxJumpForce;
                }
            }

            if (this.isJumping)
            {
                this.currentJumpForce -= 8f * UnityEngine.Time.deltaTime;

                if (this.currentJumpForce < 0.0f)
                {
                    this.currentJumpForce = 0.0f;
                }

                this.transform.position += Vector3.up * this.currentJumpForce * UnityEngine.Time.deltaTime;
            }
        }

        /// <summary>
        /// Reads left and right from whichever input backend is active.
        /// </summary>
        private float ReadDirection()
        {
            float direction = 0.0f;

#if ENABLE_INPUT_SYSTEM
            direction += this.moveAction.ReadValue<float>();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            if (Input.GetKey(KeyCode.A))
            {
                direction -= 1.0f;
            }

            if (Input.GetKey(KeyCode.D))
            {
                direction += 1.0f;
            }
#endif

            return Mathf.Clamp(direction, -1.0f, 1.0f);
        }

        /// <summary>
        /// Returns true on the frame jump is pressed on any enabled input backend.
        /// </summary>
        private bool JumpPressed()
        {
            bool pressed = false;

#if ENABLE_INPUT_SYSTEM
            pressed |= this.jumpAction.WasPressedThisFrame();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            pressed |= Input.GetKeyDown(KeyCode.W);
#endif

            return pressed;
        }
    }
}
