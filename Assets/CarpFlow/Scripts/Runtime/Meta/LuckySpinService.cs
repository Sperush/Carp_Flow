using System;
using CarpFlow;
using CarpFlow.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CarpFlow.Meta
{
    public enum SpinPayment { Free, Ad, Gems }

    public class LuckySpinService
    {
        private readonly SaveService _save;
        private readonly LuckySpinConfig _cfg;
        private readonly EconomyService _eco;
        private PlayerData D => _save.Data;
        public int RareFishCount => _save != null ? _save.PurgeExpiredRareFish() : 0;

        public LuckySpinService(SaveService save, LuckySpinConfig cfg, EconomyService eco)
        {
            _save = save;
            _cfg = cfg;
            _eco = eco;
        }

        public LuckySpinConfig Config => _cfg;

        private void Refresh()
        {
            if (D.spinDate == SaveService.Today) return;
            D.spinDate = SaveService.Today;
            D.freeSpinsUsed = 0;
            D.adSpinsUsed = 0;
            D.gemSpinsUsed = 0;
            if (_cfg != null && !_cfg.bonusChestRepeatable)
            {
                D.spinBonusProgress = 0;
                D.spinBonusClaimedToday = false;
            }
            _save.Save();
        }

        public int FreeSpinsLeft
        {
            get
            {
                Refresh();
                return Mathf.Max(0, _cfg.freeSpinsPerDay - D.freeSpinsUsed);
            }
        }

        public bool HasFreeSpin => FreeSpinsLeft > 0;

        public int BonusChestRequired => Mathf.Max(1, _cfg != null ? _cfg.bonusChestSpinsRequired : 6);

        public int BonusChestProgress
        {
            get
            {
                Refresh();
                return Mathf.Max(0, D.spinBonusProgress);
            }
        }

        public bool BonusChestClaimedToday
        {
            get
            {
                Refresh();
                return _cfg != null && !_cfg.bonusChestRepeatable && D.spinBonusClaimedToday;
            }
        }

        public bool CanClaimBonusChest
        {
            get
            {
                Refresh();
                return _cfg != null
                    && _cfg.bonusChestRewards != null
                    && _cfg.bonusChestRewards.Length > 0
                    && !BonusChestClaimedToday
                    && D.spinBonusProgress >= BonusChestRequired;
            }
        }

        public bool HasActionable => HasFreeSpin || CanClaimBonusChest;

        public ShopCatalog.Chest BuildBonusChestPreview() => new ShopCatalog.Chest
        {
            title = _cfg != null && !string.IsNullOrEmpty(_cfg.bonusChestTitle) ? _cfg.bonusChestTitle : "LUCKY BONUS CHEST",
            gemCost = 0,
            adClaimsPerDay = 0,
            rewards = _cfg != null && _cfg.bonusChestRewards != null ? _cfg.bonusChestRewards : Array.Empty<Reward>(),
        };

        public int AdSpinsLeft
        {
            get
            {
                Refresh();
                return Mathf.Max(0, _cfg.adSpinsPerDay - D.adSpinsUsed);
            }
        }

        public int GemSpinsLeft
        {
            get
            {
                Refresh();
                return _cfg != null && _cfg.gemSpinsPerDay > 0
                    ? Mathf.Max(0, _cfg.gemSpinsPerDay - D.gemSpinsUsed)
                    : int.MaxValue;
            }
        }

        public bool TrySpin(SpinPayment payment, out int segment)
        {
            segment = -1;
            Refresh();
            var segments = _cfg.segments;
            if (segments == null || segments.Length == 0) return false;
            int cost = payment == SpinPayment.Gems ? _cfg.gemSpinCost : 0;
            if (payment == SpinPayment.Free && !HasFreeSpin ||
                payment == SpinPayment.Ad && AdSpinsLeft <= 0 ||
                payment == SpinPayment.Gems && (GemSpinsLeft <= 0 || cost <= 0 || _eco.Gems < cost))
                return false;

            float total = 0;
            foreach (var item in segments) total += Mathf.Max(0, item.weight);
            if (total <= 0) return false;
            float roll = Random.value * total;
            for (int i = 0; i < segments.Length; i++)
            {
                if (segments[i].weight <= 0) continue;
                segment = i;
                roll -= segments[i].weight;
                if (roll <= 0) break;
            }

            switch (payment)
            {
                case SpinPayment.Free: D.freeSpinsUsed++; break;
                case SpinPayment.Ad: D.adSpinsUsed++; break;
                case SpinPayment.Gems: D.gemSpinsUsed++; break;
                default: return false;
            }
            D.spinBonusProgress++;
            if (!_eco.TryPurchaseReward(segments[segment].reward, cost, Placements.LuckySpin))
            {
                if (payment == SpinPayment.Free) D.freeSpinsUsed--;
                else if (payment == SpinPayment.Ad) D.adSpinsUsed--;
                else D.gemSpinsUsed--;
                D.spinBonusProgress = Mathf.Max(0, D.spinBonusProgress - 1);
                return false;
            }

            EventBus<LuckySpinUsedEvent>.Raise(new LuckySpinUsedEvent
            {
                viaAd = payment == SpinPayment.Ad, viaGems = payment == SpinPayment.Gems, segment = segment,
            });
            return true;
        }

        public bool TryClaimBonusChest(out Reward reward)
        {
            reward = default;
            if (!CanClaimBonusChest) return false;

            reward = Reward.Pick(_cfg.bonusChestRewards);
            if (!_eco.TryPurchaseReward(reward, 0, Placements.LuckySpinBonus))
                return false;

            if (_cfg.bonusChestRepeatable)
                D.spinBonusProgress = Mathf.Max(0, D.spinBonusProgress - BonusChestRequired);
            else
                D.spinBonusClaimedToday = true;

            _save.Save();
            string title = !string.IsNullOrEmpty(_cfg.bonusChestTitle) ? _cfg.bonusChestTitle : "LUCKY BONUS CHEST";
            EventBus<ChestOpenedEvent>.Raise(new ChestOpenedEvent { chest = title, viaAd = false, reward = reward });
            return true;
        }
    }
}
