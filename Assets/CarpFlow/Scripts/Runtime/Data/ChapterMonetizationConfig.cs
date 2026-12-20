using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Data
{
    /// <summary>
    /// Data-driven chapter-to-shop progression &amp; 24h flash sale bundle configuration.
    /// Synchronized with Figma 09a / 09c / 09e / 09f / 25 / 27 / 28 specs.
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Chapter Monetization Config", fileName = "ChapterMonetizationConfig")]
    public class ChapterMonetizationConfig : ScriptableObject
    {
        [Serializable]
        public class ChapterOfferDefinition
        {
            [Header("Chapter Range")]
            [Min(1)] public int chapterNumber = 1;
            [Min(1)] public int startLevel = 1;
            [Min(1)] public int clearLevel = 15;
            public bool isDefaultFree;

            [Header("Theme Identity & Visuals")]
            public string themeId = "default";
            public string themeName = "Classic Zen";
            public string themeSubtitle = "Stone courtyard pond & sakura breeze";
            public string[] scopeTags = { "Home", "Map", "Gameplay" };
            public Sprite previewSprite;
            public Sprite heroPreviewSprite;
            public Sprite wideBannerSprite;
            public Sprite unlockShowcaseSprite;

            public Sprite GetHeroPreviewSprite() => heroPreviewSprite != null ? heroPreviewSprite : previewSprite;
            public Sprite GetUnlockShowcaseSprite() => unlockShowcaseSprite != null ? unlockShowcaseSprite : (wideBannerSprite != null ? wideBannerSprite : previewSprite);
            public Color themeAccentColor = new Color32(64, 210, 255, 255);

            public string GetLocalizedThemeName()
            {
                if (string.IsNullOrEmpty(themeId)) return themeName;
                var loc = CarpFlow.Localization.LocalizationManager.Instance;
                return loc != null ? loc.GetWithFallback($"ui.theme.full.{themeId.ToLowerInvariant()}", themeName) : themeName;
            }

            public string GetLocalizedShortThemeName()
            {
                if (string.IsNullOrEmpty(themeId)) return themeName;
                var loc = CarpFlow.Localization.LocalizationManager.Instance;
                return loc != null ? loc.GetWithFallback($"ui.theme.short.{themeId.ToLowerInvariant()}", themeName) : themeName;
            }

            public string GetLocalizedThemeSubtitle()
            {
                if (string.IsNullOrEmpty(themeId)) return themeSubtitle;
                var loc = CarpFlow.Localization.LocalizationManager.Instance;
                return loc != null ? loc.GetWithFallback($"ui.theme.desc.{themeId.ToLowerInvariant()}", themeSubtitle) : themeSubtitle;
            }

            public string GetLocalizedSoundTitle()
            {
                if (string.IsNullOrEmpty(exclusiveSoundPackId)) return exclusiveSoundTitle;
                var loc = CarpFlow.Localization.LocalizationManager.Instance;
                return loc != null ? loc.GetWithFallback($"ui.sfx.full.{exclusiveSoundPackId}", exclusiveSoundTitle) : exclusiveSoundTitle;
            }

            [Header("Exclusive 24h Festive Sound Pack")]
            public string exclusiveSoundPackId = "";
            public string exclusiveSoundTitle = "";
            public string exclusiveSoundSubtitle = "";

            [Header("24h Chapter Clear Flash Sale")]
            [Min(1)] public int offerDurationHours = 24;
            [Min(0)] public int basicGemCost = 650;
            public string basicIapProductId = "";
            public string basicPriceLabel = "$2.99";
            public string basicOldPriceLabel = "$4.99";

            public string bundleIapProductId = "";
            public string bundlePriceLabel = "$3.99";
            public string bundleOldPriceLabel = "$6.99";
            [Min(0)] public int bundleBoosterEach = 2;

            [Header("Post-Chapter Shop Pricing (Theme Only)")]
            [Min(0)] public int shopGemCost = 1000;
            public string shopIapProductId = "";
            public string shopPriceLabel = "$4.99";
        }

        [Header("Pacing & Daily Sound Trial")]
        [Min(1)] public int levelsPerChapter = 15;
        [Min(1)] public int dailySoundTrialAdsPerDay = 3;
        public string defaultDailyTrialPackId = "lunar_festival";

        [Header("Chapter Catalog (Ordered Ch.1 -> Ch.N)")]
        public List<ChapterOfferDefinition> chapters = new();

        public ChapterOfferDefinition GetByChapter(int chapterNumber)
        {
            if (chapters == null) return null;
            for (int i = 0; i < chapters.Count; i++)
            {
                var c = chapters[i];
                if (c != null && c.chapterNumber == chapterNumber) return c;
            }
            return null;
        }

        public ChapterOfferDefinition GetByThemeId(string themeId)
        {
            if (chapters == null || string.IsNullOrEmpty(themeId)) return null;
            for (int i = 0; i < chapters.Count; i++)
            {
                var c = chapters[i];
                if (c != null && string.Equals(c.themeId, themeId, StringComparison.OrdinalIgnoreCase))
                    return c;
            }
            return null;
        }

        public ChapterOfferDefinition GetByClearLevel(int wonLevel)
        {
            if (chapters == null) return null;
            for (int i = 0; i < chapters.Count; i++)
            {
                var c = chapters[i];
                if (c != null && !c.isDefaultFree && c.clearLevel == wonLevel)
                    return c;
            }
            return null;
        }

        public ChapterOfferDefinition GetBySoundPackId(string packId)
        {
            if (chapters == null || string.IsNullOrEmpty(packId)) return null;
            for (int i = 0; i < chapters.Count; i++)
            {
                var c = chapters[i];
                if (c != null && string.Equals(c.exclusiveSoundPackId, packId, StringComparison.OrdinalIgnoreCase))
                    return c;
            }
            return null;
        }

        public ChapterOfferDefinition GetChapterForLevel(int level)
        {
            if (chapters == null || chapters.Count == 0) return null;
            ChapterOfferDefinition last = chapters[chapters.Count - 1];
            for (int i = 0; i < chapters.Count; i++)
            {
                var c = chapters[i];
                if (c != null && level >= c.startLevel && level <= c.clearLevel)
                    return c;
            }
            return last;
        }

        public void PopulateDefaults()
        {
            levelsPerChapter = 15;
            dailySoundTrialAdsPerDay = 3;
            defaultDailyTrialPackId = "lunar_festival";

            chapters = new List<ChapterOfferDefinition>
            {
                new ChapterOfferDefinition
                {
                    chapterNumber = 1,
                    startLevel = 1,
                    clearLevel = 15,
                    isDefaultFree = true,
                    themeId = "default",
                    themeName = "Classic Zen",
                    themeSubtitle = "Peaceful stone pond & cherry blossoms",
                    scopeTags = new[] { "Home", "Map", "Gameplay" },
                    themeAccentColor = new Color32(64, 200, 255, 255),
                    exclusiveSoundPackId = "",
                    basicGemCost = 0,
                    shopGemCost = 0
                },
                new ChapterOfferDefinition
                {
                    chapterNumber = 2,
                    startLevel = 16,
                    clearLevel = 30,
                    isDefaultFree = false,
                    themeId = "halloween",
                    themeName = "Halloween Harvest",
                    themeSubtitle = "Spooky pond, lanterns & mist",
                    scopeTags = new[] { "Home", "Map", "Gameplay" },
                    themeAccentColor = new Color32(180, 108, 255, 255),
                    exclusiveSoundPackId = "theme_halloween_party",
                    exclusiveSoundTitle = "Spooky Sound Pack",
                    exclusiveSoundSubtitle = "Theremin & cauldron",
                    offerDurationHours = 24,
                    basicGemCost = 650,
                    basicIapProductId = "com.carpflow.theme_halloween_basic",
                    basicPriceLabel = "$2.99",
                    basicOldPriceLabel = "$4.99",
                    bundleIapProductId = "com.carpflow.theme_halloween_bundle",
                    bundlePriceLabel = "$3.99",
                    bundleOldPriceLabel = "$6.99",
                    bundleBoosterEach = 2,
                    shopGemCost = 1000,
                    shopIapProductId = "com.carpflow.theme_halloween",
                    shopPriceLabel = "$4.99"
                },
                new ChapterOfferDefinition
                {
                    chapterNumber = 3,
                    startLevel = 31,
                    clearLevel = 45,
                    isDefaultFree = false,
                    themeId = "christmas",
                    themeName = "Christmas Frost",
                    themeSubtitle = "Snowy pines, frost & glacier pond",
                    scopeTags = new[] { "Home", "Map", "Gameplay" },
                    themeAccentColor = new Color32(72, 214, 255, 255),
                    exclusiveSoundPackId = "theme_christmas_noel",
                    exclusiveSoundTitle = "Christmas Jingle",
                    exclusiveSoundSubtitle = "Sleigh bells & cathedral chimes",
                    offerDurationHours = 24,
                    basicGemCost = 650,
                    basicIapProductId = "com.carpflow.theme_christmas_basic",
                    basicPriceLabel = "$2.99",
                    basicOldPriceLabel = "$4.99",
                    bundleIapProductId = "com.carpflow.theme_christmas_bundle",
                    bundlePriceLabel = "$3.99",
                    bundleOldPriceLabel = "$6.99",
                    bundleBoosterEach = 2,
                    shopGemCost = 1000,
                    shopIapProductId = "com.carpflow.theme_christmas",
                    shopPriceLabel = "$4.99"
                },
                new ChapterOfferDefinition
                {
                    chapterNumber = 4,
                    startLevel = 46,
                    clearLevel = 60,
                    isDefaultFree = false,
                    themeId = "tet",
                    themeName = "Lunar New Year",
                    themeSubtitle = "Blossoms, lanterns & golden pond",
                    scopeTags = new[] { "Home", "Map", "Gameplay" },
                    themeAccentColor = new Color32(255, 110, 72, 255),
                    exclusiveSoundPackId = "theme_tet_xuan",
                    exclusiveSoundTitle = "Lunar Fireworks",
                    exclusiveSoundSubtitle = "Guzheng, lion drums & fireworks",
                    offerDurationHours = 24,
                    basicGemCost = 650,
                    basicIapProductId = "com.carpflow.theme_tet_basic",
                    basicPriceLabel = "$2.99",
                    basicOldPriceLabel = "$4.99",
                    bundleIapProductId = "com.carpflow.theme_tet_bundle",
                    bundlePriceLabel = "$3.99",
                    bundleOldPriceLabel = "$6.99",
                    bundleBoosterEach = 2,
                    shopGemCost = 1000,
                    shopIapProductId = "com.carpflow.theme_tet",
                    shopPriceLabel = "$4.99"
                }
            };
        }
    }
}
