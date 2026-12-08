// Unity
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GUPS.AntiCheat.Demo.Demo_Android
{
	/// <summary>
	/// Aggregates keyboard input and on-screen virtual buttons for <see cref="PlayerController"/>.
	/// Uses the Input System when it is enabled, and the same arrow and space keys on the old Input Manager.
	/// </summary>
	/// <seealso cref="VirtualInputPanel"/>
	public class InputWrapper : MonoBehaviour
	{
		private bool _virtualLeft = false;
		private bool _virtualRight = false;
		private bool _virtualUp = false;
		private bool _enabled = true;
		private static InputWrapper _instance;

#if ENABLE_INPUT_SYSTEM
		private InputAction rightAction;
		private InputAction leftAction;
		private InputAction jumpAction;
#endif

		/// <summary>
		/// Lazily-created singleton accessor; instantiates a new GameObject on first use.
		/// </summary>
		public static InputWrapper Instance
		{
			get
			{
				if (_instance == null)
				{
					GameObject go = new GameObject("InputWrapper");
					go.AddComponent<InputWrapper>();
				}
				return _instance;
			}
		}

		private void Awake()
		{
			_instance = this;

#if ENABLE_INPUT_SYSTEM
			this.rightAction = new InputAction("Right", InputActionType.Button);
			this.rightAction.AddBinding("<Keyboard>/rightArrow");

			this.leftAction = new InputAction("Left", InputActionType.Button);
			this.leftAction.AddBinding("<Keyboard>/leftArrow");

			this.jumpAction = new InputAction("Jump", InputActionType.Button);
			this.jumpAction.AddBinding("<Keyboard>/space");
#endif
		}

#if ENABLE_INPUT_SYSTEM
		private void OnEnable()
		{
			this.rightAction.Enable();
			this.leftAction.Enable();
			this.jumpAction.Enable();
		}

		private void OnDisable()
		{
			this.rightAction.Disable();
			this.leftAction.Disable();
			this.jumpAction.Disable();
		}
#endif

		/// <summary>
		/// Enables or disables input gathering; disabling also clears any held virtual buttons.
		/// </summary>
		/// <param name="enabled"><c>true</c> to enable input; <c>false</c> to ignore it.</param>
		public void EnableInput(bool enabled)
		{
			_enabled = enabled;
			Reset();
		}

		/// <summary>
		/// Clears all virtual button states.
		/// </summary>
		public void Reset()
		{
			_virtualLeft = false;
			_virtualRight = false;
			_virtualUp = false;
		}

		/// <summary>
		/// Virtual left button state driven by <see cref="VirtualInputPanel"/>.
		/// </summary>
		public bool VirtualLeft
		{
			get { return _virtualLeft; }
			set { _virtualLeft = value; }
		}

		/// <summary>
		/// Virtual right button state driven by <see cref="VirtualInputPanel"/>.
		/// </summary>
		public bool VirtualRight
		{
			get { return _virtualRight; }
			set { _virtualRight = value; }
		}

		/// <summary>
		/// Virtual jump button state driven by <see cref="VirtualInputPanel"/>; auto-released after <see cref="GetUp"/> is consumed.
		/// </summary>
		public bool VirtualUp
		{
			get { return _virtualUp; }
			set { _virtualUp = value; }
		}

		/// <summary>
		/// Returns <c>true</c> while right is held by the keyboard or virtual button.
		/// </summary>
		public bool GetRight()
		{
			return _enabled && (this.KeyboardRight() || _virtualRight);
		}

		/// <summary>
		/// Returns <c>true</c> while left is held by the keyboard or virtual button.
		/// </summary>
		public bool GetLeft()
		{
			return _enabled && (this.KeyboardLeft() || _virtualLeft);
		}

		/// <summary>
		/// Returns <c>true</c> exactly once on the frame the jump button is pressed (keyboard or virtual). The virtual button is auto-released to mimic edge-triggered behavior.
		/// </summary>
		public bool GetUp()
		{
			bool result = _enabled && (this.KeyboardJump() || _virtualUp);
			_virtualUp = false;
			return result;
		}

		/// <summary>
		/// Returns true while the right arrow is held on any enabled input backend.
		/// </summary>
		private bool KeyboardRight()
		{
			bool held = false;

#if ENABLE_INPUT_SYSTEM
			held |= this.rightAction.IsPressed();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
			held |= Input.GetKey(KeyCode.RightArrow);
#endif

			return held;
		}

		/// <summary>
		/// Returns true while the left arrow is held on any enabled input backend.
		/// </summary>
		private bool KeyboardLeft()
		{
			bool held = false;

#if ENABLE_INPUT_SYSTEM
			held |= this.leftAction.IsPressed();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
			held |= Input.GetKey(KeyCode.LeftArrow);
#endif

			return held;
		}

		/// <summary>
		/// Returns true on the frame space is pressed on any enabled input backend.
		/// </summary>
		private bool KeyboardJump()
		{
			bool pressed = false;

#if ENABLE_INPUT_SYSTEM
			pressed |= this.jumpAction.WasPressedThisFrame();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER || !ENABLE_INPUT_SYSTEM
			pressed |= Input.GetKeyDown(KeyCode.Space);
#endif

			return pressed;
		}
	}
}
