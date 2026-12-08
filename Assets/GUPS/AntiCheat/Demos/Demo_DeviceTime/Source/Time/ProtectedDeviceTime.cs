// System
using System;

// Unity
using UnityEngine;

// GUPS
using GUPS.AntiCheat.Protected.Time;

namespace GUPS.AntiCheat.Demo.Demo_DeviceTime
{
    /// <summary>
    /// Device clock that reads <see cref="ProtectedTime.UtcNow"/>, so a later change of the operating-system date does not move it.
    /// </summary>
    /// <seealso cref="CheatAbleDeviceTime"/>
    /// <seealso cref="CalendarView"/>
    public class ProtectedDeviceTime : MonoBehaviour, IDeviceClock
    {
        /// <inheritdoc/>
        public string SourceName => "Protected UTC";

        /// <inheritdoc/>
        public DateTime UtcNow => ProtectedTime.UtcNow;
    }
}
