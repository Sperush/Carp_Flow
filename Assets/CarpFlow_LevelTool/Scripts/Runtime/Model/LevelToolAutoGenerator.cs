using System;
using System.Collections.Generic;
using System.Linq;
using CarpFlow.Gameplay;
using UnityEngine;

namespace CarpFlow.LevelTool
{
    public enum QuickGenMode
    {
        AutoByTargetWinRate,
        ManualParams
    }

    public struct TargetWrProfile
    {
        public LevelDifficulty difficulty;
        public int rewardGems;
        public int fishCount;
        public int taskSize;
        public int lanes;
        public int slots;
        public int pondCapacity;
        public int monoColors;
        public int biColorKinds;
        public float biColorShare;
        public int clouds;
        public int caves;
        public int caveSize;
        public int bamboos;
        public int magneticSchools;
        public float noise;
        public int maxWait;
    }

    public sealed class QuickGenOptions
    {
        public QuickGenMode mode = QuickGenMode.AutoByTargetWinRate;
        public float targetWinRate = 80f;
        public int simRuns = 60;
        public bool useCustomColors;
        public readonly HashSet<int> selectedMonoIndices = new() { 0, 1 };
        public readonly HashSet<KoiColor> selectedBiColors = new();
    }

    public struct MonoBiBreakdown
    {
        public int totalTasks;
        public int monoTasks;
        public int biTasks;
        public int monoFish;
        public int biFish;
        public int activeMonoKinds;
        public int activeBiKinds;
    }

    public sealed class LevelEvalReport
    {
        public bool hasMonteCarlo;
        public bool solvable;
        public float pMiss;
        public int inversions;
        public float iBlock;
        public int totalFish;
        public int totalClouds;
        public int totalCaveFish;
        public int totalBamboos;
        public int totalMagneticSchools;
        public int totalJadeSluices;
        public int totalResonanceBubbles;
        public float staticScore;
        public float smartWinRate;
        public float randomWinRate;
        public float avgPondPeak;
        public float finalDiffScore;
        public string verdict;
    }

    public sealed class AutoTuneResult
    {
        public bool success;
        public string errorMessage;
        public int attemptsUsed;
        public int finalSeed;
        public float finalNoise;
        public int finalMaxWait;
        public int finalPondCap;
        public LevelEvalReport eval;
    }

    /// <summary>
    /// Runtime-safe level generator, Progression V5 Blueprint preset filler, Monte Carlo Smart/Random Bot evaluator,
    /// and Target-Winrate Auto-Tuner matching Unity Inspector's LevelDifficultyEvaluatorEditor.
    /// </summary>
    public static class LevelToolAutoGenerator
    {
        public static readonly KoiColor[] Ordered21BiColors =
        {
            KoiColor.Bi(0, 1), // #1  (L16-L20): Do - Vang
            KoiColor.Bi(0, 3), // #2  (L21-L25): Do - Luc
            KoiColor.Bi(1, 4), // #3  (L26-L30): Vang - Lam
            KoiColor.Bi(2, 5), // #4  (L31-L35): Cam - Tim
            KoiColor.Bi(3, 6), // #5  (L36-L40): Luc - Hong
            KoiColor.Bi(0, 4), // #6  (L41-L45): Do - Lam
            KoiColor.Bi(1, 5), // #7  (L46-L50): Vang - Tim
            KoiColor.Bi(2, 6), // #8  (L51-L55): Cam - Hong
            KoiColor.Bi(3, 4), // #9  (L56-L60): Luc - Lam
            KoiColor.Bi(0, 5), // #10 (L61-L65): Do - Tim
            KoiColor.Bi(1, 6), // #11 (L66-L70): Vang - Hong
            KoiColor.Bi(2, 3), // #12 (L71-L75): Cam - Luc
            KoiColor.Bi(4, 6), // #13 (L76-L80): Lam - Hong
            KoiColor.Bi(0, 2), // #14 (L81-L85): Do - Cam
            KoiColor.Bi(1, 3), // #15 (L86-L90): Vang - Luc
            KoiColor.Bi(2, 4), // #16 (L91-L95): Cam - Lam
            KoiColor.Bi(3, 5), // #17 (L96-L100): Luc - Tim
            KoiColor.Bi(4, 5), // #18 (L101-L105): Lam - Tim
            KoiColor.Bi(5, 6), // #19 (L106-L110): Tim - Hong
            KoiColor.Bi(0, 6), // #20 (L111-L115): Do - Hong
            KoiColor.Bi(1, 2), // #21 (L116-L120): Vang - Cam
        };

        private static readonly Dictionary<int, (int active, int unlocked)> L1ToL15Plan = new()
        {
            { 1,  (2, 2) },
            { 2,  (3, 3) },
            { 3,  (3, 3) },
            { 4,  (4, 4) },
            { 5,  (4, 4) },
            { 6,  (3, 4) },
            { 7,  (5, 5) },
            { 8,  (5, 5) },
            { 9,  (4, 5) },
            { 10, (6, 6) },
            { 11, (6, 6) },
            { 12, (7, 7) },
            { 13, (7, 7) },
            { 14, (4, 7) },
            { 15, (7, 7) },
        };

        private struct ActiveMechFlags
        {
            public bool cloud;
            public bool cave;
            public bool bamboo;
            public bool magneticSchool;
            public bool jadeSluice;
            public bool resonanceBubble;

            public static ActiveMechFlags Detect()
            {
                var probe = new LaneSpec
                {
                    caveCount = 1,
                    bambooTask = 0,
                    jadeSluiceState = 1,
                    fish = new List<FishSpec>
                    {
                        new()
                        {
                            color = KoiColor.Mono(0),
                            cloud = true,
                            magneticSchoolCount = 3,
                            resonanceBubble = true
                        }
                    }
                };
                var flags = new ActiveMechFlags();
                foreach (var m in LaneMechanic.CreateFor(probe))
                {
                    if (m == null) continue;
                    switch (m.MechanicId)
                    {
                        case "Cloud": flags.cloud = true; break;
                        case "Cave": flags.cave = true; break;
                        case "Bamboo": flags.bamboo = true; break;
                        case "MagneticSchool": flags.magneticSchool = true; break;
                        case "JadeSluice": flags.jadeSluice = true; break;
                        case "ResonanceBubble": flags.resonanceBubble = true; break;
                    }
                }
                return flags;
            }
        }

        public static float ComputeSuggestedTargetWinRate(int levelNumber, LevelDifficulty diff)
        {
            int lvl = Mathf.Max(1, levelNumber);
            return diff switch
            {
                LevelDifficulty.Bonus => 97f,
                LevelDifficulty.Normal => Mathf.Max(76f, 100f - lvl * 0.24f),
                LevelDifficulty.Hard => Mathf.Max(46f, 70f - lvl * 0.22f),
                _ => Mathf.Max(34f, 50f - lvl * 0.20f),
            };
        }

        public static void GetProgressionCounts(int levelNum, out int activeMonoCount, out int unlockedMonoTotal, out int biKinds)
        {
            int lvl = Mathf.Max(1, levelNum);
            if (lvl <= 15)
            {
                var plan = L1ToL15Plan[lvl];
                activeMonoCount = plan.active;
                unlockedMonoTotal = plan.unlocked;
                biKinds = 0;
            }
            else
            {
                bool isRelaxBonus = lvl >= 25 && lvl % 10 == 5;
                activeMonoCount = isRelaxBonus ? 5 : 7;
                unlockedMonoTotal = 7;
                biKinds = Mathf.Min(21, 1 + (lvl - 16) / 5);
            }
        }

        public static void ApplyBlueprintV5(LevelDocument doc, QuickGenOptions opts)
        {
            if (doc == null) return;
            doc.gen ??= new LevelGenParams();

            int lvl = Mathf.Max(1, doc.levelNumber);
            GetProgressionCounts(lvl, out int monoColors, out _, out int biKinds);

            LevelDifficulty diffEnum;
            int gems;
            if (lvl % 10 == 0)
            {
                diffEnum = LevelDifficulty.SuperHard;
                gems = 25;
            }
            else if (lvl == 6 || lvl == 9 || lvl == 15 || (lvl >= 25 && lvl % 10 == 5))
            {
                diffEnum = LevelDifficulty.Bonus;
                gems = 15;
            }
            else if ((lvl % 5 == 3 || lvl % 5 == 4) && lvl >= 13)
            {
                diffEnum = LevelDifficulty.Hard;
                gems = 14;
            }
            else
            {
                diffEnum = LevelDifficulty.Normal;
                gems = 8;
            }

            float biShare;
            if (lvl <= 15) biShare = 0f;
            else if (diffEnum == LevelDifficulty.Bonus) biShare = 0.20f;
            else
            {
                float baseS = diffEnum == LevelDifficulty.Normal ? 0.25f : 0.35f;
                biShare = (float)Math.Round(Mathf.Min(0.70f, baseS + (lvl - 16) * 0.004f), 2);
            }

            int fishCnt;
            if (lvl == 1) fishCnt = 12;
            else if (lvl == 2) fishCnt = 18;
            else if (lvl == 3) fishCnt = 24;
            else if (lvl <= 15) fishCnt = Mathf.Min(45, 21 + (lvl / 2) * 3);
            else fishCnt = Mathf.Min(96, 42 + ((lvl - 15) / 4) * 3);
            if (diffEnum == LevelDifficulty.Bonus && lvl > 15) fishCnt = Mathf.Max(30, fishCnt - 12);

            int slots, lanes;
            if (lvl == 1) { slots = 4; lanes = 2; }
            else if (lvl == 2 || lvl == 3) { slots = 2; lanes = 3; }
            else if (lvl == 6 || lvl == 9 || lvl == 15 || diffEnum == LevelDifficulty.Bonus) { slots = 4; lanes = 3; }
            else if ((diffEnum == LevelDifficulty.Hard || diffEnum == LevelDifficulty.SuperHard) && lvl >= 10) { slots = 2; lanes = 4; }
            else { slots = 3; lanes = 4; }

            int clouds = (lvl < 5 || diffEnum == LevelDifficulty.Bonus)
                ? 0
                : Mathf.Min(20, 3 + (lvl - 5) / 5 + (diffEnum == LevelDifficulty.SuperHard ? 5 : (diffEnum == LevelDifficulty.Hard ? 3 : 0)));
            int caves = (lvl < 20 || diffEnum == LevelDifficulty.Bonus) ? 0 : ((diffEnum == LevelDifficulty.SuperHard && lvl >= 30) ? 2 : 1);
            int caveSize = caves == 0 ? 0 : (lvl < 40 ? 4 : 5);
            int bamboos = (lvl < 30 || diffEnum == LevelDifficulty.Bonus || diffEnum == LevelDifficulty.Normal) ? 0 : ((diffEnum == LevelDifficulty.SuperHard && lvl >= 60) ? 2 : 1);
            int magneticSchools = lvl < 35 ? 0 : (lvl == 35 ? 1 : (diffEnum == LevelDifficulty.Bonus ? 0 : (lvl >= 43 ? 2 : 1)));

            float noise;
            int maxWait, pondCap;
            if (lvl == 1) { noise = 0f; maxWait = 1; pondCap = 12; }
            else if (diffEnum == LevelDifficulty.Bonus) { noise = 0.35f; maxWait = 3; pondCap = 12; }
            else if (diffEnum == LevelDifficulty.Normal) { noise = (float)Math.Round(Mathf.Min(0.78f, 0.45f + lvl * 0.005f), 2); maxWait = 4; pondCap = lvl >= 26 ? 13 : 12; }
            else if (diffEnum == LevelDifficulty.Hard) { noise = 0.85f; maxWait = 5; pondCap = 11; }
            else { noise = 0.92f; maxWait = 6; pondCap = lvl == 10 ? 12 : 11; }

            doc.difficulty = diffEnum;
            doc.pondCapacity = pondCap;
            doc.slotCount = slots;
            doc.rewardGems = gems;
            while (doc.lanes.Count < lanes) doc.AddLane();
            while (doc.lanes.Count > lanes) doc.RemoveLane(doc.lanes.Count - 1);

            doc.gen.seed = 30000 + lvl * 100;
            doc.gen.fishCount = fishCnt;
            doc.gen.slots = slots;
            doc.gen.lanes = lanes;
            doc.gen.monoColors = monoColors;
            doc.gen.biColorKinds = biKinds;
            doc.gen.biColorShare = biShare;
            doc.gen.taskMin = 3;
            doc.gen.taskMax = 3;
            doc.gen.noise = noise;
            doc.gen.maxWait = maxWait;
            doc.gen.clouds = clouds;
            doc.gen.caves = caves;
            doc.gen.caveSize = caveSize;
            doc.gen.bamboos = bamboos;
            doc.gen.magneticSchools = magneticSchools;
            doc.gen.capacity = pondCap;

            if (opts != null)
            {
                opts.targetWinRate = ComputeSuggestedTargetWinRate(lvl, diffEnum);
                ApplyProgressionPaletteToOptions(lvl, opts);
            }
        }

        public static TargetWrProfile BuildProfileForTargetWinRate(float targetWinRate, int levelNumber)
        {
            float wr = Mathf.Clamp(targetWinRate, 1f, 100f);
            int RoundToStep3(float v) => Mathf.Clamp(((Mathf.RoundToInt(v) + 1) / 3) * 3, 12, 96);

            if (wr >= 92f)
            {
                float t = Mathf.Clamp01((100f - wr) / 8f);
                int biKinds = (levelNumber > 15 && wr < 98f) ? 2 : 0;
                return new TargetWrProfile
                {
                    difficulty = LevelDifficulty.Bonus,
                    rewardGems = 15,
                    slots = 4,
                    lanes = 3,
                    pondCapacity = 12,
                    fishCount = RoundToStep3(24f + t * 12f),
                    taskSize = 3,
                    monoColors = wr >= 96f ? 4 : 5,
                    biColorKinds = biKinds,
                    biColorShare = biKinds > 0 ? 0.20f : 0f,
                    clouds = 0,
                    caves = 0,
                    caveSize = 0,
                    bamboos = 0,
                    magneticSchools = 0,
                    noise = (float)Math.Round(0.15f + t * 0.23f, 2),
                    maxWait = wr >= 96f ? 2 : 3
                };
            }

            if (wr >= 72f)
            {
                float t = Mathf.Clamp01((92f - wr) / 20f);
                int biKinds = (wr >= 87f && levelNumber <= 15) ? 0 : Mathf.RoundToInt(Mathf.Lerp(2f, 5f, t));
                int caves = t >= 0.55f ? 1 : 0;
                return new TargetWrProfile
                {
                    difficulty = LevelDifficulty.Normal,
                    rewardGems = 8,
                    slots = 3,
                    lanes = 4,
                    pondCapacity = t < 0.5f ? 13 : 12,
                    fishCount = RoundToStep3(36f + t * 18f),
                    taskSize = 3,
                    monoColors = Mathf.RoundToInt(Mathf.Lerp(5f, 7f, t)),
                    biColorKinds = biKinds,
                    biColorShare = biKinds == 0 ? 0f : (float)Math.Round(Mathf.Lerp(0.22f, 0.36f, t), 2),
                    clouds = Mathf.RoundToInt(Mathf.Lerp(2f, 8f, t)),
                    caves = caves,
                    caveSize = caves > 0 ? 4 : 0,
                    bamboos = 0,
                    magneticSchools = t >= 0.70f ? 1 : 0,
                    noise = (float)Math.Round(Mathf.Lerp(0.45f, 0.74f, t), 2),
                    maxWait = t < 0.5f ? 3 : 4
                };
            }

            if (wr >= 48f)
            {
                float t = Mathf.Clamp01((72f - wr) / 24f);
                return new TargetWrProfile
                {
                    difficulty = LevelDifficulty.Hard,
                    rewardGems = 14,
                    slots = 2,
                    lanes = 4,
                    pondCapacity = t < 0.55f ? 12 : 11,
                    fishCount = RoundToStep3(48f + t * 18f),
                    taskSize = 3,
                    monoColors = 7,
                    biColorKinds = Mathf.RoundToInt(Mathf.Lerp(3f, 8f, t)),
                    biColorShare = (float)Math.Round(Mathf.Lerp(0.32f, 0.48f, t), 2),
                    clouds = Mathf.RoundToInt(Mathf.Lerp(7f, 13f, t)),
                    caves = t >= 0.65f ? 2 : 1,
                    caveSize = 4,
                    bamboos = 1,
                    magneticSchools = t >= 0.40f ? 1 : 0,
                    noise = (float)Math.Round(Mathf.Lerp(0.72f, 0.88f, t), 2),
                    maxWait = t < 0.5f ? 4 : 5
                };
            }

            {
                float t = Mathf.Clamp01((48f - wr) / 47f);
                return new TargetWrProfile
                {
                    difficulty = LevelDifficulty.SuperHard,
                    rewardGems = 25,
                    slots = 2,
                    lanes = 4,
                    pondCapacity = t < 0.55f ? 11 : 10,
                    fishCount = RoundToStep3(54f + t * 24f),
                    taskSize = 3,
                    monoColors = 7,
                    biColorKinds = Mathf.RoundToInt(Mathf.Lerp(5f, 12f, t)),
                    biColorShare = (float)Math.Round(Mathf.Lerp(0.42f, 0.62f, t), 2),
                    clouds = Mathf.RoundToInt(Mathf.Lerp(11f, 17f, t)),
                    caves = 2,
                    caveSize = t >= 0.45f ? 5 : 4,
                    bamboos = t >= 0.50f ? 2 : 1,
                    magneticSchools = t >= 0.35f ? 2 : 1,
                    noise = (float)Math.Round(Mathf.Lerp(0.84f, 0.96f, t), 2),
                    maxWait = t < 0.5f ? 6 : 7
                };
            }
        }

        public static TargetWrProfile ApplyProfileForTargetWinRate(LevelDocument doc, QuickGenOptions opts)
        {
            float targetWr = opts != null ? opts.targetWinRate : 80f;
            int lvl = doc != null ? doc.levelNumber : 1;
            var profile = BuildProfileForTargetWinRate(targetWr, lvl);
            if (doc == null) return profile;

            doc.gen ??= new LevelGenParams();
            doc.difficulty = profile.difficulty;
            doc.rewardGems = profile.rewardGems;
            doc.slotCount = profile.slots;
            doc.pondCapacity = profile.pondCapacity;
            while (doc.lanes.Count < profile.lanes) doc.AddLane();
            while (doc.lanes.Count > profile.lanes) doc.RemoveLane(doc.lanes.Count - 1);

            doc.gen.fishCount = profile.fishCount;
            doc.gen.taskMin = profile.taskSize;
            doc.gen.taskMax = profile.taskSize;
            doc.gen.lanes = profile.lanes;
            doc.gen.slots = profile.slots;
            doc.gen.capacity = profile.pondCapacity;
            doc.gen.monoColors = profile.monoColors;
            doc.gen.biColorKinds = profile.biColorKinds;
            doc.gen.biColorShare = profile.biColorShare;
            doc.gen.clouds = profile.clouds;
            doc.gen.caves = profile.caves;
            doc.gen.caveSize = profile.caveSize;
            doc.gen.bamboos = profile.bamboos;
            doc.gen.magneticSchools = profile.magneticSchools;
            doc.gen.noise = profile.noise;
            doc.gen.maxWait = profile.maxWait;

            if (opts != null)
            {
                opts.selectedMonoIndices.Clear();
                for (int i = 0; i < Mathf.Clamp(profile.monoColors, 1, 7); i++)
                    opts.selectedMonoIndices.Add(i);

                opts.selectedBiColors.Clear();
                for (int i = 0; i < Mathf.Clamp(profile.biColorKinds, 0, Ordered21BiColors.Length); i++)
                    opts.selectedBiColors.Add(Ordered21BiColors[i].Normalized());
            }

            return profile;
        }

        public static AutoTuneResult GenerateFromTargetWinRate(LevelDocument doc, QuickGenOptions opts, int? seedOverride = null)
        {
            if (doc == null) return new AutoTuneResult { success = false, errorMessage = "Không có LevelDocument." };
            ApplyProfileForTargetWinRate(doc, opts);
            doc.gen.seed = seedOverride.HasValue ? Mathf.Max(1, seedOverride.Value) : UnityEngine.Random.Range(1000, 99999);

            bool prevCustom = opts != null && opts.useCustomColors;
            if (opts != null) opts.useCustomColors = false;
            var res = AutoTune(doc, opts);
            if (opts != null)
            {
                opts.useCustomColors = prevCustom;
                if (res != null && res.success)
                    SyncCustomColorsFromDocument(doc, opts);
            }
            return res;
        }

        public static void ApplyProgressionPaletteToOptions(int levelNum, QuickGenOptions opts)
        {
            if (opts == null) return;
            GetProgressionCounts(levelNum, out int activeMono, out _, out int biKinds);
            opts.selectedMonoIndices.Clear();
            for (int i = 0; i < Mathf.Clamp(activeMono, 1, 7); i++)
                opts.selectedMonoIndices.Add(i);

            opts.selectedBiColors.Clear();
            for (int i = 0; i < Mathf.Clamp(biKinds, 0, Ordered21BiColors.Length); i++)
                opts.selectedBiColors.Add(Ordered21BiColors[i].Normalized());
        }

        public static void SyncCustomColorsFromDocument(LevelDocument doc, QuickGenOptions opts)
        {
            if (doc == null || opts == null) return;
            opts.selectedMonoIndices.Clear();
            opts.selectedBiColors.Clear();

            void Record(KoiColor raw)
            {
                var c = raw.Normalized();
                if (c.IsMono) opts.selectedMonoIndices.Add(Mathf.Clamp(c.a, 0, 6));
                else opts.selectedBiColors.Add(c);
            }

            if (doc.tasks != null)
                for (int i = 0; i < doc.tasks.Count; i++) Record(doc.tasks[i].color);

            if (doc.lanes != null)
                for (int l = 0; l < doc.lanes.Count; l++)
                    for (int f = 0; f < doc.lanes[l].fish.Count; f++) Record(doc.lanes[l].fish[f].color);

            if (opts.selectedMonoIndices.Count == 0 && opts.selectedBiColors.Count == 0)
                ApplyProgressionPaletteToOptions(doc.levelNumber, opts);
        }

        public static MonoBiBreakdown ComputeBreakdown(LevelDocument doc, QuickGenOptions opts)
        {
            var g = doc?.gen ?? new LevelGenParams();
            int fishCount = Mathf.Max(1, g.fishCount);
            int taskSize = Mathf.Max(1, g.taskMin <= 0 ? 3 : g.taskMin);
            var sizes = BuildTaskSizes(fishCount, taskSize);
            int totalTasks = sizes.Count;

            int monoKinds = opts != null && opts.useCustomColors
                ? opts.selectedMonoIndices.Count
                : Mathf.Clamp(g.monoColors, 0, 7);
            int biKinds = opts != null && opts.useCustomColors
                ? opts.selectedBiColors.Count
                : Mathf.Clamp(g.biColorKinds, 0, 21);

            int numBiTasks;
            if (biKinds <= 0 && monoKinds <= 0)
            {
                numBiTasks = 0;
            }
            else if (biKinds <= 0)
            {
                numBiTasks = 0;
            }
            else if (monoKinds <= 0)
            {
                numBiTasks = totalTasks;
            }
            else
            {
                numBiTasks = Mathf.Clamp(Mathf.RoundToInt(totalTasks * Mathf.Clamp01(g.biColorShare)), 0, totalTasks);
            }

            int numMonoTasks = totalTasks - numBiTasks;
            int biFish = 0;
            for (int i = 0; i < numBiTasks; i++) biFish += sizes[i];
            int monoFish = fishCount - biFish;

            return new MonoBiBreakdown
            {
                totalTasks = totalTasks,
                monoTasks = numMonoTasks,
                biTasks = numBiTasks,
                monoFish = monoFish,
                biFish = biFish,
                activeMonoKinds = monoKinds,
                activeBiKinds = biKinds
            };
        }

        public static LevelDocument GenerateCandidate(
            LevelDocument templateDoc, QuickGenOptions opts, int seed, float noise, int maxWait, int pondCap)
        {
            if (templateDoc == null) return null;
            var g = templateDoc.gen ?? new LevelGenParams();
            var activeMechs = ActiveMechFlags.Detect();
            var rng = new System.Random(seed);

            int lvlNum = Mathf.Max(1, templateDoc.levelNumber);
            int slots = Mathf.Clamp(templateDoc.slotCount, 2, 4);
            int lanesCount = Mathf.Clamp(templateDoc.lanes != null && templateDoc.lanes.Count > 0 ? templateDoc.lanes.Count : g.lanes, 2, 4);
            int fishCount = Mathf.Max(1, g.fishCount);
            int taskSize = Mathf.Max(1, g.taskMin <= 0 ? 3 : g.taskMin);
            int cap = Mathf.Clamp(pondCap, 6, 20);

            List<KoiColor> chosenMonoPool;
            List<KoiColor> chosenBiPool;

            if (opts != null && opts.useCustomColors)
            {
                chosenMonoPool = opts.selectedMonoIndices
                    .Where(idx => idx >= 0 && idx < 7)
                    .OrderBy(idx => idx)
                    .Select(KoiColor.Mono)
                    .ToList();
                chosenBiPool = opts.selectedBiColors
                    .Select(c => c.Normalized())
                    .Where(c => !c.IsMono)
                    .OrderBy(c => c.Key)
                    .ToList();

                if (chosenMonoPool.Count == 0 && chosenBiPool.Count == 0)
                    return null;

                Shuffle(chosenMonoPool, rng);
                Shuffle(chosenBiPool, rng);
            }
            else
            {
                GetProgressionCounts(lvlNum, out _, out int progUnlocked, out _);
                int wantMono = Mathf.Clamp(g.biColorKinds <= 0 ? Mathf.Max(1, g.monoColors) : g.monoColors, 0, 7);
                int wantBi = Mathf.Clamp(g.biColorKinds, 0, 21);
                if (wantMono == 0 && wantBi == 0) wantMono = 2;

                int unlockedMonoTotal = Mathf.Clamp(Mathf.Max(wantMono, progUnlocked), 1, 7);
                var unlockedMonoPool = Enumerable.Range(0, unlockedMonoTotal).Select(KoiColor.Mono).ToList();
                chosenMonoPool = wantMono == 0
                    ? new List<KoiColor>()
                    : (wantMono < unlockedMonoPool.Count
                        ? unlockedMonoPool.OrderBy(_ => rng.Next()).Take(wantMono).ToList()
                        : unlockedMonoPool.Take(wantMono).ToList());

                var fullBiPool = Ordered21BiColors.Take(wantBi).ToList();
                if (fullBiPool.Count <= 6)
                {
                    chosenBiPool = fullBiPool;
                }
                else
                {
                    var latest3 = fullBiPool.Skip(fullBiPool.Count - 3).ToList();
                    var olderSample = fullBiPool.Take(fullBiPool.Count - 3).OrderBy(_ => rng.Next()).Take(Mathf.Min(4, fullBiPool.Count - 3)).ToList();
                    chosenBiPool = latest3.Concat(olderSample).ToList();
                }
            }

            var sizes = BuildTaskSizes(fishCount, taskSize);
            int numTasks = sizes.Count;

            int numBiTasks;
            if (chosenBiPool.Count == 0) numBiTasks = 0;
            else if (chosenMonoPool.Count == 0) numBiTasks = numTasks;
            else numBiTasks = Mathf.Clamp(Mathf.RoundToInt(numTasks * Mathf.Clamp01(g.biColorShare)), 0, numTasks);

            int numMonoTasks = numTasks - numBiTasks;

            var rawColors = new List<KoiColor>(numTasks);
            for (int i = 0; i < numMonoTasks; i++)
                rawColors.Add(chosenMonoPool[i % chosenMonoPool.Count]);
            for (int i = 0; i < numBiTasks; i++)
                rawColors.Add(chosenBiPool[i % chosenBiPool.Count]);

            rawColors = rawColors.OrderBy(_ => rng.Next()).ToList();

            var optColors = new List<KoiColor>(numTasks);
            int fullPaletteLen = chosenMonoPool.Count + chosenBiPool.Count;
            while (rawColors.Count > 0)
            {
                int win = Mathf.Min(optColors.Count, Mathf.Max(2, Mathf.Min(6, fullPaletteLen - 2)));
                var recent = win > 0 ? new HashSet<KoiColor>(optColors.Skip(optColors.Count - win)) : new HashSet<KoiColor>();
                var cands = rawColors.Where(c => !recent.Contains(c)).ToList();
                var chosen = cands.Count > 0 ? cands[rng.Next(cands.Count)] : rawColors[0];
                optColors.Add(chosen);
                rawColors.Remove(chosen);
            }

            // Preserve varied remainder task sizes cleanly in random order
            Shuffle(sizes, rng);

            var cand = templateDoc.DeepClone();
            cand.pondCapacity = cap;
            cand.slotCount = slots;
            cand.tasks = new List<TaskSpec>(numTasks);
            for (int i = 0; i < numTasks; i++)
                cand.tasks.Add(new TaskSpec { color = optColors[i], count = sizes[i] });

            cand.lanes = Enumerable.Range(0, lanesCount).Select(_ => new LaneSpec { bambooTask = -1 }).ToList();

            int bamboos = Mathf.Clamp(g.bamboos, 0, Mathf.Max(0, lanesCount - 1));
            var lockedLanes = new Dictionary<int, int>();
            if (bamboos > 0 && cand.tasks.Count >= 3)
            {
                for (int b = 0; b < bamboos; b++)
                {
                    int lIdx = lanesCount - 1 - b;
                    int loT = Mathf.Min(1 + b * 2, cand.tasks.Count - 2);
                    int hiT = Mathf.Clamp(3 + b * 2, loT + 1, cand.tasks.Count - 1);
                    int unlockT = rng.Next(loT, hiT + 1);
                    cand.lanes[lIdx].bambooTask = unlockT;
                    lockedLanes[lIdx] = unlockT;
                }
            }

            var remFishPerTask = cand.tasks
                .Select(t => Enumerable.Range(0, t.count).Select(_ => new FishSpec { color = t.color }).ToList())
                .ToList();

            bool isEasyTier = cand.difficulty == LevelDifficulty.Normal || cand.difficulty == LevelDifficulty.Bonus;
            float trapProb = isEasyTier ? noise : Mathf.Min(0.96f, noise + 0.12f);

            for (int curT = 0; curT < cand.tasks.Count; curT++)
            {
                var curList = remFishPerTask[curT];
                if (curList.Count == 0) continue;

                var availLanes = Enumerable.Range(0, lanesCount)
                    .Where(l => !(lockedLanes.ContainsKey(l) && curT <= lockedLanes[l])).ToList();
                if (availLanes.Count == 0) availLanes.Add(0);

                int activeEnd = Mathf.Min(cand.tasks.Count, curT + slots);
                var activeColors = new HashSet<KoiColor>();
                for (int k = curT; k < activeEnd; k++) activeColors.Add(cand.tasks[k].color);

                if (noise > 0.01f && curT >= 1 && rng.NextDouble() < trapProb)
                {
                    int safeWait = Mathf.Max(0, maxWait);
                    int searchLim = Mathf.Min(cand.tasks.Count, activeEnd + safeWait + 2);
                    var blockers = new List<(int futT, FishSpec f)>();

                    for (int futT = activeEnd; futT < searchLim; futT++)
                    {
                        if (!activeColors.Contains(cand.tasks[futT].color) && remFishPerTask[futT].Count > 0)
                        {
                            int maxB = isEasyTier ? 1 : 2;
                            int borrow = Mathf.Min(remFishPerTask[futT].Count, rng.Next(1, maxB + 1));
                            for (int b = 0; b < borrow; b++)
                            {
                                var bf = remFishPerTask[futT][0];
                                remFishPerTask[futT].RemoveAt(0);
                                blockers.Add((futT, bf));
                            }
                        }
                    }

                    if (blockers.Count > 0)
                    {
                        int maxTrap = isEasyTier
                            ? Mathf.Max(2, (int)((cap - 4) * Mathf.Min(0.85f, noise)))
                            : Mathf.Max(availLanes.Count, (int)((cap - 2) * Mathf.Min(1f, noise * 1.1f)));

                        var selected = blockers.Take(maxTrap).ToList();
                        foreach (var unused in blockers.Skip(maxTrap))
                            remFishPerTask[unused.futT].Add(unused.f);

                        for (int idxB = 0; idxB < selected.Count; idxB++)
                        {
                            var (futT, bf) = selected[idxB];
                            var validL = availLanes.Where(l => !(lockedLanes.ContainsKey(l) && futT <= lockedLanes[l])).ToList();
                            if (validL.Count == 0) validL.Add(0);
                            int chosenL = idxB < validL.Count ? validL[idxB] : validL[rng.Next(validL.Count)];
                            cand.lanes[chosenL].fish.Add(bf);
                        }
                    }
                }

                while (curList.Count > 0)
                {
                    var f = curList[0];
                    curList.RemoveAt(0);
                    int chosenL = availLanes.OrderBy(l => cand.lanes[l].fish.Count + rng.NextDouble() * 1.5).First();
                    cand.lanes[chosenL].fish.Add(f);
                }
            }

            // Caves
            int cavesAssigned = 0;
            int caveSize = Mathf.Max(1, g.caveSize);
            for (int lIdx = lanesCount - 1; lIdx >= 0 && cavesAssigned < g.caves; lIdx--)
            {
                var laneFish = cand.lanes[lIdx].fish;
                int effCave = Mathf.Min(caveSize, laneFish.Count - 2);
                if (effCave >= 1 && laneFish.Count >= 3)
                {
                    cand.lanes[lIdx].caveCount = effCave;
                    cand.lanes[lIdx].caveFrontCount = 1;
                    var caveGroup = laneFish.GetRange(1, effCave);
                    laneFish.RemoveRange(1, effCave);
                    laneFish.AddRange(caveGroup);
                    cavesAssigned++;
                }
            }

            // Magnetic Schools (unbounded multi-pass, non-overlapping)
            if (g.magneticSchools > 0 && activeMechs.magneticSchool)
            {
                int addedSchools = 0;
                bool placedAny = true;
                while (addedSchools < g.magneticSchools && placedAny)
                {
                    placedAny = false;
                    for (int lIdx = 0; lIdx < lanesCount && addedSchools < g.magneticSchools; lIdx++)
                    {
                        var laneFish = cand.lanes[lIdx].fish;
                        int visLim = laneFish.Count - cand.lanes[lIdx].caveCount;
                        if (visLim < 4) continue;
                        int startIdx = (lvlNum == 35 && addedSchools == 0) ? 0 : 1;
                        if (TryPlaceMagneticSchoolInLane(laneFish, visLim, startIdx))
                        {
                            addedSchools++;
                            placedAny = true;
                        }
                    }
                }
            }

            // Clouds
            if (g.clouds > 0)
            {
                var cloudCands = new List<(int l, int f)>();
                for (int lIdx = 0; lIdx < lanesCount; lIdx++)
                {
                    int visLim = cand.lanes[lIdx].fish.Count - cand.lanes[lIdx].caveCount;
                    for (int fIdx = 1; fIdx < visLim; fIdx++) cloudCands.Add((lIdx, fIdx));
                }
                foreach (var (l, f) in cloudCands.OrderBy(_ => rng.Next()).Take(g.clouds))
                    cand.lanes[l].fish[f].cloud = true;
            }

            cand.ClampMechanics();
            return cand;
        }

        public static AutoTuneResult GenerateSingle(LevelDocument doc, QuickGenOptions opts)
        {
            if (doc == null) return new AutoTuneResult { success = false, errorMessage = "Không có LevelDocument." };
            doc.gen ??= new LevelGenParams();
            doc.gen.lanes = Mathf.Clamp(doc.lanes.Count, 2, 4);
            doc.gen.slots = Mathf.Clamp(doc.slotCount, 2, 4);
            doc.gen.capacity = Mathf.Clamp(doc.pondCapacity, 6, 20);

            int seed = Mathf.Max(1, doc.gen.seed);
            var cand = GenerateCandidate(doc, opts, seed, doc.gen.noise, doc.gen.maxWait, doc.pondCapacity);
            if (cand == null)
            {
                return new AutoTuneResult
                {
                    success = false,
                    errorMessage = "Hãy chọn ít nhất 1 màu Đơn sắc hoặc Nhị sắc trước khi sinh màn."
                };
            }

            doc.tasks = cand.tasks;
            doc.lanes = cand.lanes;
            doc.slotCount = cand.slotCount;
            doc.pondCapacity = cand.pondCapacity;
            doc.gen.seed = seed;

            int runs = opts != null ? Mathf.Max(1, opts.simRuns) : 60;
            var ev = Evaluate(doc, runs);
            return new AutoTuneResult
            {
                success = true,
                attemptsUsed = 1,
                finalSeed = seed,
                finalNoise = doc.gen.noise,
                finalMaxWait = doc.gen.maxWait,
                finalPondCap = doc.pondCapacity,
                eval = ev
            };
        }

        public static AutoTuneResult AutoTune(LevelDocument doc, QuickGenOptions opts)
        {
            if (doc == null) return new AutoTuneResult { success = false, errorMessage = "Không có LevelDocument." };
            doc.gen ??= new LevelGenParams();
            doc.gen.lanes = Mathf.Clamp(doc.lanes.Count, 2, 4);
            doc.gen.slots = Mathf.Clamp(doc.slotCount, 2, 4);
            doc.gen.capacity = Mathf.Clamp(doc.pondCapacity, 6, 20);

            int baseSeed = Mathf.Max(1, doc.gen.seed);
            float currNoise = Mathf.Clamp01(doc.gen.noise);
            int currWait = Mathf.Max(0, doc.gen.maxWait);
            int currCap = Mathf.Clamp(doc.pondCapacity, 8, 18);
            float targetWr = opts != null ? Mathf.Clamp(opts.targetWinRate, 1f, 100f) : 80f;

            bool isHardTier = doc.difficulty == LevelDifficulty.Hard || doc.difficulty == LevelDifficulty.SuperHard;
            int maxAttempts = isHardTier ? 28 : 20;

            LevelDocument bestCand = null;
            int bestSeed = baseSeed;
            float bestNoise = currNoise;
            int bestWait = currWait;
            float minErr = float.MaxValue;
            int attemptsUsed = 0;

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                attemptsUsed = attempt + 1;
                int testSeed = baseSeed + attempt * 29 + 7;
                var cand = GenerateCandidate(doc, opts, testSeed, currNoise, currWait, currCap);
                if (cand == null)
                {
                    return new AutoTuneResult
                    {
                        success = false,
                        errorMessage = "Hãy chọn ít nhất 1 màu Đơn sắc hoặc Nhị sắc trước khi Auto-Tune."
                    };
                }

                var ev = Evaluate(cand, 36);
                bool hasSol = ev.smartWinRate > 0f || LevelSolver.Solve(cand, 32).Solvable;
                float tierFloor = doc.difficulty == LevelDifficulty.SuperHard ? 24f : (doc.difficulty == LevelDifficulty.Hard ? 38f : 58f);
                float minValidWr = Mathf.Clamp(Mathf.Min(tierFloor, targetWr * 0.65f), 1f, 95f);

                if (hasSol && ev.smartWinRate >= minValidWr)
                {
                    float err = Mathf.Abs(ev.smartWinRate - targetWr);
                    if (doc.difficulty != LevelDifficulty.Bonus && targetWr < 92f && ev.avgPondPeak < 20f)
                        err += (24f - ev.avgPondPeak) * 1.5f;
                    if (doc.difficulty == LevelDifficulty.Normal && doc.levelNumber >= 15 && ev.randomWinRate < 20f)
                        err += (22f - ev.randomWinRate) * 0.7f;

                    if (err < minErr)
                    {
                        minErr = err;
                        bestCand = cand;
                        bestSeed = testSeed;
                        bestNoise = currNoise;
                        bestWait = currWait;
                        if (err <= 3.0f) break;
                    }
                }
                else if (hasSol && bestCand == null)
                {
                    bestCand = cand;
                    bestSeed = testSeed;
                    bestNoise = currNoise;
                    bestWait = currWait;
                }

                if (ev.smartWinRate > targetWr + 4f || (doc.difficulty != LevelDifficulty.Bonus && targetWr < 92f && ev.avgPondPeak < 18f))
                {
                    currNoise = Mathf.Clamp01(currNoise + 0.08f);
                    if (attempt % 2 == 1) currWait++;
                    if (attempt == maxAttempts / 2 && ev.smartWinRate > targetWr + 10f && currCap > 9)
                        currCap--;
                }
                else if (!hasSol || ev.smartWinRate < targetWr - 4f)
                {
                    currNoise = Mathf.Clamp01(currNoise - 0.09f);
                    if (attempt % 2 == 1) currWait = Mathf.Max(0, currWait - 1);
                    if (attempt == maxAttempts / 2 && currCap < 14)
                        currCap++;
                }
            }

            if (bestCand == null)
            {
                return new AutoTuneResult
                {
                    success = false,
                    attemptsUsed = attemptsUsed,
                    errorMessage = "Không tìm được cấu hình khả giải với thông số hiện tại. Thử tăng Sức hồ / Số rãnh hoặc giảm Chướng ngại."
                };
            }

            doc.tasks = bestCand.tasks;
            doc.lanes = bestCand.lanes;
            doc.slotCount = bestCand.slotCount;
            doc.pondCapacity = bestCand.pondCapacity;
            doc.gen.seed = bestSeed;
            doc.gen.noise = (float)Math.Round(bestNoise, 2);
            doc.gen.maxWait = bestWait;
            doc.gen.capacity = bestCand.pondCapacity;

            int finalRuns = opts != null ? Mathf.Max(1, opts.simRuns) : 60;
            var finalEv = Evaluate(doc, finalRuns);
            return new AutoTuneResult
            {
                success = true,
                attemptsUsed = attemptsUsed,
                finalSeed = bestSeed,
                finalNoise = doc.gen.noise,
                finalMaxWait = bestWait,
                finalPondCap = doc.pondCapacity,
                eval = finalEv
            };
        }

        public static LevelEvalReport Evaluate(LevelDocument doc, int runs)
        {
            var res = new LevelEvalReport { hasMonteCarlo = runs > 0 };
            if (doc == null || doc.tasks == null || doc.lanes == null || doc.tasks.Count == 0 || doc.lanes.Count == 0)
            {
                res.verdict = "Màn chơi trống!";
                return res;
            }

            var activeMechs = ActiveMechFlags.Detect();
            var uniqueColors = new HashSet<KoiColor>(doc.tasks.Select(t => t.color.Normalized()));
            float effColors = uniqueColors.Count(c => c.IsMono) + 1.25f * uniqueColors.Count(c => !c.IsMono);

            res.totalBamboos = activeMechs.bamboo ? doc.lanes.Count(l => l.bambooTask >= 0) : 0;
            res.totalMagneticSchools = activeMechs.magneticSchool ? doc.lanes.Sum(l => l.fish.Count(f => f.magneticSchoolCount > 1)) : 0;
            res.totalJadeSluices = activeMechs.jadeSluice ? doc.lanes.Count(l => l.jadeSluiceState > 0) : 0;
            res.totalResonanceBubbles = activeMechs.resonanceBubble ? doc.lanes.Sum(l => l.fish.Count(f => f.resonanceBubble)) : 0;

            float rEff = Mathf.Max(1f, doc.lanes.Count - 0.5f * res.totalBamboos - 0.35f * res.totalJadeSluices);
            res.pMiss = effColors <= doc.slotCount ? 0f : Mathf.Pow((effColors - doc.slotCount) / effColors, rEff);

            var taskQueuesByColor = new Dictionary<KoiColor, List<int>>();
            for (int tIdx = 0; tIdx < doc.tasks.Count; tIdx++)
            {
                var c = doc.tasks[tIdx].color.Normalized();
                if (!taskQueuesByColor.TryGetValue(c, out var list))
                    taskQueuesByColor[c] = list = new List<int>();
                for (int k = 0; k < doc.tasks[tIdx].count; k++) list.Add(tIdx);
            }

            var colorCursors = uniqueColors.ToDictionary(c => c, _ => 0);
            var laneTaskOrders = new List<int>[doc.lanes.Count];
            for (int i = 0; i < doc.lanes.Count; i++) laneTaskOrders[i] = new List<int>();

            int maxLen = doc.lanes.Max(l => l.fish.Count);
            for (int depth = 0; depth < maxLen; depth++)
            {
                for (int lIdx = 0; lIdx < doc.lanes.Count; lIdx++)
                {
                    if (depth < doc.lanes[lIdx].fish.Count)
                    {
                        var c = doc.lanes[lIdx].fish[depth].color.Normalized();
                        int tOrder = 999;
                        if (taskQueuesByColor.TryGetValue(c, out var qList) && qList.Count > 0)
                        {
                            int cur = colorCursors.TryGetValue(c, out int v) ? v : 0;
                            tOrder = qList[Mathf.Min(cur, qList.Count - 1)];
                            colorCursors[c] = cur + 1;
                        }
                        laneTaskOrders[lIdx].Add(tOrder);
                    }
                }
            }

            int totalPairs = 0, inversions = 0;
            for (int l = 0; l < laneTaskOrders.Length; l++)
            {
                var orders = laneTaskOrders[l];
                for (int i = 0; i < orders.Count; i++)
                    for (int j = i + 1; j < orders.Count; j++)
                    {
                        totalPairs++;
                        if (orders[i] > orders[j]) inversions++;
                    }
            }
            res.inversions = inversions;
            res.iBlock = inversions / (float)Mathf.Max(1, totalPairs);

            res.totalFish = doc.lanes.Sum(l => l.fish.Count);
            res.totalClouds = activeMechs.cloud ? doc.lanes.Sum(l => l.fish.Count(f => f.cloud)) : 0;
            res.totalCaveFish = activeMechs.cave ? doc.lanes.Sum(l => l.caveCount) : 0;

            float mPenalty = 1f + 0.7f * (res.totalClouds / (float)Mathf.Max(1, res.totalFish))
                                + 0.5f * (res.totalCaveFish / (float)Mathf.Max(1, res.totalFish))
                                + 0.25f * res.totalBamboos
                                + 0.08f * res.totalMagneticSchools
                                + 0.22f * res.totalJadeSluices
                                + 0.18f * res.totalResonanceBubbles;
            float lPond = Mathf.Min(1f, (res.totalFish / (float)doc.lanes.Count) / (doc.pondCapacity * 1.4f));
            res.staticScore = Mathf.Min(100f, (40f * res.pMiss + 40f * res.iBlock + 20f * lPond) * mPenalty);

            if (runs <= 0)
            {
                res.verdict = $"StaticScore {res.staticScore:F1}/100 (chưa chạy Bot)";
                return res;
            }

            int smartWins = 0, randWins = 0;
            float sumPeak = 0f;
            for (int r = 0; r < runs; r++)
            {
                var (sWin, sPeak) = RunSingleEpisode(doc, activeMechs, isSmartBot: true, r * 17 + 1);
                var (rWin, _) = RunSingleEpisode(doc, activeMechs, isSmartBot: false, r * 31 + 7);
                if (sWin) smartWins++;
                if (rWin) randWins++;
                sumPeak += sPeak / (float)Mathf.Max(1, doc.pondCapacity);
            }

            float wSmart = smartWins / (float)runs;
            float wRand = randWins / (float)runs;
            res.smartWinRate = wSmart * 100f;
            res.randomWinRate = wRand * 100f;
            res.avgPondPeak = (sumPeak / runs) * 100f;
            res.solvable = smartWins > 0;

            float simDiff = 100f * (1f - (0.75f * wSmart + 0.25f * wRand));
            res.finalDiffScore = 0.30f * res.staticScore + 0.70f * simDiff;

            if (res.smartWinRate < 15f) res.verdict = "Quá khó / Nguy cơ kẹt hồ";
            else if (res.smartWinRate <= 50f) res.verdict = "Chuẩn SuperHard (33% - 50% WR)";
            else if (res.smartWinRate <= 74f) res.verdict = "Chuẩn Hard (50% - 74% WR)";
            else res.verdict = "Chuẩn Normal / Bonus (75% - 100% WR)";

            return res;
        }

        private sealed class SimTask
        {
            public int id;
            public KoiColor color;
            public int count;
            public int collected;
        }

        private sealed class SimFish
        {
            public KoiColor color;
            public bool cloud;
            public int magneticSchoolCount;
            public bool resonanceBubble;

            public SimFish Clone() => new()
            {
                color = color,
                cloud = cloud,
                magneticSchoolCount = magneticSchoolCount,
                resonanceBubble = resonanceBubble
            };
        }

        private static (bool win, int peakPond) RunSingleEpisode(
            LevelDocument doc, ActiveMechFlags activeMechs, bool isSmartBot, int seed)
        {
            var rng = new System.Random(seed);
            var pond = new List<KoiColor>();
            var taskQueue = new Queue<SimTask>(doc.tasks.Select((t, idx) => new SimTask
            {
                id = idx,
                color = t.color.Normalized(),
                count = t.count,
                collected = 0
            }));

            var activeTasks = new List<SimTask>();
            var completedTasks = new HashSet<int>();
            for (int i = 0; i < doc.slotCount && taskQueue.Count > 0; i++)
                activeTasks.Add(taskQueue.Dequeue());

            var visLanes = new List<List<SimFish>>(doc.lanes.Count);
            var caveQueues = new List<Queue<SimFish>>(doc.lanes.Count);
            var caveFrontRemaining = new int[doc.lanes.Count];
            var sluiceStates = new int[doc.lanes.Count];

            for (int lIdx = 0; lIdx < doc.lanes.Count; lIdx++)
            {
                var l = doc.lanes[lIdx];
                sluiceStates[lIdx] = activeMechs.jadeSluice ? l.jadeSluiceState : 0;
                int cCnt = activeMechs.cave ? Mathf.Clamp(l.caveCount, 0, l.fish.Count) : 0;
                if (cCnt > 0 && l.fish.Count > cCnt)
                {
                    int visCount = l.fish.Count - cCnt;
                    caveFrontRemaining[lIdx] = l.ResolvedCaveFrontCount;
                    visLanes.Add(l.fish.Take(visCount).Select(f => new SimFish
                    {
                        color = f.color.Normalized(),
                        cloud = f.cloud,
                        magneticSchoolCount = f.magneticSchoolCount,
                        resonanceBubble = f.resonanceBubble
                    }).ToList());
                    caveQueues.Add(new Queue<SimFish>(l.fish.Skip(visCount).Select(f => new SimFish
                    {
                        color = f.color.Normalized(),
                        cloud = f.cloud,
                        magneticSchoolCount = f.magneticSchoolCount,
                        resonanceBubble = f.resonanceBubble
                    })));
                }
                else
                {
                    caveFrontRemaining[lIdx] = 0;
                    visLanes.Add(l.fish.Select(f => new SimFish
                    {
                        color = f.color.Normalized(),
                        cloud = f.cloud,
                        magneticSchoolCount = f.magneticSchoolCount,
                        resonanceBubble = f.resonanceBubble
                    }).ToList());
                    caveQueues.Add(new Queue<SimFish>());
                }

                if (visLanes[lIdx].Count > 0)
                    visLanes[lIdx][0].cloud = false;
            }

            var bambooTargets = new HashSet<int>(
                activeMechs.bamboo
                    ? doc.lanes.Where(l => l.bambooTask >= 0).Select(l => l.bambooTask)
                    : Enumerable.Empty<int>());
            int peakPond = 0;

            void PopResonanceBubblesMatching(KoiColor col)
            {
                if (!activeMechs.resonanceBubble) return;
                for (int l = 0; l < visLanes.Count; l++)
                {
                    if (visLanes[l].Count > 0 && visLanes[l][0].resonanceBubble)
                    {
                        var hc = visLanes[l][0].color;
                        if (hc == col || hc.a == col.a || hc.b == col.b)
                            visLanes[l][0].resonanceBubble = false;
                    }
                }
            }

            void ResolvePond()
            {
                bool changed = true;
                while (changed)
                {
                    changed = false;
                    for (int i = 0; i < pond.Count; i++)
                    {
                        var fc = pond[i];
                        var matched = activeTasks.FirstOrDefault(t => t.color == fc);
                        if (matched != null)
                        {
                            pond.RemoveAt(i);
                            matched.collected++;
                            changed = true;
                            if (matched.collected >= matched.count)
                            {
                                completedTasks.Add(matched.id);
                                PopResonanceBubblesMatching(matched.color);
                                activeTasks.Remove(matched);
                                if (taskQueue.Count > 0) activeTasks.Add(taskQueue.Dequeue());
                            }
                            break;
                        }
                    }
                }
            }

            int GetSchoolBatchSize(int lIdx)
            {
                if (visLanes[lIdx].Count == 0) return 0;
                if (!activeMechs.magneticSchool) return 1;
                int linked = visLanes[lIdx][0].magneticSchoolCount;
                return linked <= 1 ? 1 : Mathf.Min(linked, visLanes[lIdx].Count);
            }

            bool CanReleaseLane(int lIdx)
            {
                if (visLanes[lIdx].Count == 0) return false;
                if (activeMechs.bamboo)
                {
                    int bTask = doc.lanes[lIdx].bambooTask;
                    if (bTask >= 0 && !completedTasks.Contains(bTask)) return false;
                }
                if (activeMechs.jadeSluice && sluiceStates[lIdx] == 2) return false;
                if (activeMechs.resonanceBubble && visLanes[lIdx][0].resonanceBubble) return false;

                int batchSize = GetSchoolBatchSize(lIdx);
                return doc.pondCapacity - pond.Count >= batchSize;
            }

            var validLanes = new List<int>(doc.lanes.Count);
            int guard = 0;
            int maxSteps = Mathf.Max(512, doc.TotalFish * 3 + 64);
            while (guard++ < maxSteps)
            {
                if (activeTasks.Count == 0 && visLanes.All(l => l.Count == 0)) return (true, peakPond);
                if (pond.Count >= doc.pondCapacity) return (false, peakPond);

                validLanes.Clear();
                for (int i = 0; i < visLanes.Count; i++)
                    if (CanReleaseLane(i)) validLanes.Add(i);

                if (validLanes.Count == 0) return (false, peakPond);

                int chosenLane = validLanes[0];
                if (!isSmartBot)
                {
                    chosenLane = validLanes[rng.Next(validLanes.Count)];
                }
                else
                {
                    Shuffle(validLanes, rng);
                    float bestScore = -99999f;
                    foreach (int lIdx in validLanes)
                    {
                        var laneVis = visLanes[lIdx];
                        var f0 = laneVis[0];
                        int batchSize = GetSchoolBatchSize(lIdx);
                        float score = 0f;
                        var matchSlot = activeTasks.FirstOrDefault(t => t.color == f0.color);

                        if (batchSize > 1)
                        {
                            int matchedInBatch = 0;
                            for (int k = 0; k < batchSize; k++)
                                if (activeTasks.Any(t => t.color == laneVis[k].color))
                                    matchedInBatch++;
                            int unmatchedInBatch = batchSize - matchedInBatch;

                            if (matchedInBatch > 0)
                            {
                                score += matchedInBatch * 125f - unmatchedInBatch * 22f;
                                if (matchSlot != null && bambooTargets.Contains(matchSlot.id)) score += 75f;
                            }
                            else
                            {
                                score -= 28f * batchSize;
                                if (laneVis.Count > batchSize && (doc.pondCapacity - pond.Count >= batchSize + 3))
                                {
                                    bool canSeeAfter = !laneVis[batchSize].cloud;
                                    if (canSeeAfter && activeTasks.Any(t => t.color == laneVis[batchSize].color))
                                        score += 65f;
                                }
                            }
                        }
                        else if (matchSlot != null)
                        {
                            score += 150f;
                            if (matchSlot.count - matchSlot.collected == 1) score += 80f;
                            if (bambooTargets.Contains(matchSlot.id)) score += 65f;
                        }
                        else
                        {
                            score -= 30f;
                            score -= pond.Count(c => c == f0.color) * 8f;

                            if (laneVis.Count > 1)
                            {
                                bool canSee1 = !activeMechs.cloud || !laneVis[1].cloud;
                                if (canSee1 && activeTasks.Any(t => t.color == laneVis[1].color))
                                {
                                    score += 55f;
                                    if (bambooTargets.Any(bt => activeTasks.Any(at => at.id == bt && at.color == laneVis[1].color)))
                                        score += 35f;
                                }
                                else if (!canSee1)
                                {
                                    score += (float)(rng.NextDouble() * 30.0 - 12.0);
                                }
                            }

                            if (laneVis.Count > 2)
                            {
                                bool canSee2 = !activeMechs.cloud || (!laneVis[1].cloud && !laneVis[2].cloud);
                                if (canSee2 && activeTasks.Any(t => t.color == laneVis[2].color) && (doc.pondCapacity - pond.Count >= 3))
                                    score += 25f;
                            }
                        }

                        score += laneVis.Count * 0.8f + (float)(rng.NextDouble() * 12.0 - 6.0);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            chosenLane = lIdx;
                        }
                    }
                }

                int releaseCount = GetSchoolBatchSize(chosenLane);
                for (int k = 0; k < releaseCount && visLanes[chosenLane].Count > 0; k++)
                {
                    var popped = visLanes[chosenLane][0];
                    visLanes[chosenLane].RemoveAt(0);
                    pond.Add(popped.color);
                    PopResonanceBubblesMatching(popped.color);

                    if (caveQueues[chosenLane].Count > 0)
                    {
                        caveFrontRemaining[chosenLane]--;
                        if (caveFrontRemaining[chosenLane] <= 0 && k == releaseCount - 1)
                        {
                            visLanes[chosenLane].Insert(0, caveQueues[chosenLane].Dequeue());
                            caveFrontRemaining[chosenLane] = caveQueues[chosenLane].Count > 0 ? 1 : 0;
                        }
                    }

                    if (visLanes[chosenLane].Count > 0)
                        visLanes[chosenLane][0].cloud = false;

                    if (activeMechs.jadeSluice)
                    {
                        for (int s = 0; s < sluiceStates.Length; s++)
                            if (sluiceStates[s] > 0) sluiceStates[s] = sluiceStates[s] == 1 ? 2 : 1;
                    }
                }

                if (pond.Count > peakPond) peakPond = pond.Count;
                ResolvePond();
                if (pond.Count > peakPond) peakPond = pond.Count;
            }

            return (false, peakPond);
        }

        private static List<int> BuildTaskSizes(int fishCount, int taskSize)
        {
            int size = Mathf.Max(1, taskSize);
            var sizes = new List<int>(Mathf.Max(1, fishCount / size + 1));
            int rem = fishCount;
            while (rem > 0)
            {
                if (rem <= size)
                {
                    sizes.Add(rem);
                    rem = 0;
                }
                else
                {
                    int take = size;
                    if (rem - take == 1 && size > 2)
                        take = size - 1;
                    sizes.Add(take);
                    rem -= take;
                }
            }
            return sizes;
        }

        private static bool TryPlaceMagneticSchoolInLane(List<FishSpec> laneFish, int visLim, int startIdx)
        {
            var occupied = new bool[visLim];
            for (int i = 0; i < visLim; i++)
            {
                int cnt = laneFish[i].magneticSchoolCount;
                if (cnt > 1)
                {
                    for (int k = i; k < i + cnt && k < visLim; k++)
                        occupied[k] = true;
                }
            }

            for (int j = startIdx; j <= visLim - 3; j++)
            {
                if (occupied[j] || occupied[j + 1] || occupied[j + 2]) continue;
                if (laneFish[j].color == laneFish[j + 1].color && laneFish[j].color == laneFish[j + 2].color)
                {
                    laneFish[j].magneticSchoolCount = 3;
                    return true;
                }
            }

            for (int j = startIdx; j <= visLim - 3; j++)
            {
                if (occupied[j] || occupied[j + 1] || occupied[j + 2]) continue;
                var targetCol = laneFish[j].color;
                int m1 = -1, m2 = -1;
                int windowEnd = Mathf.Min(visLim, j + 6);
                for (int k = j + 1; k < windowEnd; k++)
                {
                    if (occupied[k] || laneFish[k].color != targetCol) continue;
                    if (m1 < 0) m1 = k;
                    else { m2 = k; break; }
                }
                if (m1 >= 0 && m2 >= 0)
                {
                    (laneFish[j + 1], laneFish[m1]) = (laneFish[m1], laneFish[j + 1]);
                    (laneFish[j + 2], laneFish[m2]) = (laneFish[m2], laneFish[j + 2]);
                    laneFish[j].magneticSchoolCount = 3;
                    return true;
                }
            }

            return false;
        }

        private static void Shuffle<T>(IList<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
