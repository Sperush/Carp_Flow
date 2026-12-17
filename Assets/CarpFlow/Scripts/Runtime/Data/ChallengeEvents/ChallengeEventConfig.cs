using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Data
{
    /// <summary>
    /// Master configuration asset for Challenge Surprise Events.
    /// Holds scheduler pacing rules and an extensible list of <see cref="ChallengeEventDefinitionSO"/> assets.
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Challenge Event Config", fileName = "ChallengeEventConfig")]
    public sealed class ChallengeEventConfig : ScriptableObject
    {
        [Header("Master Toggle & Scheduler")]
        public bool enableChallengeEvents = true;
        [Min(0f)] public float firstEventDelaySec = 6.5f;
        [Min(1f)] public float minCooldownBetweenEventsSec = 13.0f;
        [Min(1f)] public float maxCooldownBetweenEventsSec = 17.0f;
        [Min(1)] public int minRemainingFishToTrigger = 5;
        [Min(1)] public int minFreePondSlotsToTrigger = 2;
        [Min(0.5f)] public float retryDelayWhenIneligibleSec = 2.0f;

        [Header("Registered Events (Add / Remove / Toggle Assets)")]
        public List<ChallengeEventDefinitionSO> events = new();

        private void Reset()
        {
            ApplyDefaults(populateFallbackList: false);
        }

        public void ApplyDefaults(bool populateFallbackList)
        {
            enableChallengeEvents = true;
            firstEventDelaySec = 6.5f;
            minCooldownBetweenEventsSec = 13.0f;
            maxCooldownBetweenEventsSec = 17.0f;
            minRemainingFishToTrigger = 5;
            minFreePondSlotsToTrigger = 2;
            retryDelayWhenIneligibleSec = 2.0f;

            if (populateFallbackList)
            {
                events.Clear();
                events.Add(ReverseGateEventConfig.CreateRuntimeDefault());
                events.Add(FrostCurrentEventConfig.CreateRuntimeDefault());
                events.Add(WhirlpoolSealEventConfig.CreateRuntimeDefault());
                events.Add(StormTailwindEventConfig.CreateRuntimeDefault());
            }
        }

        public static ChallengeEventConfig CreateRuntimeDefault()
        {
            var cfg = CreateInstance<ChallengeEventConfig>();
            cfg.hideFlags = HideFlags.HideAndDontSave;
            cfg.ApplyDefaults(populateFallbackList: true);
            return cfg;
        }
    }
}
