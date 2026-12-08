// Unity
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace GUPS.AntiCheat.Demo
{
    /// <summary>
    /// Quits the demo when Escape is pressed. Uses the Input System when it is enabled, and the same key on the old Input Manager.
    /// </summary>
    public class DemoExit : MonoBehaviour
    {
#if ENABLE_INPUT_SYSTEM
        /// <summary>
        /// Escape key on the new Input System.
        /// </summary>
        private InputAction escapeAction;

        private void Awake()
        {
            this.escapeAction = new InputAction("Exit", InputActionType.Button);
            this.escapeAction.AddBinding("<Keyboard>/escape");
        }

        private void OnEnable()
        {
            this.escapeAction.Enable();
        }

        private void OnDisable()
        {
            this.escapeAction.Disable();
        }
#endif

        private void Update()
        {
            if (this.EscapePressed())
            {
                this.Quit();
            }
        }

        /// <summary>
        /// Returns true on the frame Escape is pressed on any enabled input backend.
        /// </summary>
        private bool EscapePressed()
        {
            bool pressed = false;

#if ENABLE_INPUT_SYSTEM
            pressed |= this.escapeAction.WasPressedThisFrame();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
            pressed |= Input.GetKeyDown(KeyCode.Escape);
#endif

            return pressed;
        }

        /// <summary>
        /// Leaves play mode in the editor. Closes the player in a build.
        /// </summary>
        private void Quit()
        {
#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
