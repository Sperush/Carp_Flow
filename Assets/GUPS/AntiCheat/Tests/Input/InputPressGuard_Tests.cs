#if ENABLE_INPUT_SYSTEM

// System
using System;
using System.Collections.Generic;

// Test
using NUnit.Framework;

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Input;

namespace GUPS.AntiCheat.Tests
{
    public class InputPressGuard_Tests
    {
        /// <summary>
        /// 10 presses per second -> one press every 100 ms.
        /// </summary>
        private const double Interval = 0.1;

        private static readonly InputId Button = InputId.MouseButton(0);

        [Test]
        public void Guard_First_Press_Fires_Immediately_Test()
        {
            // Arrange
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            // Act - Frame 1: nothing pressed.
            Assert.IsFalse(var_Guard.Update(var_History, 1.0, 1, Interval));
            Assert.IsFalse(var_Guard.IsDown(1));

            // Act - Frame 2: pressed.
            var_History.Record(1.016, 2);

            // Assert
            Assert.IsTrue(var_Guard.Update(var_History, 1.016, 2, Interval));
            Assert.IsTrue(var_Guard.IsDown(2));
            Assert.AreEqual(1, var_Guard.FireCount);
            Assert.IsFalse(var_Guard.IsPending);

            // Assert - Querying again in the same frame stays true but does not fire twice.
            Assert.IsFalse(var_Guard.Update(var_History, 1.016, 2, Interval));
            Assert.IsTrue(var_Guard.IsDown(2));
            Assert.AreEqual(1, var_Guard.FireCount);

            // Assert - Next frame it is down no more.
            Assert.IsFalse(var_Guard.Update(var_History, 1.032, 3, Interval));
            Assert.IsFalse(var_Guard.IsDown(3));
        }

        [Test]
        public void Guard_Too_Early_Press_Is_Delayed_Not_Lost_Test()
        {
            // Arrange
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            // Act - Press at t = 1.0 fires.
            var_History.Record(1.0, 1);
            Assert.IsTrue(var_Guard.Update(var_History, 1.0, 1, Interval));

            // Act - Press again after 50 ms: too early, kept pending.
            var_History.Record(1.05, 2);
            Assert.IsFalse(var_Guard.Update(var_History, 1.05, 2, Interval));
            Assert.IsFalse(var_Guard.IsDown(2));
            Assert.IsTrue(var_Guard.IsPending);
            Assert.AreEqual(0.05, var_Guard.GetRemainingCooldown(1.05, Interval), 1e-9);

            // Act - Next frame at 80 ms: still too early.
            Assert.IsFalse(var_Guard.Update(var_History, 1.08, 3, Interval));
            Assert.IsTrue(var_Guard.IsPending);

            // Act - Frame at 100 ms: the interval passed, the stored press fires now.
            Assert.IsTrue(var_Guard.Update(var_History, 1.1, 4, Interval));
            Assert.IsTrue(var_Guard.IsDown(4));
            Assert.IsFalse(var_Guard.IsPending);
            Assert.AreEqual(2, var_Guard.FireCount);
            Assert.AreEqual(0.0, var_Guard.GetRemainingCooldown(1.2, Interval), 1e-9);
        }

        [Test]
        public void Guard_Drop_Mode_Loses_Too_Early_Press_Test()
        {
            // Arrange - Early presses are dropped instead of kept.
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button) { KeepEarlyPresses = false };

            // Act - Press at t = 1.0 fires.
            var_History.Record(1.0, 1);
            Assert.IsTrue(var_Guard.Update(var_History, 1.0, 1, Interval));

            // Act - Press again after 50 ms: too early, dropped.
            var_History.Record(1.05, 2);
            Assert.IsFalse(var_Guard.Update(var_History, 1.05, 2, Interval));
            Assert.IsFalse(var_Guard.IsPending);

            // Assert - Nothing fires once the interval has passed, the press is gone.
            Assert.IsFalse(var_Guard.Update(var_History, 1.1, 4, Interval));
            Assert.IsFalse(var_Guard.Update(var_History, 1.5, 30, Interval));
            Assert.AreEqual(1, var_Guard.FireCount);

            // Act - A press after the interval fires as usual.
            var_History.Record(1.6, 36);
            Assert.IsTrue(var_Guard.Update(var_History, 1.6, 36, Interval));
            Assert.AreEqual(2, var_Guard.FireCount);
        }

        [Test]
        public void Guard_Drop_Mode_Never_Exceeds_Max_Rate_Test()
        {
            // Arrange - 60 fps, auto clicker at 100 clicks per second for 5 seconds, dropping early presses.
            InputPressGuard var_Guard = new InputPressGuard(Button) { KeepEarlyPresses = false };

            List<double> var_FireTimes = new List<double>();

            // Act
            int var_Fired = SimulateAutoClicker(var_Guard, 60.0, 100.0, 5.0, var_FireTimes);

            // Assert - At most 10 per second come through, and at least one per interval since presses never stop.
            Assert.LessOrEqual(var_Fired, 50);
            Assert.GreaterOrEqual(var_Fired, 25);

            for (int i = 1; i < var_FireTimes.Count; i++)
            {
                Assert.GreaterOrEqual(var_FireTimes[i] - var_FireTimes[i - 1], Interval - 1e-6);
            }
        }

        [Test]
        public void Guard_Presses_While_Pending_Are_Merged_Test()
        {
            // Arrange
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            var_History.Record(1.0, 1);
            Assert.IsTrue(var_Guard.Update(var_History, 1.0, 1, Interval));

            // Act - Five presses within the cooldown.
            for (int i = 1; i <= 5; i++)
            {
                var_History.Record(1.0 + i * 0.01, 1 + i);
                Assert.IsFalse(var_Guard.Update(var_History, 1.0 + i * 0.01, 1 + i, Interval));
            }

            // Act - Cooldown over: exactly one press fires ...
            Assert.IsTrue(var_Guard.Update(var_History, 1.1, 10, Interval));
            Assert.AreEqual(2, var_Guard.FireCount);

            // Assert - ... and nothing is left over.
            Assert.IsFalse(var_Guard.IsPending);
            Assert.IsFalse(var_Guard.Update(var_History, 1.2, 11, Interval));
            Assert.IsFalse(var_Guard.Update(var_History, 1.3, 12, Interval));
            Assert.AreEqual(2, var_Guard.FireCount);
        }

        /// <summary>
        /// Simulates a game at the given frame rate with an auto clicker pressing <paramref name="_ClicksPerSecond"/>
        /// times per second (sub-frame accurate). Returns the number of fired presses.
        /// </summary>
        private static int SimulateAutoClicker(InputPressGuard _Guard, double _FramesPerSecond, double _ClicksPerSecond, double _Seconds, List<double> _FireTimes = null)
        {
            InputPressHistory var_History = new InputPressHistory(Button);

            double var_FrameTime = 1.0 / _FramesPerSecond;
            double var_ClickTime = 1.0 / _ClicksPerSecond;

            int var_Frames = (int)Math.Round(_Seconds * _FramesPerSecond);

            double var_NextClick = 0.0;
            int var_Fired = 0;

            for (int var_Frame = 0; var_Frame < var_Frames; var_Frame++)
            {
                double var_Now = var_Frame * var_FrameTime;

                while (var_NextClick <= var_Now + 1e-9)
                {
                    var_History.Record(var_NextClick, var_Frame);
                    var_NextClick += var_ClickTime;
                }

                if (_Guard.Update(var_History, var_Now, var_Frame, Interval))
                {
                    var_Fired++;

                    _FireTimes?.Add(_Guard.LastFireTime);
                }
            }

            return var_Fired;
        }

        [Test]
        public void Guard_Auto_Clicker_Is_Limited_To_Max_Rate_Test()
        {
            // Arrange - 60 fps game, auto clicker at 100 clicks per second for 5 seconds.
            InputPressGuard var_Guard = new InputPressGuard(Button);

            List<double> var_FireTimes = new List<double>();

            // Act
            int var_Fired = SimulateAutoClicker(var_Guard, 60.0, 100.0, 5.0, var_FireTimes);

            // Assert - 500 raw clicks became exactly 10 per second.
            Assert.AreEqual(50, var_Fired);
            Assert.AreEqual(var_Fired, var_Guard.FireCount);

            // Assert - Fired presses are spaced exactly one interval apart.
            for (int i = 1; i < var_FireTimes.Count; i++)
            {
                Assert.AreEqual(Interval, var_FireTimes[i] - var_FireTimes[i - 1], 1e-6);
            }
        }

        [Test]
        public void Guard_Rate_Limit_Is_Frame_Rate_Independent_Test()
        {
            // Assert - 30, 60, 144 and 240 fps all let exactly 10 presses per second through.
            Assert.AreEqual(50, SimulateAutoClicker(new InputPressGuard(Button), 30.0, 100.0, 5.0));
            Assert.AreEqual(50, SimulateAutoClicker(new InputPressGuard(Button), 60.0, 100.0, 5.0));
            Assert.AreEqual(50, SimulateAutoClicker(new InputPressGuard(Button), 144.0, 100.0, 5.0));
            Assert.AreEqual(50, SimulateAutoClicker(new InputPressGuard(Button), 240.0, 100.0, 5.0));

            // Assert - Also for a slow auto clicker that is only slightly above the limit.
            Assert.AreEqual(50, SimulateAutoClicker(new InputPressGuard(Button), 60.0, 12.0, 5.0));
        }

        [Test]
        public void Guard_Never_Exceeds_Max_Rate_In_Any_Second_Test()
        {
            // Arrange - 60 fps, 1000 clicks per second for 10 seconds.
            InputPressGuard var_Guard = new InputPressGuard(Button);

            List<double> var_FireTimes = new List<double>();

            SimulateAutoClicker(var_Guard, 60.0, 1000.0, 10.0, var_FireTimes);

            // Assert - No one second span of fire times holds more than 10 presses.
            for (int i = 0; i < var_FireTimes.Count; i++)
            {
                int var_InSecond = 0;

                for (int j = i; j < var_FireTimes.Count && var_FireTimes[j] < var_FireTimes[i] + 1.0 - 1e-9; j++)
                {
                    var_InSecond++;
                }

                Assert.LessOrEqual(var_InSecond, 10);
            }
        }

        [Test]
        public void Guard_Human_Below_Limit_Loses_Nothing_Test()
        {
            // Arrange - A human clicking 8 times per second (every 125 ms) at 60 fps: below the limit of 10.
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            const double var_FrameTime = 1.0 / 60.0;

            int var_Fired = 0;
            int var_Clicks = 0;

            for (int var_Frame = 0; var_Frame < 180; var_Frame++)
            {
                double var_Now = var_Frame * var_FrameTime;

                if (var_Clicks < 20 && var_Now >= var_Clicks * 0.125)
                {
                    var_History.Record(var_Now, var_Frame);
                    var_Clicks++;
                }

                if (var_Guard.Update(var_History, var_Now, var_Frame, Interval))
                {
                    var_Fired++;
                }
            }

            // Assert - Every single click arrives.
            Assert.AreEqual(20, var_Clicks);
            Assert.AreEqual(20, var_Fired);
        }

        [Test]
        public void Guard_Human_Slightly_Above_Limit_Is_Delayed_Test()
        {
            // Arrange - Nine clicks every 90 ms (11 per second) at 60 fps.
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            const double var_FrameTime = 1.0 / 60.0;

            int var_Fired = 0;
            int var_Clicks = 0;

            for (int var_Frame = 0; var_Frame < 120; var_Frame++)
            {
                double var_Now = var_Frame * var_FrameTime;

                if (var_Clicks < 9 && var_Now >= var_Clicks * 0.09)
                {
                    var_History.Record(var_Now, var_Frame);
                    var_Clicks++;
                }

                if (var_Guard.Update(var_History, var_Now, var_Frame, Interval))
                {
                    var_Fired++;
                }
            }

            // Assert - The clicks are delayed onto the 100 ms grid; at most one is merged into a pending one.
            Assert.GreaterOrEqual(var_Fired, 8);
            Assert.LessOrEqual(var_Fired, 9);
        }

        [Test]
        public void Guard_Slow_Presses_Pass_Unchanged_Test()
        {
            // Arrange - One press every 0.5 seconds.
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            for (int i = 0; i < 10; i++)
            {
                double var_Now = i * 0.5;

                var_History.Record(var_Now, i);

                // Assert - Every press fires in the frame it was made.
                Assert.IsTrue(var_Guard.Update(var_History, var_Now, i, Interval));
                Assert.IsTrue(var_Guard.IsDown(i));
            }

            Assert.AreEqual(10, var_Guard.FireCount);
        }

        [Test]
        public void Guard_Zero_Interval_Disables_Limit_Test()
        {
            // Arrange
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            // Act - Presses one millisecond apart all fire.
            for (int i = 0; i < 20; i++)
            {
                var_History.Record(i * 0.001, i);

                Assert.IsTrue(var_Guard.Update(var_History, i * 0.001, i, 0.0));
            }

            Assert.AreEqual(20, var_Guard.FireCount);
        }

        [Test]
        public void Guard_Fixed_Step_Delivers_Exactly_Once_Test()
        {
            // Arrange
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            // Assert - Nothing before a press.
            Assert.IsFalse(var_Guard.IsDownFixed(0.00));

            // Act - Press fires in frame 1.
            var_History.Record(1.0, 1);
            Assert.IsTrue(var_Guard.Update(var_History, 1.0, 1, Interval));

            // Assert - First fixed step sees it, repeated queries within the same step stay true.
            Assert.IsTrue(var_Guard.IsDownFixed(1.00));
            Assert.IsTrue(var_Guard.IsDownFixed(1.00));

            // Assert - Next fixed step (still same frame) does not.
            Assert.IsFalse(var_Guard.IsDownFixed(1.02));
            Assert.IsFalse(var_Guard.IsDownFixed(1.02));

            // Assert - Neither does a later frame.
            Assert.IsFalse(var_Guard.Update(var_History, 1.016, 2, Interval));
            Assert.IsFalse(var_Guard.IsDownFixed(1.04));

            // Assert - Update loop still reports the original frame only.
            Assert.IsTrue(var_Guard.IsDown(1));
            Assert.IsFalse(var_Guard.IsDown(2));
        }

        [Test]
        public void Guard_Fixed_Step_Survives_Frames_Without_Fixed_Update_Test()
        {
            // Arrange - High frame rate: several frames pass between two fixed steps.
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            var_History.Record(1.000, 1);
            Assert.IsTrue(var_Guard.Update(var_History, 1.000, 1, Interval));

            // Act - Frames 2 and 3 run without a fixed step.
            Assert.IsFalse(var_Guard.Update(var_History, 1.004, 2, Interval));
            Assert.IsFalse(var_Guard.Update(var_History, 1.008, 3, Interval));

            // Assert - The fixed step in frame 4 still receives the press once.
            Assert.IsTrue(var_Guard.IsDownFixed(1.02));
            Assert.IsFalse(var_Guard.IsDownFixed(1.04));
        }

        [Test]
        public void Guard_Fixed_Step_Multiple_Steps_Per_Frame_Test()
        {
            // Arrange - Low frame rate: three fixed steps per frame, only the first one gets the press.
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            var_History.Record(1.0, 1);
            Assert.IsTrue(var_Guard.Update(var_History, 1.0, 1, Interval));

            int var_Delivered = 0;

            for (int i = 0; i < 3; i++)
            {
                if (var_Guard.IsDownFixed(1.0 + i * 0.02))
                {
                    var_Delivered++;
                }
            }

            // Assert
            Assert.AreEqual(1, var_Delivered);
        }

        [Test]
        public void Guard_Fixed_Step_New_Press_Rearms_Latch_Test()
        {
            // Arrange
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            var_History.Record(1.0, 1);
            var_Guard.Update(var_History, 1.0, 1, Interval);
            Assert.IsTrue(var_Guard.IsDownFixed(1.00));

            // Act - A second press fires later.
            var_History.Record(2.0, 60);
            Assert.IsTrue(var_Guard.Update(var_History, 2.0, 60, Interval));

            // Assert - Delivered once again.
            Assert.IsTrue(var_Guard.IsDownFixed(2.00));
            Assert.IsFalse(var_Guard.IsDownFixed(2.02));
        }

        [Test]
        public void Guard_Stale_Discards_Old_Presses_Test()
        {
            // Arrange - The consumer stops querying for a while (e.g. its script was disabled).
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            var_Guard.Update(var_History, 1.0, 1, Interval);

            // Act - Presses happen while nobody asks.
            var_History.Record(1.5, 30);
            var_History.Record(1.6, 36);
            var_History.Record(1.7, 42);

            // Act - Two seconds later the consumer queries again.
            Assert.IsFalse(var_Guard.Update(var_History, 3.7, 160, Interval));

            // Assert - Old presses did not fire retroactively.
            Assert.IsFalse(var_Guard.IsPending);
            Assert.AreEqual(0, var_Guard.FireCount);
        }

        [Test]
        public void Guard_Stale_Keeps_Press_Of_Current_Frame_Test()
        {
            // Arrange - First query ever happens in the very frame the press was made.
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            var_History.Record(0.5, 10);
            var_History.Record(5.0, 300);

            // Assert - The press of the current frame fires, the old one is dropped.
            Assert.IsTrue(var_Guard.Update(var_History, 5.0, 300, Interval));
            Assert.AreEqual(1, var_Guard.FireCount);
            Assert.IsFalse(var_Guard.IsPending);
        }

        [Test]
        public void Guard_Stale_Timeout_Is_Configurable_Test()
        {
            // Arrange
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button) { StaleTimeout = 10.0 };

            var_Guard.Update(var_History, 1.0, 1, Interval);

            var_History.Record(2.0, 60);

            // Act - Five seconds without a query is within the extended timeout: the press still fires.
            Assert.IsTrue(var_Guard.Update(var_History, 7.0, 400, Interval));
        }

        [Test]
        public void Guard_Null_History_Test()
        {
            // Arrange
            InputPressGuard var_Guard = new InputPressGuard(Button);

            // Assert - An input that was never pressed has no history yet.
            Assert.IsFalse(var_Guard.Update(null, 1.0, 1, Interval));
            Assert.IsFalse(var_Guard.IsDown(1));
            Assert.IsFalse(var_Guard.IsDownFixed(1.0));
        }

        [Test]
        public void Guard_Reset_Test()
        {
            // Arrange
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            var_History.Record(1.0, 1);
            var_Guard.Update(var_History, 1.0, 1, Interval);

            // Act
            var_Guard.Reset();

            // Assert
            Assert.AreEqual(0, var_Guard.FireCount);
            Assert.AreEqual(-1, var_Guard.LastFiredFrame);
            Assert.IsFalse(var_Guard.IsDown(1));
            Assert.IsFalse(var_Guard.IsDownFixed(1.0));
            Assert.IsFalse(var_Guard.IsPending);

            // Assert - After a reset the already recorded press is not replayed, but a new one fires.
            Assert.IsFalse(var_Guard.Update(var_History, 1.5, 30, Interval));

            var_History.Record(1.6, 36);
            Assert.IsTrue(var_Guard.Update(var_History, 1.6, 36, Interval));
        }

        [Test]
        public void Guard_Interval_Change_Applies_Immediately_Test()
        {
            // Arrange - Start with 10 per second, then allow 20 per second.
            InputPressHistory var_History = new InputPressHistory(Button);
            InputPressGuard var_Guard = new InputPressGuard(Button);

            var_History.Record(1.0, 1);
            Assert.IsTrue(var_Guard.Update(var_History, 1.0, 1, 0.1));

            var_History.Record(1.06, 4);
            Assert.IsFalse(var_Guard.Update(var_History, 1.06, 4, 0.1));

            // Act - With a 50 ms interval the pending press may fire now.
            Assert.IsTrue(var_Guard.Update(var_History, 1.06, 4, 0.05));
        }
    }
}

#endif
