#if ENABLE_INPUT_SYSTEM

// System
using System;

namespace GUPS.AntiCheat.Core.Input
{
    /// <summary>
    /// Rate limiter for one <see cref="InputId"/>. Turns raw presses from an <see cref="InputPressHistory"/> into
    /// guarded presses firing at most once per minimum interval; one early press is kept pending instead of lost
    /// (or dropped, see <see cref="KeepEarlyPresses"/>).
    /// </summary>
    /// <remarks>
    /// <para>
    /// A fired press is delivered once per Unity loop: <see cref="IsDown(int)"/> is <c>true</c> for the frame it
    /// fired in, <see cref="IsDownFixed(double)"/> for exactly one fixed step (the first that queries it), since fixed
    /// steps may run zero or several times per frame.
    /// </para>
    /// <para>
    /// Without a query for longer than <see cref="StaleTimeout"/>, piled up presses are discarded so an old press
    /// cannot fire late. Fired presses are stamped on the allowed-time grid, not with the delivering frame, which keeps
    /// the sustained rate at exactly <c>1 / interval</c> regardless of frame rate.
    /// </para>
    /// <para>
    /// Engine independent; time is a monotonic clock in seconds supplied by the caller.
    /// </para>
    /// </remarks>
    /// <seealso cref="InputPressHistory"/>
    public sealed class InputPressGuard
    {
        // Constants
        #region Constants

        /// <summary>
        /// Tolerance for the interval comparison, so floating point noise cannot push a boundary frame to the next one.
        /// </summary>
        private const double Epsilon = 1e-6;

        #endregion

        // Fields
        #region Fields

        /// <summary>
        /// Gets the input this guard belongs to.
        /// </summary>
        public InputId Input { get; }

        /// <summary>
        /// Gets or sets the seconds without a query after which unobserved presses are discarded (Default: 1).
        /// </summary>
        public double StaleTimeout { get; set; } = 1.0;

        /// <summary>
        /// Gets or sets whether a press arriving before the minimum interval has passed is kept pending and fires as
        /// soon as it has (<c>true</c>, Default), or is dropped so that only presses arriving after the interval fire
        /// (<c>false</c>).
        /// </summary>
        public bool KeepEarlyPresses { get; set; } = true;

        /// <summary>
        /// The <see cref="InputPressHistory.TotalPressCount"/> already consumed by this guard.
        /// </summary>
        private long seenPressCount;

        /// <summary>
        /// Whether a press is waiting for the minimum interval to pass.
        /// </summary>
        private bool pending;

        /// <summary>
        /// The time the pending press was observed.
        /// </summary>
        private double pendingSince;

        /// <summary>
        /// The time of the last update (stale check).
        /// </summary>
        private double lastUpdateTime = double.NegativeInfinity;

        /// <summary>
        /// The time of the last fired press.
        /// </summary>
        private double lastFireTime = double.NegativeInfinity;

        /// <summary>
        /// The engine frame of the last fired press.
        /// </summary>
        private int firedFrame = -1;

        /// <summary>
        /// Whether a fired press is still to be delivered to the fixed loop.
        /// </summary>
        private bool fixedLatch;

        /// <summary>
        /// Whether the latched press was delivered to a fixed step.
        /// </summary>
        private bool fixedConsumed;

        /// <summary>
        /// The fixed step id the latched press was delivered in.
        /// </summary>
        private double fixedConsumedStep;

        /// <summary>
        /// Gets whether a press is waiting for the interval to pass.
        /// </summary>
        public bool IsPending => this.pending;

        /// <summary>
        /// Gets the time of the last fired press, <see cref="double.NegativeInfinity"/> if none.
        /// </summary>
        public double LastFireTime => this.lastFireTime;

        /// <summary>
        /// Gets the frame of the last fired press, <c>-1</c> if none.
        /// </summary>
        public int LastFiredFrame => this.firedFrame;

        /// <summary>
        /// Gets the number of fired presses.
        /// </summary>
        public long FireCount { get; private set; }

        #endregion

        // Constructor
        #region Constructor

        /// <summary>
        /// Creates a guard.
        /// </summary>
        /// <param name="_Input">The guarded input.</param>
        public InputPressGuard(InputId _Input)
        {
            this.Input = _Input;
        }

        #endregion

        // Update
        #region Update

        /// <summary>
        /// Consumes new raw presses and fires the pending press once the interval has passed. Safe to call several
        /// times per frame.
        /// </summary>
        /// <param name="_History">The press history, or <c>null</c> if nothing was recorded yet.</param>
        /// <param name="_Now">The current time in seconds.</param>
        /// <param name="_Frame">The current frame.</param>
        /// <param name="_MinInterval">The minimum interval between fired presses in seconds; <c>0</c> or less disables the limit.</param>
        /// <returns><c>true</c> if a press fired in this call.</returns>
        public bool Update(InputPressHistory _History, double _Now, int _Frame, double _MinInterval)
        {
            // No query for a while: only presses of this frame may still fire.
            bool var_Stale = double.IsNegativeInfinity(this.lastUpdateTime) || _Now - this.lastUpdateTime > this.StaleTimeout;

            this.lastUpdateTime = _Now;

            if (var_Stale)
            {
                this.pending = false;
            }

            if (_History != null && _History.TotalPressCount != this.seenPressCount)
            {
                this.seenPressCount = _History.TotalPressCount;

                // Presses arriving while one is pending merge into it; the pending time stays that of the first.
                if (!this.pending && (!var_Stale || _History.LastPressFrame == _Frame))
                {
                    this.pending = true;
                    this.pendingSince = _Now;
                }
            }

            bool var_Fired = this.Fire(_Now, _Frame, _MinInterval);

            // Dropping mode: a press that could not fire now is lost instead of waiting for the interval.
            if (!this.KeepEarlyPresses)
            {
                this.pending = false;
            }

            return var_Fired;
        }

        /// <summary>
        /// Fires the pending press if the interval since the last fired press has passed.
        /// </summary>
        /// <param name="_Now">The current time in seconds.</param>
        /// <param name="_Frame">The current frame.</param>
        /// <param name="_MinInterval">The minimum interval in seconds.</param>
        /// <returns><c>true</c> if a press fired.</returns>
        private bool Fire(double _Now, int _Frame, double _MinInterval)
        {
            if (!this.pending)
            {
                return false;
            }

            double var_FireTime = this.pendingSince;

            if (_MinInterval > 0.0 && !double.IsNegativeInfinity(this.lastFireTime))
            {
                double var_Allowed = this.lastFireTime + _MinInterval;

                if (_Now + Epsilon < var_Allowed)
                {
                    return false;
                }

                // Stamp with the moment the press became allowed, not the delivering frame, to keep the cadence exact.
                if (var_Allowed > var_FireTime)
                {
                    var_FireTime = var_Allowed;
                }
            }

            if (var_FireTime > _Now)
            {
                var_FireTime = _Now;
            }

            this.pending = false;
            this.lastFireTime = var_FireTime;
            this.firedFrame = _Frame;
            this.FireCount++;

            // Arm the fixed loop latch.
            this.fixedLatch = true;
            this.fixedConsumed = false;

            return true;
        }

        #endregion

        // Query
        #region Query

        /// <summary>
        /// Returns whether a press fired in the given frame. For <c>Update</c> / <c>LateUpdate</c>.
        /// </summary>
        /// <param name="_Frame">The current frame.</param>
        /// <returns><c>true</c> if a press fired in this frame.</returns>
        public bool IsDown(int _Frame)
        {
            return this.firedFrame == _Frame;
        }

        /// <summary>
        /// Returns whether a press is delivered in the given fixed step: the first step that queries it, for all
        /// queries within that step. For <c>FixedUpdate</c>.
        /// </summary>
        /// <param name="_FixedStep">An id unique to the current fixed step (e.g. <c>Time.fixedTimeAsDouble</c>).</param>
        /// <returns><c>true</c> if the press is delivered in this step.</returns>
        public bool IsDownFixed(double _FixedStep)
        {
            if (!this.fixedLatch)
            {
                return false;
            }

            if (!this.fixedConsumed)
            {
                this.fixedConsumed = true;
                this.fixedConsumedStep = _FixedStep;

                return true;
            }

            if (this.fixedConsumedStep == _FixedStep)
            {
                return true;
            }

            // A later step: delivered, release the latch.
            this.fixedLatch = false;

            return false;
        }

        /// <summary>
        /// Returns the seconds until the next press may fire, <c>0</c> if it may fire now.
        /// </summary>
        /// <param name="_Now">The current time in seconds.</param>
        /// <param name="_MinInterval">The minimum interval in seconds.</param>
        /// <returns>The remaining cooldown in seconds.</returns>
        public double GetRemainingCooldown(double _Now, double _MinInterval)
        {
            if (_MinInterval <= 0.0 || double.IsNegativeInfinity(this.lastFireTime))
            {
                return 0.0;
            }

            return Math.Max(0.0, this.lastFireTime + _MinInterval - _Now);
        }

        /// <summary>
        /// Resets the guard to its initial state.
        /// </summary>
        public void Reset()
        {
            this.seenPressCount = 0;
            this.pending = false;
            this.pendingSince = 0.0;
            this.lastUpdateTime = double.NegativeInfinity;
            this.lastFireTime = double.NegativeInfinity;
            this.firedFrame = -1;
            this.fixedLatch = false;
            this.fixedConsumed = false;
            this.fixedConsumedStep = 0.0;
            this.FireCount = 0;
        }

        #endregion
    }
}

#endif
