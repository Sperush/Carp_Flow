using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CarpFlow.LevelTool
{
    public sealed class SolverStep
    {
        public int StepNumber;
        public int LaneIndex;
        public KoiColor FishColor;
        public int ReleasedCount;
        public int PondAfter;
        public readonly List<int> CompletedTaskIndices = new();
        public readonly List<int> UnlockedLaneIndices = new();
    }

    public sealed class SolverReport
    {
        public bool Solvable;
        public string Summary;
        public int TotalSteps;
        public int PeakPond;
        public int PondCapacity;
        public float DifficultyScore;
        public string DifficultyLabel;
        public string CompactMoves;
        public readonly List<SolverStep> Steps = new();
    }

    /// <summary>
    /// Fast deterministic Beam Search + Heuristic Lookahead solver for CarpFlow LevelDocument.
    /// Respects active gameplay mechanics: SlotQueue, PondCapacity, Cave visibility, Bamboo lock, and MagneticSchool.
    /// </summary>
    public static class LevelSolver
    {
        private sealed class SimState
        {
            public int[] LanePointers;
            public int[] TaskRemaining;
            public int[] ActiveSlots;
            public int NextTaskIndex;
            public int[] PondCounts;
            public int PondTotal;
            public int PeakPond;
            public bool[] UnlockedBamboo;
            public List<SolverStep> Steps;
            public float Score;
            public string Signature;
        }

        public static SolverReport Solve(LevelDocument doc, int beamWidth = 48)
        {
            var report = new SolverReport
            {
                PondCapacity = doc != null ? doc.pondCapacity : 12
            };

            if (doc == null)
            {
                report.Summary = "Không có dữ liệu màn chơi.";
                return report;
            }

            var validation = LevelValidator.Validate(doc);
            if (!validation.IsValid)
            {
                report.Summary = "Cần sửa lỗi cân bằng màu trước khi giải thử.";
                return report;
            }

            int laneCount = doc.lanes.Count;
            int taskCount = doc.tasks.Count;
            int slotCount = Mathf.Clamp(doc.slotCount, 2, 4);

            var effectiveLanes = new FishSpec[laneCount][];
            for (int l = 0; l < laneCount; l++)
                effectiveLanes[l] = doc.lanes[l].BuildEffectiveReleaseOrder().ToArray();

            var init = new SimState
            {
                LanePointers = new int[laneCount],
                TaskRemaining = new int[taskCount],
                ActiveSlots = new int[slotCount],
                NextTaskIndex = 0,
                PondCounts = new int[64], // KoiColor.Key max = 6*8+6 = 54
                PondTotal = 0,
                PeakPond = 0,
                UnlockedBamboo = new bool[laneCount],
                Steps = new List<SolverStep>(doc.TotalFish),
                Score = 0f
            };

            for (int t = 0; t < taskCount; t++)
                init.TaskRemaining[t] = doc.tasks[t].count;

            for (int s = 0; s < slotCount; s++)
            {
                init.ActiveSlots[s] = init.NextTaskIndex < taskCount ? init.NextTaskIndex++ : -1;
            }

            for (int l = 0; l < laneCount; l++)
                init.UnlockedBamboo[l] = doc.lanes[l].bambooTask < 0;

            init.Signature = BuildSignature(init);

            var beam = new List<SimState> { init };
            var visited = new HashSet<string> { init.Signature };

            int maxIterations = doc.TotalFish + 4;
            for (int iter = 0; iter < maxIterations && beam.Count > 0; iter++)
            {
                var nextBeam = new List<SimState>(beam.Count * laneCount);

                for (int b = 0; b < beam.Count; b++)
                {
                    var state = beam[b];
                    if (IsWon(effectiveLanes, state))
                    {
                        return BuildWinReport(doc, state);
                    }

                    for (int l = 0; l < laneCount; l++)
                    {
                        if (!CanReleaseLane(doc, effectiveLanes, state, l, out int releaseCount))
                            continue;

                        var child = StepState(doc, effectiveLanes, state, l, releaseCount);
                        if (IsWon(effectiveLanes, child))
                            return BuildWinReport(doc, child);

                        if (visited.Add(child.Signature))
                        {
                            child.Score = ScoreState(doc, effectiveLanes, child);
                            nextBeam.Add(child);
                        }
                    }
                }

                if (nextBeam.Count == 0)
                    break;

                nextBeam.Sort((a, b) => b.Score.CompareTo(a.Score));
                if (nextBeam.Count > beamWidth)
                    nextBeam.RemoveRange(beamWidth, nextBeam.Count - beamWidth);

                beam = nextBeam;
            }

            report.Solvable = false;
            report.DifficultyScore = 100f;
            report.DifficultyLabel = "Kẹt (Deadlock)";
            report.Summary = "Không tìm thấy đường thắng hợp lệ — có thể bị đầy hồ hoặc kẹt Khóa Tre.";
            return report;
        }

        private static bool CanReleaseLane(LevelDocument doc, FishSpec[][] effectiveLanes, SimState state, int laneIdx, out int releaseCount)
        {
            releaseCount = 0;
            var laneFish = effectiveLanes[laneIdx];
            int ptr = state.LanePointers[laneIdx];
            if (ptr >= laneFish.Length) return false;
            if (!state.UnlockedBamboo[laneIdx]) return false;

            var head = laneFish[ptr];
            int available = laneFish.Length - ptr;
            releaseCount = head.magneticSchoolCount > 1 ? Mathf.Min(head.magneticSchoolCount, available) : 1;
            return state.PondTotal + releaseCount <= doc.pondCapacity;
        }

        private static SimState StepState(LevelDocument doc, FishSpec[][] effectiveLanes, SimState src, int laneIdx, int releaseCount)
        {
            var dst = new SimState
            {
                LanePointers = (int[])src.LanePointers.Clone(),
                TaskRemaining = (int[])src.TaskRemaining.Clone(),
                ActiveSlots = (int[])src.ActiveSlots.Clone(),
                NextTaskIndex = src.NextTaskIndex,
                PondCounts = (int[])src.PondCounts.Clone(),
                PondTotal = src.PondTotal,
                PeakPond = src.PeakPond,
                UnlockedBamboo = (bool[])src.UnlockedBamboo.Clone(),
                Steps = new List<SolverStep>(src.Steps.Count + 1)
            };
            dst.Steps.AddRange(src.Steps);

            var laneFish = effectiveLanes[laneIdx];
            int ptr = dst.LanePointers[laneIdx];
            KoiColor headColor = laneFish[ptr].color.Normalized();

            var step = new SolverStep
            {
                StepNumber = dst.Steps.Count + 1,
                LaneIndex = laneIdx,
                FishColor = headColor,
                ReleasedCount = releaseCount
            };

            for (int i = 0; i < releaseCount; i++)
            {
                var c = laneFish[ptr + i].color.Normalized();
                dst.PondCounts[c.Key]++;
                dst.PondTotal++;
            }
            dst.LanePointers[laneIdx] += releaseCount;
            dst.PeakPond = Mathf.Max(dst.PeakPond, dst.PondTotal);

            // Match pond fish against active task slots until steady state
            bool matched;
            do
            {
                matched = false;
                for (int s = 0; s < dst.ActiveSlots.Length; s++)
                {
                    int taskIdx = dst.ActiveSlots[s];
                    if (taskIdx < 0) continue;

                    int key = doc.tasks[taskIdx].color.Normalized().Key;
                    if (dst.PondCounts[key] > 0 && dst.TaskRemaining[taskIdx] > 0)
                    {
                        int consume = Mathf.Min(dst.PondCounts[key], dst.TaskRemaining[taskIdx]);
                        dst.PondCounts[key] -= consume;
                        dst.PondTotal -= consume;
                        dst.TaskRemaining[taskIdx] -= consume;
                        matched = true;

                        if (dst.TaskRemaining[taskIdx] == 0)
                        {
                            step.CompletedTaskIndices.Add(taskIdx);
                            for (int l = 0; l < doc.lanes.Count; l++)
                            {
                                if (!dst.UnlockedBamboo[l] && doc.lanes[l].bambooTask == taskIdx)
                                {
                                    dst.UnlockedBamboo[l] = true;
                                    step.UnlockedLaneIndices.Add(l);
                                }
                            }

                            dst.ActiveSlots[s] = dst.NextTaskIndex < doc.tasks.Count ? dst.NextTaskIndex++ : -1;
                        }
                    }
                }
            }
            while (matched);

            step.PondAfter = dst.PondTotal;
            dst.Steps.Add(step);
            dst.Signature = BuildSignature(dst);
            return dst;
        }

        private static bool IsWon(FishSpec[][] effectiveLanes, SimState state)
        {
            for (int l = 0; l < effectiveLanes.Length; l++)
            {
                if (state.LanePointers[l] < effectiveLanes[l].Length)
                    return false;
            }
            return state.PondTotal == 0;
        }

        private static float ScoreState(LevelDocument doc, FishSpec[][] effectiveLanes, SimState state)
        {
            int released = 0;
            for (int l = 0; l < doc.lanes.Count; l++)
                released += state.LanePointers[l];

            int completedTasks = 0;
            for (int t = 0; t < state.TaskRemaining.Length; t++)
            {
                if (state.TaskRemaining[t] == 0) completedTasks++;
            }

            // Count how many exposed heads match an active task right now
            int immediateMatches = 0;
            for (int l = 0; l < effectiveLanes.Length; l++)
            {
                if (!state.UnlockedBamboo[l]) continue;
                int ptr = state.LanePointers[l];
                if (ptr >= effectiveLanes[l].Length) continue;
                var c = effectiveLanes[l][ptr].color.Normalized();
                for (int s = 0; s < state.ActiveSlots.Length; s++)
                {
                    int ti = state.ActiveSlots[s];
                    if (ti >= 0 && doc.tasks[ti].color.Normalized() == c)
                    {
                        immediateMatches++;
                        break;
                    }
                }
            }

            float pondPenalty = state.PondTotal * 6f + state.PeakPond * 2.5f;
            return released * 10f + completedTasks * 18f + immediateMatches * 4f - pondPenalty;
        }

        private static string BuildSignature(SimState s)
        {
            var sb = new StringBuilder(64);
            for (int i = 0; i < s.LanePointers.Length; i++)
            {
                sb.Append(s.LanePointers[i]).Append(',');
            }
            sb.Append('|');
            for (int i = 0; i < s.ActiveSlots.Length; i++)
            {
                int ti = s.ActiveSlots[i];
                sb.Append(ti).Append(':').Append(ti >= 0 ? s.TaskRemaining[ti] : 0).Append(';');
            }
            return sb.ToString();
        }

        private static SolverReport BuildWinReport(LevelDocument doc, SimState state)
        {
            float peakRatio = state.PeakPond / (float)Mathf.Max(1, doc.pondCapacity);
            int cloudCount = 0;
            int bambooCount = 0;
            int caveFish = 0;
            for (int l = 0; l < doc.lanes.Count; l++)
            {
                if (doc.lanes[l].bambooTask >= 0) bambooCount++;
                caveFish += doc.lanes[l].caveCount;
                for (int f = 0; f < doc.lanes[l].fish.Count; f++)
                    if (doc.lanes[l].fish[f].cloud) cloudCount++;
            }

            float diff = Mathf.Clamp(
                peakRatio * 55f + (4 - doc.slotCount) * 10f + cloudCount * 1.2f + bambooCount * 6f + caveFish * 1.1f,
                5f, 98f);

            string diffLabel = diff < 30f ? "Dễ" : (diff < 55f ? "Trung bình" : (diff < 78f ? "Khó" : "Rất khó"));

            var compact = new StringBuilder();
            for (int i = 0; i < state.Steps.Count; i++)
            {
                if (i > 0) compact.Append(" → ");
                compact.Append('R').Append(state.Steps[i].LaneIndex + 1);
            }

            var report = new SolverReport
            {
                Solvable = true,
                TotalSteps = state.Steps.Count,
                PeakPond = state.PeakPond,
                PondCapacity = doc.pondCapacity,
                DifficultyScore = diff,
                DifficultyLabel = diffLabel,
                CompactMoves = compact.ToString(),
                Summary = $"Giải được trong {state.Steps.Count} bước • Đỉnh hồ {state.PeakPond}/{doc.pondCapacity} • Độ khó ước tính: {diff:0} ({diffLabel})"
            };
            report.Steps.AddRange(state.Steps);
            return report;
        }
    }
}
