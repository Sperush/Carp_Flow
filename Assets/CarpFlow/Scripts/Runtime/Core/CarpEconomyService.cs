using System;
using CarpFlow.Core;

namespace CarpFlow
{
    /// <summary>Wallet + booster inventory. All mutations go through here so UI updates via events.</summary>
    public class EconomyService
    {
        private readonly SaveService _save;
        private PlayerData D => _save.Data;

        public EconomyService(SaveService save) => _save = save;

        public int Gems => D.gems;

        public bool HasInfiniteHearts => D != null && D.infiniteHeartsExpiryUtcTicks > DateTime.UtcNow.Ticks;

        public int BaseMaxHearts => GameServices.Config?.economy != null
            ? UnityEngine.Mathf.Max(1, GameServices.Config.economy.maxHearts)
            : 5;

        public int MaxHearts
        {
            get
            {
                int passBonus = Services.Get<Meta.ShopService>()?.PassActive == true
                    ? (GameServices.Config?.shop != null ? UnityEngine.Mathf.Max(0, GameServices.Config.shop.dragonPassMaxHeartsBonus) : 2)
                    : 0;
                return BaseMaxHearts + passBonus;
            }
        }

        public TimeSpan HeartRegenInterval
        {
            get
            {
                int baseMinutes = GameServices.Config?.economy != null && GameServices.Config.economy.heartRegenMinutes > 0
                    ? GameServices.Config.economy.heartRegenMinutes
                    : 30;
                bool passActive = Services.Get<Meta.ShopService>()?.PassActive == true;
                double secs = baseMinutes * 60.0 * (passActive ? 0.5 : 1.0);
                return TimeSpan.FromSeconds(Math.Max(10.0, secs));
            }
        }

        public int HeartRefillGemCost => GameServices.Config?.economy != null && GameServices.Config.economy.heartRefillGemCost > 0
            ? GameServices.Config.economy.heartRefillGemCost
            : 60;

        public int Hearts
        {
            get
            {
                SyncHeartsRegen(saveIfChanged: true);
                return D != null ? UnityEngine.Mathf.Clamp(D.hearts, 0, MaxHearts) : BaseMaxHearts;
            }
        }

        public bool IsHeartsFull => Hearts >= MaxHearts;
        public bool HasPlayableHeart => HasInfiniteHearts || Hearts > 0;

        public TimeSpan TimeUntilNextHeart
        {
            get
            {
                SyncHeartsRegen(saveIfChanged: true);
                if (D == null || D.hearts >= MaxHearts || D.lastHeartRegenUtcTicks <= 0) return TimeSpan.Zero;
                long intervalTicks = HeartRegenInterval.Ticks;
                long elapsed = DateTime.UtcNow.Ticks - D.lastHeartRegenUtcTicks;
                long rem = intervalTicks - elapsed;
                return rem > 0 ? TimeSpan.FromTicks(rem) : TimeSpan.Zero;
            }
        }

        public bool SyncHeartsRegen(bool saveIfChanged = true)
        {
            if (D == null) return false;
            int max = MaxHearts;

            if (D.hearts < 0)
            {
                _save.VerifyIntegrity();
                D.hearts = max;
                D.lastHeartRegenUtcTicks = 0;
                if (saveIfChanged) _save.CommitAuthorizedMutation();
                return true;
            }

            if (D.hearts > max)
            {
                _save.VerifyIntegrity();
                D.hearts = max;
                D.lastHeartRegenUtcTicks = 0;
                if (saveIfChanged) _save.CommitAuthorizedMutation();
                return true;
            }

            if (D.hearts >= max)
            {
                if (D.lastHeartRegenUtcTicks != 0)
                {
                    _save.VerifyIntegrity();
                    D.lastHeartRegenUtcTicks = 0;
                    if (saveIfChanged) _save.CommitAuthorizedMutation();
                }
                return false;
            }

            long now = DateTime.UtcNow.Ticks;
            if (D.lastHeartRegenUtcTicks <= 0 || D.lastHeartRegenUtcTicks > now)
            {
                _save.VerifyIntegrity();
                D.lastHeartRegenUtcTicks = now;
                if (saveIfChanged) _save.CommitAuthorizedMutation();
                return false;
            }

            long intervalTicks = HeartRegenInterval.Ticks;
            long elapsed = now - D.lastHeartRegenUtcTicks;
            if (elapsed >= intervalTicks)
            {
                int gained = (int)Math.Min(max - D.hearts, elapsed / intervalTicks);
                if (gained > 0)
                {
                    _save.VerifyIntegrity();
                    D.hearts = Math.Min(max, D.hearts + gained);
                    D.lastHeartRegenUtcTicks = D.hearts >= max ? 0 : D.lastHeartRegenUtcTicks + gained * intervalTicks;
                    if (saveIfChanged) _save.CommitAuthorizedMutation();
                    EventBus<HeartsChangedEvent>.Raise(new HeartsChangedEvent
                    {
                        delta = gained, value = D.hearts, placement = "regen", track = false
                    });
                    return true;
                }
            }

            return false;
        }

        public bool ConsumeHeart(string placement = "level_fail")
        {
            SyncHeartsRegen(saveIfChanged: true);
            if (HasInfiniteHearts) return true;
            if (D == null || D.hearts <= 0) return false;

            _save.VerifyIntegrity();
            int max = MaxHearts;
            bool wasFull = D.hearts >= max;
            D.hearts = Math.Max(0, D.hearts - 1);
            if (wasFull || D.lastHeartRegenUtcTicks <= 0)
            {
                D.lastHeartRegenUtcTicks = DateTime.UtcNow.Ticks;
            }
            _save.CommitAuthorizedMutation();
            EventBus<HeartsChangedEvent>.Raise(new HeartsChangedEvent
            {
                delta = -1, value = D.hearts, placement = placement, track = true
            });
            return true;
        }

        public void AddHearts(int amount, string placement = "heart_add")
        {
            if (D == null || amount <= 0) return;
            SyncHeartsRegen(saveIfChanged: false);
            _save.VerifyIntegrity();
            int max = MaxHearts;
            int before = UnityEngine.Mathf.Max(0, D.hearts);
            D.hearts = Math.Min(max, before + amount);
            int actual = D.hearts - before;
            if (D.hearts >= max) D.lastHeartRegenUtcTicks = 0;
            _save.CommitAuthorizedMutation();
            EventBus<HeartsChangedEvent>.Raise(new HeartsChangedEvent
            {
                delta = actual, value = D.hearts, placement = placement, track = actual > 0
            });
        }

        public void RefillHeartsFull(string placement = "heart_refill") => AddHearts(MaxHearts, placement);

        public TimeSpan InfiniteHeartsRemaining
        {
            get
            {
                if (D == null) return TimeSpan.Zero;
                long rem = D.infiniteHeartsExpiryUtcTicks - DateTime.UtcNow.Ticks;
                return rem > 0 ? TimeSpan.FromTicks(rem) : TimeSpan.Zero;
            }
        }

        public static string FormatHeartTimer(TimeSpan rem)
        {
            if (rem <= TimeSpan.Zero) return "FULL";
            int totalSecs = (int)Math.Ceiling(rem.TotalSeconds);
            int h = totalSecs / 3600;
            int m = (totalSecs % 3600) / 60;
            int s = totalSecs % 60;
            return h > 0 ? $"{h}:{m:D2}:{s:D2}" : $"{m:D2}:{s:D2}";
        }

        public void AddGems(int amount, string placement = null)
        {
            if (amount == 0) return;
            _save.VerifyIntegrity();
            D.gems = System.Math.Max(0, D.gems + amount);
            _save.CommitAuthorizedMutation();
            EventBus<GemsChangedEvent>.Raise(new GemsChangedEvent { value = D.gems, delta = amount, placement = placement });
        }

        public bool TrySpendGems(int amount, string placement = null)
        {
            if (amount < 0) return false;
            _save.VerifyIntegrity();
            if (D.gems < amount) return false;
            AddGems(-amount, placement);
            return true;
        }

        public int GetBooster(BoosterId id) => D.boosters[(int)id];

        public void AddBooster(BoosterId id, int amount, string placement = null)
        {
            _save.VerifyIntegrity();
            int before = D.boosters[(int)id];
            D.boosters[(int)id] = System.Math.Max(0, before + amount);
            _save.CommitAuthorizedMutation();
            EventBus<BoosterCountChangedEvent>.Raise(new BoosterCountChangedEvent
            {
                id = id, count = D.boosters[(int)id], delta = D.boosters[(int)id] - before, placement = placement,
            });
        }

        public bool TryConsumeBooster(BoosterId id, string placement = null)
        {
            _save.VerifyIntegrity();
            if (GetBooster(id) <= 0) return false;
            AddBooster(id, -1, placement);
            return true;
        }

        public void Grant(Reward reward, string placement = null)
        {
            TryPurchaseReward(reward, 0, placement);
        }

        public bool TryPurchaseReward(Reward reward, int cost, string placement)
        {
            if (cost < 0 || reward.amount <= 0) return false;
            _save.VerifyIntegrity();
            if (D.gems < cost) return false;
            if (!reward.IsBooster && reward.type is not (RewardType.Gems or RewardType.RareRainbowFish or RewardType.InfiniteHearts)) return false;

            D.gems -= cost;
            int afterSpend = D.gems;
            if (reward.type == RewardType.Gems) D.gems += reward.amount;
            else if (reward.IsBooster) D.boosters[(int)reward.Booster] += reward.amount;
            else if (reward.type == RewardType.InfiniteHearts)
            {
                long nowTicks = DateTime.UtcNow.Ticks;
                long baseTicks = D.infiniteHeartsExpiryUtcTicks > nowTicks ? D.infiniteHeartsExpiryUtcTicks : nowTicks;
                D.infiniteHeartsExpiryUtcTicks = baseTicks + TimeSpan.FromMinutes(reward.amount).Ticks;
            }
            else
            {
                int days = GameServices.Config?.luckySpin != null && GameServices.Config.luckySpin.rareFishBuffDays > 0
                    ? GameServices.Config.luckySpin.rareFishBuffDays
                    : 3;
                long nowTicks = DateTime.UtcNow.Ticks;
                long expiryTicks = DateTime.UtcNow.AddDays(days).Ticks;
                D.rareFishExpiryUtcTicks ??= new System.Collections.Generic.List<long>();
                D.rareFishExpiryUtcTicks.RemoveAll(t => t <= nowTicks);
                for (int i = 0; i < reward.amount; i++) D.rareFishExpiryUtcTicks.Add(expiryTicks);
                D.rareRainbowFish = D.rareFishExpiryUtcTicks.Count;
                int rainbowId = Data.FishDefinition.RareRainbowFishId;
                if (D.fishClaimed == null || D.fishClaimed.Length <= rainbowId)
                {
                    Array.Resize(ref D.fishClaimed, System.Math.Max(29, rainbowId + 1));
                }
                D.lastViewedFishIndex = 0;
            }
            _save.CommitAuthorizedMutation();

            if (cost > 0)
                EventBus<GemsChangedEvent>.Raise(new GemsChangedEvent { value = afterSpend, delta = -cost, placement = placement });
            if (reward.type == RewardType.Gems)
                EventBus<GemsChangedEvent>.Raise(new GemsChangedEvent { value = D.gems, delta = reward.amount, placement = placement });
            else if (reward.IsBooster)
                EventBus<BoosterCountChangedEvent>.Raise(new BoosterCountChangedEvent
                {
                    id = reward.Booster, count = GetBooster(reward.Booster), delta = reward.amount, placement = placement,
                });
            else if (reward.type == RewardType.InfiniteHearts)
                EventBus<HeartsChangedEvent>.Raise(new HeartsChangedEvent());
            else if (reward.type == RewardType.RareRainbowFish)
                EventBus<Meta.FishCollectionChangedEvent>.Raise(new Meta.FishCollectionChangedEvent(Data.FishDefinition.RareRainbowFishId));
            return true;
        }
    }
}

namespace CarpFlow.Core
{
    public class EconomyService : CarpFlow.EconomyService
    {
        public EconomyService(SaveService save) : base(save) { }
    }
}
