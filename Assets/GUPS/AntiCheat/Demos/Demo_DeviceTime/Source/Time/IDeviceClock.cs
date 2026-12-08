// System
using System;

namespace GUPS.AntiCheat.Demo.Demo_DeviceTime
{
    /// <summary>
    /// Clock attached to <see cref="CalendarView"/> after the intro dialog choice.
    /// </summary>
    public interface IDeviceClock
    {
        /// <summary>
        /// Short name shown under the calendar.
        /// </summary>
        string SourceName { get; }

        /// <summary>
        /// UTC instant this clock reports.
        /// </summary>
        DateTime UtcNow { get; }
    }
}
