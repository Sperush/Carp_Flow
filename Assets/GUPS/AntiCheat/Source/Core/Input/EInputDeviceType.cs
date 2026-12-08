#if ENABLE_INPUT_SYSTEM

namespace GUPS.AntiCheat.Core.Input
{
    /// <summary>
    /// The kind of input an <see cref="InputId"/> refers to. Inputs are monitored and guarded per type, code and
    /// device.
    /// </summary>
    public enum EInputDeviceType : byte
    {
        /// <summary>
        /// Unknown or unset input type.
        /// </summary>
        Unknown = 0,

        /// <summary>
        /// A keyboard key. The code is the <see cref="UnityEngine.InputSystem.Key"/> of the key.
        /// </summary>
        Keyboard = 1,

        /// <summary>
        /// A mouse button. The code is a <see cref="UnityEngine.InputSystem.LowLevel.MouseButton"/> value.
        /// </summary>
        Mouse = 2,

        /// <summary>
        /// A gamepad button. The code is a <see cref="UnityEngine.InputSystem.LowLevel.GamepadButton"/> value.
        /// </summary>
        Gamepad = 3,

        /// <summary>
        /// A touch. The code is the touch slot index (0 = first finger, ...).
        /// </summary>
        Touch = 4,

        /// <summary>
        /// An <c>InputAction</c>. The code is a process-wide id assigned to the action instance.
        /// </summary>
        InputAction = 5
    }
}

#endif
