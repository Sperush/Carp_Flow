// Unity
using UnityEngine;

// GUPS
using GUPS.AntiCheat.Core.Punisher;
using System;

namespace GUPS.AntiCheat.Demo.Demo_DataChain
{
    /// <summary>
    /// Demo <see cref="IPunisher"/> that activates a UI message GameObject when the threat threshold is reached.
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
        /// Threat rating at which this punisher fires. Kept low so the demo triggers quickly.
        /// </summary>
        [SerializeField]
        [Tooltip("Has a low high threat rating, to showcase the punisher quickly.")]
        private uint threatRating = 250;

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

        /// <inheritdoc/>
        public void Punish()
        {
            this.HasPunished = true;

            this.messageText.gameObject.SetActive(true);
        }

        #endregion
    }
}