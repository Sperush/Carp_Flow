using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Data
{
    /// <summary>
    /// Per-mode pacing rules for Surprise Events across Adventure Hard, Adventure SuperHard, and Weekly Challenge.
    /// </summary>
    [Serializable]
    public struct EventModeSchedule
    {
        public bool enabled;
        [Tooltip("Maximum distinct event types sampled from the registered pool per run (0 = all enabled events).")]
        [Min(0)] public int distinctEventTypesPerRun;
        [Tooltip("Maximum total events triggered in a single run (0 = unlimited).")]
        [Min(0)] public int maxEventsPerRun;
        [Min(0f)] public float firstEventDelaySec;
        [Min(1f)] public float minCooldownBetweenEventsSec;
        [Min(1f)] public float maxCooldownBetweenEventsSec;
        [Min(1)] public int minRemainingFishToTrigger;
        [Min(1)] public int minFreePondSlotsToTrigger;
        [Tooltip("Grace delay before events can resume after reviving from a loss.")]
        [Min(0f)] public float reviveGraceDelaySec;

        public void ClampValid()
        {
            distinctEventTypesPerRun = Mathf.Max(0, distinctEventTypesPerRun);
            maxEventsPerRun = Mathf.Max(0, maxEventsPerRun);
            firstEventDelaySec = Mathf.Max(0f, firstEventDelaySec);
            minCooldownBetweenEventsSec = Mathf.Max(1f, minCooldownBetweenEventsSec);
            maxCooldownBetweenEventsSec = Mathf.Max(minCooldownBetweenEventsSec, maxCooldownBetweenEventsSec);
            minRemainingFishToTrigger = Mathf.Max(1, minRemainingFishToTrigger);
            minFreePondSlotsToTrigger = Mathf.Max(1, minFreePondSlotsToTrigger);
            reviveGraceDelaySec = Mathf.Max(0f, reviveGraceDelaySec);
        }

        public static EventModeSchedule CreateAdventureHardDefault() => new()
        {
            enabled = true,
            distinctEventTypesPerRun = 2,
            maxEventsPerRun = 2,
            firstEventDelaySec = 10.0f,
            minCooldownBetweenEventsSec = 20.0f,
            maxCooldownBetweenEventsSec = 26.0f,
            minRemainingFishToTrigger = 10,
            minFreePondSlotsToTrigger = 3,
            reviveGraceDelaySec = 8.0f,
        };

        public static EventModeSchedule CreateAdventureSuperHardDefault() => new()
        {
            enabled = true,
            distinctEventTypesPerRun = 3,
            maxEventsPerRun = 3,
            firstEventDelaySec = 8.0f,
            minCooldownBetweenEventsSec = 15.0f,
            maxCooldownBetweenEventsSec = 20.0f,
            minRemainingFishToTrigger = 8,
            minFreePondSlotsToTrigger = 2,
            reviveGraceDelaySec = 7.0f,
        };
    }

    /// <summary>
    /// Master configuration asset for Surprise Events (Weekly Challenge + Adventure Hard/SuperHard).
    /// Holds scheduler pacing rules and an extensible list of <see cref="ChallengeEventDefinitionSO"/> assets.
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Challenge Event Config", fileName = "ChallengeEventConfig")]
    public sealed class ChallengeEventConfig : ScriptableObject
    {
        [Header("Master Toggle & Weekly Challenge Scheduler")]
        public bool enableChallengeEvents = true;
        [Min(0f)] public float firstEventDelaySec = 6.5f;
        [Min(1f)] public float minCooldownBetweenEventsSec = 13.0f;
        [Min(1f)] public float maxCooldownBetweenEventsSec = 17.0f;
        [Min(1)] public int minRemainingFishToTrigger = 5;
        [Min(1)] public int minFreePondSlotsToTrigger = 2;
        [Min(0.5f)] public float retryDelayWhenIneligibleSec = 2.0f;
        [Min(0f)] public float challengeReviveGraceDelaySec = 6.0f;

        [Header("Adventure Mode — Hard & SuperHard")]
        public bool enableAdventureEvents = true;
        [Min(1)] public int adventureMinLevel = 10;
        public EventModeSchedule adventureHard = EventModeSchedule.CreateAdventureHardDefault();
        public EventModeSchedule adventureSuperHard = EventModeSchedule.CreateAdventureSuperHardDefault();

        [Header("Registered Events (Add / Remove / Toggle Assets)")]
        public List<ChallengeEventDefinitionSO> events = new();

        private void Reset()
        {
            ApplyDefaults(populateFallbackList: false);
        }

        private void OnValidate()
        {
            minCooldownBetweenEventsSec = Mathf.Max(1f, minCooldownBetweenEventsSec);
            maxCooldownBetweenEventsSec = Mathf.Max(minCooldownBetweenEventsSec, maxCooldownBetweenEventsSec);
            minRemainingFishToTrigger = Mathf.Max(1, minRemainingFishToTrigger);
            minFreePondSlotsToTrigger = Mathf.Max(1, minFreePondSlotsToTrigger);
            retryDelayWhenIneligibleSec = Mathf.Max(0.5f, retryDelayWhenIneligibleSec);
            challengeReviveGraceDelaySec = Mathf.Max(0f, challengeReviveGraceDelaySec);
            adventureMinLevel = Mathf.Max(1, adventureMinLevel);
            adventureHard.ClampValid();
            adventureSuperHard.ClampValid();
        }

        public bool TryResolveSchedule(int challengeStage, LevelDefinition def, out EventModeSchedule schedule)
        {
            if (challengeStage > 0)
            {
                if (!enableChallengeEvents)
                {
                    schedule = default;
                    return false;
                }

                schedule = new EventModeSchedule
                {
                    enabled = true,
                    distinctEventTypesPerRun = 0,
                    maxEventsPerRun = 0,
                    firstEventDelaySec = firstEventDelaySec,
                    minCooldownBetweenEventsSec = minCooldownBetweenEventsSec,
                    maxCooldownBetweenEventsSec = maxCooldownBetweenEventsSec,
                    minRemainingFishToTrigger = minRemainingFishToTrigger,
                    minFreePondSlotsToTrigger = minFreePondSlotsToTrigger,
                    reviveGraceDelaySec = challengeReviveGraceDelaySec,
                };
                schedule.ClampValid();
                return true;
            }

            if (!enableAdventureEvents || def == null || def.levelNumber < adventureMinLevel)
            {
                schedule = default;
                return false;
            }

            if (def.difficulty == LevelDifficulty.Hard && adventureHard.enabled)
            {
                schedule = adventureHard;
                schedule.ClampValid();
                return true;
            }

            if (def.difficulty == LevelDifficulty.SuperHard && adventureSuperHard.enabled)
            {
                schedule = adventureSuperHard;
                schedule.ClampValid();
                return true;
            }

            schedule = default;
            return false;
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
            challengeReviveGraceDelaySec = 6.0f;

            enableAdventureEvents = true;
            adventureMinLevel = 10;
            adventureHard = EventModeSchedule.CreateAdventureHardDefault();
            adventureSuperHard = EventModeSchedule.CreateAdventureSuperHardDefault();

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
