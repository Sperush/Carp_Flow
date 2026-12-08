// System
using System;

// Unity
using UnityEngine;

// GUPS
using GUPS.AntiCheat.Core.Punisher;

namespace GUPS.AntiCheat.Demo.Demo_DataChain
{
    /// <summary>
    /// Demo <see cref="IPunisher"/> that spawns a configurable number of <see cref="FakeCoin"/> prefabs around the play field when the threat threshold is reached.
    /// </summary>
    /// <seealso cref="IPunisher"/>
    /// <seealso cref="FakeCoin"/>
    public class SpawnFakeCoinsPunisher : MonoBehaviour, IPunisher
    {
        // Name
        #region Name

        /// <inheritdoc/>
        public String Name => "Spawn Fake Coins Punisher";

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
        /// Prefab instantiated as a fake coin. Touching one removes 10 points from the player.
        /// </summary>
        public GameObject FakeCoins;

        /// <summary>
        /// Number of fake coins to spawn when the punisher fires.
        /// </summary>
        public int FakeCoinsCount = 10;

        /// <inheritdoc/>
        public bool PunishOnce => true;

        /// <inheritdoc/>
        public bool HasPunished { get; private set; } = false;

        /// <inheritdoc/>
        public void Punish()
        {
            this.HasPunished = true;

            // Scatter the fake coins around the play field.
            for (int i = 0; i < this.FakeCoinsCount; i++)
            {
                Instantiate(this.FakeCoins, new Vector3(UnityEngine.Random.Range(-10, 10), UnityEngine.Random.Range(1, 3), 0), Quaternion.Euler(0, 0, 45));
            }
        }

        #endregion
    }
}