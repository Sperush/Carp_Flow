using System;
using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Data;
using UnityEngine;

namespace CarpFlow.Meta
{
    /// <summary>
    /// Decoupled service managing Koi Food inventory, daily free ad food,
    /// feeding blessed (3/3) Koi in the Home pond for EXP, and upgrading Koi levels (+Win Gems bonus).
    /// Zero references to UI views; all state changes emit <see cref="EventBus{T}"/> events.
    /// </summary>
    public class KoiFeedService
    {
        private readonly SaveService _save;
        private readonly KoiFoodConfig _config;
        private readonly EconomyService _eco;
        private readonly FishCollectionService _fish;
        private string _lastConsumedFoodId;

        public KoiFoodConfig Config => _config;

        private PlayerData D => _save?.Data;

        public KoiFeedService(SaveService save, KoiFoodConfig config, EconomyService eco, FishCollectionService fish)
        {
            _save = save;
            _config = config;
            _eco = eco;
            _fish = fish;
            EnsureFoodInitialized();
        }

        private void EnsureFoodInitialized()
        {
            if (D == null || _config?.foods == null) return;
            D.foodIds ??= new List<string>();
            D.foodCounts ??= new List<int>();
            while (D.foodCounts.Count < D.foodIds.Count) D.foodCounts.Add(0);

            if (D.fishLevels == null || D.fishLevels.Length < 29) Array.Resize(ref D.fishLevels, 29);
            if (D.fishExp == null || D.fishExp.Length < 29) Array.Resize(ref D.fishExp, 29);

            for (int i = 0; i < _config.foods.Count; i++)
            {
                var f = _config.foods[i];
                if (f != null && !string.IsNullOrEmpty(f.foodId) && FindFoodIndex(f.foodId) < 0)
                {
                    D.foodIds.Add(f.foodId);
                    D.foodCounts.Add(0);
                }
            }

            if (string.IsNullOrEmpty(D.selectedFoodId) && _config.foods.Count > 0)
            {
                D.selectedFoodId = _config.foods[0].foodId;
            }
        }

        private int FindFoodIndex(string foodId)
        {
            if (D?.foodIds == null || string.IsNullOrEmpty(foodId)) return -1;
            for (int i = 0; i < D.foodIds.Count; i++)
            {
                if (string.Equals(D.foodIds[i], foodId, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        public string SelectedFoodId
        {
            get
            {
                EnsureFoodInitialized();
                if (!string.IsNullOrEmpty(D?.selectedFoodId)) return D.selectedFoodId;
                return _config?.foods != null && _config.foods.Count > 0 ? _config.foods[0].foodId : "pellets";
            }
        }

        public void SelectFood(string foodId)
        {
            if (D == null || string.IsNullOrEmpty(foodId)) return;
            EnsureFoodInitialized();
            if (string.Equals(D.selectedFoodId, foodId, StringComparison.OrdinalIgnoreCase)) return;
            D.selectedFoodId = foodId;
            _save.Save();
            EventBus<KoiFoodChangedEvent>.Raise(new KoiFoodChangedEvent { foodId = foodId, totalBagCount = TotalFoodCount });
        }

        public int GetFoodCount(string foodId)
        {
            EnsureFoodInitialized();
            int idx = FindFoodIndex(foodId);
            return idx >= 0 && idx < D.foodCounts.Count ? Mathf.Max(0, D.foodCounts[idx]) : 0;
        }

        public int TotalFoodCount
        {
            get
            {
                EnsureFoodInitialized();
                if (D?.foodCounts == null) return 0;
                int sum = 0;
                for (int i = 0; i < D.foodCounts.Count; i++)
                    sum += Mathf.Max(0, D.foodCounts[i]);
                return sum;
            }
        }

        public void AddFood(string foodId, int amount)
        {
            if (D == null || amount <= 0 || string.IsNullOrEmpty(foodId)) return;
            EnsureFoodInitialized();
            int idx = FindFoodIndex(foodId);
            if (idx < 0)
            {
                D.foodIds.Add(foodId);
                D.foodCounts.Add(amount);
            }
            else
            {
                D.foodCounts[idx] = Mathf.Max(0, D.foodCounts[idx] + amount);
            }
            _save.Save();
            EventBus<KoiFoodChangedEvent>.Raise(new KoiFoodChangedEvent { foodId = foodId, totalBagCount = TotalFoodCount });
        }

        public bool TryConsumeFood(string foodId, int amount = 1)
        {
            if (D == null || amount <= 0 || string.IsNullOrEmpty(foodId)) return false;
            EnsureFoodInitialized();
            int idx = FindFoodIndex(foodId);
            if (idx < 0 || D.foodCounts[idx] < amount) return false;
            _lastConsumedFoodId = foodId;
            D.foodCounts[idx] -= amount;
            _save.Save();
            EventBus<KoiFoodChangedEvent>.Raise(new KoiFoodChangedEvent { foodId = foodId, totalBagCount = TotalFoodCount });
            return true;
        }

        private void RefreshDailyFreeFood()
        {
            if (D == null) return;
            if (D.dailyFreeFoodDate == SaveService.Today) return;
            D.dailyFreeFoodDate = SaveService.Today;
            D.dailyFreeFoodClaims = 0;
            _save.Save();
        }

        public int DailyFreeAdsLeft
        {
            get
            {
                RefreshDailyFreeFood();
                int cap = _config != null ? _config.dailyFreeAdsPerDay : 3;
                return Mathf.Max(0, cap - (D != null ? D.dailyFreeFoodClaims : 0));
            }
        }

        public bool TryClaimDailyFreeFood(out string grantedFoodId, out int grantedQty)
        {
            grantedFoodId = _config != null ? _config.dailyFreeFoodId : "pellets";
            grantedQty = _config != null ? _config.dailyFreeQuantity : 5;
            if (D == null || DailyFreeAdsLeft <= 0) return false;

            D.dailyFreeFoodDate = SaveService.Today;
            D.dailyFreeFoodClaims++;
            AddFood(grantedFoodId, grantedQty);
            EventBus<KoiFoodAcquiredEvent>.Raise(new KoiFoodAcquiredEvent
            {
                foodId = grantedFoodId, amount = grantedQty, method = "ad"
            });
            return true;
        }

        public bool TryBuyFoodPack(string foodId)
        {
            if (_config == null || _eco == null) return false;
            var def = _config.GetFood(foodId);
            if (def == null) return false;
            if (!_eco.TrySpendGems(def.gemCost, Placements.ShopFood)) return false;

            AddFood(def.foodId, def.packQuantity);
            if (GetFoodCount(SelectedFoodId) <= 0)
            {
                SelectFood(def.foodId);
            }
            EventBus<KoiFoodAcquiredEvent>.Raise(new KoiFoodAcquiredEvent
            {
                foodId = def.foodId, amount = def.packQuantity, method = "gem"
            });
            return true;
        }

        // ── Koi Level, EXP & Upgrade ────────────────────────────────────────

        public bool IsFishEligibleForExp(int fishId)
        {
            if (_fish == null || fishId < 0) return false;
            var def = _fish.GetFish(fishId);
            if (def == null || def.IsRainbow) return false;
            return _fish.IsUnlocked(fishId) && _fish.IsGrafted(fishId) && _fish.IsClaimed(fishId);
        }

        public int GetFishLevel(int fishId)
        {
            if (D?.fishLevels == null || fishId < 0 || fishId >= D.fishLevels.Length) return 1;
            int maxLv = _config != null ? _config.MaxLevel : 5;
            return Mathf.Clamp(Mathf.Max(1, D.fishLevels[fishId]), 1, maxLv);
        }

        public bool IsFishMaxLevel(int fishId)
        {
            int maxLv = _config != null ? _config.MaxLevel : 5;
            return GetFishLevel(fishId) >= maxLv;
        }

        public int GetFishExpRequired(int fishId)
        {
            if (IsFishMaxLevel(fishId)) return 0;
            int lv = GetFishLevel(fishId);
            var tier = _config?.GetTier(lv);
            return tier != null ? Mathf.Max(0, tier.expRequired) : 100;
        }

        public int GetFishExp(int fishId)
        {
            if (D?.fishExp == null || fishId < 0 || fishId >= D.fishExp.Length) return 0;
            int req = GetFishExpRequired(fishId);
            return req > 0 ? Mathf.Clamp(D.fishExp[fishId], 0, req) : 0;
        }

        public bool IsFishReadyToUpgrade(int fishId)
        {
            if (!IsFishEligibleForExp(fishId) || IsFishMaxLevel(fishId)) return false;
            int req = GetFishExpRequired(fishId);
            return req > 0 && GetFishExp(fishId) >= req;
        }

        public int GetReadyToUpgradeCount()
        {
            if (_fish == null) return 0;
            int count = 0;
            int total = _fish.TotalCount;
            for (int i = 0; i < total; i++)
            {
                var def = _fish.GetFishByIndex(i);
                if (def != null && IsFishReadyToUpgrade(def.id)) count++;
            }
            return count;
        }

        public int GetFishGemBonusPercent(int fishId)
        {
            if (_fish == null || fishId < 0) return 0;
            var def = _fish.GetFish(fishId);
            if (def == null || def.IsRainbow) return 0;
            int lv = GetFishLevel(fishId);
            var tier = _config?.GetTier(lv);
            if (tier != null) return tier.gemBonusPercent;
            return FishCollectionService.GemBonusPercentPerFish + Mathf.Max(0, lv - 1) * 2;
        }

        public int GetNextLevelGemBonusPercent(int fishId)
        {
            if (_fish == null || fishId < 0) return 0;
            var def = _fish.GetFish(fishId);
            if (def == null || def.IsRainbow) return 0;
            int nextLv = Mathf.Min(GetFishLevel(fishId) + 1, _config != null ? _config.MaxLevel : 5);
            var tier = _config?.GetTier(nextLv);
            if (tier != null) return tier.gemBonusPercent;
            return FishCollectionService.GemBonusPercentPerFish + Mathf.Max(0, nextLv - 1) * 2;
        }

        public struct FeedFishResult
        {
            public int fishId;
            public int expGained;
            public bool reachedMaxExp;
            public bool alreadyMax;
        }

        public bool IsFishNeedingExp(int fishId)
        {
            return IsFishEligibleForExp(fishId) && !IsFishMaxLevel(fishId) && !IsFishReadyToUpgrade(fishId);
        }

        public bool HasAnyEligibleFishNeedingExp(IReadOnlyList<int> targetFishIds)
        {
            if (targetFishIds != null)
            {
                bool foundInTargets = false;
                for (int i = 0; i < targetFishIds.Count; i++)
                {
                    int fid = targetFishIds[i];
                    if (IsFishEligibleForExp(fid))
                    {
                        foundInTargets = true;
                        if (IsFishNeedingExp(fid)) return true;
                    }
                }
                if (foundInTargets) return false;
            }

            if (_fish == null) return false;
            for (int i = 0; i < _fish.TotalCount; i++)
            {
                var def = _fish.GetFishByIndex(i);
                if (def != null && IsFishNeedingExp(def.id))
                    return true;
            }
            return false;
        }

        public bool TryGrantExpToFish(int fishId, int expAmount, out FeedFishResult result)
        {
            result = new FeedFishResult { fishId = fishId };
            if (D == null || expAmount <= 0 || !IsFishEligibleForExp(fishId)) return false;

            if (D.fishLevels == null || D.fishLevels.Length < 29) Array.Resize(ref D.fishLevels, 29);
            if (D.fishExp == null || D.fishExp.Length < 29) Array.Resize(ref D.fishExp, 29);

            if (IsFishMaxLevel(fishId))
            {
                result.reachedMaxExp = true;
                result.alreadyMax = true;
                return false;
            }

            int lv = GetFishLevel(fishId);
            int req = GetFishExpRequired(fishId);
            int before = Mathf.Clamp(D.fishExp[fishId], 0, req);
            if (req <= 0 || before >= req)
            {
                result.reachedMaxExp = true;
                result.alreadyMax = true;
                return false;
            }

            int after = Mathf.Min(req, before + expAmount);
            D.fishLevels[fishId] = lv;
            D.fishExp[fishId] = after;

            _save.Save();
            EventBus<KoiExpChangedEvent>.Raise(new KoiExpChangedEvent { fishId = fishId, exp = after, level = lv });
            EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(fishId));

            result = new FeedFishResult
            {
                fishId = fishId,
                expGained = after - before,
                reachedMaxExp = after >= req,
                alreadyMax = false
            };
            if (result.expGained > 0)
            {
                EventBus<KoiFedEvent>.Raise(new KoiFedEvent
                {
                    foodId = !string.IsNullOrEmpty(_lastConsumedFoodId) ? _lastConsumedFoodId : SelectedFoodId,
                    fishCount = 1,
                    expTotal = result.expGained
                });
            }
            return true;
        }

        public bool TryGrantExpToAnyEligible(IReadOnlyList<int> preferredFishIds, int expAmount, out FeedFishResult result)
        {
            if (preferredFishIds != null)
            {
                for (int i = 0; i < preferredFishIds.Count; i++)
                {
                    if (TryGrantExpToFish(preferredFishIds[i], expAmount, out result))
                        return true;
                }
            }

            if (_fish != null)
            {
                for (int i = 0; i < _fish.TotalCount; i++)
                {
                    var def = _fish.GetFishByIndex(i);
                    if (def != null && TryGrantExpToFish(def.id, expAmount, out result))
                        return true;
                }
            }

            result = default;
            return false;
        }

        /// <summary>
        /// Feeds currently eligible summoned fish (or fallback: all blessed permanent fish if none summoned)
        /// using 1 unit of <paramref name="foodId"/>.
        /// </summary>
        public bool TrySprinkleFeed(string foodId, IReadOnlyList<int> targetFishIds, List<FeedFishResult> results)
        {
            results?.Clear();
            if (D == null || _config == null) return false;
            var food = _config.GetFood(foodId);
            if (food == null || GetFoodCount(food.foodId) <= 0) return false;

            var eligible = new List<int>(8);
            if (targetFishIds != null)
            {
                for (int i = 0; i < targetFishIds.Count; i++)
                {
                    int fid = targetFishIds[i];
                    if (IsFishEligibleForExp(fid) && !eligible.Contains(fid))
                        eligible.Add(fid);
                }
            }

            if (eligible.Count == 0 && _fish != null)
            {
                for (int i = 0; i < _fish.TotalCount; i++)
                {
                    var def = _fish.GetFishByIndex(i);
                    if (def != null && IsFishEligibleForExp(def.id))
                        eligible.Add(def.id);
                }
            }

            bool anyCanGain = false;
            for (int i = 0; i < eligible.Count; i++)
            {
                int fid = eligible[i];
                if (!IsFishMaxLevel(fid) && !IsFishReadyToUpgrade(fid))
                {
                    anyCanGain = true;
                    break;
                }
            }
            if (!anyCanGain) return false;

            if (!TryConsumeFood(food.foodId, 1)) return false;

            if (D.fishLevels == null || D.fishLevels.Length < 29) Array.Resize(ref D.fishLevels, 29);
            if (D.fishExp == null || D.fishExp.Length < 29) Array.Resize(ref D.fishExp, 29);

            int totalFed = 0;
            int totalExp = 0;
            for (int i = 0; i < eligible.Count; i++)
            {
                int fid = eligible[i];
                if (IsFishMaxLevel(fid))
                {
                    results?.Add(new FeedFishResult { fishId = fid, expGained = 0, reachedMaxExp = true, alreadyMax = true });
                    continue;
                }

                int lv = GetFishLevel(fid);
                int req = GetFishExpRequired(fid);
                int before = Mathf.Clamp(D.fishExp[fid], 0, req);
                if (before >= req)
                {
                    results?.Add(new FeedFishResult { fishId = fid, expGained = 0, reachedMaxExp = true, alreadyMax = true });
                    continue;
                }

                int after = Mathf.Min(req, before + food.expPerFeed);
                D.fishLevels[fid] = lv;
                D.fishExp[fid] = after;
                int gained = after - before;
                if (gained > 0)
                {
                    totalFed++;
                    totalExp += gained;
                }

                results?.Add(new FeedFishResult
                {
                    fishId = fid,
                    expGained = gained,
                    reachedMaxExp = after >= req,
                    alreadyMax = false
                });
                EventBus<KoiExpChangedEvent>.Raise(new KoiExpChangedEvent { fishId = fid, exp = after, level = lv });
            }

            _save.Save();
            EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(-1));
            if (totalFed > 0 && totalExp > 0)
            {
                EventBus<KoiFedEvent>.Raise(new KoiFedEvent
                {
                    foodId = food.foodId, fishCount = totalFed, expTotal = totalExp
                });
            }
            return true;
        }

        /// <summary>DEBUG / QA helper: adds EXP directly to all blessed permanent fish.</summary>
        public void DebugAddExpToAllBlessed(int amount)
        {
            if (D == null || _fish == null || amount <= 0) return;
            if (D.fishLevels == null || D.fishLevels.Length < 29) Array.Resize(ref D.fishLevels, 29);
            if (D.fishExp == null || D.fishExp.Length < 29) Array.Resize(ref D.fishExp, 29);

            for (int i = 0; i < _fish.TotalCount; i++)
            {
                var def = _fish.GetFishByIndex(i);
                if (def == null || !IsFishEligibleForExp(def.id) || IsFishMaxLevel(def.id)) continue;
                int req = GetFishExpRequired(def.id);
                D.fishLevels[def.id] = GetFishLevel(def.id);
                D.fishExp[def.id] = Mathf.Min(req, Mathf.Max(0, D.fishExp[def.id]) + amount);
                EventBus<KoiExpChangedEvent>.Raise(new KoiExpChangedEvent { fishId = def.id, exp = D.fishExp[def.id], level = D.fishLevels[def.id] });
            }
            _save.Save();
            EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(-1));
        }

        public bool TryUpgradeFish(int fishId)
        {
            if (!IsFishReadyToUpgrade(fishId) || D == null) return false;
            if (D.fishLevels == null || D.fishLevels.Length < 29) Array.Resize(ref D.fishLevels, 29);
            if (D.fishExp == null || D.fishExp.Length < 29) Array.Resize(ref D.fishExp, 29);

            int curLv = GetFishLevel(fishId);
            int maxLv = _config != null ? _config.MaxLevel : 5;
            if (curLv >= maxLv) return false;

            int nextLv = curLv + 1;
            D.fishLevels[fishId] = nextLv;
            D.fishExp[fishId] = 0;
            _save.Save();

            EventBus<KoiUpgradedEvent>.Raise(new KoiUpgradedEvent { fishId = fishId, newLevel = nextLv });
            EventBus<KoiExpChangedEvent>.Raise(new KoiExpChangedEvent { fishId = fishId, exp = 0, level = nextLv });
            EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(fishId));
            return true;
        }
    }
}
