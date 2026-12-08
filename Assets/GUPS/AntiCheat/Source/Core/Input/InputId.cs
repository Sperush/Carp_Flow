#if ENABLE_INPUT_SYSTEM

// System
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

// Unity
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace GUPS.AntiCheat.Core.Input
{
    /// <summary>
    /// Identifies a monitored / guarded input: a keyboard key, mouse button, gamepad button or touch slot of one
    /// device, or an <see cref="InputAction"/> instance.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Equality uses <see cref="Type"/>, <see cref="Code"/> and <see cref="DeviceId"/>; <see cref="Name"/> is for
    /// logging. Create ids through the factory methods.
    /// </para>
    /// <para>
    /// <see cref="DeviceId"/> is the <see cref="InputDevice.deviceId"/> of the device the input belongs to, so the same
    /// button on two gamepads yields two ids and is tracked and guarded separately. <c>0</c> means "no specific
    /// device"; the <see cref="InputSystemInputSource"/> always records with the device set.
    /// </para>
    /// <para>
    /// Actions are identified per instance, not per action id: <c>PlayerInput</c> hands every further player an
    /// instantiated copy of the asset whose actions keep their ids, so instance identity is what separates players.
    /// </para>
    /// </remarks>
    public readonly struct InputId : IEquatable<InputId>
    {
        // Fields
        #region Fields

        /// <summary>
        /// Gets the kind of input this id refers to.
        /// </summary>
        public EInputDeviceType Type { get; }

        /// <summary>
        /// Gets the type specific code (key, button, touch slot or action code).
        /// </summary>
        public int Code { get; }

        /// <summary>
        /// Gets the <see cref="InputDevice.deviceId"/> of the device, <c>0</c> if unspecified.
        /// </summary>
        public int DeviceId { get; }

        /// <summary>
        /// Gets an optional readable name (e.g. the action name). May be <c>null</c>.
        /// </summary>
        public String Name { get; }

        /// <summary>
        /// Gets whether the id refers to a valid input.
        /// </summary>
        public bool IsValid => this.Type != EInputDeviceType.Unknown;

        /// <summary>
        /// Gets whether the id refers to a specific device.
        /// </summary>
        public bool HasDevice => this.DeviceId != 0;

        #endregion

        // Constructor
        #region Constructor

        /// <summary>
        /// Creates an id without a specific device.
        /// </summary>
        /// <param name="_Type">The kind of input.</param>
        /// <param name="_Code">The type specific code.</param>
        public InputId(EInputDeviceType _Type, int _Code)
            : this(_Type, _Code, 0, null)
        {
        }

        /// <summary>
        /// Creates an id for a specific device.
        /// </summary>
        /// <param name="_Type">The kind of input.</param>
        /// <param name="_Code">The type specific code.</param>
        /// <param name="_DeviceId">The <see cref="InputDevice.deviceId"/>, <c>0</c> for none.</param>
        public InputId(EInputDeviceType _Type, int _Code, int _DeviceId)
            : this(_Type, _Code, _DeviceId, null)
        {
        }

        /// <summary>
        /// Creates an id for a specific device with a readable name.
        /// </summary>
        /// <param name="_Type">The kind of input.</param>
        /// <param name="_Code">The type specific code.</param>
        /// <param name="_DeviceId">The <see cref="InputDevice.deviceId"/>, <c>0</c> for none.</param>
        /// <param name="_Name">An optional readable name, ignored for equality.</param>
        public InputId(EInputDeviceType _Type, int _Code, int _DeviceId, String _Name)
        {
            this.Type = _Type;
            this.Code = _Code;
            this.DeviceId = _DeviceId;
            this.Name = _Name;
        }

        #endregion

        // Factory
        #region Factory

        /// <summary>
        /// The invalid / empty id.
        /// </summary>
        public static readonly InputId None = new InputId(EInputDeviceType.Unknown, 0);

        /// <summary>
        /// Returns the device id of a device, <c>0</c> for <c>null</c>.
        /// </summary>
        /// <param name="_Device">The device.</param>
        /// <returns>The device id.</returns>
        private static int IdOf(InputDevice _Device)
        {
            return _Device == null ? 0 : _Device.deviceId;
        }

        /// <summary>
        /// Creates an id for a keyboard key.
        /// </summary>
        /// <param name="_Key">The key.</param>
        /// <param name="_DeviceId">The keyboard's device id, <c>0</c> for none.</param>
        /// <returns>The key id, or <see cref="None"/> for <see cref="UnityEngine.InputSystem.Key.None"/>.</returns>
        public static InputId Key(Key _Key, int _DeviceId = 0)
        {
            if (_Key == UnityEngine.InputSystem.Key.None)
            {
                return None;
            }

            return new InputId(EInputDeviceType.Keyboard, (int)_Key, _DeviceId);
        }

        /// <summary>
        /// Creates an id for a key of the given keyboard.
        /// </summary>
        /// <param name="_Key">The key.</param>
        /// <param name="_Keyboard">The keyboard, <c>null</c> for no specific device.</param>
        /// <returns>The key id.</returns>
        public static InputId Key(Key _Key, Keyboard _Keyboard)
        {
            return Key(_Key, IdOf(_Keyboard));
        }

        /// <summary>
        /// Creates an id for a mouse button.
        /// </summary>
        /// <param name="_Button">The button.</param>
        /// <param name="_DeviceId">The mouse's device id, <c>0</c> for none.</param>
        /// <returns>The mouse button id.</returns>
        public static InputId MouseButton(MouseButton _Button, int _DeviceId = 0)
        {
            return new InputId(EInputDeviceType.Mouse, (int)_Button, _DeviceId);
        }

        /// <summary>
        /// Creates an id for a button of the given mouse.
        /// </summary>
        /// <param name="_Button">The button.</param>
        /// <param name="_Mouse">The mouse, <c>null</c> for no specific device.</param>
        /// <returns>The mouse button id.</returns>
        public static InputId MouseButton(MouseButton _Button, Mouse _Mouse)
        {
            return MouseButton(_Button, IdOf(_Mouse));
        }

        /// <summary>
        /// Creates an id for a mouse button by index, following <see cref="UnityEngine.InputSystem.LowLevel.MouseButton"/>
        /// (0 = left, 1 = right, 2 = middle, 3 = forward, 4 = back).
        /// </summary>
        /// <param name="_Button">The button index.</param>
        /// <param name="_DeviceId">The mouse's device id, <c>0</c> for none.</param>
        /// <returns>The mouse button id.</returns>
        public static InputId MouseButton(int _Button, int _DeviceId = 0)
        {
            return new InputId(EInputDeviceType.Mouse, _Button, _DeviceId);
        }

        /// <summary>
        /// Creates an id for a gamepad button. Aliases (<c>South</c> / <c>A</c> / <c>Cross</c>) share one id.
        /// </summary>
        /// <param name="_Button">The gamepad button.</param>
        /// <param name="_DeviceId">The gamepad's device id, <c>0</c> for none.</param>
        /// <returns>The gamepad button id.</returns>
        public static InputId GamepadButton(GamepadButton _Button, int _DeviceId = 0)
        {
            return new InputId(EInputDeviceType.Gamepad, (int)_Button, _DeviceId);
        }

        /// <summary>
        /// Creates an id for a button of the given gamepad.
        /// </summary>
        /// <param name="_Button">The gamepad button.</param>
        /// <param name="_Gamepad">The gamepad, <c>null</c> for no specific device.</param>
        /// <returns>The gamepad button id.</returns>
        public static InputId GamepadButton(GamepadButton _Button, Gamepad _Gamepad)
        {
            return GamepadButton(_Button, IdOf(_Gamepad));
        }

        /// <summary>
        /// Creates an id for a touch slot.
        /// </summary>
        /// <param name="_TouchIndex">The touch slot index (0 = first finger).</param>
        /// <param name="_DeviceId">The touchscreen's device id, <c>0</c> for none.</param>
        /// <returns>The touch id.</returns>
        public static InputId Touch(int _TouchIndex, int _DeviceId = 0)
        {
            return new InputId(EInputDeviceType.Touch, _TouchIndex, _DeviceId);
        }

        /// <summary>
        /// Creates an id for a touch slot of the given touchscreen.
        /// </summary>
        /// <param name="_TouchIndex">The touch slot index (0 = first finger).</param>
        /// <param name="_Touchscreen">The touchscreen, <c>null</c> for no specific device.</param>
        /// <returns>The touch id.</returns>
        public static InputId Touch(int _TouchIndex, Touchscreen _Touchscreen)
        {
            return Touch(_TouchIndex, IdOf(_Touchscreen));
        }

        /// <summary>
        /// Compares actions by reference, independent of any equality an action might define.
        /// </summary>
        private sealed class ActionReferenceComparer : IEqualityComparer<InputAction>
        {
            public static readonly ActionReferenceComparer Instance = new ActionReferenceComparer();

            public bool Equals(InputAction _Left, InputAction _Right)
            {
                return ReferenceEquals(_Left, _Right);
            }

            public int GetHashCode(InputAction _Action)
            {
                return RuntimeHelpers.GetHashCode(_Action);
            }
        }

        /// <summary>
        /// Lock guarding the action registry.
        /// </summary>
        private static readonly object registryLock = new object();

        /// <summary>
        /// Codes assigned to action instances, stable for the process lifetime.
        /// </summary>
        private static readonly Dictionary<InputAction, int> actionCodes = new Dictionary<InputAction, int>(ActionReferenceComparer.Instance);

        /// <summary>
        /// Forgets the registered action instances on runtime start (domain reload may be disabled).
        /// </summary>
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetActionRegistry()
        {
            lock (registryLock)
            {
                actionCodes.Clear();
            }
        }

        /// <summary>
        /// Creates an id for an <see cref="InputAction"/> instance; the same instance always yields the same input id,
        /// while per player copies of one action (see <c>PlayerInput</c>) yield different ids.
        /// </summary>
        /// <param name="_Action">The action.</param>
        /// <returns>The action id, or <see cref="None"/> if <paramref name="_Action"/> is <c>null</c>.</returns>
        public static InputId Action(InputAction _Action)
        {
            if (_Action == null)
            {
                return None;
            }

            lock (registryLock)
            {
                if (!actionCodes.TryGetValue(_Action, out int var_Code))
                {
                    var_Code = actionCodes.Count + 1;
                    actionCodes.Add(_Action, var_Code);
                }

                return new InputId(EInputDeviceType.InputAction, var_Code, 0, _Action.name);
            }
        }

        #endregion

        // Conversion
        #region Conversion

        /// <summary>
        /// Returns the key of a keyboard id, <see cref="UnityEngine.InputSystem.Key.None"/> for other ids.
        /// </summary>
        /// <returns>The key.</returns>
        public Key ToKey()
        {
            return this.Type == EInputDeviceType.Keyboard ? (Key)this.Code : UnityEngine.InputSystem.Key.None;
        }

        /// <summary>
        /// Returns the button of a mouse id. Only meaningful for <see cref="EInputDeviceType.Mouse"/>.
        /// </summary>
        /// <returns>The mouse button.</returns>
        public MouseButton ToMouseButton()
        {
            return (MouseButton)this.Code;
        }

        /// <summary>
        /// Returns the button of a gamepad id. Only meaningful for <see cref="EInputDeviceType.Gamepad"/>.
        /// </summary>
        /// <returns>The gamepad button.</returns>
        public GamepadButton ToGamepadButton()
        {
            return (GamepadButton)this.Code;
        }

        /// <summary>
        /// Returns e.g. <c>Keyboard/Space</c>, <c>Mouse/Left</c>, <c>Gamepad/South#17</c>, <c>Touch/0</c> or
        /// <c>InputAction/Jump</c>. The device id is appended with <c>#</c> if set.
        /// </summary>
        /// <returns>The readable representation.</returns>
        public override String ToString()
        {
            String var_Text;

            switch (this.Type)
            {
                case EInputDeviceType.Keyboard:
                    var_Text = "Keyboard/" + ((Key)this.Code).ToString();
                    break;
                case EInputDeviceType.Mouse:
                    var_Text = "Mouse/" + ((MouseButton)this.Code).ToString();
                    break;
                case EInputDeviceType.Gamepad:
                    var_Text = "Gamepad/" + ((GamepadButton)this.Code).ToString();
                    break;
                case EInputDeviceType.InputAction:
                    var_Text = "InputAction/" + (this.Name ?? this.Code.ToString());
                    break;
                default:
                    var_Text = this.Type.ToString() + "/" + this.Code.ToString();
                    break;
            }

            return this.DeviceId != 0 ? var_Text + "#" + this.DeviceId.ToString() : var_Text;
        }

        #endregion

        // Equality
        #region Equality

        /// <inheritdoc/>
        public bool Equals(InputId _Other)
        {
            return this.Type == _Other.Type && this.Code == _Other.Code && this.DeviceId == _Other.DeviceId;
        }

        /// <inheritdoc/>
        public override bool Equals(object _Obj)
        {
            return _Obj is InputId var_Other && this.Equals(var_Other);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                int var_Hash = (int)this.Type;

                var_Hash = (var_Hash * 397) ^ this.Code;
                var_Hash = (var_Hash * 397) ^ this.DeviceId;

                return var_Hash;
            }
        }

        /// <summary>
        /// Equality by type, code and device.
        /// </summary>
        public static bool operator ==(InputId _Left, InputId _Right)
        {
            return _Left.Equals(_Right);
        }

        /// <summary>
        /// Inequality by type, code and device.
        /// </summary>
        public static bool operator !=(InputId _Left, InputId _Right)
        {
            return !_Left.Equals(_Right);
        }

        #endregion
    }
}

#endif
