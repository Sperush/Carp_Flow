using System;
using CarpFlow.Core;
using CarpFlow.Data;
using UnityEngine;

namespace CarpFlow.Meta
{
    public struct FishCollectionChangedEvent
    {
        public int fishId;
        public FishCollectionChangedEvent(int id) => fishId = id;
    }

    /// <summary>
    /// Service managing the fish collection progression, unlocks, and claim rewards.
    /// Resilient to adding, modifying, and deleting fish in FishCollectionConfig.
    /// </summary>
    public class FishCollectionService
    {
        private readonly SaveService _save;
        private readonly FishCollectionConfig _config;
        private readonly EconomyService _eco;

        public event Action<FishDefinition> OnFishClaimed;

        public FishCollectionConfig Config => _config;
        public EconomyService Economy => _eco;

        public FishCollectionService(SaveService save, FishCollectionConfig config, EconomyService eco)
        {
            _save = save;
            _config = config;
            _eco = eco;
            EnsureClaimCapacity(TotalCount);
        }

        public int TotalCount => _config != null ? _config.Count : 0;

        public FishDefinition GetFish(int id) => _config != null ? _config.Get(id) : null;

        public FishDefinition GetFishByIndex(int index) => _config != null ? _config.GetByIndex(index) : null;

        private void EnsureClaimCapacity(int minCapacity)
        {
            if (_save?.Data == null) return;
            if (_save.Data.fishClaimed == null || _save.Data.fishClaimed.Length < minCapacity)
            {
                int newSize = Mathf.Max(minCapacity, 29);
                Array.Resize(ref _save.Data.fishClaimed, newSize);
            }
            if (_save.Data.fishUnlockSeen == null || _save.Data.fishUnlockSeen.Length < minCapacity)
            {
                int newSize = Mathf.Max(minCapacity, 29);
                Array.Resize(ref _save.Data.fishUnlockSeen, newSize);
            }
            if (_save.Data.fishGrafted == null || _save.Data.fishGrafted.Length < minCapacity)
            {
                int newSize = Mathf.Max(minCapacity, 29);
                Array.Resize(ref _save.Data.fishGrafted, newSize);
            }
            if (_save.Data.fishBlessingSteps == null || _save.Data.fishBlessingSteps.Length < minCapacity)
            {
                int newSize = Mathf.Max(minCapacity, 29);
                Array.Resize(ref _save.Data.fishBlessingSteps, newSize);
            }
            if (_save.Data.fishSummoned == null || _save.Data.fishSummoned.Length < minCapacity)
            {
                int newSize = Mathf.Max(minCapacity, 29);
                Array.Resize(ref _save.Data.fishSummoned, newSize);
            }
        }

        public bool IsUnlockSeen(int id)
        {
            if (_save?.Data?.fishUnlockSeen == null) return false;
            if (id < 0 || id >= _save.Data.fishUnlockSeen.Length) return false;
            return _save.Data.fishUnlockSeen[id];
        }

        public void MarkUnlockSeen(int id)
        {
            if (_save?.Data == null) return;
            EnsureClaimCapacity(id + 1);
            if (id >= 0 && id < _save.Data.fishUnlockSeen.Length)
            {
                _save.Data.fishUnlockSeen[id] = true;
                _save.Save();
            }
        }

        public static int MaxBlessingSteps => Mathf.Max(1, GameServices.Config?.fishCollection != null ? GameServices.Config.fishCollection.maxBlessingSteps : 3);
        public static int MaxSummonedFish => Mathf.Max(1, GameServices.Config?.fishCollection != null ? GameServices.Config.fishCollection.maxSummonedFish : 7);

        public int GetBlessingStep(int id)
        {
            if (IsGrafted(id)) return MaxBlessingSteps;
            if (_save?.Data?.fishBlessingSteps == null) return 0;
            if (id < 0 || id >= _save.Data.fishBlessingSteps.Length) return 0;
            return Mathf.Clamp(_save.Data.fishBlessingSteps[id], 0, MaxBlessingSteps);
        }

        public bool IsSummoned(int id)
        {
            if (!IsGrafted(id) || !IsClaimed(id)) return false;
            if (_save?.Data?.fishSummoned == null) return false;
            if (id < 0 || id >= _save.Data.fishSummoned.Length) return false;
            return _save.Data.fishSummoned[id];
        }

        public int SummonedCount
        {
            get
            {
                int count = 0;
                int total = TotalCount;
                for (int i = 0; i < total; i++)
                {
                    var def = GetFishByIndex(i);
                    if (def != null && IsSummoned(def.id)) count++;
                }
                return count;
            }
        }

        public bool CanSummon(int id)
        {
            return IsUnlocked(id) && IsGrafted(id) && IsClaimed(id) && !IsSummoned(id) && SummonedCount < MaxSummonedFish;
        }

        public bool TrySummon(int id)
        {
            if (!CanSummon(id)) return false;
            EnsureClaimCapacity(id + 1);
            _save.Data.fishSummoned[id] = true;
            _save.Save();
            EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(id));
            return true;
        }

        public bool Recall(int id)
        {
            if (!IsSummoned(id)) return false;
            EnsureClaimCapacity(id + 1);
            _save.Data.fishSummoned[id] = false;
            _save.Save();
            EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(id));
            return true;
        }

        public bool HasRareRainbowFish => ActiveRareFishCapacityBonus > 0;
        public int RareRainbowFishCount => ActiveRareFishCapacityBonus;
        public int ActiveRareFishCapacityBonus => _save != null ? _save.PurgeExpiredRareFish() : 0;

        public int GetActiveRareFishCapacityBonus() => ActiveRareFishCapacityBonus;

        public TimeSpan GetNextRareFishRemainingTime()
        {
            int count = ActiveRareFishCapacityBonus;
            if (count <= 0 || _save?.Data?.rareFishExpiryUtcTicks == null) return TimeSpan.Zero;
            long nowTicks = DateTime.UtcNow.Ticks;
            long minExpiry = long.MaxValue;
            foreach (var ticks in _save.Data.rareFishExpiryUtcTicks)
            {
                if (ticks > nowTicks && ticks < minExpiry) minExpiry = ticks;
            }
            return minExpiry != long.MaxValue ? TimeSpan.FromTicks(minExpiry - nowTicks) : TimeSpan.Zero;
        }

        public string FormatRareFishRemainingTime()
        {
            TimeSpan span = GetNextRareFishRemainingTime();
            if (span <= TimeSpan.Zero) return string.Empty;
            var loc = CarpFlow.Localization.LocalizationManager.Instance;
            if (span.TotalDays >= 1.0)
            {
                int d = (int)span.TotalDays;
                return loc != null
                    ? loc.GetWithFallback("ui.common.duration_dh_fmt", $"{d}d {span.Hours}h", d, span.Hours)
                    : $"{d}d {span.Hours}h";
            }
            if (span.TotalHours >= 1.0)
            {
                int h = (int)span.TotalHours;
                return loc != null
                    ? loc.GetWithFallback("ui.common.duration_hm_fmt", $"{h}h {span.Minutes}m", h, span.Minutes)
                    : $"{h}h {span.Minutes}m";
            }
            int m = Mathf.Max(0, span.Minutes);
            int s = Mathf.Max(0, span.Seconds);
            return loc != null
                ? loc.GetWithFallback("ui.common.duration_ms_fmt", $"{m}m {s}s", m, s)
                : $"{m}m {s}s";
        }

        /// <summary>
        /// Cost in Gems for the next guaranteed Blessing step (1/3 of total cost).
        /// </summary>
        public int GetStepCostGems(int id)
        {
            var def = GetFish(id);
            if (def == null) return 0;
            return Mathf.Max(5, Mathf.CeilToInt(def.graftingCostGems / (float)MaxBlessingSteps));
        }

        public bool IsGrafted(int id)
        {
            var def = GetFish(id);
            if (def != null && def.IsRainbow) return HasRareRainbowFish;
            if (IsClaimed(id)) return true;
            if (_save?.Data?.fishGrafted == null) return false;
            if (id < 0 || id >= _save.Data.fishGrafted.Length) return false;
            return _save.Data.fishGrafted[id];
        }

        /// <summary>
        /// Guaranteed 3-step Spirit Blessing (no RNG failure!).
        /// Spends 1 step worth of Gems to advance 1/3 -> 2/3 -> 3/3 with 100% certainty.
        /// </summary>
        public bool TryGraft(int id, out bool success)
        {
            success = false;
            if (!CanGraft(id) || _eco == null) return false;
            var def = GetFish(id);
            if (def == null) return false;

            EnsureClaimCapacity(id + 1);

            int stepCost = GetStepCostGems(id);
            if (stepCost < 0 || _eco.Gems < stepCost) return false;
            if (stepCost > 0 && !_eco.TrySpendGems(stepCost, Placements.FishGraft)) return false;

            int nextStep = Mathf.Clamp(GetBlessingStep(id) + 1, 1, MaxBlessingSteps);
            _save.Data.fishBlessingSteps[id] = nextStep;
            success = nextStep >= MaxBlessingSteps;
            _save.Data.fishGrafted[id] = success;
            _save.Save();

            EventBus<FishCollectionActionEvent>.Raise(new FishCollectionActionEvent { fishId = id, action = success ? "graft" : "bless_step" });
            EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(id));
            return true;
        }

        public bool CanGraft(int id)
        {
            var def = GetFish(id);
            if (def != null && def.IsRainbow) return false;
            return IsUnlocked(id) && !IsGrafted(id);
        }

        public bool IsUnlocked(int id)
        {
            var def = GetFish(id);
            if (def == null) return false;
            if (def.IsRainbow) return HasRareRainbowFish;
            if (IsClaimed(id) || IsUnlockSeen(id) || IsGrafted(id)) return true;
            if (_save?.Data == null) return false;
            // Player unlocks fish when they win def.unlockLevel.
            // Since D.level is incremented upon winning (e.g. after winning Lv 1, D.level is 2),
            // D.level > def.unlockLevel means the level has been won.
            return _save.Data.level > def.unlockLevel;
        }

        public bool IsUnlockedByIndex(int index)
        {
            var def = GetFishByIndex(index);
            if (def == null) return false;
            return IsUnlocked(def.id);
        }

        public bool IsClaimed(int id)
        {
            if (_save?.Data?.fishClaimed == null) return false;
            if (id < 0) return false;
            if (id >= _save.Data.fishClaimed.Length) return false;
            return _save.Data.fishClaimed[id];
        }

        public bool CanClaim(int id)
        {
            return IsUnlocked(id) && IsGrafted(id) && !IsClaimed(id);
        }

        public void Claim(int id)
        {
            if (!CanClaim(id)) return;

            var def = GetFish(id);
            if (def == null) return;

            EnsureClaimCapacity(id + 1);
            _save.Data.fishClaimed[id] = true;
            _save.Data.fishUnlockSeen[id] = true;
            _save.Data.fishGrafted[id] = true;
            if (def.rewardGems > 0 && _eco != null) _eco.AddGems(def.rewardGems, Placements.FishClaim);
            else _save.Save();

            OnFishClaimed?.Invoke(def);
            EventBus<FishCollectionActionEvent>.Raise(new FishCollectionActionEvent { fishId = id, action = "claim" });
            EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(id));
        }

        /// <summary>
        /// Returns the index of the most recently unlocked fish (highest unlocked index).
        /// Falls back to 0 if none are unlocked yet.
        /// </summary>
        public int GetMostRecentlyUnlockedIndex()
        {
            int total = TotalCount;
            if (total == 0) return 0;

            var first = GetFishByIndex(0);
            if (first != null && first.IsRainbow && IsUnlocked(first.id) && !IsClaimed(first.id))
            {
                return 0;
            }

            for (int i = total - 1; i >= 0; i--)
            {
                if (IsUnlockedByIndex(i)) return i;
            }
            return 0;
        }

        /// <summary>
        /// Returns the index of the first unlocked fish whose blessing is not finished yet
        /// (or first claimable fish, falling back to the most recently unlocked fish).
        /// </summary>
        public int GetFirstUnblessedIndex()
        {
            int total = TotalCount;
            if (total == 0) return 0;

            var first = GetFishByIndex(0);
            if (first != null && first.IsRainbow && IsUnlocked(first.id) && !IsClaimed(first.id))
            {
                return 0;
            }

            for (int i = 0; i < total; i++)
            {
                var def = GetFishByIndex(i);
                if (def != null && CanGraft(def.id)) return i;
            }

            for (int i = 0; i < total; i++)
            {
                var def = GetFishByIndex(i);
                if (def != null && CanClaim(def.id)) return i;
            }

            return GetMostRecentlyUnlockedIndex();
        }

        /// <summary>
        /// Check if completing this level unlocks new fish that haven't been claimed or acknowledged yet.
        /// Returns all matching fish in ascending unlock order (e.g. winning Level 1 unlocks both Red and Yellow).
        /// </summary>
        public System.Collections.Generic.List<FishDefinition> GetPendingUnlocksForLevel(int wonLevel)
        {
            var list = new System.Collections.Generic.List<FishDefinition>();
            if (_config == null || _config.fishList == null) return list;

            for (int i = 0; i < _config.fishList.Count; i++)
            {
                var def = _config.fishList[i];
                if (def == null || def.IsRainbow) continue;

                // Unlock condition: fish unlockLevel <= wonLevel and not seen yet
                if (def.unlockLevel <= wonLevel && !IsUnlockSeen(def.id) && !IsClaimed(def.id))
                {
                    list.Add(def);
                }
            }
            return list;
        }

        /// <summary>
        /// Check if completing this level unlocks a new fish that hasn't been claimed or acknowledged yet.
        /// </summary>
        public FishDefinition GetPendingUnlockForLevel(int level)
        {
            var list = GetPendingUnlocksForLevel(level);
            return list != null && list.Count > 0 ? list[0] : null;
        }

        public int UnlockedCount
        {
            get
            {
                int count = 0;
                int total = TotalCount;
                for (int i = 0; i < total; i++)
                {
                    if (IsUnlockedByIndex(i)) count++;
                }
                return count;
            }
        }

        public int ClaimedCount
        {
            get
            {
                int count = 0;
                int total = TotalCount;
                for (int i = 0; i < total; i++)
                {
                    var def = GetFishByIndex(i);
                    if (def != null && !def.IsRainbow && IsClaimed(def.id)) count++;
                }
                return count;
            }
        }

        public static int GemBonusPercentPerFish => Mathf.Max(0, GameServices.Config?.fishCollection != null ? GameServices.Config.fishCollection.gemBonusPercentPerFish : 2);

        public int GraftedCount
        {
            get
            {
                int count = 0;
                int total = TotalCount;
                for (int i = 0; i < total; i++)
                {
                    var def = GetFishByIndex(i);
                    if (def != null && !def.IsRainbow && IsGrafted(def.id)) count++;
                }
                return count;
            }
        }

        /// <summary>
        /// Per-fish Win Gems blessing reward (shown on each fish's blessing bar pill).
        /// Rainbow fish grants temporary pond capacity rather than a permanent % gem blessing.
        /// </summary>
        public int GetSingleFishGemBonusPercent(int id)
        {
            var def = GetFish(id);
            if (def == null || def.IsRainbow) return 0;
            var feed = Services.Get<KoiFeedService>();
            if (feed != null && IsGrafted(id))
            {
                return feed.GetFishGemBonusPercent(id);
            }
            return GemBonusPercentPerFish;
        }

        /// <summary>
        /// Permanent Collection Codex gameplay bonus:
        /// Sum of per-fish Win Gems bonuses across all blessed permanent fish.
        /// </summary>
        public int GetGemBonusPercent()
        {
            var feed = Services.Get<KoiFeedService>();
            if (feed == null)
            {
                int raw = GraftedCount * GemBonusPercentPerFish;
                int cap = _config != null ? _config.maxTotalGemBonusPercent : 56;
                return cap > 0 ? Mathf.Clamp(raw, 0, cap) : Mathf.Max(0, raw);
            }

            int totalSum = 0;
            int total = TotalCount;
            for (int i = 0; i < total; i++)
            {
                var def = GetFishByIndex(i);
                if (def != null && !def.IsRainbow && IsGrafted(def.id))
                {
                    totalSum += feed.GetFishGemBonusPercent(def.id);
                }
            }
            return Mathf.Max(0, totalSum);
        }

        public float GetGemBonusMultiplier() => 1f + GetGemBonusPercent() * 0.01f;

        public bool HasAnyClaimable()
        {
            int total = TotalCount;
            for (int i = 0; i < total; i++)
            {
                var def = GetFishByIndex(i);
                if (def != null && CanClaim(def.id)) return true;
            }
            return false;
        }

        public bool HasAnyGraftable()
        {
            int total = TotalCount;
            for (int i = 0; i < total; i++)
            {
                var def = GetFishByIndex(i);
                if (def != null && CanGraft(def.id)) return true;
            }
            return false;
        }

        public int LastViewedIndex
        {
            get => _save != null && _save.Data != null ? _save.Data.lastViewedFishIndex : 0;
            set
            {
                if (_save?.Data != null)
                {
                    int total = TotalCount;
                    _save.Data.lastViewedFishIndex = total > 0 ? Mathf.Clamp(value, 0, total - 1) : 0;
                    _save.Save();
                }
            }
        }
    }
}
