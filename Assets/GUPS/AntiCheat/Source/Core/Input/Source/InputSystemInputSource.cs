#if ENABLE_INPUT_SYSTEM

// System
using System;

// Unity
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace GUPS.AntiCheat.Core.Input
{
    /// <summary>
    /// <see cref="IInputSource"/> for the Input System package. Observes keyboard, mouse, gamepad and touch presses
    /// per device and performed button actions of any action map.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Keyboard, mouse and gamepad presses are read from the raw input events (<see cref="InputSystem.onEvent"/>) as
    /// released-to-pressed transitions and stamped with the event time, which is sub-frame accurate and frame rate
    /// independent. Every press carries the <see cref="InputDevice.deviceId"/>, so two gamepads are two inputs.
    /// Touchscreens use custom state handling and are sampled after every input update instead.
    /// </para>
    /// <para>
    /// Every <c>performed</c> of a <see cref="InputActionType.Button"/> action (<see cref="InputSystem.onActionChange"/>)
    /// is recorded as a press of <see cref="InputId.Action(InputAction)"/>. Value and pass-through actions perform on
    /// every value change and are not counted. Editor-only input updates are ignored.
    /// </para>
    /// </remarks>
    public sealed class InputSystemInputSource : IInputSource
    {
        // Tables
        #region Tables

        /// <summary>
        /// The monitored gamepad buttons, each once (no aliases).
        /// </summary>
        private static readonly GamepadButton[] gamepadButtons =
        {
            GamepadButton.South,
            GamepadButton.East,
            GamepadButton.West,
            GamepadButton.North,
            GamepadButton.LeftShoulder,
            GamepadButton.RightShoulder,
            GamepadButton.Select,
            GamepadButton.Start,
            GamepadButton.LeftStick,
            GamepadButton.RightStick,
            GamepadButton.DpadUp,
            GamepadButton.DpadDown,
            GamepadButton.DpadLeft,
            GamepadButton.DpadRight,
            GamepadButton.LeftTrigger,
            GamepadButton.RightTrigger
        };

        #endregion

        // Fields
        #region Fields

        /// <summary>
        /// The sink receiving press events.
        /// </summary>
        private IInputPressSink sink;

        /// <summary>
        /// The registered event callback.
        /// </summary>
        private Action<InputEventPtr, InputDevice> onEventCallback;

        /// <summary>
        /// The registered after-update callback.
        /// </summary>
        private Action onAfterUpdateCallback;

        /// <summary>
        /// The registered action change callback.
        /// </summary>
        private Action<object, InputActionChange> onActionChangeCallback;

        /// <summary>
        /// Whether a failure reading an event was logged already.
        /// </summary>
        private bool warnedEventFailure;

        #endregion

        // Source
        #region Source

        /// <inheritdoc/>
        public bool SupportsSubFramePresses => true;

        /// <inheritdoc/>
        public void Attach(IInputPressSink _Sink)
        {
            this.sink = _Sink;

            if (this.onEventCallback == null)
            {
                this.onEventCallback = this.OnEvent;
                this.onAfterUpdateCallback = this.OnAfterUpdate;
                this.onActionChangeCallback = this.OnActionChange;

                InputSystem.onEvent += this.onEventCallback;
                InputSystem.onAfterUpdate += this.onAfterUpdateCallback;
                InputSystem.onActionChange += this.onActionChangeCallback;
            }
        }

        /// <inheritdoc/>
        public void Poll(IInputPressSink _Sink)
        {
            // Event driven; presses arrive through the Input System callbacks.
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (this.onEventCallback != null)
            {
                InputSystem.onEvent -= this.onEventCallback;
                InputSystem.onAfterUpdate -= this.onAfterUpdateCallback;
                InputSystem.onActionChange -= this.onActionChangeCallback;

                this.onEventCallback = null;
                this.onAfterUpdateCallback = null;
                this.onActionChangeCallback = null;
            }

            this.sink = null;
        }

        #endregion

        // Events
        #region Events

        /// <summary>
        /// Returns whether the current input update is a game update (not editor).
        /// </summary>
        /// <returns><c>true</c> for dynamic, fixed and manual updates.</returns>
        private static bool IsGameUpdate()
        {
            InputUpdateType var_UpdateType = InputState.currentUpdateType;

            return var_UpdateType == InputUpdateType.Dynamic || var_UpdateType == InputUpdateType.Fixed || var_UpdateType == InputUpdateType.Manual;
        }

        /// <summary>
        /// Returns a usable press time: the given time, or the current input time if the given one is not set
        /// (event times can be unset or reset when entering play mode in the editor).
        /// </summary>
        /// <param name="_Time">The candidate time.</param>
        /// <returns>The press time.</returns>
        private static double SanitizeTime(double _Time)
        {
            return _Time > 0.0 ? _Time : InputState.currentTime;
        }

        /// <summary>
        /// Reports every button an incoming event transitions to pressed.
        /// </summary>
        /// <param name="_EventPtr">The event about to be applied.</param>
        /// <param name="_Device">The target device.</param>
        private void OnEvent(InputEventPtr _EventPtr, InputDevice _Device)
        {
            if (this.sink == null || _Device == null)
            {
                return;
            }

            // Editor input is not game input.
            if (InputState.currentUpdateType == InputUpdateType.Editor)
            {
                return;
            }

            FourCC var_Type = _EventPtr.type;

            if (var_Type != StateEvent.Type && var_Type != DeltaStateEvent.Type)
            {
                return;
            }

            // Devices with custom state handling (touchscreens) are sampled in OnAfterUpdate.
            if (_Device is Touchscreen || !(_Device is Keyboard || _Device is Mouse || _Device is Gamepad))
            {
                return;
            }

            // The Input System discards state events older than the device's last update (a device never goes back
            // in time), so they change no button and are no presses. Android keyboards are the exception it makes.
            if (_EventPtr.time < _Device.lastUpdateTime
#if UNITY_ANDROID
                && !(_Device is Keyboard)
#endif
                )
            {
                return;
            }

            try
            {
                double var_Time = SanitizeTime(_EventPtr.time);

                foreach (InputControl var_Control in _EventPtr.EnumerateChangedControls(_Device))
                {
                    ButtonControl var_Button = var_Control as ButtonControl;

                    if (var_Button == null)
                    {
                        continue;
                    }

                    // The event is not applied yet: current state is the previous state, the event carries the new one.
                    if (var_Button.isPressed)
                    {
                        continue;
                    }

                    if (!var_Button.ReadValueFromEvent(_EventPtr, out float var_Value) || !var_Button.IsValueConsideredPressed(var_Value))
                    {
                        continue;
                    }

                    InputId var_Input = Resolve(_Device, var_Button);

                    if (var_Input.IsValid)
                    {
                        this.sink.RecordPress(var_Input, var_Time);
                    }
                }
            }
            catch (Exception var_Exception)
            {
                // Never break input processing.
                if (!this.warnedEventFailure)
                {
                    this.warnedEventFailure = true;

                    UnityEngine.Debug.LogWarning("[GUPS][AntiCheat] InputSystemInputSource: Reading an input event failed, the presses of this event are not counted. " + var_Exception.Message);
                }
            }
        }

        /// <summary>
        /// Samples touchscreens after each game input update.
        /// </summary>
        private void OnAfterUpdate()
        {
            if (this.sink == null || !IsGameUpdate())
            {
                return;
            }

            ReadOnlyArray<InputDevice> var_Devices = InputSystem.devices;

            for (int i = 0; i < var_Devices.Count; i++)
            {
                if (var_Devices[i] is Touchscreen var_Touchscreen && var_Touchscreen.wasUpdatedThisFrame)
                {
                    this.SampleTouchscreen(var_Touchscreen);
                }
            }
        }

        /// <summary>
        /// Records every performed button action as a press. Raised before the action's own callbacks, so guarded
        /// callbacks already see it.
        /// </summary>
        /// <param name="_Object">The action or map.</param>
        /// <param name="_Change">The change.</param>
        private void OnActionChange(object _Object, InputActionChange _Change)
        {
            if (_Change != InputActionChange.ActionPerformed || this.sink == null)
            {
                return;
            }

            // Only button actions perform discretely.
            if (!(_Object is InputAction var_Action) || var_Action.type != InputActionType.Button)
            {
                return;
            }

            if (InputState.currentUpdateType == InputUpdateType.Editor)
            {
                return;
            }

            this.sink.RecordPress(InputId.Action(var_Action), InputState.currentTime);
        }

        #endregion

        // Sampling
        #region Sampling

        /// <summary>
        /// Reports the touches that began this update, stamped with the touch start time.
        /// </summary>
        /// <param name="_Touchscreen">The touchscreen.</param>
        private void SampleTouchscreen(Touchscreen _Touchscreen)
        {
            ReadOnlyArray<TouchControl> var_Touches = _Touchscreen.touches;

            for (int i = 0; i < var_Touches.Count; i++)
            {
                TouchControl var_Touch = var_Touches[i];

                if (var_Touch.press.wasPressedThisFrame)
                {
                    this.sink.RecordPress(InputId.Touch(i, _Touchscreen.deviceId), SanitizeTime(var_Touch.startTime.ReadValue()));
                }
            }
        }

        #endregion

        // Resolve
        #region Resolve

        /// <summary>
        /// Maps a button control of a device to its <see cref="InputId"/>.
        /// </summary>
        /// <param name="_Device">The device.</param>
        /// <param name="_Button">The control.</param>
        /// <returns>The id, or <see cref="InputId.None"/> if not monitored.</returns>
        private static InputId Resolve(InputDevice _Device, ButtonControl _Button)
        {
            if (_Device is Keyboard)
            {
                // Real keys only; skips "anyKey" and IME controls.
                if (_Button is KeyControl var_Key)
                {
                    return InputId.Key(var_Key.keyCode, _Device.deviceId);
                }

                return InputId.None;
            }

            if (_Device is Mouse var_Mouse)
            {
                if (_Button == var_Mouse.leftButton) return InputId.MouseButton(MouseButton.Left, var_Mouse);
                if (_Button == var_Mouse.rightButton) return InputId.MouseButton(MouseButton.Right, var_Mouse);
                if (_Button == var_Mouse.middleButton) return InputId.MouseButton(MouseButton.Middle, var_Mouse);
                if (_Button == var_Mouse.forwardButton) return InputId.MouseButton(MouseButton.Forward, var_Mouse);
                if (_Button == var_Mouse.backButton) return InputId.MouseButton(MouseButton.Back, var_Mouse);

                // Skips the synthetic "press" control.
                return InputId.None;
            }

            if (_Device is Gamepad var_Gamepad)
            {
                for (int i = 0; i < gamepadButtons.Length; i++)
                {
                    if (var_Gamepad[gamepadButtons[i]] == _Button)
                    {
                        return InputId.GamepadButton(gamepadButtons[i], var_Gamepad);
                    }
                }

                return InputId.None;
            }

            return InputId.None;
        }

        /// <summary>
        /// Returns the device of an id: the device with its <see cref="InputId.DeviceId"/>, or the current device
        /// of the type if none is set.
        /// </summary>
        /// <typeparam name="T">The device type.</typeparam>
        /// <param name="_Input">The input.</param>
        /// <param name="_Current">The current device of the type.</param>
        /// <returns>The device, or <c>null</c>.</returns>
        private static T ResolveDevice<T>(InputId _Input, T _Current) where T : InputDevice
        {
            if (!_Input.HasDevice)
            {
                return _Current;
            }

            return InputSystem.GetDeviceById(_Input.DeviceId) as T;
        }

        /// <summary>
        /// Resolves the button control of an <see cref="InputId"/>.
        /// </summary>
        /// <param name="_Input">The input.</param>
        /// <returns>The control, or <c>null</c>.</returns>
        private static ButtonControl ResolveControl(InputId _Input)
        {
            switch (_Input.Type)
            {
                case EInputDeviceType.Keyboard:
                    {
                        Keyboard var_Keyboard = ResolveDevice(_Input, Keyboard.current);

                        if (var_Keyboard == null)
                        {
                            return null;
                        }

                        Key var_Key = _Input.ToKey();

                        return var_Key == Key.None ? null : var_Keyboard[var_Key];
                    }

                case EInputDeviceType.Mouse:
                    {
                        Mouse var_Mouse = ResolveDevice(_Input, Mouse.current);

                        if (var_Mouse == null)
                        {
                            return null;
                        }

                        switch (_Input.ToMouseButton())
                        {
                            case MouseButton.Left: return var_Mouse.leftButton;
                            case MouseButton.Right: return var_Mouse.rightButton;
                            case MouseButton.Middle: return var_Mouse.middleButton;
                            case MouseButton.Forward: return var_Mouse.forwardButton;
                            case MouseButton.Back: return var_Mouse.backButton;
                            default: return null;
                        }
                    }

                case EInputDeviceType.Gamepad:
                    {
                        Gamepad var_Gamepad = ResolveDevice(_Input, Gamepad.current);

                        GamepadButton var_Button = _Input.ToGamepadButton();

                        // The indexer throws for unknown values.
                        if (var_Gamepad == null || Array.IndexOf(gamepadButtons, var_Button) < 0)
                        {
                            return null;
                        }

                        return var_Gamepad[var_Button];
                    }

                case EInputDeviceType.Touch:
                    {
                        Touchscreen var_Touchscreen = ResolveDevice(_Input, Touchscreen.current);

                        if (var_Touchscreen == null || _Input.Code < 0 || _Input.Code >= var_Touchscreen.touches.Count)
                        {
                            return null;
                        }

                        return var_Touchscreen.touches[_Input.Code].press;
                    }

                default:
                    return null;
            }
        }

        /// <inheritdoc/>
        public bool IsPressed(InputId _Input)
        {
            ButtonControl var_Control = ResolveControl(_Input);

            return var_Control != null && var_Control.isPressed;
        }

        #endregion
    }
}

#endif
