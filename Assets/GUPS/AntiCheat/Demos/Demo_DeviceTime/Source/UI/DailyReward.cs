// System
using System;

// Unity
using UnityEngine;
using UnityEngine.UI;

namespace GUPS.AntiCheat.Demo.Demo_DeviceTime
{
    /// <summary>
    /// Daily reward that becomes claimable when the calendar's selected clock reaches the next claim instant.
    /// </summary>
    /// <remarks>
    /// The next claim is one day after the real UTC captured at start. The calendar's clock is whichever device-time script the intro dialog loaded.
    /// </remarks>
    /// <seealso cref="CalendarView"/>
    public class DailyReward : MonoBehaviour
    {
        /// <summary>
        /// Calendar whose <see cref="CalendarView.SelectedUtc"/> is compared with the next claim.
        /// </summary>
        [SerializeField]
        [Tooltip("Calendar whose selected clock is compared with the next claim.")]
        private CalendarView calendar;

        /// <summary>
        /// Claim button. Interactable only when <see cref="CanClaim"/> is true.
        /// </summary>
        [SerializeField]
        private Button claimButton;

        /// <summary>
        /// Explains whether the reward is waiting, ready, or already claimed.
        /// </summary>
        [SerializeField]
        private Text statusText;

        /// <summary>
        /// Real UTC captured at start. The reward is due one day later.
        /// </summary>
        private DateTime nextClaimUtc;

        /// <summary>
        /// Whether the reward was already taken.
        /// </summary>
        private bool claimed;

        /// <summary>
        /// <c>true</c> when the selected clock has reached the next claim and the reward is still available.
        /// </summary>
        public bool CanClaim => !this.claimed && this.calendar != null && this.calendar.SelectedUtc >= this.nextClaimUtc;

        private void Start()
        {
            if (this.calendar == null)
            {
                this.calendar = DemoFind.FindFirst<CalendarView>();
            }

            // Due one real day after the scene starts. Only the clock the dialog chose is compared with this instant.
            this.nextClaimUtc = DateTime.UtcNow.AddDays(1);

            if (this.claimButton != null)
            {
                this.claimButton.onClick.AddListener(this.Claim);
            }
        }

        private void Update()
        {
            if (this.claimButton != null)
            {
                this.claimButton.interactable = this.CanClaim;
            }

            if (this.statusText == null)
            {
                return;
            }

            if (this.claimed)
            {
                this.statusText.text = "Reward claimed.";
                return;
            }

            if (this.CanClaim)
            {
                this.statusText.text = "Daily reward is ready on this clock.";
                return;
            }

            TimeSpan remaining = this.nextClaimUtc - (this.calendar != null ? this.calendar.SelectedUtc : DateTime.UtcNow);

            if (remaining < TimeSpan.Zero)
            {
                remaining = TimeSpan.Zero;
            }

            this.statusText.text = "Next reward in " + FormatRemaining(remaining) + " on this clock.";
        }

        /// <summary>
        /// Takes the reward when the selected clock has reached <see cref="nextClaimUtc"/>.
        /// </summary>
        public void Claim()
        {
            if (!this.CanClaim)
            {
                return;
            }

            this.claimed = true;
        }

        /// <summary>
        /// Formats a wait as days, hours and minutes.
        /// </summary>
        /// <param name="remaining">Time until the next claim.</param>
        private static string FormatRemaining(TimeSpan remaining)
        {
            if (remaining.TotalDays >= 1d)
            {
                return remaining.Days.ToString() + "d " + remaining.Hours.ToString() + "h";
            }

            return remaining.Hours.ToString() + "h " + remaining.Minutes.ToString("00") + "m";
        }
    }
}
