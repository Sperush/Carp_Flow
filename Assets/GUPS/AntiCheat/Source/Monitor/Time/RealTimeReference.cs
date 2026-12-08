// System
using System;
using System.Threading;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
#endif

namespace GUPS.AntiCheat.Monitor.Time
{
    /// <summary>
    /// Real-time reference clock based on kernel waits rather than a time API.
    /// </summary>
    /// <remarks>
    /// A background thread blocks in a kernel wait for <see cref="IntervalMs"/> and counts wake-ups. Speed hacks can
    /// scale every time API in the process, but not how long the kernel blocks. The wait is issued directly to the OS; WebGL falls back
    /// to <see cref="DateTime.UtcNow"/>.
    /// </remarks>
    internal sealed class RealTimeReference : IDisposable
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        // P/Invoke - kernel32
        #region P/Invoke - kernel32

        /// <summary>
        /// Blocks the calling thread for the given number of milliseconds.
        /// </summary>
        /// <param name="dwMilliseconds">The wait duration in milliseconds.</param>
        /// <param name="bAlertable">Whether the wait may be ended early by an APC. Always <c>false</c> here.</param>
        /// <returns>Zero when the interval elapsed.</returns>
        [DllImport("kernel32.dll")]
        private static extern uint SleepEx(uint dwMilliseconds, [MarshalAs(UnmanagedType.Bool)] bool bAlertable);

        #endregion
#endif

        // Interval
        #region Interval

        /// <summary>
        /// The wait interval of the reference thread in milliseconds. One tick equals one interval.
        /// </summary>
        public const int IntervalMs = 100;

        /// <summary>
        /// The wait interval of the reference thread in seconds.
        /// </summary>
        public const double IntervalSeconds = IntervalMs / 1000.0;

        #endregion

        // State
        #region State

        /// <summary>
        /// Number of completed kernel waits since <see cref="Start"/>.
        /// </summary>
        private long ticks;

        /// <summary>
        /// Whether the reference clock is running.
        /// </summary>
        private volatile bool running;

        /// <summary>
        /// Incremented on every <see cref="Start"/>. A thread only counts ticks for the generation it was started with,
        /// so a thread from a previous run that outlived <see cref="Stop"/> can never add to the current count.
        /// </summary>
        private int generation;

#if UNITY_WEBGL && !UNITY_EDITOR
        /// <summary>
        /// The wall-clock time captured on <see cref="Start"/> (WebGL fallback only).
        /// </summary>
        private DateTime startUtc;
#else
        /// <summary>
        /// The background thread that performs the kernel waits.
        /// </summary>
        private Thread thread;

#if !(UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN)
        /// <summary>
        /// Never signalled event used as the wait primitive on non-Windows platforms. <c>WaitOne</c> hands the timeout
        /// straight to the OS wait.
        /// </summary>
        private readonly ManualResetEvent neverSignalled = new ManualResetEvent(false);
#endif
#endif

        /// <summary>
        /// Gets a value indicating whether the reference clock is running.
        /// </summary>
        public bool IsRunning => this.running;

        /// <summary>
        /// Gets the number of completed intervals since <see cref="Start"/>. Safe to read from any thread.
        /// </summary>
        public long Ticks
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                if (!this.running)
                {
                    return 0;
                }

                return (long)((DateTime.UtcNow - this.startUtc).TotalMilliseconds / IntervalMs);
#else
                return Interlocked.Read(ref this.ticks);
#endif
            }
        }

        /// <summary>
        /// Gets the real elapsed seconds since <see cref="Start"/>, quantised to <see cref="IntervalSeconds"/>.
        /// </summary>
        public double ElapsedSeconds => this.Ticks * IntervalSeconds;

        #endregion

        // Lifecycle
        #region Lifecycle

        /// <summary>
        /// Starts the reference clock. Does nothing when it is already running.
        /// </summary>
        public void Start()
        {
            if (this.running)
            {
                return;
            }

            Interlocked.Exchange(ref this.ticks, 0);

            int var_Generation = Interlocked.Increment(ref this.generation);

            this.running = true;

#if UNITY_WEBGL && !UNITY_EDITOR
            this.startUtc = DateTime.UtcNow;
#else
            // Above-normal priority so the thread is not starved under load.
            this.thread = new Thread(() => this.Run(var_Generation))
            {
                IsBackground = true,
                Name = "GUPS.AntiCheat.RealTimeReference",
                Priority = ThreadPriority.AboveNormal
            };

            this.thread.Start();
#endif
        }

        /// <summary>
        /// Stops the reference clock. Does nothing when it is not running.
        /// </summary>
        public void Stop()
        {
            if (!this.running)
            {
                return;
            }

            this.running = false;

#if !UNITY_WEBGL || UNITY_EDITOR
            this.thread = null;
#endif
        }

        /// <summary>
        /// Stops the reference clock.
        /// </summary>
        public void Dispose()
        {
            this.Stop();
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        /// <summary>
        /// Blocks the calling thread for one interval with a direct OS wait.
        /// </summary>
        private void WaitOneInterval()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            SleepEx((uint)IntervalMs, false);
#else
            this.neverSignalled.WaitOne(IntervalMs);
#endif
        }

        /// <summary>
        /// Thread body: wait one interval, count one tick, repeat until stopped or superseded by a newer generation.
        /// </summary>
        /// <param name="_Generation">The generation this thread belongs to.</param>
        private void Run(int _Generation)
        {
            try
            {
                while (this.running && Volatile.Read(ref this.generation) == _Generation)
                {
                    this.WaitOneInterval();

                    if (!this.running || Volatile.Read(ref this.generation) != _Generation)
                    {
                        break;
                    }

                    Interlocked.Increment(ref this.ticks);
                }
            }
            catch (ThreadAbortException)
            {
                // Domain unload / editor reload.
            }
        }
#endif

        #endregion
    }
}
