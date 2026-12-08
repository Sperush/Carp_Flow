// Unity
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GUPS.AntiCheat.Demo.Demo_Protected
{
    /// <summary>
    /// Horizontal-only player controller driven by A/D and arrow-key input, clamped to the play-field width.
    /// Uses the Input System when it is enabled, and the legacy Horizontal axis when the old Input Manager is enabled.
    /// </summary>
    public class PlayerMovement : MonoBehaviour
    {
        /// <summary>
        /// Horizontal speed in units per second.
        /// </summary>
        private float speed = 7.5f;

#if ENABLE_INPUT_SYSTEM
        /// <summary>
        /// Horizontal movement input action (A/D and arrow keys).
        /// </summary>
        private InputAction moveAction;

        private void Awake()
        {
            this.moveAction = new InputAction("Move", InputActionType.Value);
            this.moveAction.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/a")
                .With("Negative", "<Keyboard>/leftArrow")
                .With("Positive", "<Keyboard>/d")
                .With("Positive", "<Keyboard>/rightArrow");
        }

        private void OnEnable() => this.moveAction.Enable();
        private void OnDisable() => this.moveAction.Disable();
#endif

        /// <summary>
        /// Update the player movement by getting the horizontal input and moving the player to the left or right.
        /// </summary>
        private void Update()
        {
            float horizontal = this.ReadHorizontal();

            Vector3 direction = new Vector3(horizontal, 0.0f, 0.0f);

            Vector3 nextPosition = this.transform.position + direction * this.speed * Time.deltaTime;

            nextPosition.x = Mathf.Clamp(nextPosition.x, -8.5f, 8.5f);

            this.transform.position = nextPosition;
        }

        /// <summary>
        /// Reads horizontal input from whichever input backend is active. When both are active, either one can move the player.
        /// </summary>
        private float ReadHorizontal()
        {
            float horizontal = 0.0f;

#if ENABLE_INPUT_SYSTEM
            horizontal += this.moveAction.ReadValue<float>();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            horizontal += Input.GetAxis("Horizontal");
#endif

            return Mathf.Clamp(horizontal, -1.0f, 1.0f);
        }
    }
}
