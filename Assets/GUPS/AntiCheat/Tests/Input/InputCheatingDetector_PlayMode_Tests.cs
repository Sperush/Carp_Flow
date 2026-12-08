#if ENABLE_INPUT_SYSTEM

// System
using System.Collections;
using System.Collections.Generic;

// Test
using NUnit.Framework;

// Unity
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Input;

// GUPS - AntiCheat
using GUPS.AntiCheat.Detector.Input;
using GUPS.AntiCheat.Monitor.Input;
using GUPS.AntiCheat.Protected.Input;

namespace GUPS.AntiCheat.Tests
{
    /// <summary>
    /// In-game tests of the InputMonitor + InputCheatingDetector pair registered at a real AntiCheat-Monitor: the
    /// default thresholds (10 / 30), detection of auto clickers, and that several controllers are judged separately.
    /// </summary>
    public class InputCheatingDetector_PlayMode_Tests : InputPlayModeFixture
    {
        [UnityTest]
        public IEnumerator Detector_Is_Registered_With_Default_Limits_Test()
        {
            // Act - Let the monitor start.
            yield return null;

            // Assert - Wired up like the prefab.
            Assert.AreSame(this.AntiCheat, AntiCheatMonitor.Instance);
            Assert.AreSame(this.Detector, AntiCheatMonitor.Instance.GetDetector<InputCheatingDetector>());
            Assert.AreSame(this.Monitor, this.Detector.Monitor);
            Assert.IsTrue(this.Monitor.IsStarted);
            Assert.IsTrue(this.Monitor.SubFrameAccurate);

            // Assert - The two limits of the protection.
            Assert.AreEqual(10u, this.Detector.MaxPressesPerSecond);
            Assert.AreEqual(30u, this.Detector.CheatingPressesPerSecond);
            Assert.AreEqual(EInputRateMode.Peak, this.Detector.RateMode);
            Assert.AreEqual(5f, this.Detector.ReportInterval);
            Assert.AreEqual(5f, this.Monitor.WindowSeconds);

            // Assert - ProtectedInput takes its limit from the detector.
            Assert.IsTrue(ProtectedInput.IsMonitored);
            Assert.AreSame(this.Detector, ProtectedInput.Detector);
            Assert.AreEqual(10u, ProtectedInput.MaxPressesPerSecond);
            Assert.AreEqual(0.1, ProtectedInput.MinPressInterval, 1e-9);
        }

        [UnityTest]
        public IEnumerator Monitor_Counts_Presses_Per_Device_With_Event_Times_Test()
        {
            Gamepad var_First = this.AddGamepad();
            Gamepad var_Second = this.AddGamepad();

            yield return null;

            // Act - Five presses 100 ms apart on the first, two on the second controller.
            yield return Burst(var_First, 5, 0.5);
            yield return Burst(var_Second, 2, 0.1);

            // Assert - Counted per device, the same button without a device is a different input.
            Assert.AreEqual(5, this.Monitor.GetPressCount(ButtonOf(var_First)));
            Assert.AreEqual(2, this.Monitor.GetPressCount(ButtonOf(var_Second)));
            Assert.AreEqual(0, this.Monitor.GetPressCount(InputId.GamepadButton(Button)));
            Assert.AreEqual(0, this.Monitor.GetPressCount(InputId.GamepadButton(GamepadButton.East, var_First)));

            // Assert - The recorded ids carry the device.
            InputStatus var_Status = this.Monitor.GetStatus(ButtonOf(var_First));

            Assert.AreEqual(var_First.deviceId, var_Status.Input.DeviceId);
            Assert.IsTrue(var_Status.SubFrameAccurate);
            Assert.AreEqual(5, var_Status.PressCount);
            Assert.AreEqual(5, var_Status.PeakPressesPerSecond);
            Assert.AreEqual(1f, var_Status.AveragePressesPerSecond, 0.0001f);

            // Assert - The event timestamps are kept: the five presses span 0.4 seconds although they arrived in one update.
            List<double> var_Times = new List<double>();

            this.Monitor.GetHistory(ButtonOf(var_First)).CopyTimestamps(var_Times);

            Assert.AreEqual(5, var_Times.Count);
            Assert.AreEqual(0.4, var_Times[4] - var_Times[0], 0.05);
            Assert.LessOrEqual(var_Status.LastPressTime, InputPressTracker.Now());
        }

        [UnityTest]
        public IEnumerator Detector_Flags_Auto_Clicker_At_30_Presses_Per_Second_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();
            InputId var_Input = ButtonOf(var_Gamepad);

            DetectionCollector var_Collector = this.Observe();

            int var_EventCount = 0;
            this.Detector.OnCheatingDetectionEvent.AddListener(_ => var_EventCount++);

            yield return null;

            // Act - Exactly the threshold: 30 presses within one second.
            yield return Burst(var_Gamepad, 30, 0.9);

            // Assert - Detected and flagged.
            Assert.IsTrue(this.Detector.PossibleCheatingDetected);
            Assert.IsTrue(this.Detector.IsFlagged(var_Input));
            Assert.IsTrue(ProtectedInput.IsFlaggedAsCheating(var_Input));
            Assert.AreEqual(1, this.Detector.FlaggedInputCount);
            Assert.AreEqual(var_Input, this.Detector.LastDetectedInput);
            Assert.AreEqual(var_Gamepad.deviceId, this.Detector.LastDetectedInput.DeviceId);
            Assert.GreaterOrEqual(this.Detector.LastDetectedPressesPerSecond, 30f);

            // Assert - Reported once, through observer and inspector event, with the configured limits.
            Assert.AreEqual(1, var_Collector.Count);
            Assert.AreEqual(1, var_EventCount);

            IInputCheatingDetectionStatus var_Detection = var_Collector.Last;

            Assert.AreEqual(var_Input, var_Detection.Input);
            Assert.GreaterOrEqual(var_Detection.PressesPerSecond, 30f);
            Assert.AreEqual(30u, var_Detection.CheatingPressesPerSecond);
            Assert.AreEqual(10u, var_Detection.MaxPressesPerSecond);
            Assert.AreEqual(EInputRateMode.Peak, var_Detection.RateMode);
            Assert.AreEqual(100u, var_Detection.ThreatRating);
            Assert.AreEqual(0.3f, var_Detection.PossibilityOfFalsePositive, 0.0001f);

            // Assert - The AntiCheat-Monitor raised its threat level.
            Assert.Greater(this.AntiCheat.ThreatLevel, 0f);
        }

        [UnityTest]
        public IEnumerator Detector_Does_Not_Flag_Below_Threshold_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();

            DetectionCollector var_Collector = this.Observe();

            yield return null;

            // Act - One press below the threshold within a second.
            yield return Burst(var_Gamepad, 29, 0.9);

            // Assert
            Assert.AreEqual(29, this.Monitor.GetPeakPressesPerSecond(ButtonOf(var_Gamepad)));
            Assert.IsFalse(this.Detector.PossibleCheatingDetected);
            Assert.IsFalse(this.Detector.IsFlagged(ButtonOf(var_Gamepad)));
            Assert.AreEqual(0, var_Collector.Count);
            Assert.AreEqual(0f, this.AntiCheat.ThreatLevel);
        }

        [UnityTest]
        public IEnumerator Detector_Ignores_Fast_Human_Clicking_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();

            DetectionCollector var_Collector = this.Observe();

            yield return null;

            // Act - A fast human: 8 presses per second, sustained for 3 seconds (24 presses, many above the guard limit).
            yield return Burst(var_Gamepad, 24, 3.0);

            // Assert - Far above the guarded rate but far below the cheating threshold: nothing is reported.
            Assert.AreEqual(24, this.Monitor.GetPressCount(ButtonOf(var_Gamepad)));
            Assert.AreEqual(8, this.Monitor.GetPeakPressesPerSecond(ButtonOf(var_Gamepad)));
            Assert.IsFalse(this.Detector.PossibleCheatingDetected);
            Assert.AreEqual(0, var_Collector.Count);
        }

        [UnityTest]
        public IEnumerator Detector_Judges_Controllers_Separately_Test()
        {
            // Arrange - Two players on their own controllers.
            Gamepad var_First = this.AddGamepad();
            Gamepad var_Second = this.AddGamepad();

            DetectionCollector var_Collector = this.Observe();

            yield return null;

            // Act - Both hammer the same button, 20 times each within the same second: 40 presses of "South" in total,
            // processed by one input update.
            yield return WaitForHistory(0.9);

            QueueBurst(var_First, 20, 0.9);
            QueueBurst(var_Second, 20, 0.9);

            yield return null;

            // Assert - Neither player reaches 30 on their own, so nobody is reported.
            Assert.AreEqual(20, this.Monitor.GetPeakPressesPerSecond(ButtonOf(var_First)));
            Assert.AreEqual(20, this.Monitor.GetPeakPressesPerSecond(ButtonOf(var_Second)));
            Assert.IsFalse(this.Detector.PossibleCheatingDetected);
            Assert.AreEqual(0, this.Detector.FlaggedInputCount);
            Assert.AreEqual(0, var_Collector.Count);

            // Act - Only the first player attaches an auto clicker (30 more presses, compressed into the time since
            // their last press - still at least 30 within one second).
            yield return Burst(var_First, 30, 0.9);

            // Assert - Only the first controller is flagged and reported.
            Assert.IsTrue(this.Detector.IsFlagged(ButtonOf(var_First)));
            Assert.IsFalse(this.Detector.IsFlagged(ButtonOf(var_Second)));
            Assert.AreEqual(1, this.Detector.FlaggedInputCount);
            Assert.AreEqual(1, var_Collector.Count);
            Assert.AreEqual(var_First.deviceId, var_Collector.Last.Input.DeviceId);
            Assert.AreEqual(Button, var_Collector.Last.Input.ToGamepadButton());
        }

        [UnityTest]
        public IEnumerator Detector_Reports_Once_Per_Report_Interval_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();

            DetectionCollector var_Collector = this.Observe();

            yield return null;

            // Act - The auto clicker keeps running: two bursts within the report interval (5 seconds).
            yield return Burst(var_Gamepad, 40, 0.9);
            yield return Burst(var_Gamepad, 40, 0.9);

            // Assert - Still flagged, but reported only once.
            Assert.IsTrue(this.Detector.IsFlagged(ButtonOf(var_Gamepad)));
            Assert.AreEqual(1, var_Collector.Count);

            // Act - Without a report interval every evaluation above the threshold is reported.
            this.Detector.ReportInterval = 0f;

            yield return Burst(var_Gamepad, 40, 0.9);

            // Assert
            Assert.AreEqual(2, var_Collector.Count);
        }

        [UnityTest]
        public IEnumerator Detector_Average_Rate_Mode_Needs_Sustained_Rate_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();

            this.Detector.RateMode = EInputRateMode.Average;

            yield return null;

            // Act - A one second burst of 40: peak 40, but averaged over the 5 second window only 8 per second.
            yield return Burst(var_Gamepad, 40, 0.9);

            // Assert
            Assert.AreEqual(40, this.Monitor.GetPeakPressesPerSecond(ButtonOf(var_Gamepad)));
            Assert.AreEqual(8f, this.Monitor.GetAveragePressesPerSecond(ButtonOf(var_Gamepad)), 0.0001f);
            Assert.IsFalse(this.Detector.IsFlagged(ButtonOf(var_Gamepad)));

            // Act - With a one second window the average equals the burst rate.
            this.Monitor.WindowSeconds = 1f;

            yield return Burst(var_Gamepad, 40, 0.9);

            // Assert
            Assert.IsTrue(this.Detector.IsFlagged(ButtonOf(var_Gamepad)));
            Assert.AreEqual(EInputRateMode.Average, this.Detector.RateMode);
        }

        [UnityTest]
        public IEnumerator Detector_Unflags_When_Rate_Drops_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();

            // Arrange - A short window, so the test does not have to wait 5 seconds.
            this.Monitor.WindowSeconds = 1f;

            yield return null;

            // Act
            yield return Burst(var_Gamepad, 40, 0.9);

            Assert.IsTrue(this.Detector.IsFlagged(ButtonOf(var_Gamepad)));

            // Act - The auto clicker stops; the presses leave the window.
            yield return WaitRealSeconds(1.2);
            yield return null;

            // Assert - Released, but the detection itself is remembered.
            Assert.IsFalse(this.Detector.IsFlagged(ButtonOf(var_Gamepad)));
            Assert.AreEqual(0, this.Detector.FlaggedInputCount);
            Assert.IsTrue(this.Detector.PossibleCheatingDetected);
        }

        [UnityTest]
        public IEnumerator Detector_Inactive_Does_Not_Report_Test()
        {
            Gamepad var_Gamepad = this.AddGamepad();

            DetectionCollector var_Collector = this.Observe();

            this.Detector.IsActive = false;

            yield return null;

            // Act
            yield return Burst(var_Gamepad, 40, 0.9);

            // Assert - The monitor still counts, the detector stays silent.
            Assert.AreEqual(40, this.Monitor.GetPressCount(ButtonOf(var_Gamepad)));
            Assert.IsFalse(this.Detector.PossibleCheatingDetected);
            Assert.IsFalse(this.Detector.IsFlagged(ButtonOf(var_Gamepad)));
            Assert.AreEqual(0, var_Collector.Count);
        }

        [UnityTest]
        public IEnumerator Detector_Judges_Action_Instances_Separately_Test()
        {
            // Arrange - Two players, each with their own copy of the actions bound to their own controller.
            Gamepad var_First = this.AddGamepad();
            Gamepad var_Second = this.AddGamepad();

            InputAction var_FirstAttack = this.CreateAttackAction(var_First);
            InputAction var_SecondAttack = this.CreateAttackAction(var_Second);

            yield return null;

            // Act - Player one uses an auto clicker.
            yield return Burst(var_First, 30, 0.9);

            // Assert - The action performed 30 times and is flagged, the other player's action is untouched.
            Assert.AreEqual(30, this.Monitor.GetPressCount(InputId.Action(var_FirstAttack)));
            Assert.AreEqual(0, this.Monitor.GetPressCount(InputId.Action(var_SecondAttack)));
            Assert.IsTrue(this.Detector.IsFlagged(InputId.Action(var_FirstAttack)));
            Assert.IsFalse(this.Detector.IsFlagged(InputId.Action(var_SecondAttack)));

            // Assert - The physical button of the first controller is flagged as well.
            Assert.IsTrue(this.Detector.IsFlagged(ButtonOf(var_First)));
            Assert.IsFalse(this.Detector.IsFlagged(ButtonOf(var_Second)));
            Assert.AreEqual(2, this.Detector.FlaggedInputCount);
        }
    }
}

#endif
