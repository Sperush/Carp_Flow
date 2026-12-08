using System;
using System.Collections.Generic;
using System.Linq;

namespace CarpFlow
{
    /// <summary>
    /// Deterministic level generator. It first builds a task queue, then simulates a guaranteed solution
    /// (release order) and finally deals that release order into lanes, so every generated level is solvable by construction.
    /// Mechanics (cloud / cave / bamboo) are layered on top without breaking the solution path.
    /// </summary>
    public static class LevelGenerator
    {
        public class Result
        {
            public List<TaskSpec> tasks = new();
            public List<LaneSpec> lanes = new();
            public List<KoiColor> solution = new();
            public int peakWait;
        }

        public static Result Generate(LevelGenParams p)
        {
            var rng = new Random(p.seed);
            var tasks = BuildTasks(p, rng);
            var result = new Result { tasks = tasks };
            var doneAt = SimulateSolution(p, tasks, rng, result);
            DealLanes(p, result, doneAt, rng);
            AddCaves(p, result, rng);
            AddClouds(p, result, rng);
            AddMagneticSchools(p, result, rng);
            AddJadeSluices(p, result, rng);
            AddResonanceBubbles(p, result, rng);
            return result;
        }

        // ---------------------------------------------------------------- tasks
        private static List<TaskSpec> BuildTasks(LevelGenParams p, Random rng)
        {
            int min = Math.Max(1, Math.Min(p.taskMin, p.taskMax));
            int max = Math.Max(min, p.taskMax);
            var sizes = new List<int>();
            int remaining = p.fishCount;
            while (remaining > 0)
            {
                int s;
                if (remaining <= max) s = remaining;
                else
                {
                    s = rng.Next(min, max + 1);
                    if (remaining - s < min) s = remaining - min;
                }
                sizes.Add(s);
                remaining -= s;
            }

            var mono = Enumerable.Range(0, Math.Clamp(p.monoColors, 1, 7)).Select(KoiColor.Mono).ToList();
            var bi = new List<KoiColor>();
            if (p.biColorKinds > 0)
            {
                var pairs = new List<KoiColor>();
                for (int i = 0; i < 7; i++)
                for (int j = i + 1; j < 7; j++)
                    pairs.Add(KoiColor.Bi(i, j));
                Shuffle(pairs, rng);
                bi = SelectHighContrastBiColors(pairs, p.biColorKinds);
            }

            int biTasks = bi.Count == 0 ? 0 : Math.Clamp((int)Math.Round(sizes.Count * p.biColorShare), 1, sizes.Count);
            var kinds = new List<KoiColor>();
            for (int i = 0; i < biTasks; i++) kinds.Add(bi[i % bi.Count]);
            int monoTasks = sizes.Count - biTasks;
            for (int i = 0; i < monoTasks; i++)
                kinds.Add(i < mono.Count ? mono[i] : mono[rng.Next(mono.Count)]);
            Shuffle(kinds, rng);

            var tasks = new List<TaskSpec>();
            for (int i = 0; i < sizes.Count; i++) tasks.Add(new TaskSpec { color = kinds[i], count = sizes[i] });
            return tasks;
        }

        // ---------------------------------------------------------------- solution path
        private static int[] SimulateSolution(LevelGenParams p, List<TaskSpec> tasks, Random rng, Result result)
        {
            int taskCount = tasks.Count;
            var rem = tasks.Select(t => t.count).ToArray();
            var doneAt = new int[taskCount];
            var active = new List<int>();
            int next = 0;
            while (active.Count < p.slots && next < taskCount) active.Add(next++);

            var budget = new Dictionary<KoiColor, int>();
            foreach (var t in tasks) budget[t.color] = (budget.TryGetValue(t.color, out var v) ? v : 0) + t.count;

            var wait = new List<KoiColor>();
            var order = result.solution;
            int total = p.fishCount;

            void Consume(int taskIdx)
            {
                rem[taskIdx]--;
                if (rem[taskIdx] > 0) return;
                doneAt[taskIdx] = order.Count - 1;
                active.Remove(taskIdx);
                if (next < taskCount) active.Add(next++);
                // waiting fish may now match new slots
                for (int i = wait.Count - 1; i >= 0; i--)
                {
                    int s = FindSlot(active, tasks, rem, wait[i]);
                    if (s < 0) continue;
                    wait.RemoveAt(i);
                    Consume(s);
                    i = Math.Min(i, wait.Count);
                }
            }

            while (order.Count < total)
            {
                float progress = order.Count / (float)total;
                bool tension = progress >= 0.3f && progress < 0.9f;
                var needed = active.Where(t => rem[t] > 0 && budget[tasks[t].color] > 0).Select(t => tasks[t].color).Distinct().ToList();
                var future = budget.Where(kv => kv.Value > 0 && !needed.Contains(kv.Key)).Select(kv => kv.Key).ToList();

                KoiColor c;
                bool takeFuture = future.Count > 0 && (needed.Count == 0 ||
                                  (tension && wait.Count < p.maxWait && rng.NextDouble() < p.noise));
                if (takeFuture) c = future[rng.Next(future.Count)];
                else if (needed.Count > 0) c = needed[rng.Next(needed.Count)];
                else break;

                budget[c]--;
                order.Add(c);
                int slot = FindSlot(active, tasks, rem, c);
                if (slot >= 0) Consume(slot);
                else wait.Add(c);
                result.peakWait = Math.Max(result.peakWait, wait.Count);
            }

            return doneAt;
        }

        private static int FindSlot(List<int> active, List<TaskSpec> tasks, int[] rem, KoiColor c)
        {
            foreach (var t in active)
                if (rem[t] > 0 && tasks[t].color == c)
                    return t;
            return -1;
        }

        // ---------------------------------------------------------------- lanes
        private static void DealLanes(LevelGenParams p, Result r, int[] doneAt, Random rng)
        {
            int laneCount = Math.Clamp(p.lanes, 1, 4);
            int n = r.solution.Count;
            for (int i = 0; i < laneCount; i++) r.lanes.Add(new LaneSpec());

            var allowedFrom = new int[laneCount];
            int bamboos = Math.Min(p.bamboos, laneCount - 1);
            if (bamboos > 0)
            {
                var laneIdx = Enumerable.Range(0, laneCount).ToList();
                Shuffle(laneIdx, rng);
                var candidates = Enumerable.Range(0, r.tasks.Count)
                    .Where(t => doneAt[t] >= n * 0.12f && doneAt[t] <= n * 0.6f).ToList();
                Shuffle(candidates, rng);
                for (int b = 0; b < bamboos && b < candidates.Count; b++)
                {
                    int lane = laneIdx[b];
                    r.lanes[lane].bambooTask = candidates[b];
                    allowedFrom[lane] = doneAt[candidates[b]] + 1;
                }
            }

            for (int i = 0; i < n; i++)
            {
                var open = new List<int>();
                for (int l = 0; l < laneCount; l++)
                    if (allowedFrom[l] <= i) open.Add(l);
                int a = open[rng.Next(open.Count)];
                int bLane = open[rng.Next(open.Count)];
                int pick = r.lanes[a].fish.Count <= r.lanes[bLane].fish.Count ? a : bLane;
                r.lanes[pick].fish.Add(new FishSpec { color = r.solution[i] });
            }

            foreach (var lane in r.lanes)
                if (lane.bambooTask >= 0 && lane.fish.Count < 2)
                    lane.bambooTask = -1;
        }

        private static void AddCaves(LevelGenParams p, Result r, Random rng)
        {
            if (p.caves <= 0) return;
            var lanes = r.lanes.Where(l => l.bambooTask < 0 && l.fish.Count >= 5).ToList();
            Shuffle(lanes, rng);
            for (int i = 0; i < p.caves && i < lanes.Count; i++)
            {
                var lane = lanes[i];
                int visible = rng.Next(2, 4);
                lane.caveCount = Math.Clamp(Math.Min(p.caveSize, lane.fish.Count - visible), 1, lane.fish.Count - 2);
            }
        }

        private static void AddClouds(LevelGenParams p, Result r, Random rng)
        {
            if (p.clouds <= 0) return;
            var spots = new List<FishSpec>();
            foreach (var lane in r.lanes)
                for (int j = 1; j < lane.fish.Count - lane.caveCount; j++)
                    spots.Add(lane.fish[j]);
            Shuffle(spots, rng);
            for (int i = 0; i < p.clouds && i < spots.Count; i++) spots[i].cloud = true;
        }

        public static void AddMagneticSchools(LevelGenParams p, Result r, Random rng)
        {
            if (p.magneticSchools <= 0) return;
            int added = 0;
            foreach (var lane in r.lanes)
            {
                if (added >= p.magneticSchools) break;
                int visibleLimit = lane.fish.Count - lane.caveCount;
                if (visibleLimit < 3) continue;

                // Ưu tiên 1: Tìm 3 con cá liên tiếp đã cùng màu sẵn trong làn
                bool foundInLane = false;
                for (int j = 0; j <= visibleLimit - 3 && added < p.magneticSchools; j++)
                {
                    if (lane.fish[j].color == lane.fish[j + 1].color && lane.fish[j].color == lane.fish[j + 2].color)
                    {
                        lane.fish[j].magneticSchoolCount = 3;
                        added++;
                        foundInLane = true;
                        break;
                    }
                }
                if (foundInLane) continue;

                // Ưu tiên 2: Tìm màu xuất hiện >= 3 lần trong phần hiển thị của làn và gom 3 con lại cạnh nhau
                for (int j = 0; j <= visibleLimit - 3 && added < p.magneticSchools; j++)
                {
                    KoiColor targetCol = lane.fish[j].color;
                    int match1 = -1, match2 = -1;
                    for (int k = j + 1; k < visibleLimit; k++)
                    {
                        if (lane.fish[k].color == targetCol)
                        {
                            if (match1 < 0) match1 = k;
                            else { match2 = k; break; }
                        }
                    }
                    if (match1 >= 0 && match2 >= 0)
                    {
                        (lane.fish[j + 1], lane.fish[match1]) = (lane.fish[match1], lane.fish[j + 1]);
                        if (match2 == j + 1) match2 = match1;
                        (lane.fish[j + 2], lane.fish[match2]) = (lane.fish[match2], lane.fish[j + 2]);
                        lane.fish[j].magneticSchoolCount = 3;
                        added++;
                        break;
                    }
                }
            }
        }

        private static void AddJadeSluices(LevelGenParams p, Result r, Random rng)
        {
            if (p.jadeSluices <= 0) return;
            var eligible = r.lanes.Where(l => l.bambooTask < 0 && l.fish.Count >= 3).ToList();
            if (eligible.Count < 2) return;
            int count = Math.Min(p.jadeSluices, eligible.Count);
            for (int i = 0; i < count; i++)
            {
                // Alternate Open (1) and Closed (2) so at least one sluice starts Open
                eligible[i].jadeSluiceState = (i % 2 == 0) ? 1 : 2;
            }
        }

        private static void AddResonanceBubbles(LevelGenParams p, Result r, Random rng)
        {
            if (p.resonanceBubbles <= 0) return;
            var seenColors = new HashSet<KoiColor>();
            var candidates = new List<FishSpec>();
            foreach (var lane in r.lanes)
            {
                if (lane.fish.Count > 0) seenColors.Add(lane.fish[0].color);
            }
            foreach (var lane in r.lanes)
            {
                int visibleLimit = lane.fish.Count - lane.caveCount;
                for (int j = 1; j < visibleLimit; j++)
                {
                    if (seenColors.Contains(lane.fish[j].color))
                    {
                        candidates.Add(lane.fish[j]);
                    }
                }
            }
            Shuffle(candidates, rng);
            for (int i = 0; i < p.resonanceBubbles && i < candidates.Count; i++)
            {
                candidates[i].resonanceBubble = true;
            }
        }

        // Canonical CIE L*a*b* approximations for the 7 GDD base colors (Red, Yellow, Orange, Green, Blue, Purple, Pink)
        // Used to enforce Perceptual Color Distance (Delta E >= 22) when selecting bi-color pairs in a level.
        private static readonly (float L, float a, float b)[] CanonicalLab =
        {
            (54f,  72f,  48f), // 0: Red
            (89f,  -6f,  84f), // 1: Yellow
            (68f,  42f,  66f), // 2: Orange
            (66f, -58f,  44f), // 3: Green
            (52f,  12f, -64f), // 4: Blue
            (44f,  52f, -46f), // 5: Purple
            (68f,  58f,  -8f), // 6: Pink
        };

        public static float ComputeDeltaE(int colorIdxA, int colorIdxB)
        {
            var c1 = CanonicalLab[Math.Clamp(colorIdxA, 0, CanonicalLab.Length - 1)];
            var c2 = CanonicalLab[Math.Clamp(colorIdxB, 0, CanonicalLab.Length - 1)];
            float dL = c1.L - c2.L;
            float da = c1.a - c2.a;
            float db = c1.b - c2.b;
            return (float)Math.Sqrt(dL * dL + da * da + db * db);
        }

        private static List<KoiColor> SelectHighContrastBiColors(List<KoiColor> shuffledPairs, int count)
        {
            var chosen = new List<KoiColor>(count);
            // Pass 1: Prefer pairs with high internal contrast (Delta E >= 22) and distinct pattern/color separation from already chosen pairs
            foreach (var c in shuffledPairs)
            {
                if (chosen.Count >= count) break;
                if (IsLowInternalContrast(c.a, c.b)) continue;
                if (ConflictsWithChosen(c, chosen)) continue;
                chosen.Add(c);
            }
            // Pass 2: Allow any non-conflicting pair if still needed
            foreach (var c in shuffledPairs)
            {
                if (chosen.Count >= count) break;
                if (chosen.Contains(c) || ConflictsWithChosen(c, chosen)) continue;
                chosen.Add(c);
            }
            // Pass 3: Fallback to fill remaining quota
            foreach (var c in shuffledPairs)
            {
                if (chosen.Count >= count) break;
                if (!chosen.Contains(c)) chosen.Add(c);
            }
            return chosen;
        }

        private static bool IsLowInternalContrast(int a, int b)
        {
            if (a == b) return false;
            int lo = Math.Min(a, b);
            int hi = Math.Max(a, b);
            // Red-Orange (0,2), Yellow-Orange (1,2), Red-Pink (0,6), Blue-Purple (4,5) or perceptual Delta E < 22
            if ((lo == 0 && hi == 2) || (lo == 1 && hi == 2) || (lo == 0 && hi == 6) || (lo == 4 && hi == 5))
                return true;
            return ComputeDeltaE(lo, hi) < 22f;
        }

        private static bool ConflictsWithChosen(KoiColor candidate, List<KoiColor> chosen)
        {
            int candMode = candidate.PatternType;
            foreach (var existing in chosen)
            {
                int existMode = existing.PatternType;
                // Prevent co-occurrence of two bi-color pairs that share one color while the other color has low contrast (e.g. Red-Orange with Orange-Yellow)
                if (candidate.a == existing.a && IsLowInternalContrast(candidate.b, existing.b)) return true;
                if (candidate.b == existing.b && IsLowInternalContrast(candidate.a, existing.a)) return true;
                if (candidate.a == existing.b && IsLowInternalContrast(candidate.b, existing.a)) return true;
                if (candidate.b == existing.a && IsLowInternalContrast(candidate.a, existing.b)) return true;

                // Also avoid same pattern archetype if average perceptual distance between the two pairs is < 22
                if (candMode == existMode)
                {
                    float dAA = ComputeDeltaE(candidate.a, existing.a);
                    float dBB = ComputeDeltaE(candidate.b, existing.b);
                    if (0.5f * (dAA + dBB) < 22f) return true;
                }
            }
            return false;
        }

        public static void Shuffle<T>(IList<T> list, Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
