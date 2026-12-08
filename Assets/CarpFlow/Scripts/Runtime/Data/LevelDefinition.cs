using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow
{
    [Serializable]
    public class FishSpec
    {
        public KoiColor color;
        [Tooltip("Cloud Trap: color hidden until the fish reaches the lane head.")]
        public bool cloud;
        [Tooltip("Magnetic School: number of consecutive linked fish in this school (0 = none, 3..4 = linked head).")]
        public int magneticSchoolCount;
        [Tooltip("Resonance Bubble: fish trapped in a bubble until a same-color fish passes above the lane in the pond.")]
        public bool resonanceBubble;

        public FishSpec Clone() => new FishSpec
        {
            color = color,
            cloud = cloud,
            magneticSchoolCount = magneticSchoolCount,
            resonanceBubble = resonanceBubble
        };
    }

    [Serializable]
    public class LaneSpec
    {
        [Tooltip("Index 0 = lane head (closest to the pond).")]
        public List<FishSpec> fish = new();
        [Tooltip("Cave: the LAST N fish of this lane start hidden inside the cave and come out one by one.")]
        public int caveCount;
        [Tooltip("Bamboo Lock: lane is blocked until task with this index (in the task list) is completed. -1 = none.")]
        public int bambooTask = -1;
        [Tooltip("Jade Sluice: alternating gate on this lane (0 = none, 1 = starts open, 2 = starts closed).")]
        public int jadeSluiceState;
    }

    [Serializable]
    public class TaskSpec
    {
        public KoiColor color;
        [Min(1)] public int count = 3;
    }

    /// <summary>Parameters used by <see cref="LevelGenerator"/>; kept on the asset so designers can tweak and regenerate.</summary>
    [Serializable]
    public class LevelGenParams
    {
        public int seed = 1;
        [Min(4)] public int fishCount = 12;
        [Range(2, 4)] public int slots = 4;
        [Range(2, 4)] public int lanes = 2;
        [Range(1, 7)] public int monoColors = 2;
        [Tooltip("Number of distinct bi-color koi kinds mixed in (0 = mono only).")]
        [Range(0, 21)] public int biColorKinds;
        [Tooltip("Share of fish that are bi-color (0..1).")]
        [Range(0, 1)] public float biColorShare;
        [Range(2, 6)] public int taskMin = 3;
        [Range(2, 8)] public int taskMax = 3;
        [Tooltip("Probability (0..1) of releasing a fish nobody needs yet in the 'tension' part of the solution path.")]
        [Range(0, 1)] public float noise = 0.1f;
        [Tooltip("Max fish waiting in the pond along the guaranteed solution path.")]
        [Range(0, 12)] public int maxWait = 2;
        public int clouds;
        public int caves;
        public int caveSize = 4;
        public int bamboos;
        public int magneticSchools;
        public int jadeSluices;
        public int resonanceBubbles;
        [Range(8, 18)] public int capacity = 12;
    }

    [CreateAssetMenu(menuName = "CarpFlow/Level Definition", fileName = "Level_000")]
    public class LevelDefinition : ScriptableObject
    {
        public int levelNumber = 1;
        public LevelDifficulty difficulty = LevelDifficulty.Normal;
        [Range(6, 20)] public int pondCapacity = 12;
        [Range(2, 4)] public int slotCount = 4;
        [Tooltip("Task queue in order. The first 'slotCount' are active at start.")]
        public List<TaskSpec> tasks = new();
        public List<LaneSpec> lanes = new();
        [Min(0)] public int rewardGems = 50;
        [TextArea] public string designNote;
        public LevelGenParams gen = new();

        public int TotalFish
        {
            get
            {
                int n = 0;
                foreach (var l in lanes) n += l.fish.Count;
                return n;
            }
        }

        /// <summary>Returns null when valid, otherwise an error message.</summary>
        public string Validate()
        {
            if (lanes.Count < 1 || lanes.Count > 4) return "Lane count must be 1..4";
            if (tasks.Count == 0) return "No tasks";
            var need = new Dictionary<KoiColor, int>();
            foreach (var t in tasks) need[t.color] = (need.TryGetValue(t.color, out var v) ? v : 0) + t.count;
            foreach (var l in lanes)
            {
                if (l.caveCount > l.fish.Count) return "Cave count exceeds lane fish";
                if (l.bambooTask >= tasks.Count) return "Bamboo task index out of range";
                foreach (var f in l.fish) need[f.color] = (need.TryGetValue(f.color, out var v) ? v : 0) - 1;
            }
            foreach (var kv in need)
                if (kv.Value != 0)
                    return $"Color {kv.Key} mismatch: tasks - fish = {kv.Value}";
            return null;
        }

        public void Apply(LevelGenerator.Result r)
        {
            tasks = r.tasks;
            lanes = r.lanes;
            slotCount = gen.slots;
            pondCapacity = gen.capacity;
        }
    }
}
