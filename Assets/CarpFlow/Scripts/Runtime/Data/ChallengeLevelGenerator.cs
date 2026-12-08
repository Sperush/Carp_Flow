using System;
using System.Globalization;
using UnityEngine;

namespace CarpFlow
{
    /// <summary>
    /// Procedural difficulty curve and generator dedicated to the Weekly Challenge progression
    /// (completely independent from Advance/Adventure levels, deterministic per weekly season,
    /// and systematically harder with rotating weekly mechanic spotlights).
    /// </summary>
    public static class ChallengeLevelGenerator
    {
        private struct StageArchetype
        {
            public string name;
            public LevelDifficulty difficulty;
            public int fishCount;
            public int slots;
            public int lanes;
            public int monoColors;
            public int biColorKinds;
            public float biColorShare;
            public float noise;
            public int maxWait;
            public int clouds;
            public int caves;
            public int caveSize;
            public int bamboos;
            public int magneticSchools;
            public int jadeSluices;
            public int resonanceBubbles;
            public int capacity;
            public int rewardGems;
        }

        private static readonly StageArchetype[] CurveMilestones =
        {
            // Stage 1: Gatekeeper (Hard) — tighter than Advance mid-game, introduces layered pressure
            new StageArchetype
            {
                name = "Gatekeeper",
                difficulty = LevelDifficulty.Hard,
                fishCount = 51,
                slots = 3,
                lanes = 4,
                monoColors = 7,
                biColorKinds = 4,
                biColorShare = 0.38f,
                noise = 0.62f,
                maxWait = 5,
                clouds = 10,
                caves = 1,
                caveSize = 4,
                bamboos = 1,
                magneticSchools = 0,
                jadeSluices = 0,
                resonanceBubbles = 1,
                capacity = 11,
                rewardGems = 40,
            },
            // Stage 2: Tactical (Hard) — deeper bi-color density + dual caves + first magnetic school
            new StageArchetype
            {
                name = "Tactical",
                difficulty = LevelDifficulty.Hard,
                fishCount = 57,
                slots = 3,
                lanes = 4,
                monoColors = 7,
                biColorKinds = 6,
                biColorShare = 0.45f,
                noise = 0.70f,
                maxWait = 6,
                clouds = 13,
                caves = 2,
                caveSize = 4,
                bamboos = 1,
                magneticSchools = 1,
                jadeSluices = 0,
                resonanceBubbles = 1,
                capacity = 11,
                rewardGems = 50,
            },
            // Stage 3: Pressure Peak (SuperHard) — drops to 2 slots + Jade Sluices
            new StageArchetype
            {
                name = "Pressure Peak",
                difficulty = LevelDifficulty.SuperHard,
                fishCount = 66,
                slots = 2,
                lanes = 4,
                monoColors = 7,
                biColorKinds = 8,
                biColorShare = 0.52f,
                noise = 0.76f,
                maxWait = 6,
                clouds = 16,
                caves = 2,
                caveSize = 5,
                bamboos = 1,
                magneticSchools = 1,
                jadeSluices = 2,
                resonanceBubbles = 2,
                capacity = 11,
                rewardGems = 65,
            },
            // Stage 4: Gauntlet (SuperHard) — dual bamboo locks + dual magnetic schools
            new StageArchetype
            {
                name = "Gauntlet",
                difficulty = LevelDifficulty.SuperHard,
                fishCount = 72,
                slots = 2,
                lanes = 4,
                monoColors = 7,
                biColorKinds = 10,
                biColorShare = 0.58f,
                noise = 0.74f,
                maxWait = 6,
                clouds = 18,
                caves = 2,
                caveSize = 5,
                bamboos = 2,
                magneticSchools = 2,
                jadeSluices = 0,
                resonanceBubbles = 2,
                capacity = 11,
                rewardGems = 80,
            },
            // Stage 5: Weekly Dragon Boss (SuperHard) — all mechanics active with tight pond capacity 10
            new StageArchetype
            {
                name = "Weekly Dragon Boss",
                difficulty = LevelDifficulty.SuperHard,
                fishCount = 84,
                slots = 2,
                lanes = 4,
                monoColors = 7,
                biColorKinds = 12,
                biColorShare = 0.64f,
                noise = 0.82f,
                maxWait = 7,
                clouds = 20,
                caves = 2,
                caveSize = 5,
                bamboos = 2,
                magneticSchools = 2,
                jadeSluices = 2,
                resonanceBubbles = 3,
                capacity = 10,
                rewardGems = 100,
            },
        };

        public static bool TryParseStageSeed(string csv, int stage, out int stageSeed)
        {
            stageSeed = 0;
            if (string.IsNullOrWhiteSpace(csv) || stage < 1)
                return false;

            string[] parts = csv.Split(new[] { ',', ';' });
            int idx = stage - 1;
            if (idx >= parts.Length)
                return false;

            string token = parts[idx]?.Trim();
            if (string.IsNullOrEmpty(token))
                return false;

            if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) && parsed > 0)
            {
                stageSeed = parsed;
                return true;
            }
            return false;
        }

        public static int ComputeSeed(
            int seasonNumber,
            int stage,
            int attempt = 0,
            int seedOverride = 0,
            int stageSeedOverride = 0)
        {
            unchecked
            {
                if (stageSeedOverride > 0)
                {
                    if (attempt == 0)
                        return stageSeedOverride;
                    uint sh = (uint)stageSeedOverride ^ (uint)(attempt * 31337) ^ 0x2F6E2B1u;
                    int ss = (int)(sh & 0x7FFFFFFFu);
                    return ss > 0 ? ss : 1;
                }

                uint baseKey = seedOverride > 0
                    ? ((uint)seedOverride * 2654435761u) ^ 0x9E3779B9u
                    : (uint)(seasonNumber * 100003);
                uint h = baseKey ^ (uint)(stage * 7919) ^ (uint)(attempt * 31337) ^ 0x5A17C93Du;
                int s = (int)(h & 0x7FFFFFFFu);
                return s > 0 ? s : 1;
            }
        }

        public static LevelGenParams BuildParams(
            int seasonNumber,
            int stage,
            int totalStages,
            out LevelDifficulty difficulty,
            out int rewardGems,
            out string spotlightName,
            int seedOverride = 0,
            int stageSeedOverride = 0,
            int spotlightOverride = -1)
        {
            int safeSeason = Math.Max(1, seasonNumber);
            int safeTotal = Math.Max(1, totalStages);
            int clampedStage = Mathf.Clamp(stage, 1, safeTotal);

            StageArchetype arch = EvaluateCurve(clampedStage, safeTotal);
            int fishCount = ((arch.fishCount + 2) / 3) * 3;
            int spotlight = (spotlightOverride >= 0 && spotlightOverride <= 2)
                ? spotlightOverride
                : (seedOverride > 0 ? Math.Abs(seedOverride) % 3 : Math.Abs(safeSeason) % 3);

            int clouds = arch.clouds;
            int caves = arch.caves;
            int bamboos = arch.bamboos;
            int jadeSluices = arch.jadeSluices;
            int magneticSchools = arch.magneticSchools;
            int resonanceBubbles = arch.resonanceBubbles;

            switch (spotlight)
            {
                case 0:
                    spotlightName = "Mist & Cavern";
                    clouds = Mathf.Clamp(clouds + 2, 0, 24);
                    if (clampedStage == 1) caves = Mathf.Clamp(caves + 1, 0, 2);
                    break;
                case 1:
                    spotlightName = "Lock & Sluice";
                    if (clampedStage >= 2) jadeSluices = 2;
                    if (clampedStage == 3) bamboos = Mathf.Clamp(bamboos + 1, 0, 2);
                    break;
                default:
                    spotlightName = "Spirit School";
                    if (clampedStage >= 2)
                    {
                        magneticSchools = Mathf.Clamp(magneticSchools + 1, 0, 3);
                        resonanceBubbles = Mathf.Clamp(resonanceBubbles + 1, 0, 4);
                    }
                    break;
            }

            difficulty = arch.difficulty;
            rewardGems = arch.rewardGems;

            return new LevelGenParams
            {
                seed = ComputeSeed(safeSeason, clampedStage, 0, seedOverride, stageSeedOverride),
                fishCount = fishCount,
                slots = Mathf.Clamp(arch.slots, 2, 4),
                lanes = Mathf.Clamp(arch.lanes, 2, 4),
                monoColors = Mathf.Clamp(arch.monoColors, 1, 7),
                biColorKinds = Mathf.Clamp(arch.biColorKinds, 0, 21),
                biColorShare = Mathf.Clamp01(arch.biColorShare),
                taskMin = 3,
                taskMax = 3,
                noise = Mathf.Clamp01(arch.noise),
                maxWait = Mathf.Clamp(arch.maxWait, 0, Mathf.Max(1, arch.capacity - 2)),
                clouds = clouds,
                caves = caves,
                caveSize = arch.caveSize,
                bamboos = bamboos,
                magneticSchools = magneticSchools,
                jadeSluices = jadeSluices,
                resonanceBubbles = resonanceBubbles,
                capacity = Mathf.Clamp(arch.capacity, 8, 18),
            };
        }

        public static LevelDefinition Generate(
            int seasonNumber,
            int stage,
            int totalStages,
            int seedOverride = 0,
            int stageSeedOverride = 0,
            int spotlightOverride = -1)
        {
            int safeSeason = Math.Max(1, seasonNumber);
            int safeTotal = Math.Max(1, totalStages);
            int clampedStage = Mathf.Clamp(stage, 1, safeTotal);

            var gen = BuildParams(
                safeSeason,
                clampedStage,
                safeTotal,
                out LevelDifficulty difficulty,
                out int rewardGems,
                out string spotlightName,
                seedOverride,
                stageSeedOverride,
                spotlightOverride);

            string seedSrc = stageSeedOverride > 0
                ? $"StageOverride({stageSeedOverride})"
                : (seedOverride > 0 ? $"Remote({seedOverride})" : $"Season({safeSeason})");

            var def = ScriptableObject.CreateInstance<LevelDefinition>();
            def.name = $"Challenge_S{safeSeason}_Stage{clampedStage}";
            def.levelNumber = clampedStage;
            def.difficulty = difficulty;
            def.rewardGems = rewardGems;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                gen.seed = ComputeSeed(safeSeason, clampedStage, attempt, seedOverride, stageSeedOverride);
                def.gen = JsonUtility.FromJson<LevelGenParams>(JsonUtility.ToJson(gen));
                def.Apply(LevelGenerator.Generate(def.gen));
                if (def.Validate() == null)
                {
                    def.designNote = $"Weekly Challenge S{safeSeason} Stage {clampedStage}/{safeTotal} | Curve={difficulty} | Spotlight={spotlightName} | SeedSrc={seedSrc} | Seed={def.gen.seed}";
                    return def;
                }
            }

            // Guaranteed valid fallback if mechanic overlays collided
            gen.seed = ComputeSeed(safeSeason, clampedStage, 99, seedOverride, stageSeedOverride);
            gen.caves = 0;
            gen.bamboos = 0;
            gen.jadeSluices = 0;
            def.gen = JsonUtility.FromJson<LevelGenParams>(JsonUtility.ToJson(gen));
            def.Apply(LevelGenerator.Generate(def.gen));
            def.designNote = $"Weekly Challenge S{safeSeason} Stage {clampedStage}/{safeTotal} | Curve={difficulty} | Spotlight={spotlightName} | SeedSrc={seedSrc} | Seed={def.gen.seed} | Fallback";
            return def;
        }

        private static StageArchetype EvaluateCurve(int stage, int totalStages)
        {
            if (totalStages == CurveMilestones.Length && stage >= 1 && stage <= CurveMilestones.Length)
                return CurveMilestones[stage - 1];

            float t = totalStages <= 1 ? 1f : Mathf.Clamp01((stage - 1f) / (totalStages - 1f));
            float scaled = t * (CurveMilestones.Length - 1);
            int lo = Mathf.Clamp(Mathf.FloorToInt(scaled), 0, CurveMilestones.Length - 1);
            int hi = Mathf.Clamp(lo + 1, 0, CurveMilestones.Length - 1);
            float u = scaled - lo;

            StageArchetype a = CurveMilestones[lo];
            StageArchetype b = CurveMilestones[hi];

            return new StageArchetype
            {
                name = u < 0.5f ? a.name : b.name,
                difficulty = t >= 0.45f ? LevelDifficulty.SuperHard : LevelDifficulty.Hard,
                fishCount = Mathf.RoundToInt(Mathf.Lerp(a.fishCount, b.fishCount, u)),
                slots = u < 0.5f ? a.slots : b.slots,
                lanes = 4,
                monoColors = 7,
                biColorKinds = Mathf.RoundToInt(Mathf.Lerp(a.biColorKinds, b.biColorKinds, u)),
                biColorShare = Mathf.Lerp(a.biColorShare, b.biColorShare, u),
                noise = Mathf.Lerp(a.noise, b.noise, u),
                maxWait = Mathf.RoundToInt(Mathf.Lerp(a.maxWait, b.maxWait, u)),
                clouds = Mathf.RoundToInt(Mathf.Lerp(a.clouds, b.clouds, u)),
                caves = Mathf.RoundToInt(Mathf.Lerp(a.caves, b.caves, u)),
                caveSize = Mathf.RoundToInt(Mathf.Lerp(a.caveSize, b.caveSize, u)),
                bamboos = Mathf.RoundToInt(Mathf.Lerp(a.bamboos, b.bamboos, u)),
                magneticSchools = Mathf.RoundToInt(Mathf.Lerp(a.magneticSchools, b.magneticSchools, u)),
                jadeSluices = Mathf.RoundToInt(Mathf.Lerp(a.jadeSluices, b.jadeSluices, u)),
                resonanceBubbles = Mathf.RoundToInt(Mathf.Lerp(a.resonanceBubbles, b.resonanceBubbles, u)),
                capacity = Mathf.RoundToInt(Mathf.Lerp(a.capacity, b.capacity, u)),
                rewardGems = Mathf.RoundToInt(Mathf.Lerp(a.rewardGems, b.rewardGems, u)),
            };
        }
    }
}
