using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Mutable deep-copy representation of a CarpFlow level used by the editor tool.
    /// Keeps all mutations isolated from ScriptableObject assets until explicitly saved.
    /// </summary>
    public sealed class LevelDocument
    {
        public int levelNumber = 1;
        public LevelDifficulty difficulty = LevelDifficulty.Normal;
        public int pondCapacity = 12;
        public int slotCount = 4;
        public int rewardGems = 50;
        public string designNote = string.Empty;
        public List<TaskSpec> tasks = new();
        public List<LaneSpec> lanes = new();
        public LevelGenParams gen = new();

        public string sourceAssetPath;
        public string displayName = "Level_001";

        public int TotalFish
        {
            get
            {
                int total = 0;
                for (int i = 0; i < lanes.Count; i++)
                    total += lanes[i].fish.Count;
                return total;
            }
        }

        public int TotalTaskCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < tasks.Count; i++)
                    total += tasks[i].count;
                return total;
            }
        }

        public static LevelDocument FromLevelDefinition(LevelDefinition def, string assetPath = null)
        {
            if (def == null) return CreateDefault(1);

            var doc = new LevelDocument
            {
                levelNumber = def.levelNumber,
                difficulty = def.difficulty,
                pondCapacity = Mathf.Clamp(def.pondCapacity, 6, 20),
                slotCount = Mathf.Clamp(def.slotCount, 2, 4),
                rewardGems = Mathf.Max(0, def.rewardGems),
                designNote = def.designNote ?? string.Empty,
                sourceAssetPath = assetPath,
                displayName = string.IsNullOrEmpty(def.name) ? $"Level_{def.levelNumber:000}" : def.name,
                gen = CloneGenParams(def.gen)
            };

            if (def.tasks != null)
            {
                for (int i = 0; i < def.tasks.Count; i++)
                {
                    var t = def.tasks[i];
                    if (t == null) continue;
                    doc.tasks.Add(new TaskSpec
                    {
                        color = t.color.Normalized(),
                        count = Mathf.Max(1, t.count)
                    });
                }
            }

            if (def.lanes != null)
            {
                for (int i = 0; i < def.lanes.Count; i++)
                {
                    var l = def.lanes[i];
                    if (l == null) continue;
                    doc.lanes.Add(CloneLane(l));
                }
            }

            if (doc.lanes.Count == 0)
                doc.lanes.Add(new LaneSpec());

            doc.ClampMechanics();
            return doc;
        }

        public static LevelDocument CreateDefault(int levelNum = 1)
        {
            var doc = new LevelDocument
            {
                levelNumber = Mathf.Max(1, levelNum),
                difficulty = LevelDifficulty.Normal,
                pondCapacity = 12,
                slotCount = 4,
                rewardGems = 50,
                designNote = string.Empty,
                displayName = $"Level_{Mathf.Max(1, levelNum):000}",
                gen = new LevelGenParams
                {
                    seed = Mathf.Max(1, levelNum) * 101,
                    fishCount = 12,
                    slots = 4,
                    lanes = 2,
                    monoColors = 2,
                    capacity = 12
                }
            };

            doc.tasks.Add(new TaskSpec { color = KoiColor.Mono(0), count = 3 });
            doc.tasks.Add(new TaskSpec { color = KoiColor.Mono(1), count = 3 });
            doc.tasks.Add(new TaskSpec { color = KoiColor.Mono(0), count = 3 });
            doc.tasks.Add(new TaskSpec { color = KoiColor.Mono(1), count = 3 });

            var lane0 = new LaneSpec();
            var lane1 = new LaneSpec();
            for (int i = 0; i < 3; i++)
            {
                lane0.fish.Add(new FishSpec { color = KoiColor.Mono(0) });
                lane1.fish.Add(new FishSpec { color = KoiColor.Mono(1) });
            }
            for (int i = 0; i < 3; i++)
            {
                lane0.fish.Add(new FishSpec { color = KoiColor.Mono(1) });
                lane1.fish.Add(new FishSpec { color = KoiColor.Mono(0) });
            }

            doc.lanes.Add(lane0);
            doc.lanes.Add(lane1);
            return doc;
        }

        public LevelDocument DeepClone()
        {
            var copy = new LevelDocument
            {
                levelNumber = levelNumber,
                difficulty = difficulty,
                pondCapacity = pondCapacity,
                slotCount = slotCount,
                rewardGems = rewardGems,
                designNote = designNote,
                sourceAssetPath = sourceAssetPath,
                displayName = displayName,
                gen = CloneGenParams(gen)
            };

            for (int i = 0; i < tasks.Count; i++)
            {
                var t = tasks[i];
                copy.tasks.Add(new TaskSpec { color = t.color.Normalized(), count = t.count });
            }

            for (int i = 0; i < lanes.Count; i++)
                copy.lanes.Add(CloneLane(lanes[i]));

            return copy;
        }

        public void ApplyToLevelDefinition(LevelDefinition target)
        {
            if (target == null) return;
            ClampMechanics();

            target.levelNumber = levelNumber;
            target.difficulty = difficulty;
            target.pondCapacity = Mathf.Clamp(pondCapacity, 6, 20);
            target.slotCount = Mathf.Clamp(slotCount, 2, 4);
            target.rewardGems = Mathf.Max(0, rewardGems);
            target.designNote = designNote ?? string.Empty;
            target.gen = CloneGenParams(gen);

            target.tasks = new List<TaskSpec>(tasks.Count);
            for (int i = 0; i < tasks.Count; i++)
            {
                target.tasks.Add(new TaskSpec
                {
                    color = tasks[i].color.Normalized(),
                    count = Mathf.Max(1, tasks[i].count)
                });
            }

            target.lanes = new List<LaneSpec>(lanes.Count);
            for (int i = 0; i < lanes.Count; i++)
                target.lanes.Add(CloneLane(lanes[i]));
        }

        public void AddFish(int laneIndex, KoiColor color)
        {
            if (!IsValidLane(laneIndex)) return;
            lanes[laneIndex].fish.Add(new FishSpec { color = color.Normalized() });
            ClampMechanics();
        }

        public void InsertFish(int laneIndex, int fishIndex, FishSpec spec)
        {
            if (!IsValidLane(laneIndex) || spec == null) return;
            var list = lanes[laneIndex].fish;
            int idx = Mathf.Clamp(fishIndex, 0, list.Count);
            list.Insert(idx, spec.Clone());
            ClampMechanics();
        }

        public void RemoveFish(int laneIndex, int fishIndex)
        {
            if (!IsValidFish(laneIndex, fishIndex)) return;
            lanes[laneIndex].fish.RemoveAt(fishIndex);
            ClampMechanics();
        }

        public bool MoveFish(int fromLane, int fromIndex, int toLane, int toIndex)
        {
            if (!IsValidFish(fromLane, fromIndex) || !IsValidLane(toLane)) return false;

            var item = lanes[fromLane].fish[fromIndex];
            lanes[fromLane].fish.RemoveAt(fromIndex);

            if (fromLane == toLane && toIndex > fromIndex)
                toIndex--;

            var targetList = lanes[toLane].fish;
            int clampedTarget = Mathf.Clamp(toIndex, 0, targetList.Count);
            targetList.Insert(clampedTarget, item);
            ClampMechanics();
            return true;
        }

        public void AddLane()
        {
            if (lanes.Count >= 4) return;
            lanes.Add(new LaneSpec());
            gen.lanes = lanes.Count;
            ClampMechanics();
        }

        public void RemoveLane(int laneIndex)
        {
            if (lanes.Count <= 1 || !IsValidLane(laneIndex)) return;
            lanes.RemoveAt(laneIndex);
            gen.lanes = lanes.Count;
            ClampMechanics();
        }

        public void AddTask(KoiColor color, int count = 3)
        {
            tasks.Add(new TaskSpec
            {
                color = color.Normalized(),
                count = Mathf.Max(1, count)
            });
            ClampMechanics();
        }

        public void RemoveTask(int taskIndex)
        {
            if (taskIndex < 0 || taskIndex >= tasks.Count) return;
            tasks.RemoveAt(taskIndex);

            for (int i = 0; i < lanes.Count; i++)
            {
                var lane = lanes[i];
                if (lane.bambooTask == taskIndex)
                    lane.bambooTask = -1;
                else if (lane.bambooTask > taskIndex)
                    lane.bambooTask--;
            }
            ClampMechanics();
        }

        public bool MoveTask(int fromIndex, int toIndex)
        {
            if (fromIndex < 0 || fromIndex >= tasks.Count) return false;
            if (toIndex < 0 || toIndex >= tasks.Count || fromIndex == toIndex) return false;

            var item = tasks[fromIndex];
            tasks.RemoveAt(fromIndex);
            tasks.Insert(toIndex, item);

            for (int i = 0; i < lanes.Count; i++)
            {
                int bt = lanes[i].bambooTask;
                if (bt < 0) continue;
                if (bt == fromIndex)
                    lanes[i].bambooTask = toIndex;
                else if (fromIndex < toIndex && bt > fromIndex && bt <= toIndex)
                    lanes[i].bambooTask = bt - 1;
                else if (toIndex < fromIndex && bt >= toIndex && bt < fromIndex)
                    lanes[i].bambooTask = bt + 1;
            }
            ClampMechanics();
            return true;
        }

        public void ClampMechanics()
        {
            pondCapacity = Mathf.Clamp(pondCapacity, 6, 20);
            slotCount = Mathf.Clamp(slotCount, 2, 4);
            rewardGems = Mathf.Max(0, rewardGems);
            levelNumber = Mathf.Max(1, levelNumber);

            for (int i = 0; i < tasks.Count; i++)
            {
                if (tasks[i] == null) tasks[i] = new TaskSpec { color = KoiColor.Mono(0), count = 1 };
                tasks[i].color = tasks[i].color.Normalized();
                tasks[i].count = Mathf.Max(1, tasks[i].count);
            }

            for (int l = 0; l < lanes.Count; l++)
            {
                var lane = lanes[l];
                if (lane == null)
                {
                    lanes[l] = new LaneSpec();
                    lane = lanes[l];
                }
                if (lane.fish == null) lane.fish = new List<FishSpec>();

                int maxCave = Mathf.Max(0, lane.fish.Count - 1);
                if (lane.fish.Count == 0) maxCave = 0;
                lane.caveCount = Mathf.Clamp(lane.caveCount, 0, maxCave);

                if (lane.bambooTask >= tasks.Count || lane.bambooTask < -1)
                    lane.bambooTask = -1;

                lane.jadeSluiceState = Mathf.Clamp(lane.jadeSluiceState, 0, 2);

                int visibleLimit = lane.fish.Count - lane.caveCount;
                for (int f = 0; f < lane.fish.Count; f++)
                {
                    var spec = lane.fish[f];
                    if (spec == null)
                    {
                        lane.fish[f] = new FishSpec { color = KoiColor.Mono(0) };
                        spec = lane.fish[f];
                    }
                    spec.color = spec.color.Normalized();

                    if (spec.magneticSchoolCount <= 1)
                    {
                        spec.magneticSchoolCount = 0;
                    }
                    else
                    {
                        int available = lane.fish.Count - f;
                        if (f >= visibleLimit || available < 2)
                        {
                            spec.magneticSchoolCount = 0;
                        }
                        else
                        {
                            spec.magneticSchoolCount = Mathf.Clamp(spec.magneticSchoolCount, 2, Mathf.Min(4, available));
                        }
                    }
                }
            }
        }

        public bool IsValidLane(int laneIndex) => laneIndex >= 0 && laneIndex < lanes.Count;

        public bool IsValidFish(int laneIndex, int fishIndex) =>
            IsValidLane(laneIndex) && fishIndex >= 0 && fishIndex < lanes[laneIndex].fish.Count;

        private static LaneSpec CloneLane(LaneSpec src)
        {
            var copy = new LaneSpec
            {
                caveCount = src.caveCount,
                bambooTask = src.bambooTask,
                jadeSluiceState = src.jadeSluiceState,
                fish = new List<FishSpec>(src.fish != null ? src.fish.Count : 0)
            };
            if (src.fish != null)
            {
                for (int i = 0; i < src.fish.Count; i++)
                {
                    var f = src.fish[i];
                    if (f != null)
                    {
                        var cloned = f.Clone();
                        cloned.color = cloned.color.Normalized();
                        copy.fish.Add(cloned);
                    }
                }
            }
            return copy;
        }

        private static LevelGenParams CloneGenParams(LevelGenParams src)
        {
            if (src == null) return new LevelGenParams();
            return JsonUtility.FromJson<LevelGenParams>(JsonUtility.ToJson(src));
        }
    }
}
