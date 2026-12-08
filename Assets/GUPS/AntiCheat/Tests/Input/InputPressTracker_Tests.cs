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
    public class InputPressTracker_Tests
    {
        /// <summary>
        /// Test source reporting a scripted set of presses on every poll.
        /// </summary>
        private sealed class FakeSource : IInputSource
        {
            public readonly List<InputId> PressesPerPoll = new List<InputId>();
            public readonly HashSet<InputId> Held = new HashSet<InputId>();

            public int AttachCount;
            public int PollCount;
            public bool Disposed;

            public bool SupportsSubFramePresses => false;

            public void Attach(IInputPressSink _Sink)
            {
                this.AttachCount++;
            }

            public void Poll(IInputPressSink _Sink)
            {
                this.PollCount++;

                foreach (InputId var_Input in this.PressesPerPoll)
                {
                    _Sink.RecordPress(var_Input);
                }
            }

            public bool IsPressed(InputId _Input)
            {
                return this.Held.Contains(_Input);
            }

            public void Dispose()
            {
                this.Disposed = true;
            }
        }

        [Test]
        public void Tracker_Window_Is_Clamped_Test()
        {
            // Arrange
            InputPressTracker var_Tracker = new InputPressTracker(0.0, null);

            // Assert
            Assert.AreEqual(InputPressTracker.MinWindowSeconds, var_Tracker.WindowSeconds);

            // Act
            var_Tracker.WindowSeconds = 7.5;

            // Assert
            Assert.AreEqual(7.5, var_Tracker.WindowSeconds);
            Assert.IsNull(var_Tracker.Source);
            Assert.IsFalse(var_Tracker.SupportsSubFramePresses);

            var_Tracker.Dispose();
        }

        [Test]
        public void Tracker_Records_Presses_Per_Input_Test()
        {
            // Arrange
            InputPressTracker var_Tracker = new InputPressTracker(5.0, null);

            InputId var_Left = InputId.MouseButton(0);
            InputId var_Space = InputId.Key(Key.Space);

            // Act
            var_Tracker.RecordPress(var_Left);
            var_Tracker.RecordPress(var_Left);
            var_Tracker.RecordPress(var_Space);

            // Assert - Counted separately per input.
            Assert.AreEqual(2, var_Tracker.GetPressCount(var_Left));
            Assert.AreEqual(1, var_Tracker.GetPressCount(var_Space));
            Assert.AreEqual(0, var_Tracker.GetPressCount(InputId.MouseButton(1)));

            Assert.AreEqual(2, var_Tracker.GetPeakPressesPerSecond(var_Left));
            Assert.AreEqual(2f / 5f, var_Tracker.GetAveragePressesPerSecond(var_Left), 0.0001f);

            Assert.IsNotNull(var_Tracker.GetHistory(var_Left));
            Assert.IsNull(var_Tracker.GetHistory(InputId.MouseButton(1)));
            Assert.AreEqual(2, var_Tracker.TrackedInputs.Count);

            var_Tracker.Dispose();
        }

        [Test]
        public void Tracker_Records_Presses_Per_Device_Test()
        {
            // Arrange
            InputPressTracker var_Tracker = new InputPressTracker(5.0, null);

            InputId var_First = InputId.GamepadButton(GamepadButton.South, 17);
            InputId var_Second = InputId.GamepadButton(GamepadButton.South, 23);

            // Act - Two players hammer the same button on their own controllers.
            var_Tracker.RecordPress(var_First);
            var_Tracker.RecordPress(var_First);
            var_Tracker.RecordPress(var_First);
            var_Tracker.RecordPress(var_Second);

            // Assert - Counted separately, not summed up.
            Assert.AreEqual(3, var_Tracker.GetPressCount(var_First));
            Assert.AreEqual(1, var_Tracker.GetPressCount(var_Second));
            Assert.AreEqual(0, var_Tracker.GetPressCount(InputId.GamepadButton(GamepadButton.South)));
            Assert.AreEqual(2, var_Tracker.TrackedInputs.Count);

            var_Tracker.Dispose();
        }

        [Test]
        public void Tracker_Records_Press_With_Given_Time_Test()
        {
            // Arrange
            InputPressTracker var_Tracker = new InputPressTracker(60.0, null);

            InputId var_Left = InputId.MouseButton(MouseButton.Left, 4);

            double var_Now = InputPressTracker.Now();

            // Act - Event times lie before the processing time.
            var_Tracker.RecordPress(var_Left, var_Now - 0.5);
            var_Tracker.RecordPress(var_Left, var_Now - 0.25);

            // Assert - The given time is kept.
            InputPressHistory var_History = var_Tracker.GetHistory(var_Left);

            Assert.IsNotNull(var_History);
            Assert.AreEqual(2, var_History.Count);
            Assert.AreEqual(var_Now - 0.25, var_History.LastPressTime, 0.0001);

            // Act - A time ahead of now is clamped to now.
            var_Tracker.RecordPress(var_Left, var_Now + 1000.0);

            // Assert
            Assert.LessOrEqual(var_History.LastPressTime, InputPressTracker.Now());
            Assert.AreEqual(3, var_History.Count);

            var_Tracker.Dispose();
        }

        [Test]
        public void Tracker_Ignores_Invalid_Input_Test()
        {
            // Arrange
            InputPressTracker var_Tracker = new InputPressTracker(5.0, null);

            // Act
            var_Tracker.RecordPress(InputId.None);

            // Assert
            Assert.AreEqual(0, var_Tracker.TrackedInputs.Count);

            var_Tracker.Dispose();
        }

        [Test]
        public void Tracker_Raises_PressRecorded_Test()
        {
            // Arrange
            InputPressTracker var_Tracker = new InputPressTracker(5.0, null);

            List<InputId> var_Notified = new List<InputId>();

            var_Tracker.PressRecorded += _History => var_Notified.Add(_History.Input);

            // Act
            var_Tracker.RecordPress(InputId.Key(Key.A));
            var_Tracker.RecordPress(InputId.Key(Key.B));
            var_Tracker.RecordPress(InputId.Key(Key.A));

            // Assert
            Assert.AreEqual(3, var_Notified.Count);
            Assert.AreEqual(InputId.Key(Key.A), var_Notified[0]);
            Assert.AreEqual(InputId.Key(Key.B), var_Notified[1]);
            Assert.AreEqual(InputId.Key(Key.A), var_Notified[2]);

            var_Tracker.Dispose();
        }

        [Test]
        public void Tracker_Polls_Source_Once_Per_Frame_Test()
        {
            // Arrange
            FakeSource var_Source = new FakeSource();

            var_Source.PressesPerPoll.Add(InputId.MouseButton(0));
            var_Source.PressesPerPoll.Add(InputId.Key(Key.Space));

            InputPressTracker var_Tracker = new InputPressTracker(5.0, var_Source);

            // Assert - Attached exactly once.
            Assert.AreEqual(1, var_Source.AttachCount);
            Assert.AreSame(var_Source, var_Tracker.Source);

            // Act - Several polls within the same engine frame.
            var_Tracker.Poll();
            var_Tracker.Poll();
            var_Tracker.Poll();

            // Assert - The source was polled once and each press recorded once.
            Assert.AreEqual(1, var_Source.PollCount);
            Assert.AreEqual(1, var_Tracker.GetPressCount(InputId.MouseButton(0)));
            Assert.AreEqual(1, var_Tracker.GetPressCount(InputId.Key(Key.Space)));
            Assert.AreEqual(Time.frameCount, var_Tracker.LastPolledFrame);

            var_Tracker.Dispose();
        }

        [Test]
        public void Tracker_IsPressed_Delegates_To_Source_Test()
        {
            // Arrange
            FakeSource var_Source = new FakeSource();

            var_Source.Held.Add(InputId.Key(Key.W));

            InputPressTracker var_Tracker = new InputPressTracker(5.0, var_Source);

            // Assert
            Assert.IsTrue(var_Tracker.IsPressed(InputId.Key(Key.W)));
            Assert.IsFalse(var_Tracker.IsPressed(InputId.Key(Key.S)));

            var_Tracker.Dispose();
        }

        [Test]
        public void Tracker_Without_Source_Is_Never_Pressed_Test()
        {
            // Arrange
            InputPressTracker var_Tracker = new InputPressTracker(5.0, null);

            // Assert
            Assert.IsFalse(var_Tracker.IsPressed(InputId.Key(Key.W)));

            var_Tracker.Dispose();
        }

        [Test]
        public void Tracker_Clear_Test()
        {
            // Arrange
            InputPressTracker var_Tracker = new InputPressTracker(5.0, null);

            var_Tracker.RecordPress(InputId.MouseButton(0));

            // Act
            var_Tracker.Clear();

            // Assert
            Assert.AreEqual(0, var_Tracker.GetPressCount(InputId.MouseButton(0)));
            Assert.AreEqual(0, var_Tracker.TrackedInputs.Count);

            var_Tracker.Dispose();
        }

        [Test]
        public void Tracker_Dispose_Releases_Source_Test()
        {
            // Arrange
            FakeSource var_Source = new FakeSource();
            InputPressTracker var_Tracker = new InputPressTracker(5.0, var_Source);

            var_Tracker.RecordPress(InputId.MouseButton(0));

            // Act
            var_Tracker.Dispose();

            // Assert
            Assert.IsTrue(var_Source.Disposed);
            Assert.IsNull(var_Tracker.Source);
            Assert.AreEqual(0, var_Tracker.TrackedInputs.Count);

            // Assert - A disposed tracker ignores further presses and polls.
            var_Tracker.RecordPress(InputId.MouseButton(0));
            var_Tracker.Poll();
            Assert.AreEqual(0, var_Tracker.TrackedInputs.Count);

            // Assert - Disposing twice is harmless.
            var_Tracker.Dispose();
        }
    }
}

#endif
