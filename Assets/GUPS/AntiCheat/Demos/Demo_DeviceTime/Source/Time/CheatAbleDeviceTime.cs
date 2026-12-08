// System
using System;

// Unity
using UnityEngine;

namespace GUPS.AntiCheat.Demo.Demo_DeviceTime
{
    /// <summary>
    /// Device clock that reads <see cref="DateTime.UtcNow"/>, so changing the operating-system date moves it.
    /// </summary>
    /// <seealso cref="ProtectedDeviceTime"/>
    /// <seealso cref="CalendarView"/>
    public class CheatAbleDeviceTime : MonoBehaviour, IDeviceClock
    {
        /// <inheritdoc/>
        public string SourceName => "Device clock";

        /// <inheritdoc/>
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
