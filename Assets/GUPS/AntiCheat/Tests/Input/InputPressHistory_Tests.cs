#if ENABLE_INPUT_SYSTEM

// System
using System.Collections.Generic;

// Test
using NUnit.Framework;

// Unity
using UnityEngine;

// GUPS - AntiCheat - Core
using GUPS.AntiCheat.Core.Input;

namespace GUPS.AntiCheat.Tests
{
    public class InputPressHistory_Tests
    {
        private static InputPressHistory NewHistory()
        {
            return new InputPressHistory(InputId.MouseButton(0));
        }

        [Test]
        public void History_Empty_Test()
        {
            // Arrange
            InputPressHistory var_History = NewHistory();

            // Assert
            Assert.AreEqual(0, var_History.Count);
            Assert.AreEqual(0, var_History.TotalPressCount);
            Assert.AreEqual(0, var_History.GetPressCount(10.0, 5.0));
            Assert.AreEqual(0, var_History.GetPeakPressesPerSecond(10.0, 5.0));
            Assert.AreEqual(0f, var_History.GetAveragePressesPerSecond(10.0, 5.0));
            Assert.AreEqual(-1, var_History.LastPressFrame);
            Assert.IsTrue(double.IsNegativeInfinity(var_History.LastPressTime));
        }

        [Test]
        public void History_Record_And_Count_Test()
        {
            // Arrange
            InputPressHistory var_History = NewHistory();

            // Act
            var_History.Record(1.0, 1);
            var_History.Record(1.5, 2);
            var_History.Record(2.0, 3);

            // Assert
            Assert.AreEqual(3, var_History.Count);
            Assert.AreEqual(3, var_History.TotalPressCount);
            Assert.AreEqual(2.0, var_History.LastPressTime);
            Assert.AreEqual(3, var_History.LastPressFrame);
            Assert.AreEqual(3, var_History.GetPressCount(2.0, 5.0));
        }

        [Test]
        public void History_Prune_Drops_Old_Presses_Test()
        {
            // Arrange
            InputPressHistory var_History = NewHistory();

            for (int i = 0; i < 10; i++)
            {
                var_History.Record(i, i);
            }

            // Act - Window of 5 seconds at t = 9 keeps presses at t >= 4.
            int var_Remaining = var_History.Prune(9.0, 5.0);

            // Assert
            Assert.AreEqual(6, var_Remaining);
            Assert.AreEqual(6, var_History.Count);

            // Assert - Total count is not affected by pruning.
            Assert.AreEqual(10, var_History.TotalPressCount);

            // Act - Everything leaves the window.
            Assert.AreEqual(0, var_History.Prune(100.0, 5.0));
        }

        [Test]
        public void History_Average_Test()
        {
            // Arrange
            InputPressHistory var_History = NewHistory();

            for (int i = 0; i < 25; i++)
            {
                var_History.Record(i * 0.2, i);
            }

            // Assert - 25 presses within 5 seconds -> 5 per second.
            Assert.AreEqual(5f, var_History.GetAveragePressesPerSecond(4.8, 5.0), 0.0001f);
        }

        [Test]
        public void History_Peak_Detects_Burst_Test()
        {
            // Arrange - A slow clicker (1 per second) followed by a burst of 40 presses within 0.5 seconds.
            InputPressHistory var_History = NewHistory();

            for (int i = 0; i < 4; i++)
            {
                var_History.Record(i, i);
            }

            for (int i = 0; i < 40; i++)
            {
                var_History.Record(4.0 + i * 0.0125, 100 + i);
            }

            // Assert - Average is diluted by the window ...
            Assert.AreEqual(44f / 5f, var_History.GetAveragePressesPerSecond(4.5, 5.0), 0.0001f);

            // Assert - ... but the peak exposes the burst.
            Assert.AreEqual(40, var_History.GetPeakPressesPerSecond(4.5, 5.0));
        }

        [Test]
        public void History_Peak_Sliding_Span_Test()
        {
            // Arrange - Presses at 0.0, 0.6, 0.9, 1.4, 1.8: the best one second span [0.6, 1.6) holds three.
            InputPressHistory var_History = NewHistory();

            var_History.Record(0.0, 1);
            var_History.Record(0.6, 2);
            var_History.Record(0.9, 3);
            var_History.Record(1.4, 4);
            var_History.Record(1.8, 5);

            // Assert
            Assert.AreEqual(3, var_History.GetPeakPressesPerSecond(2.0, 5.0));
            Assert.AreEqual(2, var_History.GetPeakPressesWithin(2.0, 5.0, 0.5));
            Assert.AreEqual(5, var_History.GetPeakPressesWithin(2.0, 5.0, 2.0));
        }

        [Test]
        public void History_Peak_Excludes_Presses_Outside_Window_Test()
        {
            // Arrange - A burst that left the window must not count anymore.
            InputPressHistory var_History = NewHistory();

            for (int i = 0; i < 50; i++)
            {
                var_History.Record(i * 0.01, i);
            }

            var_History.Record(10.0, 100);

            // Assert
            Assert.AreEqual(1, var_History.GetPeakPressesPerSecond(10.0, 5.0));
            Assert.AreEqual(1, var_History.GetPressCount(10.0, 5.0));
        }

        [Test]
        public void History_PressCountWithin_Test()
        {
            // Arrange
            InputPressHistory var_History = NewHistory();

            var_History.Record(1.0, 1);
            var_History.Record(2.0, 2);
            var_History.Record(3.0, 3);
            var_History.Record(4.0, 4);

            // Assert
            Assert.AreEqual(2, var_History.GetPressCountWithin(4.0, 1.5));
            Assert.AreEqual(4, var_History.GetPressCountWithin(4.0, 10.0));
            Assert.AreEqual(1, var_History.GetPressCountWithin(4.0, 0.0));
        }

        [Test]
        public void History_PressesInLastFrame_Test()
        {
            // Arrange
            InputPressHistory var_History = NewHistory();

            var_History.Record(1.00, 7);
            var_History.Record(1.01, 7);
            var_History.Record(1.02, 7);

            // Assert - Three sub-frame presses in frame 7.
            Assert.AreEqual(7, var_History.LastPressFrame);
            Assert.AreEqual(3, var_History.PressesInLastFrame);

            // Act
            var_History.Record(1.1, 8);

            // Assert
            Assert.AreEqual(8, var_History.LastPressFrame);
            Assert.AreEqual(1, var_History.PressesInLastFrame);
        }

        [Test]
        public void History_Record_Keeps_Order_Test()
        {
            // Arrange - A slightly earlier timestamp must not break the sorted window.
            InputPressHistory var_History = NewHistory();

            var_History.Record(2.0, 1);
            var_History.Record(1.5, 2);

            List<double> var_Timestamps = new List<double>();
            var_History.CopyTimestamps(var_Timestamps);

            // Assert
            Assert.AreEqual(2, var_Timestamps.Count);
            Assert.AreEqual(2.0, var_Timestamps[0]);
            Assert.AreEqual(2.0, var_Timestamps[1]);
        }

        [Test]
        public void History_Clear_Test()
        {
            // Arrange
            InputPressHistory var_History = NewHistory();

            var_History.Record(1.0, 1);
            var_History.Record(2.0, 2);

            // Act
            var_History.Clear();

            // Assert
            Assert.AreEqual(0, var_History.Count);
            Assert.AreEqual(2, var_History.TotalPressCount);
        }
    }
}

#endif
