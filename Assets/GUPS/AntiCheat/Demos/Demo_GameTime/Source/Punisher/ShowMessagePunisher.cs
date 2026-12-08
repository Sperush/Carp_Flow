// System
using System;

// Unity
using UnityEngine;

// GUPS
using GUPS.AntiCheat.Core.Punisher;
using GUPS.AntiCheat.Detector;
using GUPS.AntiCheat.Monitor.Time;

namespace GUPS.AntiCheat.Demo.Demo_GameTime
{
    /// <summary>
    /// Demo <see cref="IPunisher"/> that shows whether game time was stopped, slowed down or sped up.
    /// </summary>
    /// <seealso cref="IPunisher"/>
    public class ShowMessagePunisher : MonoBehaviour, IPunisher
    {
        // Name
        #region Name

        /// <inheritdoc/>
        public String Name => "Show Message Punisher";

        #endregion

        // Platform
        #region Platform

        /// <inheritdoc/>
        public bool IsSupported => true;

        /// <summary>
        /// Whether the punisher is active and can administer punitive actions (default: <c>true</c>).
        /// </summary>
        [SerializeField]
        [Header("Punisher - Settings")]
        [Tooltip("Gets or sets whether the punisher is active and can administer punitive actions (Default: true).")]
        private bool isActive = true;

        /// <inheritdoc/>
        public bool IsActive { get => this.isActive; set => this.isActive = value; }

        #endregion

        // Threat Rating
        #region Threat Rating

        /// <summary>
        /// Very low threat rating because this punisher only shows a message rather than enforcing real penalties.
        /// </summary>
        [SerializeField]
        [Tooltip("Has a very low threat rating, as it is not a real punishment, but just a message.")]
        private uint threatRating = 5;

        /// <inheritdoc/>
        public uint ThreatRating => this.threatRating;

        #endregion

        // Punishment
        #region Punishment

        /// <summary>
        /// UI text whose GameObject is activated when the punisher fires.
        /// </summary>
        public UnityEngine.UI.Text messageText;

        /// <inheritdoc/>
        public bool PunishOnce => true;

        /// <inheritdoc/>
        public bool HasPunished { get; private set; } = false;

        /// <summary>
        /// Detector on the same monitor. Its <see cref="GameTimeCheatingDetector.TimeDeviation"/> picks the message.
        /// </summary>
        private GameTimeCheatingDetector detector;

        /// <summary>
        /// Finds the game time detector next to this punisher.
        /// </summary>
        private void Start()
        {
            if (this.transform.parent == null)
            {
                return;
            }

            this.detector = this.transform.parent.GetComponentInChildren<GameTimeCheatingDetector>();
        }

        /// <summary>
        /// Keeps the message in line with the detector, and hides it once the cheat is cleared.
        /// </summary>
        private void Update()
        {
            if (this.detector == null || this.messageText == null || !this.messageText.gameObject.activeSelf)
            {
                return;
            }

            if (!this.detector.PossibleCheatingDetected)
            {
                this.messageText.gameObject.SetActive(false);
                this.HasPunished = false;
                return;
            }

            this.messageText.text = this.MessageFor(this.detector.TimeDeviation);
        }

        /// <inheritdoc/>
        public void Punish()
        {
            this.HasPunished = true;

            if (this.messageText == null)
            {
                return;
            }

            ETimeDeviation var_Deviation = this.detector != null ? this.detector.TimeDeviation : ETimeDeviation.SpeedUp;

            this.messageText.text = this.MessageFor(var_Deviation);
            this.messageText.gameObject.SetActive(true);
        }

        /// <summary>
        /// Sentence shown for a cheat kind.
        /// </summary>
        /// <param name="_Deviation">Stopped, slowed down or sped up.</param>
        /// <returns>The demo warning for that kind.</returns>
        private string MessageFor(ETimeDeviation _Deviation)
        {
            switch (_Deviation)
            {
                case ETimeDeviation.Stopped:
                    return "Cheating detected: game time was stopped.";
                case ETimeDeviation.SlowedDown:
                    return "Cheating detected: game time was slowed down.";
                default:
                    return "Cheating detected: game time was sped up.";
            }
        }

        #endregion
    }
}
