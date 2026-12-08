using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Data
{
    /// <summary>
    /// Modular configuration asset defining all Koi Food pouches, daily ad-free food grants,
    /// and post-blessing (3/3) Koi EXP upgrade tiers.
    /// Add, edit, or remove entries directly in the Inspector without touching runtime code.
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Koi Food Config", fileName = "KoiFoodConfig")]
    public class KoiFoodConfig : ScriptableObject
    {
        [Serializable]
        public class KoiFoodDefinition
        {
            public string foodId = "pellets";
            public string displayName = "Koi Pellets";
            public string displayNameKey = "ui.food.pellets";
            public string shortName = "Pellets";
            public string rarityTag = "COMMON";
            public Color rarityColor = new Color32(115, 160, 210, 255);
            [Min(1)] public int expPerFeed = 15;
            [Min(1)] public int packQuantity = 10;
            [Min(1)] public int gemCost = 30;
            public Sprite icon;
            public Sprite dropSprite;
            [Min(1)] public int piecesPerTap = 5;
            public Color accentColor = new Color32(124, 232, 255, 255);

            public string GetLocalizedName()
            {
                var loc = CarpFlow.Localization.LocalizationManager.Instance;
                string key = !string.IsNullOrEmpty(displayNameKey) ? displayNameKey : $"ui.food.{foodId}";
                return loc != null ? loc.GetWithFallback(key, displayName) : displayName;
            }

            public string GetLocalizedShortName()
            {
                string fb = !string.IsNullOrEmpty(shortName) ? shortName : displayName;
                var loc = CarpFlow.Localization.LocalizationManager.Instance;
                return loc != null && !string.IsNullOrEmpty(foodId)
                    ? loc.GetWithFallback($"ui.food.short.{foodId}", fb)
                    : fb;
            }

            public string GetLocalizedRarityTag()
            {
                string tagU = (rarityTag ?? "COMMON").Trim().ToUpperInvariant();
                string key = tagU switch
                {
                    "RARE" => "ui.shop.rare",
                    "POPULAR" => "ui.shop.popular",
                    "BEST VALUE" => "ui.shop.best_value",
                    _ => "ui.food.tag_common"
                };
                var loc = CarpFlow.Localization.LocalizationManager.Instance;
                return loc != null ? loc.GetWithFallback(key, tagU) : tagU;
            }
        }

        [Serializable]
        public class KoiUpgradeTier
        {
            [Min(1)] public int level = 1;
            [Tooltip("EXP required to upgrade from this level to the next (0 = Max Level).")]
            [Min(0)] public int expRequired = 100;
            [Tooltip("Total Win Gems % bonus granted by this Koi at this level.")]
            [Min(0)] public int gemBonusPercent = 2;
            public string auraLabel = "Lv.1 Aura";
            public Color auraTint = new Color32(124, 232, 255, 255);
        }

        [Header("Daily Free Ad Food")]
        public string dailyFreeFoodId = "pellets";
        [Min(1)] public int dailyFreeQuantity = 5;
        [Min(1)] public int dailyFreeAdsPerDay = 3;

        [Header("Shop & Inventory Food Pouches")]
        public List<KoiFoodDefinition> foods = new();

        [Header("Post-Blessing (3/3) Koi Level & EXP Tiers")]
        public List<KoiUpgradeTier> upgradeTiers = new();

        [NonSerialized] private Dictionary<string, KoiFoodDefinition> _foodMap;
        [NonSerialized] private int _cachedFoodCount = -1;

        public int MaxLevel
        {
            get
            {
                if (upgradeTiers == null || upgradeTiers.Count == 0) return 5;
                int max = 1;
                for (int i = 0; i < upgradeTiers.Count; i++)
                {
                    if (upgradeTiers[i] != null && upgradeTiers[i].level > max)
                        max = upgradeTiers[i].level;
                }
                return max;
            }
        }

        private void OnEnable() => InvalidateCache();
        private void OnValidate() => InvalidateCache();

        public void InvalidateCache()
        {
            _foodMap = null;
            _cachedFoodCount = -1;
        }

        private void EnsureCache()
        {
            int count = foods != null ? foods.Count : 0;
            if (_foodMap != null && _cachedFoodCount == count) return;
            _foodMap = new Dictionary<string, KoiFoodDefinition>(Mathf.Max(4, count), StringComparer.OrdinalIgnoreCase);
            _cachedFoodCount = count;
            if (foods == null) return;
            for (int i = 0; i < count; i++)
            {
                var f = foods[i];
                if (f != null && !string.IsNullOrEmpty(f.foodId))
                    _foodMap[f.foodId] = f;
            }
        }

        public KoiFoodDefinition GetFood(string foodId)
        {
            EnsureCache();
            if (!string.IsNullOrEmpty(foodId) && _foodMap.TryGetValue(foodId, out var def))
                return def;
            return foods != null && foods.Count > 0 ? foods[0] : null;
        }

        public KoiUpgradeTier GetTier(int level)
        {
            if (upgradeTiers == null || upgradeTiers.Count == 0) return null;
            int clamped = Mathf.Max(1, level);
            KoiUpgradeTier best = upgradeTiers[0];
            for (int i = 0; i < upgradeTiers.Count; i++)
            {
                var t = upgradeTiers[i];
                if (t == null) continue;
                if (t.level == clamped) return t;
                if (t.level <= clamped && (best == null || t.level > best.level))
                    best = t;
            }
            return best;
        }

        public void PopulateDefaults()
        {
            dailyFreeFoodId = "pellets";
            dailyFreeQuantity = 5;
            dailyFreeAdsPerDay = 3;

            foods = new List<KoiFoodDefinition>
            {
                new KoiFoodDefinition
                {
                    foodId = "pellets",
                    displayName = "Koi Pellets",
                    displayNameKey = "ui.food.pellets",
                    shortName = "Pellets",
                    rarityTag = "COMMON",
                    rarityColor = new Color32(82, 178, 255, 255),
                    expPerFeed = 15,
                    piecesPerTap = 5,
                    packQuantity = 10,
                    gemCost = 30,
                    accentColor = new Color32(124, 232, 255, 255)
                },
                new KoiFoodDefinition
                {
                    foodId = "spirulina",
                    displayName = "Spirulina",
                    displayNameKey = "ui.food.spirulina",
                    shortName = "Spirulina",
                    rarityTag = "RARE",
                    rarityColor = new Color32(72, 224, 150, 255),
                    expPerFeed = 35,
                    piecesPerTap = 5,
                    packQuantity = 10,
                    gemCost = 80,
                    accentColor = new Color32(82, 235, 114, 255)
                },
                new KoiFoodDefinition
                {
                    foodId = "shrimp",
                    displayName = "Dried Shrimp",
                    displayNameKey = "ui.food.shrimp",
                    shortName = "Shrimp",
                    rarityTag = "POPULAR",
                    rarityColor = new Color32(255, 180, 56, 255),
                    expPerFeed = 65,
                    piecesPerTap = 5,
                    packQuantity = 10,
                    gemCost = 150,
                    accentColor = new Color32(255, 213, 79, 255)
                },
                new KoiFoodDefinition
                {
                    foodId = "silkworm",
                    displayName = "Silkworm",
                    displayNameKey = "ui.food.silkworm",
                    shortName = "Silkworm",
                    rarityTag = "BEST VALUE",
                    rarityColor = new Color32(236, 98, 255, 255),
                    expPerFeed = 120,
                    piecesPerTap = 5,
                    packQuantity = 10,
                    gemCost = 280,
                    accentColor = new Color32(214, 130, 255, 255)
                }
            };

            upgradeTiers = new List<KoiUpgradeTier>
            {
                new KoiUpgradeTier { level = 1, expRequired = 100, gemBonusPercent = 2, auraLabel = "Lv.1 Aura", auraTint = new Color32(124, 232, 255, 255) },
                new KoiUpgradeTier { level = 2, expRequired = 100, gemBonusPercent = 5, auraLabel = "Lv.2 Aura", auraTint = new Color32(82, 235, 114, 255) },
                new KoiUpgradeTier { level = 3, expRequired = 100, gemBonusPercent = 7, auraLabel = "Lv.3 Aura", auraTint = new Color32(255, 213, 79, 255) },
                new KoiUpgradeTier { level = 4, expRequired = 150, gemBonusPercent = 10, auraLabel = "Lv.4 Aura", auraTint = new Color32(255, 136, 68, 255) },
                new KoiUpgradeTier { level = 5, expRequired = 0, gemBonusPercent = 12, auraLabel = "Lv.5 MAX", auraTint = new Color32(228, 120, 255, 255) },
            };

            InvalidateCache();
        }
    }
}
