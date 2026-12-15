using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.LevelTool
{
    public enum IssueSeverity
    {
        Warning,
        Error
    }

    public sealed class ValidationIssue
    {
        public IssueSeverity Severity;
        public string Message;
    }

    public sealed class ValidationReport
    {
        public bool IsValid;
        public readonly List<ValidationIssue> Issues = new();
        public readonly Dictionary<KoiColor, int> ColorDelta = new();
        public readonly Dictionary<KoiColor, int> TaskCounts = new();
        public readonly Dictionary<KoiColor, int> FishCounts = new();
        public int TotalTaskFish;
        public int TotalLaneFish;
        public int MismatchColorCount;
    }

    /// <summary>
    /// Validates structural & color balance rules of a LevelDocument and provides 1-click auto-fix tools.
    /// </summary>
    public static class LevelValidator
    {
        public static ValidationReport Validate(LevelDocument doc)
        {
            var report = new ValidationReport();
            if (doc == null)
            {
                report.Issues.Add(new ValidationIssue { Severity = IssueSeverity.Error, Message = "Chưa có dữ liệu màn chơi." });
                return report;
            }

            if (doc.lanes.Count < 1 || doc.lanes.Count > 4)
                report.Issues.Add(new ValidationIssue { Severity = IssueSeverity.Error, Message = "Số rãnh phải từ 1 đến 4." });

            if (doc.slotCount < 2 || doc.slotCount > 4)
                report.Issues.Add(new ValidationIssue { Severity = IssueSeverity.Error, Message = "Số ô Task phải từ 2 đến 4." });

            if (doc.pondCapacity < 6 || doc.pondCapacity > 20)
                report.Issues.Add(new ValidationIssue { Severity = IssueSeverity.Error, Message = "Sức chứa hồ phải từ 6 đến 20." });

            if (doc.tasks.Count == 0)
                report.Issues.Add(new ValidationIssue { Severity = IssueSeverity.Error, Message = "Chưa có Task nào trong hàng chờ." });

            for (int i = 0; i < doc.tasks.Count; i++)
            {
                var t = doc.tasks[i];
                var c = t.color.Normalized();
                report.TaskCounts[c] = (report.TaskCounts.TryGetValue(c, out int tc) ? tc : 0) + t.count;
                report.ColorDelta[c] = (report.ColorDelta.TryGetValue(c, out int d) ? d : 0) + t.count;
                report.TotalTaskFish += t.count;
            }

            for (int l = 0; l < doc.lanes.Count; l++)
            {
                var lane = doc.lanes[l];
                if (lane.caveCount > lane.fish.Count)
                {
                    report.Issues.Add(new ValidationIssue
                    {
                        Severity = IssueSeverity.Error,
                        Message = $"Rãnh {l + 1}: Số cá trong Hang ({lane.caveCount}) vượt tổng cá ({lane.fish.Count})."
                    });
                }

                if (lane.bambooTask >= doc.tasks.Count)
                {
                    report.Issues.Add(new ValidationIssue
                    {
                        Severity = IssueSeverity.Error,
                        Message = $"Rãnh {l + 1}: Khóa Tre trỏ tới Task #{lane.bambooTask + 1} không tồn tại."
                    });
                }

                int visibleLimit = Mathf.Max(0, lane.fish.Count - lane.caveCount);
                int frontCount = lane.caveCount > 0 ? lane.ResolvedCaveFrontCount : visibleLimit;
                for (int f = 0; f < lane.fish.Count; f++)
                {
                    var fish = lane.fish[f];
                    var c = fish.color.Normalized();
                    report.FishCounts[c] = (report.FishCounts.TryGetValue(c, out int fc) ? fc : 0) + 1;
                    report.ColorDelta[c] = (report.ColorDelta.TryGetValue(c, out int d) ? d : 0) - 1;
                    report.TotalLaneFish++;

                    if (fish.magneticSchoolCount > 1)
                    {
                        bool inCave = f >= visibleLimit;
                        bool crossesCave = lane.caveCount > 0 && f < frontCount && f + fish.magneticSchoolCount > frontCount;
                        bool exceedsVisible = !inCave && f + fish.magneticSchoolCount > visibleLimit;
                        if (inCave || crossesCave || exceedsVisible)
                        {
                            report.Issues.Add(new ValidationIssue
                            {
                                Severity = IssueSeverity.Warning,
                                Message = $"Rãnh {l + 1} cá #{f + 1}: Đàn nối đuôi x{fish.magneticSchoolCount} bị vướng Hang hoặc thiếu cá."
                            });
                        }
                    }
                }
            }

            if (report.TotalLaneFish == 0)
                report.Issues.Add(new ValidationIssue { Severity = IssueSeverity.Error, Message = "Chưa có con cá nào trên các rãnh." });

            foreach (var kv in report.ColorDelta)
            {
                if (kv.Value == 0) continue;
                report.MismatchColorCount++;
                string diffStr = kv.Value > 0 ? $"Task dư +{kv.Value}" : $"Rãnh dư +{-kv.Value}";
                report.Issues.Add(new ValidationIssue
                {
                    Severity = IssueSeverity.Error,
                    Message = $"Lệch màu {kv.Key}: {diffStr} cá."
                });
            }

            bool hasError = false;
            for (int i = 0; i < report.Issues.Count; i++)
            {
                if (report.Issues[i].Severity == IssueSeverity.Error)
                {
                    hasError = true;
                    break;
                }
            }
            report.IsValid = !hasError;
            return report;
        }

        /// <summary>
        /// Adjusts/rebuilds tasks so their per-color counts match the exact fish counts currently on lanes,
        /// preserving existing task order and Bamboo task links where possible.
        /// </summary>
        public static void AutoSyncTasksFromLanes(LevelDocument doc)
        {
            if (doc == null) return;

            var laneTotals = new Dictionary<KoiColor, int>();
            var colorOrder = new List<KoiColor>();
            for (int l = 0; l < doc.lanes.Count; l++)
            {
                var lane = doc.lanes[l];
                for (int f = 0; f < lane.fish.Count; f++)
                {
                    var c = lane.fish[f].color.Normalized();
                    if (!laneTotals.ContainsKey(c)) colorOrder.Add(c);
                    laneTotals[c] = (laneTotals.TryGetValue(c, out int v) ? v : 0) + 1;
                }
            }

            var remaining = new Dictionary<KoiColor, int>(laneTotals);
            var keptTasks = new List<TaskSpec>();
            var indexMap = new Dictionary<int, int>();

            for (int i = 0; i < doc.tasks.Count; i++)
            {
                var old = doc.tasks[i];
                var c = old.color.Normalized();
                if (!remaining.TryGetValue(c, out int avail) || avail <= 0)
                    continue;

                int take = Mathf.Min(avail, Mathf.Max(1, old.count));
                remaining[c] = avail - take;
                indexMap[i] = keptTasks.Count;
                keptTasks.Add(new TaskSpec { color = c, count = take });
            }

            // Append remaining fish into chunks of 3 (or existing task size preference)
            int defaultChunk = Mathf.Clamp(doc.gen != null ? doc.gen.taskMax : 3, 2, 5);
            for (int i = 0; i < colorOrder.Count; i++)
            {
                var c = colorOrder[i];
                if (!remaining.TryGetValue(c, out int rem) || rem <= 0) continue;

                while (rem > 0)
                {
                    int take = rem <= defaultChunk + 1 ? rem : defaultChunk;
                    if (rem - take == 1 && take > 2) take--;
                    keptTasks.Add(new TaskSpec { color = c, count = take });
                    rem -= take;
                }
                remaining[c] = 0;
            }

            for (int l = 0; l < doc.lanes.Count; l++)
            {
                int bt = doc.lanes[l].bambooTask;
                if (bt >= 0)
                    doc.lanes[l].bambooTask = indexMap.TryGetValue(bt, out int mapped) ? mapped : -1;
            }

            doc.tasks = keptTasks;
            doc.ClampMechanics();
        }

        /// <summary>
        /// Modifies lane fish (adds missing colors evenly to shortest lanes, trims excess from lane tails)
        /// so lanes match existing tasks.
        /// </summary>
        public static void AutoFillMissingFishToLanes(LevelDocument doc)
        {
            if (doc == null || doc.lanes.Count == 0) return;

            var need = new Dictionary<KoiColor, int>();
            for (int i = 0; i < doc.tasks.Count; i++)
            {
                var c = doc.tasks[i].color.Normalized();
                need[c] = (need.TryGetValue(c, out int v) ? v : 0) + doc.tasks[i].count;
            }

            // Remove excess fish from tail to head
            for (int l = 0; l < doc.lanes.Count; l++)
            {
                var fish = doc.lanes[l].fish;
                for (int f = fish.Count - 1; f >= 0; f--)
                {
                    var c = fish[f].color.Normalized();
                    if (need.TryGetValue(c, out int rem) && rem > 0)
                        need[c] = rem - 1;
                    else
                        fish.RemoveAt(f);
                }
            }

            // Add missing fish to shortest lanes
            foreach (var kv in need)
            {
                int count = kv.Value;
                for (int i = 0; i < count; i++)
                {
                    int shortest = 0;
                    for (int l = 1; l < doc.lanes.Count; l++)
                    {
                        if (doc.lanes[l].fish.Count < doc.lanes[shortest].fish.Count)
                            shortest = l;
                    }
                    doc.lanes[shortest].fish.Add(new FishSpec { color = kv.Key });
                }
            }

            doc.ClampMechanics();
        }

        /// <summary>
        /// Shuffles fish positions across lanes while keeping per-color totals and lane lengths balanced.
        /// </summary>
        public static void SmartShuffleLanes(LevelDocument doc, int seed)
        {
            if (doc == null || doc.lanes.Count == 0) return;
            var allFish = new List<FishSpec>();
            var lengths = new int[doc.lanes.Count];
            for (int l = 0; l < doc.lanes.Count; l++)
            {
                lengths[l] = doc.lanes[l].fish.Count;
                for (int f = 0; f < doc.lanes[l].fish.Count; f++)
                {
                    var spec = doc.lanes[l].fish[f].Clone();
                    spec.magneticSchoolCount = 0;
                    allFish.Add(spec);
                }
                doc.lanes[l].fish.Clear();
            }

            var rng = new System.Random(seed);
            LevelGenerator.Shuffle(allFish, rng);

            int cursor = 0;
            for (int l = 0; l < doc.lanes.Count; l++)
            {
                for (int k = 0; k < lengths[l] && cursor < allFish.Count; k++)
                    doc.lanes[l].fish.Add(allFish[cursor++]);
            }

            doc.ClampMechanics();
        }
    }
}
