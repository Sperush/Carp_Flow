#if ENABLE_INPUT_SYSTEM

// System
using System;
using System.Collections;

// Test
using NUnit.Framework;

// Unity
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Input;

// GUPS - AntiCheat
using GUPS.AntiCheat.Protected.Input;

namespace GUPS.AntiCheat.Tests
{
    /// <summary>
    /// In-game tests of <see cref="ProtectedInput"/> driven by a real InputMonitor / InputCheatingDetector: the
    /// default limit of 10 presses per second, delayed presses, and one rate limit per controller and action instance.
    /// </summary>
    public class ProtectedInput_PlayMode_Tests : InputPlayModeFixture
    {
        [UnityTest]
        public IEnumerator ProtectedInput_Takes_Limit_From_Detector_Test()
        {
            yield return null;

            // Assert - Default.
            Assert.IsTrue(ProtectedInput.IsMonitored);
            Assert.AreEqual(10u, ProtectedInput.MaxPressesPerSecond);
            Assert.AreEqual(0.1, ProtectedInput.MinPressInterval, 1e-9);

            // Act - Changed at runtime, e.g. per weapon.
            this.Detector.MaxPressesPerSecond = 5;

            // Assert
            Assert.AreEqual(5u, ProtectedInput.MaxPressesPerSecond);
            Assert.AreEqual(0.2, ProtectedInput.MinPressInterval, 1e-9);
        }

        [UnityTest]
        public IEnumerator ProtectedInput_First_Press_Fires_In_The_Frame_It_Arrives_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();

            yield return null;

            // Assert - Nothing pressed yet.
            Assert.IsFalse(ProtectedInput.GetGamepadButtonDown(Button, var_Gamepad));

            // Act
            yield return Press(var_Gamepad);

            // Assert - Fires in the frame the press was processed, stays true for the whole frame, the current-device
            // overload sees the same input.
            Assert.IsTrue(ProtectedInput.GetGamepadButtonDown(Button, var_Gamepad));
            Assert.IsTrue(ProtectedInput.GetGamepadButtonDown(Button, var_Gamepad));
            Assert.AreSame(var_Gamepad, Gamepad.current);
            Assert.IsTrue(ProtectedInput.GetGamepadButtonDown(Button));
            Assert.IsFalse(ProtectedInput.GetGamepadButtonDown(GamepadButton.East, var_Gamepad));
            Assert.AreEqual(1, ProtectedInput.GetPressCount(ButtonOf(var_Gamepad)));

            yield return null;

            // Assert - Down for one frame only.
            Assert.IsFalse(ProtectedInput.GetGamepadButtonDown(Button, var_Gamepad));
        }

        [UnityTest]
        public IEnumerator ProtectedInput_Too_Early_Press_Is_Delayed_Not_Lost_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();
            InputId var_Input = ButtonOf(var_Gamepad);

            // Arrange - One press per second, so editor frame times cannot reach the interval by accident.
            this.Detector.MaxPressesPerSecond = 1;

            yield return null;

            // Act - First press fires.
            yield return Press(var_Gamepad);

            Assert.IsTrue(ProtectedInput.GetGamepadButtonDown(Button, var_Gamepad));

            // Act - Second press too early: kept pending.
            yield return Press(var_Gamepad);

            Assert.IsFalse(ProtectedInput.GetGamepadButtonDown(Button, var_Gamepad));
            Assert.IsTrue(ProtectedInput.IsPending(var_Input));
            Assert.Greater(ProtectedInput.GetRemainingCooldown(var_Input), 0.0);
            Assert.LessOrEqual(ProtectedInput.GetRemainingCooldown(var_Input), 1.0);

            // Act - Keep asking every frame until the interval has passed.
            int var_Fired = 0;
            int var_FiredFrame = -1;

            double var_Start = InputPressTracker.Now();

            while (InputPressTracker.Now() - var_Start < 1.5)
            {
                yield return null;

                if (ProtectedInput.GetGamepadButtonDown(Button, var_Gamepad))
                {
                    var_Fired++;
                    var_FiredFrame = UnityEngine.Time.frameCount;
                }
            }

            // Assert - The delayed press fired exactly once and nothing is left pending.
            Assert.AreEqual(1, var_Fired);
            Assert.AreNotEqual(-1, var_FiredFrame);
            Assert.IsFalse(ProtectedInput.IsPending(var_Input));
            Assert.AreEqual(2, ProtectedInput.GetPressCount(var_Input));
        }

        [UnityTest]
        public IEnumerator ProtectedInput_Auto_Clicker_Is_Limited_To_Ten_Per_Second_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();
            InputId var_Input = ButtonOf(var_Gamepad);

            yield return null;

            // Act - An auto clicker presses twice every frame for one real second, the game asks every frame. The
            // presses queued in a frame are processed by the next frame's input update.
            int var_Frames = 0;
            int var_Fired = 0;
            int var_Raw = 0;

            double var_Start = InputPressTracker.Now();

            while (InputPressTracker.Now() - var_Start < 1.0)
            {
                QueuePress(var_Gamepad);
                QueuePress(var_Gamepad);

                var_Raw += 2;
                var_Frames++;

                if (ProtectedInput.GetGamepadButtonDown(Button, var_Gamepad))
                {
                    var_Fired++;
                }

                yield return null;
            }

            // Assert - Every raw press was seen by the monitor ...
            Assert.AreEqual(var_Raw, ProtectedInput.GetPressCount(var_Input));
            Assert.Greater(var_Raw, var_Fired);

            // Assert - ... but at most 10 per second came through (plus the one that fires immediately), independent
            // of the frame rate. With less than 10 frames the guard can fire at most once per frame.
            Assert.LessOrEqual(var_Fired, 11);
            Assert.GreaterOrEqual(var_Fired, Math.Min(var_Frames - 1, 9));
        }

        [UnityTest]
        public IEnumerator ProtectedInput_Guards_Each_Controller_Separately_Test()
        {
            // Arrange - Two players, one press per second to make the pending state deterministic.
            Gamepad var_First = this.AddGamepad();
            Gamepad var_Second = this.AddGamepad();

            this.Detector.MaxPressesPerSecond = 1;

            yield return null;

            // Act - Both press in the same frame.
            QueuePress(var_First);
            QueuePress(var_Second);

            yield return null;

            // Assert - Both fire; the second player is not throttled by the first.
            Assert.IsTrue(ProtectedInput.GetGamepadButtonDown(Button, var_First));
            Assert.IsTrue(ProtectedInput.GetGamepadButtonDown(Button, var_Second));

            // Act - Only the second player presses again (too early for them).
            yield return Press(var_Second);

            // Assert - Pending for the second, nothing for the first.
            Assert.IsFalse(ProtectedInput.GetGamepadButtonDown(Button, var_First));
            Assert.IsFalse(ProtectedInput.GetGamepadButtonDown(Button, var_Second));
            Assert.IsFalse(ProtectedInput.IsPending(ButtonOf(var_First)));
            Assert.IsTrue(ProtectedInput.IsPending(ButtonOf(var_Second)));

            // Assert - The device-less id is a different input and never pressed; the current-device overload follows
            // the controller that last produced input.
            Assert.AreEqual(0, ProtectedInput.GetPressCount(InputId.GamepadButton(Button)));
            Assert.AreSame(var_Second, Gamepad.current);
            Assert.AreEqual(2, ProtectedInput.GetPressCount(ButtonOf(var_Second)));
            Assert.AreEqual(1, ProtectedInput.GetPressCount(ButtonOf(var_First)));
        }

        [UnityTest]
        public IEnumerator ProtectedInput_Guards_Action_Instances_Separately_Test()
        {
            // Arrange - Two players with their own copy of the actions (like PlayerInput does).
            Gamepad var_First = this.AddGamepad();
            Gamepad var_Second = this.AddGamepad();

            InputAction var_FirstAttack = this.CreateAttackAction(var_First);
            InputAction var_SecondAttack = this.CreateAttackAction(var_Second);

            this.Detector.MaxPressesPerSecond = 1;

            yield return null;

            // Act - Player one attacks.
            yield return Press(var_First);

            // Assert - Only their action fires.
            Assert.IsTrue(ProtectedInput.WasPressedThisFrame(var_FirstAttack));
            Assert.IsFalse(ProtectedInput.WasPressedThisFrame(var_SecondAttack));

            // Act - Player two attacks right after.
            yield return Press(var_Second);

            // Assert - Not throttled by player one.
            Assert.IsTrue(ProtectedInput.WasPressedThisFrame(var_SecondAttack));
            Assert.IsFalse(ProtectedInput.WasPressedThisFrame(var_FirstAttack));

            // Act - Both attack again in the same frame, too early.
            QueuePress(var_First);
            QueuePress(var_Second);

            yield return null;

            // Assert - Each pending on their own guard.
            Assert.IsFalse(ProtectedInput.WasPressedThisFrame(var_FirstAttack));
            Assert.IsFalse(ProtectedInput.WasPressedThisFrame(var_SecondAttack));
            Assert.IsTrue(ProtectedInput.IsPending(InputId.Action(var_FirstAttack)));
            Assert.IsTrue(ProtectedInput.IsPending(InputId.Action(var_SecondAttack)));
            Assert.AreEqual(2, ProtectedInput.GetPressCount(InputId.Action(var_FirstAttack)));
            Assert.AreEqual(2, ProtectedInput.GetPressCount(InputId.Action(var_SecondAttack)));
        }

        [UnityTest]
        public IEnumerator ProtectedInput_OnPerformed_Is_Rate_Limited_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();

            InputAction var_Attack = this.CreateAttackAction(var_Gamepad);

            this.Detector.MaxPressesPerSecond = 1;

            yield return null;

            int var_Calls = 0;

            IDisposable var_Subscription = this.Track(ProtectedInput.OnPerformed(var_Attack, _ => var_Calls++));

            // Act - Two performs in one input update.
            QueuePress(var_Gamepad);
            QueuePress(var_Gamepad);

            yield return null;

            // Assert - Delivered once, the second waits.
            Assert.AreEqual(1, var_Calls);
            Assert.IsTrue(ProtectedInput.IsPending(InputId.Action(var_Attack)));

            // Act - Once the interval has passed the waiting perform is delivered after the next input update.
            yield return WaitRealSeconds(1.05);
            yield return null;

            // Assert
            Assert.AreEqual(2, var_Calls);
            Assert.IsFalse(ProtectedInput.IsPending(InputId.Action(var_Attack)));

            // Act - Unsubscribed callbacks are not invoked.
            var_Subscription.Dispose();

            yield return WaitRealSeconds(1.05);
            yield return Press(var_Gamepad);

            // Assert
            Assert.AreEqual(2, var_Calls);
        }

        [UnityTest]
        public IEnumerator ProtectedInput_Hold_Queries_Pass_Through_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();

            yield return null;

            // Act - Press and hold.
            InputSystem.QueueStateEvent(var_Gamepad, new GamepadState().WithButton(Button));

            yield return null;

            // Assert
            Assert.IsTrue(ProtectedInput.GetGamepadButton(Button, var_Gamepad));
            Assert.IsTrue(ProtectedInput.GetGamepadButton(Button));
            Assert.IsTrue(ProtectedInput.IsPressed(ButtonOf(var_Gamepad)));
            Assert.IsFalse(ProtectedInput.GetGamepadButton(GamepadButton.East, var_Gamepad));

            yield return null;

            // Assert - Still held the next frame (not a "down" query).
            Assert.IsTrue(ProtectedInput.GetGamepadButton(Button, var_Gamepad));

            // Act - Release.
            InputSystem.QueueStateEvent(var_Gamepad, new GamepadState());

            yield return null;

            // Assert
            Assert.IsFalse(ProtectedInput.GetGamepadButton(Button, var_Gamepad));
            Assert.IsFalse(ProtectedInput.IsPressed(ButtonOf(var_Gamepad)));
        }

        [UnityTest]
        public IEnumerator ProtectedInput_Without_Detector_Uses_Default_Limit_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();

            // Arrange - No anti cheat in the scene.
            this.DestroyAntiCheat();

            yield return null;

            // Assert - Falls back to the default, nothing is reported.
            Assert.IsFalse(ProtectedInput.IsMonitored);
            Assert.AreEqual(ProtectedInput.DefaultMaxPressesPerSecond, ProtectedInput.MaxPressesPerSecond);
            Assert.AreEqual(10u, ProtectedInput.MaxPressesPerSecond);

            // Act - The game polls (nothing pressed yet), which starts the internal tracker; then the player presses.
            Assert.IsFalse(ProtectedInput.GetGamepadButtonDown(Button, var_Gamepad));

            yield return Press(var_Gamepad);

            // Assert
            Assert.IsTrue(ProtectedInput.GetGamepadButtonDown(Button, var_Gamepad));
            Assert.AreEqual(1, ProtectedInput.GetPressCount(ButtonOf(var_Gamepad)));
            Assert.IsFalse(ProtectedInput.IsFlaggedAsCheating(ButtonOf(var_Gamepad)));
        }
    }
}

#endif
