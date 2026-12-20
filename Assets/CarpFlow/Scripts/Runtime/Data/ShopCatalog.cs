using System;
using UnityEngine;

namespace CarpFlow
{
    [CreateAssetMenu(menuName = "CarpFlow/Shop Catalog", fileName = "ShopCatalog")]
    public class ShopCatalog : ScriptableObject
    {
        [Serializable]
        public class GemPack
        {
            public string title = "Package 1";
            [Tooltip("Store product id (consumable).")]
            public string productId = "com.carpflow.gems_1";
            public int gems = 250;
            [Tooltip("Fallback price label when the store has no localized price.")]
            public string priceLabel = "$0.99";
        }

        [Serializable]
        public class BoosterOffer
        {
            public BoosterId booster;
            public int amount = 1;
            public int gemCost = 100;
        }

        [Serializable]
        public class Chest
        {
            public string title = "BRONZE CHEST";
            [Tooltip("0 = free via rewarded ad.")]
            public int gemCost;
            public int adClaimsPerDay = 3;
            public Reward[] rewards = Array.Empty<Reward>();
        }

        public GemPack[] gemPacks = Array.Empty<GemPack>();
        public BoosterOffer[] boosterOffers = Array.Empty<BoosterOffer>();
        public Chest[] chests = Array.Empty<Chest>();

        [Header("Specials")]
        public string noAdsProductId = "com.carpflow.noads";
        public string noAdsPriceLabel = "$2.99";
        public string dragonPassProductId = "com.carpflow.dragonpass";
        public string dragonPassPriceLabel = "$4.99";
        public Reward dragonPassDaily = new Reward(RewardType.Gems, 60);
        public int dragonPassDays = 30;
        public int dragonPassFreeAds = 30;
        public int dragonPassInstantGems = 450;
        public int dragonPassMaxHeartsBonus = 2;
        public int hudBoosterAdsPerDay = 0;
        public Reward[] dailyGiftRewards = Array.Empty<Reward>();
        public Reward dailyFreeGift = new Reward(RewardType.Gems, 8);

        [Header("Starter Dragon Pack")]
        public string starterPackProductId = "com.carpflow.starterpack";
        public string starterPackPriceLabel = "$1.99";
        public string starterPackOldPriceLabel = "$7.99";
        public int starterPackDiscountPercent = 75;
        public int starterPackFreeAds = 20;
        public int starterPackGems = 900;
        public int starterPackBoosterEach = 3;
        public bool starterPackIncludesNoAds = false;
    }
}
