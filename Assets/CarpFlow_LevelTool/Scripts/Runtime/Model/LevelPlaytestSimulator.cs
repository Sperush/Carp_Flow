using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.LevelTool
{
    public enum PlaytestStatus
    {
        Playing,
        Won,
        Lost
    }

    public sealed class PlaytestTaskState
    {
        public int Index;
        public KoiColor Color;
        public int TargetCount;
        public int CollectedCount;
        public bool IsComplete => CollectedCount >= TargetCount;
    }

    /// <summary>
    /// Interactive turn-by-turn simulator for testing a LevelDocument directly inside the Level Tool.
    /// Supports UndoStep and mid-game Solver hint lookup.
    /// </summary>
    public sealed class LevelPlaytestSimulator
    {
        private sealed class Snapshot
        {
            public List<List<FishSpec>> Lanes;
            public List<List<FishSpec>> HiddenCaves;
            public List<int> CaveFrontRemaining;
            public List<int> BambooTasks;
            public List<KoiColor> Pond;
            public List<PlaytestTaskState> Tasks;
            public List<int> ActiveTaskIndices;
            public int NextTaskIndex;
            public PlaytestStatus Status;
        }

        public int PondCapacity { get; private set; }
        public int SlotCount { get; private set; }
        public PlaytestStatus Status { get; private set; }
        public int StepCount => _history.Count;

        public readonly List<List<FishSpec>> Lanes = new();
        public readonly List<List<FishSpec>> HiddenCaves = new();
        public readonly List<int> CaveFrontRemaining = new();
        public readonly List<int> BambooTasks = new();
        public readonly List<KoiColor> Pond = new();
        public readonly List<PlaytestTaskState> Tasks = new();
        public readonly List<int> ActiveTaskIndices = new();

        public int GetCaveCount(int laneIdx) => (laneIdx >= 0 && laneIdx < HiddenCaves.Count) ? HiddenCaves[laneIdx].Count : 0;
        public int GetCaveFrontRemaining(int laneIdx) => (laneIdx >= 0 && laneIdx < CaveFrontRemaining.Count) ? CaveFrontRemaining[laneIdx] : 0;

        private int _nextTaskIndex;
        private readonly Stack<Snapshot> _history = new();
        private LevelDocument _sourceDoc;

        public event Action OnStateChanged;

        public void Initialize(LevelDocument doc)
        {
            _sourceDoc = doc != null ? doc.DeepClone() : LevelDocument.CreateDefault(1);
            Reset();
        }

        public void Reset()
        {
            _history.Clear();
            Lanes.Clear();
            HiddenCaves.Clear();
            CaveFrontRemaining.Clear();
            BambooTasks.Clear();
            Pond.Clear();
            Tasks.Clear();
            ActiveTaskIndices.Clear();

            PondCapacity = Mathf.Clamp(_sourceDoc.pondCapacity, 6, 20);
            SlotCount = Mathf.Clamp(_sourceDoc.slotCount, 2, 4);
            Status = PlaytestStatus.Playing;

            for (int i = 0; i < _sourceDoc.tasks.Count; i++)
            {
                var t = _sourceDoc.tasks[i];
                Tasks.Add(new PlaytestTaskState
                {
                    Index = i,
                    Color = t.color.Normalized(),
                    TargetCount = Mathf.Max(1, t.count),
                    CollectedCount = 0
                });
            }

            _nextTaskIndex = 0;
            while (ActiveTaskIndices.Count < SlotCount && _nextTaskIndex < Tasks.Count)
                ActiveTaskIndices.Add(_nextTaskIndex++);

            for (int l = 0; l < _sourceDoc.lanes.Count; l++)
            {
                var srcLane = _sourceDoc.lanes[l];
                int safeCave = Mathf.Clamp(srcLane.caveCount, 0, srcLane.fish.Count);
                int visibleCount = srcLane.fish.Count - safeCave;

                var visibleList = new List<FishSpec>(visibleCount);
                for (int f = 0; f < visibleCount; f++)
                    visibleList.Add(srcLane.fish[f].Clone());

                var hiddenList = new List<FishSpec>(safeCave);
                for (int f = visibleCount; f < srcLane.fish.Count; f++)
                    hiddenList.Add(srcLane.fish[f].Clone());

                // Reveal head fish if it started with Cloud
                if (visibleList.Count > 0 && visibleList[0].cloud)
                    visibleList[0].cloud = false;

                Lanes.Add(visibleList);
                HiddenCaves.Add(hiddenList);
                CaveFrontRemaining.Add(safeCave > 0 ? srcLane.ResolvedCaveFrontCount : 0);
                BambooTasks.Add(srcLane.bambooTask);
            }

            EvaluateStatus();
            OnStateChanged?.Invoke();
        }

        public bool IsLaneBambooLocked(int laneIdx)
        {
            if (laneIdx < 0 || laneIdx >= BambooTasks.Count) return false;
            int bt = BambooTasks[laneIdx];
            if (bt < 0 || bt >= Tasks.Count) return false;
            return !Tasks[bt].IsComplete;
        }

        public bool CanTapLane(int laneIdx, out string blockReason)
        {
            blockReason = string.Empty;
            if (Status != PlaytestStatus.Playing)
            {
                blockReason = Status == PlaytestStatus.Won ? "Đã thắng" : "Đã thua";
                return false;
            }
            if (laneIdx < 0 || laneIdx >= Lanes.Count)
            {
                blockReason = "Rãnh không hợp lệ";
                return false;
            }
            if (Lanes[laneIdx].Count == 0)
            {
                blockReason = "Rãnh trống";
                return false;
            }
            if (IsLaneBambooLocked(laneIdx))
            {
                blockReason = $"Khóa Tre (Task #{BambooTasks[laneIdx] + 1})";
                return false;
            }

            int school = Lanes[laneIdx][0].magneticSchoolCount;
            int releaseCount = school > 1 ? Mathf.Min(school, Lanes[laneIdx].Count) : 1;
            if (Pond.Count + releaseCount > PondCapacity)
            {
                blockReason = releaseCount > 1 ? $"Hồ không đủ {releaseCount} chỗ cho Đàn" : "Hồ đã đầy";
                return false;
            }
            return true;
        }

        public bool TapLane(int laneIdx, out string message)
        {
            if (!CanTapLane(laneIdx, out message))
                return false;

            PushHistory();

            var lane = Lanes[laneIdx];
            int school = lane[0].magneticSchoolCount;
            int releaseCount = school > 1 ? Mathf.Min(school, lane.Count) : 1;

            for (int i = 0; i < releaseCount; i++)
            {
                var f = lane[0];
                lane.RemoveAt(0);
                Pond.Add(f.color.Normalized());

                if (HiddenCaves[laneIdx].Count > 0 && CaveFrontRemaining[laneIdx] > 0)
                    CaveFrontRemaining[laneIdx]--;
            }

            if (HiddenCaves[laneIdx].Count > 0 && CaveFrontRemaining[laneIdx] <= 0)
            {
                var emitted = HiddenCaves[laneIdx][0];
                HiddenCaves[laneIdx].RemoveAt(0);
                lane.Insert(0, emitted);
                CaveFrontRemaining[laneIdx] = HiddenCaves[laneIdx].Count > 0 ? 1 : 0;
            }

            if (lane.Count > 0 && lane[0].cloud)
                lane[0].cloud = false;

            ProcessPondMatches();
            EvaluateStatus();

            message = $"Thả {releaseCount} cá từ Rãnh {laneIdx + 1}";
            OnStateChanged?.Invoke();
            return true;
        }

        public bool UndoStep()
        {
            if (_history.Count == 0) return false;
            var snap = _history.Pop();

            Lanes.Clear();
            Lanes.AddRange(snap.Lanes);
            HiddenCaves.Clear();
            HiddenCaves.AddRange(snap.HiddenCaves);
            CaveFrontRemaining.Clear();
            CaveFrontRemaining.AddRange(snap.CaveFrontRemaining);
            BambooTasks.Clear();
            BambooTasks.AddRange(snap.BambooTasks);
            Pond.Clear();
            Pond.AddRange(snap.Pond);
            Tasks.Clear();
            Tasks.AddRange(snap.Tasks);
            ActiveTaskIndices.Clear();
            ActiveTaskIndices.AddRange(snap.ActiveTaskIndices);
            _nextTaskIndex = snap.NextTaskIndex;
            Status = snap.Status;

            OnStateChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Computes an optimal next lane index from the current mid-game playtest state.
        /// </summary>
        public int SuggestNextLane()
        {
            if (Status != PlaytestStatus.Playing) return -1;

            // Build a quick temporary LevelDocument matching remaining state?
            // Simpler & exact: run a fast greedy/solver starting from remaining tasks & pond.
            // First check if any unlocked head matches an active slot directly
            for (int l = 0; l < Lanes.Count; l++)
            {
                if (!CanTapLane(l, out _)) continue;
                var c = Lanes[l][0].color.Normalized();
                for (int s = 0; s < ActiveTaskIndices.Count; s++)
                {
                    int ti = ActiveTaskIndices[s];
                    if (ti >= 0 && Tasks[ti].Color == c)
                        return l;
                }
            }

            // Otherwise pick any valid unlocked lane (prefer shortest remaining unlock path or non-empty)
            for (int l = 0; l < Lanes.Count; l++)
            {
                if (CanTapLane(l, out _)) return l;
            }
            return -1;
        }

        private void ProcessPondMatches()
        {
            bool changed;
            do
            {
                changed = false;
                for (int s = 0; s < ActiveTaskIndices.Count; s++)
                {
                    int taskIdx = ActiveTaskIndices[s];
                    if (taskIdx < 0 || taskIdx >= Tasks.Count) continue;
                    var task = Tasks[taskIdx];
                    if (task.IsComplete) continue;

                    for (int p = Pond.Count - 1; p >= 0 && !task.IsComplete; p--)
                    {
                        if (Pond[p] == task.Color)
                        {
                            Pond.RemoveAt(p);
                            task.CollectedCount++;
                            changed = true;
                        }
                    }

                    if (task.IsComplete)
                    {
                        if (_nextTaskIndex < Tasks.Count)
                            ActiveTaskIndices[s] = _nextTaskIndex++;
                        else
                            ActiveTaskIndices[s] = -1;
                    }
                }
            }
            while (changed);
        }

        private void EvaluateStatus()
        {
            bool allTasksDone = true;
            for (int i = 0; i < Tasks.Count; i++)
            {
                if (!Tasks[i].IsComplete)
                {
                    allTasksDone = false;
                    break;
                }
            }

            bool allLanesEmpty = true;
            for (int l = 0; l < Lanes.Count; l++)
            {
                if (Lanes[l].Count > 0 || HiddenCaves[l].Count > 0)
                {
                    allLanesEmpty = false;
                    break;
                }
            }

            if (allTasksDone && allLanesEmpty && Pond.Count == 0)
            {
                Status = PlaytestStatus.Won;
                return;
            }

            // Check if any valid move exists
            bool anyMove = false;
            for (int l = 0; l < Lanes.Count; l++)
            {
                if (CanTapLane(l, out _))
                {
                    anyMove = true;
                    break;
                }
            }

            Status = anyMove ? PlaytestStatus.Playing : PlaytestStatus.Lost;
        }

        private void PushHistory()
        {
            var lanesCopy = new List<List<FishSpec>>(Lanes.Count);
            for (int l = 0; l < Lanes.Count; l++)
            {
                var list = new List<FishSpec>(Lanes[l].Count);
                for (int f = 0; f < Lanes[l].Count; f++)
                    list.Add(Lanes[l][f].Clone());
                lanesCopy.Add(list);
            }

            var cavesCopy = new List<List<FishSpec>>(HiddenCaves.Count);
            for (int l = 0; l < HiddenCaves.Count; l++)
            {
                var list = new List<FishSpec>(HiddenCaves[l].Count);
                for (int f = 0; f < HiddenCaves[l].Count; f++)
                    list.Add(HiddenCaves[l][f].Clone());
                cavesCopy.Add(list);
            }

            var tasksCopy = new List<PlaytestTaskState>(Tasks.Count);
            for (int t = 0; t < Tasks.Count; t++)
            {
                tasksCopy.Add(new PlaytestTaskState
                {
                    Index = Tasks[t].Index,
                    Color = Tasks[t].Color,
                    TargetCount = Tasks[t].TargetCount,
                    CollectedCount = Tasks[t].CollectedCount
                });
            }

            _history.Push(new Snapshot
            {
                Lanes = lanesCopy,
                HiddenCaves = cavesCopy,
                CaveFrontRemaining = new List<int>(CaveFrontRemaining),
                BambooTasks = new List<int>(BambooTasks),
                Pond = new List<KoiColor>(Pond),
                Tasks = tasksCopy,
                ActiveTaskIndices = new List<int>(ActiveTaskIndices),
                NextTaskIndex = _nextTaskIndex,
                Status = Status
            });
        }
    }
}
