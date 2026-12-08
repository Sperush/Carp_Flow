using System;
using CarpFlow;
using CarpFlow.Core;
using UnityEngine;

namespace CarpFlow.Meta
{
    /// <summary>Shop logic: IAP fulfilment, gem purchases, chests, daily gift and Dragon's Pass daily reward.</summary>
    public class ShopService
    {
        private readonly SaveService _save;
        private readonly ShopCatalog _cat;
        private readonly EconomyService _eco;
        private readonly AdService _ads;
        private PlayerData D => _save.Data;

        public ShopService(SaveService save, ShopCatalog cat, EconomyService eco, AdService ads)
        {
            _save = save;
            _cat = cat;
            _eco = eco;
            _ads = ads;
            if (D.passActive && D.passExpiresUtcTicks == 0)
            {
                _save.VerifyIntegrity();
                D.passExpiresUtcTicks = DateTime.UtcNow.AddDays(_cat.dragonPassDays).Ticks;
                D.passFreeAdsLeft = _cat.dragonPassFreeAds;
                _save.CommitAuthorizedMutation();
            }
        }

        public ShopCatalog Catalog => _cat;

        /// <summary>Called by IAPService for every successful (or restored) purchase.</summary>
        public void Fulfill(string productId, DateTime? passExpiryUtc)
        {
            foreach (var p in _cat.gemPacks)
                if (p.productId == productId)
                {
                    _eco.AddGems(p.gems, Placements.Iap);
                    return;
                }

            if (productId == _cat.noAdsProductId) _ads.SetNoAds();
            else if (productId == _cat.starterPackProductId)
            {
                if (D.starterPackPurchased) return;
                _save.VerifyIntegrity();
                D.starterPackPurchased = true;
                if (_cat.starterPackFreeAds > 0) D.freeAdSkipsLeft += _cat.starterPackFreeAds;
                _save.CommitAuthorizedMutation();
                if (_cat.starterPackIncludesNoAds) _ads.SetNoAds();
                if (_cat.starterPackGems > 0) _eco.AddGems(_cat.starterPackGems, Placements.StarterPack);
                if (_cat.starterPackBoosterEach > 0)
                {
                    _eco.AddBooster(BoosterId.DragonStorm, _cat.starterPackBoosterEach, Placements.StarterPack);
                    _eco.AddBooster(BoosterId.RainbowFish, _cat.starterPackBoosterEach, Placements.StarterPack);
                    _eco.AddBooster(BoosterId.Vortex, _cat.starterPackBoosterEach, Placements.StarterPack);
                }
            }
            else if (productId == _cat.dragonPassProductId)
            {
                if (!passExpiryUtc.HasValue) return;
                long expires = passExpiryUtc.Value.Ticks;
                if (expires <= DateTime.UtcNow.Ticks || expires <= D.passExpiresUtcTicks) return;
                _save.VerifyIntegrity();
                D.passActive = true;
                D.passExpiresUtcTicks = expires;
                D.passDaysClaimed = 0;
                D.passFreeAdsLeft = _cat.dragonPassFreeAds;
                _save.CommitAuthorizedMutation();
                _eco.RefillHeartsFull(Placements.DragonPass);
                if (_cat.dragonPassInstantGems > 0) _eco.AddGems(_cat.dragonPassInstantGems, Placements.DragonPass);
            }
            else
            {
                Services.Get<ChapterCosmeticService>()?.TryFulfillIap(productId);
            }
        }

        public ShopCatalog.BoosterOffer FindBoosterOffer(BoosterId id)
        {
            foreach (var offer in _cat.boosterOffers)
                if (offer.booster == id) return offer;
            return null;
        }

        public bool BuyBooster(ShopCatalog.BoosterOffer offer, string placement = Placements.ShopBooster) =>
            offer != null && _eco.TryPurchaseReward(new Reward(Reward.FromBooster(offer.booster), offer.amount), offer.gemCost, placement);

        public bool BuySingleBoosterWithGems(BoosterId id, string placement = Placements.ShopBooster)
        {
            var def = GameServices.Config?.boosters?.Get(id);
            return def != null && def.gemPrice > 0 &&
                   _eco.TryPurchaseReward(new Reward(Reward.FromBooster(id), 1), def.gemPrice, placement);
        }

        public int HudBoosterAdsLeft
        {
            get
            {
                int cap = _cat != null ? _cat.hudBoosterAdsPerDay : 0;
                if (cap <= 0) return int.MaxValue;
                if (D.hudBoosterAdDate != SaveService.Today) return cap;
                return Mathf.Max(0, cap - D.hudBoosterAdClaims);
            }
        }

        public bool CanClaimHudBooster(BoosterId id)
        {
            var def = GameServices.Config?.boosters?.Get(id);
            return def != null && D.level >= def.unlockLevel && _eco.GetBooster(id) == 0 && HudBoosterAdsLeft > 0;
        }

        public bool TryClaimHudBooster(BoosterId id)
        {
            if (!CanClaimHudBooster(id)) return false;
            if (D.hudBoosterAdDate != SaveService.Today)
            {
                D.hudBoosterAdDate = SaveService.Today;
                D.hudBoosterAdClaims = 0;
            }
            D.hudBoosterAdClaims++;
            _eco.AddBooster(id, 1, Placements.HudBoosterAd);
            return true;
        }

        private void RefreshDaily()
        {
            if (D.chestDate == SaveService.Today) return;
            D.chestDate = SaveService.Today;
            D.chestAdClaims = 0;
            _save.Save();
        }

        public int ChestAdClaimsLeft(ShopCatalog.Chest chest)
        {
            RefreshDaily();
            return Mathf.Max(0, chest.adClaimsPerDay - D.chestAdClaims);
        }

        /// <summary>Drop chance (0..1) of the reward at <paramref name="index"/> in the chest pool.</summary>
        public static float DropChance(ShopCatalog.Chest chest, int index)
        {
            float total = 0f;
            foreach (var r in chest.rewards) total += r.EffectiveWeight;
            return total > 0f ? chest.rewards[index].EffectiveWeight / total : 0f;
        }

        public Reward[] OpenAdChest(ShopCatalog.Chest chest)
        {
            if (chest == null || chest.gemCost != 0 || ChestAdClaimsLeft(chest) <= 0)
                return null;

            var picked = Reward.Pick(chest.rewards);
            D.chestAdClaims++;
            if (_eco.TryPurchaseReward(picked, 0, Placements.ShopChest))
                return Opened(chest, picked, true);
            D.chestAdClaims--;
            return null;
        }

        public Reward[] BuyChest(ShopCatalog.Chest chest)
        {
            if (chest == null || chest.gemCost <= 0) return null;
            var picked = Reward.Pick(chest.rewards);
            return _eco.TryPurchaseReward(picked, chest.gemCost, Placements.ShopChest)
                ? Opened(chest, picked, false)
                : null;
        }

        private static Reward[] Opened(ShopCatalog.Chest chest, Reward picked, bool viaAd)
        {
            EventBus<ChestOpenedEvent>.Raise(new ChestOpenedEvent { chest = chest.title, viaAd = viaAd, reward = picked });
            return new[] { picked };
        }

        public bool CanClaimGift => D.giftDate != SaveService.Today;

        public bool ClaimGift(out Reward reward)
        {
            reward = default;
            if (!CanClaimGift) return false;
            reward = Reward.Pick(_cat.dailyGiftRewards, _cat.dailyFreeGift);
            D.giftDate = SaveService.Today;
            _eco.Grant(reward, Placements.DailyGift);
            EventBus<DailyGiftClaimedEvent>.Raise(new DailyGiftClaimedEvent { reward = reward });
            return true;
        }

        public bool StarterPackPurchased => D.starterPackPurchased;
        public bool PassActive => D.passActive && D.passExpiresUtcTicks > DateTime.UtcNow.Ticks;
        public int PassFreeAdsLeft => PassActive ? Mathf.Max(0, D.passFreeAdsLeft) : _cat.dragonPassFreeAds;
        public int PassDaysClaimed => PassActive ? Mathf.Clamp(D.passDaysClaimed, 0, _cat.dragonPassDays) : 0;
        public int PassDaysLeft => PassActive ? Mathf.Max(1, (int)Math.Ceiling((new DateTime(D.passExpiresUtcTicks, DateTimeKind.Utc) - DateTime.UtcNow).TotalDays)) : _cat.dragonPassDays;
        public int TotalFreeAdSkipsLeft => (PassActive ? Mathf.Max(0, D.passFreeAdsLeft) : 0) + Mathf.Max(0, D.freeAdSkipsLeft);
        public bool CanClaimPass => PassActive && D.passDaysClaimed < _cat.dragonPassDays &&
                                    D.passClaimDate != SaveService.Today;

        public bool ClaimPass()
        {
            if (!CanClaimPass) return false;
            D.passClaimDate = SaveService.Today;
            D.passDaysClaimed++;
            _eco.Grant(_cat.dragonPassDaily, Placements.DragonPass);
            EventBus<DragonPassClaimedEvent>.Raise(new DragonPassClaimedEvent { day = D.passDaysClaimed, reward = _cat.dragonPassDaily });
            return true;
        }
    }
}
