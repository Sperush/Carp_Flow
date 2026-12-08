#if ENABLE_INPUT_SYSTEM

// System
using System.Collections.Generic;

// Test
using NUnit.Framework;

// Unity
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Input;

namespace GUPS.AntiCheat.Tests
{
    public class InputId_Tests
    {
        [Test]
        public void InputId_Key_Keyboard_Test()
        {
            // Arrange
            InputId var_Space = InputId.Key(Key.Space);

            // Assert
            Assert.AreEqual(EInputDeviceType.Keyboard, var_Space.Type);
            Assert.AreEqual((int)Key.Space, var_Space.Code);
            Assert.AreEqual(0, var_Space.DeviceId);
            Assert.IsFalse(var_Space.HasDevice);
            Assert.IsTrue(var_Space.IsValid);
            Assert.AreEqual(Key.Space, var_Space.ToKey());
            Assert.AreEqual("Keyboard/Space", var_Space.ToString());
        }

        [Test]
        public void InputId_MouseButton_Uses_Input_System_Enum_Test()
        {
            // Assert - Index overload follows the LowLevel.MouseButton values.
            Assert.AreEqual(InputId.MouseButton(MouseButton.Left), InputId.MouseButton(0));
            Assert.AreEqual(InputId.MouseButton(MouseButton.Right), InputId.MouseButton(1));
            Assert.AreEqual(InputId.MouseButton(MouseButton.Middle), InputId.MouseButton(2));
            Assert.AreEqual(InputId.MouseButton(MouseButton.Forward), InputId.MouseButton(3));
            Assert.AreEqual(InputId.MouseButton(MouseButton.Back), InputId.MouseButton(4));

            // Assert - Type, code and conversion.
            InputId var_Right = InputId.MouseButton(MouseButton.Right);

            Assert.AreEqual(EInputDeviceType.Mouse, var_Right.Type);
            Assert.AreEqual((int)MouseButton.Right, var_Right.Code);
            Assert.AreEqual(MouseButton.Right, var_Right.ToMouseButton());
        }

        [Test]
        public void InputId_GamepadButton_Test()
        {
            // Arrange
            InputId var_South = InputId.GamepadButton(GamepadButton.South);

            // Assert
            Assert.AreEqual(EInputDeviceType.Gamepad, var_South.Type);
            Assert.AreEqual((int)GamepadButton.South, var_South.Code);
            Assert.AreEqual(GamepadButton.South, var_South.ToGamepadButton());

            // Assert - Aliases of the same physical button share one id.
            Assert.AreEqual(var_South, InputId.GamepadButton(GamepadButton.A));
            Assert.AreEqual(var_South, InputId.GamepadButton(GamepadButton.Cross));
            Assert.AreNotEqual(var_South, InputId.GamepadButton(GamepadButton.North));
        }

        [Test]
        public void InputId_Device_Separates_Inputs_Test()
        {
            // Arrange - The same button on two gamepads.
            InputId var_First = InputId.GamepadButton(GamepadButton.South, 17);
            InputId var_Second = InputId.GamepadButton(GamepadButton.South, 23);
            InputId var_Any = InputId.GamepadButton(GamepadButton.South);

            // Assert - Different devices are different inputs.
            Assert.AreNotEqual(var_First, var_Second);
            Assert.IsTrue(var_First != var_Second);
            Assert.AreNotEqual(var_First, var_Any);

            // Assert - Same device is the same input, aliases included.
            Assert.AreEqual(var_First, InputId.GamepadButton(GamepadButton.A, 17));
            Assert.AreEqual(var_First.GetHashCode(), InputId.GamepadButton(GamepadButton.A, 17).GetHashCode());

            // Assert - Device is exposed.
            Assert.AreEqual(17, var_First.DeviceId);
            Assert.IsTrue(var_First.HasDevice);
            Assert.IsFalse(var_Any.HasDevice);
        }

        [Test]
        public void InputId_Null_Device_Means_No_Device_Test()
        {
            // Assert - Device overloads accept null and yield the device-less id.
            Assert.AreEqual(InputId.Key(Key.W), InputId.Key(Key.W, (Keyboard)null));
            Assert.AreEqual(InputId.MouseButton(MouseButton.Left), InputId.MouseButton(MouseButton.Left, (Mouse)null));
            Assert.AreEqual(InputId.GamepadButton(GamepadButton.East), InputId.GamepadButton(GamepadButton.East, (Gamepad)null));
            Assert.AreEqual(InputId.Touch(1), InputId.Touch(1, (Touchscreen)null));
        }

        [Test]
        public void InputId_None_Is_Invalid_Test()
        {
            // Assert
            Assert.IsFalse(InputId.None.IsValid);
            Assert.AreEqual(InputId.None, InputId.Key(Key.None));
            Assert.AreEqual(InputId.None, InputId.Key(Key.None, 42));
            Assert.AreEqual(Key.None, InputId.None.ToKey());
        }

        [Test]
        public void InputId_ToKey_Is_None_For_Other_Types_Test()
        {
            // Assert
            Assert.AreEqual(Key.None, InputId.MouseButton(MouseButton.Right).ToKey());
            Assert.AreEqual(Key.None, InputId.GamepadButton(GamepadButton.West).ToKey());
            Assert.AreEqual(Key.None, InputId.Touch(0).ToKey());
        }

        [Test]
        public void InputId_Equality_Ignores_Name_Test()
        {
            // Arrange
            InputId var_A = new InputId(EInputDeviceType.Keyboard, 32, 5, "a");
            InputId var_B = new InputId(EInputDeviceType.Keyboard, 32, 5, "b");
            InputId var_C = new InputId(EInputDeviceType.Mouse, 32, 5, "a");
            InputId var_D = new InputId(EInputDeviceType.Keyboard, 32, 6, "a");

            // Assert
            Assert.AreEqual(var_A, var_B);
            Assert.IsTrue(var_A == var_B);
            Assert.AreEqual(var_A.GetHashCode(), var_B.GetHashCode());
            Assert.AreNotEqual(var_A, var_C);
            Assert.IsTrue(var_A != var_C);
            Assert.AreNotEqual(var_A, var_D);
        }

        [Test]
        public void InputId_Action_Is_Stable_Per_Instance_Test()
        {
            // Arrange
            InputAction var_Jump = new InputAction("Jump", InputActionType.Button);
            InputAction var_Fire = new InputAction("Fire", InputActionType.Button);

            // Act
            InputId var_Action = InputId.Action(var_Jump);
            InputId var_ActionAgain = InputId.Action(var_Jump);
            InputId var_Other = InputId.Action(var_Fire);

            // Assert
            Assert.AreEqual(var_Action, var_ActionAgain);
            Assert.AreNotEqual(var_Action, var_Other);
            Assert.AreEqual(EInputDeviceType.InputAction, var_Action.Type);
            Assert.AreEqual(0, var_Action.DeviceId);
            Assert.AreEqual("InputAction/Jump", var_Action.ToString());
            Assert.AreEqual(InputId.None, InputId.Action((InputAction)null));
        }

        [Test]
        public void InputId_Action_Separates_Instantiated_Asset_Copies_Test()
        {
            // Arrange - PlayerInput hands every further player an instantiated copy of the asset; the copied actions
            // keep their ids, so ids alone would collapse the players.
            InputActionAsset var_Asset = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap var_Map = var_Asset.AddActionMap("Player");
            var_Map.AddAction("Jump", InputActionType.Button);

            InputActionAsset var_Copy = Object.Instantiate(var_Asset);

            try
            {
                InputAction var_First = var_Asset.FindAction("Jump");
                InputAction var_Second = var_Copy.FindAction("Jump");

                // Assert - Same action id, different instances, different inputs.
                Assert.AreEqual(var_First.id, var_Second.id);
                Assert.AreNotSame(var_First, var_Second);
                Assert.AreNotEqual(InputId.Action(var_First), InputId.Action(var_Second));
            }
            finally
            {
                Object.DestroyImmediate(var_Copy);
                Object.DestroyImmediate(var_Asset);
            }
        }

        [Test]
        public void InputId_Works_As_Dictionary_Key_Test()
        {
            // Arrange
            Dictionary<InputId, int> var_Map = new Dictionary<InputId, int>();

            var_Map[InputId.MouseButton(0)] = 1;
            var_Map[InputId.MouseButton(MouseButton.Left)] = 2;
            var_Map[InputId.Key(Key.Space)] = 3;
            var_Map[InputId.Key(Key.Space, 9)] = 4;

            // Assert - MouseButton(0) and MouseButton(Left) share one entry; Space with and without device do not.
            Assert.AreEqual(3, var_Map.Count);
            Assert.AreEqual(2, var_Map[InputId.MouseButton(0)]);
            Assert.AreEqual(3, var_Map[InputId.Key(Key.Space)]);
            Assert.AreEqual(4, var_Map[InputId.Key(Key.Space, 9)]);
        }

        [Test]
        public void InputId_ToString_Test()
        {
            // Assert
            Assert.AreEqual("Gamepad/" + GamepadButton.South, InputId.GamepadButton(GamepadButton.South).ToString());
            Assert.AreEqual("Gamepad/RightTrigger#17", InputId.GamepadButton(GamepadButton.RightTrigger, 17).ToString());
            Assert.AreEqual("Mouse/Left", InputId.MouseButton(MouseButton.Left).ToString());
            Assert.AreEqual("Mouse/Back#3", InputId.MouseButton(4, 3).ToString());
            Assert.AreEqual("Touch/1", InputId.Touch(1).ToString());
            Assert.AreEqual("Keyboard/A#2", InputId.Key(Key.A, 2).ToString());
        }
    }
}

#endif
