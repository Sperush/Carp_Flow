using System;
using System.Collections.Generic;
using CarpFlow;
using CarpFlow.Core;

namespace CarpFlow.Meta
{
    /// <summary>Daily missions: picks N tasks per day (deterministic per date), tracks progress via game events.</summary>
    public class DailyTaskService
    {
        private static readonly DailyTaskConfig.MilestoneChest[] DefaultMilestones =
        {
            new DailyTaskConfig.MilestoneChest { requiredPoints = 20, reward = new Reward(RewardType.Gems, 5) },
            new DailyTaskConfig.MilestoneChest { requiredPoints = 40, reward = new Reward(RewardType.Gems, 10) },
            new DailyTaskConfig.MilestoneChest { requiredPoints = 60, reward = new Reward(RewardType.Gems, 10) },
            new DailyTaskConfig.MilestoneChest { requiredPoints = 80, reward = new Reward(RewardType.Gems, 15) },
            new DailyTaskConfig.MilestoneChest { requiredPoints = 100, reward = new Reward(RewardType.Gems, 20) },
        };

        private readonly SaveService _save;
        private readonly DailyTaskConfig _cfg;
        private readonly EconomyService _eco;
        private int _pendingLostStreak;
        private int _pendingLostStreakChestsClaimed;
        private PlayerData D => _save.Data;

        public DailyTaskService(SaveService save, DailyTaskConfig cfg, EconomyService eco)
        {
            _save = save;
            _cfg = cfg;
            _eco = eco;
            Refresh();
            EventBus<LevelStartedEvent>.Subscribe(_ => OnLevelStarted());
            EventBus<LevelWonEvent>.Subscribe(_ => Progress(DailyTaskType.WinLevels));
            EventBus<LevelFailedEvent>.Subscribe(_ => OnLevelFailed());
            EventBus<LevelRevivedEvent>.Subscribe(_ => OnLevelRevived());
            EventBus<FishReleasedEvent>.Subscribe(_ => Progress(DailyTaskType.ReleaseKoi));
            EventBus<FishAscendedEvent>.Subscribe(_ => Progress(DailyTaskType.AscendDragons));
            EventBus<BoosterUsedEvent>.Subscribe(_ => Progress(DailyTaskType.UseBoosters));
            EventBus<RewardedAdWatchedEvent>.Subscribe(_ => Progress(DailyTaskType.WatchAds));
            EventBus<LuckySpinUsedEvent>.Subscribe(_ => Progress(DailyTaskType.SpinWheel));
        }

        public string Date => D.dailyDate;
        public Reward RewardOf(int i) => D.dailyTaskRewards[i];
        public int Count => D.dailyTaskIds.Length;
        public DailyTaskConfig.TaskTemplate Get(int i)
        {
            if (D == null || D.dailyTaskIds == null || _cfg == null || _cfg.pool == null || _cfg.pool.Length == 0 ||
                i < 0 || i >= D.dailyTaskIds.Length)
                return null;
            int id = Math.Max(0, Math.Min(D.dailyTaskIds[i], _cfg.pool.Length - 1));
            return _cfg.pool[id];
        }
        public int ProgressOf(int i)
        {
            var t = Get(i);
            return t != null ? Math.Min(D.dailyProgress[i], t.target) : 0;
        }
        public bool IsClaimed(int i) => D.dailyClaimed[i];
        public bool IsDone(int i)
        {
            var t = Get(i);
            return t != null && D.dailyProgress[i] >= t.target;
        }
        public bool CanClaim(int i) => IsDone(i) && !IsClaimed(i);
        public string TitleOf(int i)
        {
            var template = Get(i);
            if (template == null) return string.Empty;
            var manager = Localization.LocalizationManager.Instance;
            return manager != null ? manager.Get(template.title, template.target) : string.Format(template.title, template.target);
        }
        public Reward Bonus => MilestoneCount > 0 ? GetMilestone(MilestoneCount - 1).reward : _cfg.completionBonus;

        public int StarPointsOf(int i)
        {
            if (D == null || D.dailyTaskIds == null || i < 0 || i >= D.dailyTaskIds.Length) return 20;
            var t = Get(i);
            return t != null && t.starPoints > 0 ? t.starPoints : 20;
        }

        public int DailyPoints
        {
            get
            {
                if (D == null || D.dailyClaimed == null || D.dailyTaskIds == null) return 0;
                int pts = 0;
                int n = Math.Min(D.dailyTaskIds.Length, D.dailyClaimed.Length);
                for (int i = 0; i < n; i++)
                {
                    if (D.dailyClaimed[i]) pts += StarPointsOf(i);
                }
                return pts;
            }
        }

        public int MilestoneCount =>
            (_cfg != null && _cfg.milestoneChests != null && _cfg.milestoneChests.Length > 0)
                ? _cfg.milestoneChests.Length
                : DefaultMilestones.Length;

        public int MaxDailyPoints => MilestoneCount > 0
            ? Math.Max(1, GetMilestone(MilestoneCount - 1).requiredPoints)
            : 100;

        public DailyTaskConfig.MilestoneChest GetMilestone(int index)
        {
            var arr = (_cfg != null && _cfg.milestoneChests != null && _cfg.milestoneChests.Length > 0)
                ? _cfg.milestoneChests
                : DefaultMilestones;
            if (arr.Length == 0) return DefaultMilestones[0];
            int idx = Math.Max(0, Math.Min(index, arr.Length - 1));
            return arr[idx] ?? DefaultMilestones[Math.Min(idx, DefaultMilestones.Length - 1)];
        }

        public bool IsMilestoneReached(int index) =>
            index >= 0 && index < MilestoneCount && DailyPoints >= GetMilestone(index).requiredPoints;

        public bool IsMilestoneClaimed(int index) =>
            D != null && D.dailyMilestonesClaimed != null && index >= 0 && index < D.dailyMilestonesClaimed.Length && D.dailyMilestonesClaimed[index];

        public bool CanClaimMilestone(int index) =>
            IsMilestoneReached(index) && !IsMilestoneClaimed(index);

        public int ClaimedCount
        {
            get
            {
                int n = 0;
                foreach (var c in D.dailyClaimed) if (c) n++;
                return n;
            }
        }

        public bool CanClaimBonus => MilestoneCount > 0
            ? CanClaimMilestone(MilestoneCount - 1)
            : (Count > 0 && ClaimedCount == Count && !D.dailyBonusClaimed);

        public bool BonusClaimed => MilestoneCount > 0
            ? IsMilestoneClaimed(MilestoneCount - 1)
            : D.dailyBonusClaimed;

        public int WinStreak
        {
            get
            {
                Refresh();
                return D.winStreak;
            }
        }
        public int BestWinStreak => D.bestWinStreak;

        public int StreakWinsPerChest => _cfg != null && _cfg.streakWinsPerChest > 0 ? _cfg.streakWinsPerChest : 5;
        public int StreakBaseGemReward => _cfg != null && _cfg.streakBaseGemReward > 0 ? _cfg.streakBaseGemReward : 5;
        public int StreakGemRewardStep => _cfg != null && _cfg.streakGemRewardStep > 0 ? _cfg.streakGemRewardStep : 5;
        public int StreakMaxGemReward => _cfg != null && _cfg.streakMaxGemReward > 0 ? _cfg.streakMaxGemReward : 0;

        public int WinStreakChestsClaimed
        {
            get
            {
                Refresh();
                return D.winStreak <= 0 ? 0 : Math.Max(0, D.winStreakChestsClaimed);
            }
        }

        public int NextStreakChestIndex => WinStreakChestsClaimed + 1;
        public int NextStreakChestTargetWins => NextStreakChestIndex * StreakWinsPerChest;

        public int GetStreakChestGemReward(int chestIndex)
        {
            int idx = Math.Max(1, chestIndex);
            int amount = StreakBaseGemReward + (idx - 1) * StreakGemRewardStep;
            if (StreakMaxGemReward > 0) amount = Math.Min(amount, StreakMaxGemReward);
            return Math.Max(1, amount);
        }

        public int NextStreakChestGems => GetStreakChestGemReward(NextStreakChestIndex);
        public int ClaimableStreakChestCount => Math.Max(0, (WinStreak / StreakWinsPerChest) - WinStreakChestsClaimed);
        public bool CanClaimWinStreakChest => ClaimableStreakChestCount > 0;

        public int StreakProgressInCurrentCycle
        {
            get
            {
                int step = StreakWinsPerChest;
                int raw = WinStreak - WinStreakChestsClaimed * step;
                return Math.Max(0, Math.Min(step, raw));
            }
        }

        public int WinsRemainingForNextStreakChest => Math.Max(0, NextStreakChestTargetWins - WinStreak);

        public int StreakMilestone1 => StreakWinsPerChest;
        public int StreakMilestone2 => StreakWinsPerChest * 2;

        public int StreakBonusPercent1 => 0;
        public int StreakBonusPercent2 => 0;

        public Reward StreakMilestone1Reward => new Reward(RewardType.Gems, NextStreakChestGems);
        public Reward StreakMilestone2Reward => new Reward(RewardType.Gems, GetStreakChestGemReward(NextStreakChestIndex + 1));

        public int CurrentStreakTier => WinStreak / StreakWinsPerChest;

        public int CurrentStreakBonusPercent => 0;

        public float GetWinStreakGemMultiplier() => 1f;

        public bool IsStreakMilestoneClaimed(int tier)
        {
            Refresh();
            return WinStreakChestsClaimed >= Math.Max(1, tier);
        }

        public bool CanClaimStreakMilestone(int tier)
        {
            Refresh();
            return tier == 1 && CanClaimWinStreakChest;
        }

        public bool HasClaimable
        {
            get
            {
                Refresh();
                for (int i = 0; i < Count; i++) if (CanClaim(i)) return true;
                for (int m = 0; m < MilestoneCount; m++) if (CanClaimMilestone(m)) return true;
                return false;
            }
        }

        public TimeSpan TimeLeft => DateTime.Today.AddDays(1) - DateTime.Now;

        public void Refresh()
        {
            if (D == null || _cfg == null || _cfg.pool == null || _cfg.pool.Length == 0) return;

            int expectedN = Math.Min(Math.Max(1, _cfg.tasksPerDay), _cfg.pool.Length);
            int mCount = MilestoneCount;

            if (D.dailyDate == SaveService.Today && HasValidPoolIds(D.dailyTaskIds))
            {
                bool dirty = false;
                if (D.dailyTaskRewards == null || D.dailyTaskRewards.Length != D.dailyTaskIds.Length)
                {
                    // Preserve the rewards already shown to players who started today's tasks.
                    D.dailyTaskRewards = new Reward[D.dailyTaskIds.Length];
                    for (int i = 0; i < D.dailyTaskIds.Length; i++)
                    {
                        var t = Get(i);
                        D.dailyTaskRewards[i] = t != null ? t.reward : default;
                    }
                    dirty = true;
                }

                // Same-day 4->5 task migration without losing existing progress/claims.
                if (D.dailyTaskIds.Length < expectedN)
                {
                    int oldLen = D.dailyTaskIds.Length;
                    var used = new HashSet<int>(D.dailyTaskIds);
                    var usedTypes = new HashSet<DailyTaskType>();
                    for (int i = 0; i < oldLen; i++)
                    {
                        var t = Get(i);
                        if (t != null) usedTypes.Add(t.type);
                    }
                    var candidates = new List<int>();
                    for (int i = 0; i < _cfg.pool.Length; i++)
                    {
                        if (!used.Contains(i) && IsTaskEligible(_cfg.pool[i]) && !usedTypes.Contains(_cfg.pool[i].type))
                            candidates.Add(i);
                    }
                    if (candidates.Count < expectedN - oldLen)
                    {
                        for (int i = 0; i < _cfg.pool.Length; i++)
                        {
                            if (!used.Contains(i) && IsTaskEligible(_cfg.pool[i]) && !candidates.Contains(i))
                                candidates.Add(i);
                        }
                    }
                    var rng = new Random(SaveService.Today.GetHashCode());
                    LevelGenerator.Shuffle(candidates, rng);

                    int addCount = Math.Min(expectedN - oldLen, candidates.Count);
                    if (addCount > 0)
                    {
                        int newLen = oldLen + addCount;
                        Array.Resize(ref D.dailyTaskIds, newLen);
                        Array.Resize(ref D.dailyTaskRewards, newLen);
                        var nextProg = new int[newLen];
                        if (D.dailyProgress != null)
                            Array.Copy(D.dailyProgress, nextProg, Math.Min(D.dailyProgress.Length, oldLen));
                        D.dailyProgress = nextProg;

                        var nextClaim = new bool[newLen];
                        if (D.dailyClaimed != null)
                            Array.Copy(D.dailyClaimed, nextClaim, Math.Min(D.dailyClaimed.Length, oldLen));
                        D.dailyClaimed = nextClaim;

                        for (int k = 0; k < addCount; k++)
                        {
                            int idx = oldLen + k;
                            D.dailyTaskIds[idx] = candidates[k];
                            D.dailyTaskRewards[idx] = Reward.Pick(_cfg.rewardPool, Get(idx).reward);
                        }
                        dirty = true;
                    }
                }

                if (D.dailyProgress == null || D.dailyProgress.Length != D.dailyTaskIds.Length)
                {
                    Array.Resize(ref D.dailyProgress, D.dailyTaskIds.Length);
                    dirty = true;
                }
                if (D.dailyClaimed == null || D.dailyClaimed.Length != D.dailyTaskIds.Length)
                {
                    Array.Resize(ref D.dailyClaimed, D.dailyTaskIds.Length);
                    dirty = true;
                }
                if (D.dailyMilestonesClaimed == null || D.dailyMilestonesClaimed.Length != mCount)
                {
                    bool wasNullOrEmpty = D.dailyMilestonesClaimed == null || D.dailyMilestonesClaimed.Length == 0;
                    var nextM = new bool[mCount];
                    if (D.dailyMilestonesClaimed != null)
                        Array.Copy(D.dailyMilestonesClaimed, nextM, Math.Min(D.dailyMilestonesClaimed.Length, mCount));
                    if (wasNullOrEmpty && D.dailyBonusClaimed && mCount > 0)
                        nextM[mCount - 1] = true;
                    D.dailyMilestonesClaimed = nextM;
                    dirty = true;
                }

                if (D.winStreak <= 0 && D.winStreakChestsClaimed != 0)
                {
                    D.winStreakChestsClaimed = 0;
                    dirty = true;
                }

                if (dirty) _save.Save();
                return;
            }

            var dayRng = new Random((SaveService.Today ?? string.Empty).GetHashCode());
            D.dailyTaskIds = PickBalancedDailyTaskIds(expectedN, dayRng);
            int actualN = D.dailyTaskIds.Length;
            D.dailyTaskRewards = new Reward[actualN];
            for (int i = 0; i < actualN; i++)
            {
                var t = Get(i);
                D.dailyTaskRewards[i] = Reward.Pick(_cfg.rewardPool, t != null ? t.reward : default);
            }
            D.dailyProgress = new int[actualN];
            D.dailyClaimed = new bool[actualN];
            D.dailyMilestonesClaimed = new bool[mCount];
            D.dailyBonusClaimed = false;
            if (D.winStreak <= 0) D.winStreakChestsClaimed = 0;
            D.streakMilestone1Claimed = false;
            D.streakMilestone2Claimed = false;
            D.dailyDate = SaveService.Today;
            _save.Save();
        }

        private bool HasValidPoolIds(int[] taskIds)
        {
            if (taskIds == null || taskIds.Length == 0 || _cfg == null || _cfg.pool == null) return false;
            for (int i = 0; i < taskIds.Length; i++)
            {
                if (taskIds[i] < 0 || taskIds[i] >= _cfg.pool.Length) return false;
            }
            return true;
        }

        private bool IsTaskEligible(DailyTaskConfig.TaskTemplate t)
        {
            if (t == null) return false;
            int lv = D != null ? D.level : 1;

            if (t.type == DailyTaskType.SpinWheel)
            {
                int spinUnlock = GameServices.Config?.metaProgression != null
                    ? GameServices.Config.metaProgression.GetUnlockLevel(FeatureId.LuckySpin)
                    : 8;
                return lv >= spinUnlock;
            }

            if (t.type == DailyTaskType.UseBoosters)
            {
                int boosterUnlock = 5;
                var boosters = GameServices.Config?.boosters?.boosters;
                if (boosters != null && boosters.Length > 0)
                {
                    int minLv = int.MaxValue;
                    for (int i = 0; i < boosters.Length; i++)
                    {
                        if (boosters[i].unlockLevel > 0 && boosters[i].unlockLevel < minLv)
                            minLv = boosters[i].unlockLevel;
                    }
                    if (minLv != int.MaxValue) boosterUnlock = minLv;
                }
                if (lv >= boosterUnlock) return true;
                if (D?.boosterUnlocked != null)
                {
                    for (int i = 0; i < D.boosterUnlocked.Length; i++)
                        if (D.boosterUnlocked[i]) return true;
                }
                return false;
            }

            return true;
        }

        private static bool IsMetaTaskType(DailyTaskType type) =>
            type == DailyTaskType.UseBoosters || type == DailyTaskType.WatchAds || type == DailyTaskType.SpinWheel;

        private static float EstimateEffort(DailyTaskConfig.TaskTemplate t)
        {
            if (t == null) return 0f;
            return t.type switch
            {
                DailyTaskType.PlayLevels => t.target * 0.9f,
                DailyTaskType.WinLevels => t.target * 1.15f,
                DailyTaskType.ReleaseKoi => t.target / 35f,
                DailyTaskType.AscendDragons => t.target / 33f,
                DailyTaskType.UseBoosters => 5.5f,
                DailyTaskType.WatchAds => 6.0f,
                DailyTaskType.SpinWheel => 5.0f,
                _ => t.target
            };
        }

        private int[] PickBalancedDailyTaskIds(int expectedN, Random rng)
        {
            var eligible = new List<int>();
            for (int i = 0; i < _cfg.pool.Length; i++)
            {
                if (IsTaskEligible(_cfg.pool[i])) eligible.Add(i);
            }
            if (eligible.Count == 0)
            {
                for (int i = 0; i < _cfg.pool.Length; i++) eligible.Add(i);
            }

            var tier1 = new List<int>();
            var tier2 = new List<int>();
            var tier3 = new List<int>();
            var meta = new List<int>();
            var tier5 = new List<int>();

            for (int k = 0; k < eligible.Count; k++)
            {
                int idx = eligible[k];
                var t = _cfg.pool[idx];
                if (IsMetaTaskType(t.type))
                {
                    meta.Add(idx);
                    continue;
                }

                float effort = EstimateEffort(t);
                if (effort <= 3.1f) tier1.Add(idx);
                else if (effort <= 5.0f) tier2.Add(idx);
                else if (effort <= 7.0f) tier3.Add(idx);
                else tier5.Add(idx);
            }

            LevelGenerator.Shuffle(tier1, rng);
            LevelGenerator.Shuffle(tier2, rng);
            LevelGenerator.Shuffle(tier3, rng);
            LevelGenerator.Shuffle(meta, rng);
            LevelGenerator.Shuffle(tier5, rng);

            var chosen = new List<int>(expectedN);
            var usedIds = new HashSet<int>();
            var usedTypes = new HashSet<DailyTaskType>();

            int PickDistinctFrom(List<int> bucket)
            {
                for (int i = 0; i < bucket.Count; i++)
                {
                    int id = bucket[i];
                    if (usedIds.Contains(id)) continue;
                    var type = _cfg.pool[id].type;
                    if (usedTypes.Contains(type)) continue;
                    usedIds.Add(id);
                    usedTypes.Add(type);
                    return id;
                }
                return -1;
            }

            if (expectedN == 5)
            {
                List<int>[] buckets = { tier1, tier2, tier3, meta, tier5 };
                for (int slot = 0; slot < buckets.Length; slot++)
                {
                    int picked = PickDistinctFrom(buckets[slot]);
                    if (picked >= 0) chosen.Add(picked);
                }
            }

            if (chosen.Count < expectedN)
            {
                var fallback = new List<int>(eligible);
                LevelGenerator.Shuffle(fallback, rng);
                fallback.Sort((a, b) => EstimateEffort(_cfg.pool[a]).CompareTo(EstimateEffort(_cfg.pool[b])));

                for (int pass = 0; pass < 2 && chosen.Count < expectedN; pass++)
                {
                    bool requireUniqueType = pass == 0;
                    for (int i = 0; i < fallback.Count && chosen.Count < expectedN; i++)
                    {
                        int id = fallback[i];
                        if (usedIds.Contains(id)) continue;
                        var type = _cfg.pool[id].type;
                        if (requireUniqueType && usedTypes.Contains(type)) continue;
                        usedIds.Add(id);
                        usedTypes.Add(type);
                        chosen.Add(id);
                    }
                }
            }

            return chosen.ToArray();
        }

        public void Progress(DailyTaskType type, int amount = 1)
        {
            Refresh();
            bool changed = false;
            for (int i = 0; i < Count; i++)
            {
                if (Get(i).type != type || D.dailyClaimed[i]) continue;
                D.dailyProgress[i] += amount;
                changed = true;
            }
            if (!changed) return;
            _save.Save();
            EventBus<DailyTasksChangedEvent>.Raise(default);
        }

        /// <summary>V4 Daily Missions: claims mission star points toward the 5 milestone chests without directly granting Gems.</summary>
        public bool ClaimStars(int i, out int starsEarned)
        {
            starsEarned = 0;
            bool changedDay = Date != SaveService.Today;
            Refresh();
            if (changedDay || i < 0 || i >= Count || !CanClaim(i)) return false;
            D.dailyClaimed[i] = true;
            starsEarned = StarPointsOf(i);
            _save.Save();
            EventBus<DailyTaskClaimedEvent>.Raise(new DailyTaskClaimedEvent { task = Get(i).type.ToString(), reward = new Reward(RewardType.Gems, 0) });
            EventBus<DailyTasksChangedEvent>.Raise(default);
            return true;
        }

        public bool Claim(int i, out Reward reward)
        {
            reward = default;
            bool changedDay = Date != SaveService.Today;
            Refresh();
            if (changedDay || i < 0 || i >= Count || !CanClaim(i)) return false;
            reward = RewardOf(i);
            D.dailyClaimed[i] = true;
            _eco.Grant(reward, Placements.DailyTask);
            EventBus<DailyTaskClaimedEvent>.Raise(new DailyTaskClaimedEvent { task = Get(i).type.ToString(), reward = reward });
            EventBus<DailyTasksChangedEvent>.Raise(default);
            return true;
        }

        public bool ClaimMilestone(int index, out Reward reward)
        {
            reward = default;
            Refresh();
            if (index < 0 || index >= MilestoneCount || !CanClaimMilestone(index)) return false;
            reward = GetMilestone(index).reward;
            if (D.dailyMilestonesClaimed == null || D.dailyMilestonesClaimed.Length != MilestoneCount)
                Array.Resize(ref D.dailyMilestonesClaimed, MilestoneCount);
            D.dailyMilestonesClaimed[index] = true;
            if (index == MilestoneCount - 1) D.dailyBonusClaimed = true;
            _eco.Grant(reward, Placements.DailyTaskBonus);
            EventBus<DailyTaskClaimedEvent>.Raise(new DailyTaskClaimedEvent { task = $"milestone_{index}", bonus = true, reward = reward });
            EventBus<DailyTasksChangedEvent>.Raise(default);
            return true;
        }

        public bool ClaimBonus() => ClaimMilestone(MilestoneCount - 1, out _);

        public bool ClaimNextWinStreakChest(out Reward reward)
        {
            reward = default;
            if (!CanClaimWinStreakChest) return false;

            int chestIndex = NextStreakChestIndex;
            int gems = GetStreakChestGemReward(chestIndex);
            D.winStreakChestsClaimed = chestIndex;
            reward = new Reward(RewardType.Gems, gems);

            _eco.Grant(reward, Placements.DailyTaskBonus);
            _save.Save();
            EventBus<DailyTaskClaimedEvent>.Raise(new DailyTaskClaimedEvent
            {
                task = $"streak_chest_{chestIndex}",
                bonus = true,
                reward = reward
            });
            EventBus<DailyTasksChangedEvent>.Raise(default);
            return true;
        }

        public bool ClaimStreakMilestone(int tier, out Reward reward) => ClaimNextWinStreakChest(out reward);

        public void RecordLevelWin()
        {
            Refresh();
            ClearPendingLostStreak();
            D.winStreak = Math.Max(0, D.winStreak) + 1;
            if (D.winStreak > D.bestWinStreak)
                D.bestWinStreak = D.winStreak;
            _save.Save();
            EventBus<DailyTasksChangedEvent>.Raise(default);
        }

        public void ResetWinStreak()
        {
            Refresh();
            ClearPendingLostStreak();
            if (D.winStreak <= 0 && D.winStreakChestsClaimed <= 0) return;
            D.winStreak = 0;
            D.winStreakChestsClaimed = 0;
            _save.Save();
            EventBus<DailyTasksChangedEvent>.Raise(default);
        }

        private void OnLevelStarted()
        {
            ClearPendingLostStreak();
            Progress(DailyTaskType.PlayLevels);
        }

        private void OnLevelFailed()
        {
            Refresh();
            if (D.winStreak <= 0 && D.winStreakChestsClaimed <= 0)
            {
                ClearPendingLostStreak();
                return;
            }
            _pendingLostStreak = D.winStreak;
            _pendingLostStreakChestsClaimed = D.winStreakChestsClaimed;
            D.winStreak = 0;
            D.winStreakChestsClaimed = 0;
            _save.Save();
            EventBus<DailyTasksChangedEvent>.Raise(default);
        }

        private void OnLevelRevived()
        {
            Refresh();
            int streakToRestore = _pendingLostStreak;
            int chestsToRestore = _pendingLostStreakChestsClaimed;
            ClearPendingLostStreak();
            if (streakToRestore <= 0) return;
            if (D.winStreak >= streakToRestore) return;
            D.winStreak = streakToRestore;
            D.winStreakChestsClaimed = Math.Max(0, chestsToRestore);
            _save.Save();
            EventBus<DailyTasksChangedEvent>.Raise(default);
        }

        private void ClearPendingLostStreak()
        {
            _pendingLostStreak = 0;
            _pendingLostStreakChestsClaimed = 0;
        }
    }
}
