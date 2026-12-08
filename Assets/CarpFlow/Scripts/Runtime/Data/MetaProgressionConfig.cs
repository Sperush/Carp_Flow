using System;
using UnityEngine;

namespace CarpFlow
{
    public enum FeatureId
    {
        Map = 0,
        DailyTask = 1,
        LuckySpin = 2,
        KoiDex = 3,
        League = 4
    }

    [CreateAssetMenu(menuName = "CarpFlow/Meta Progression Config", fileName = "MetaProgressionConfig")]
    public class MetaProgressionConfig : ScriptableObject
    {
        [Header("Map Chapters")]
        [Min(1)] public int levelsPerChapter = 15;
        public string[] chapterNames =
        {
            "Jade Waterfall",
            "Lotus Valley",
            "Cloud Summit",
            "Golden Gate",
            "Celestial Pond",
            "Dragon Spire",
            "Starlight Reef",
            "Eternal Sanctuary"
        };

        [Header("Dragon League")]
        public string leagueTitle = "LEGEND I";
        public string leagueSubtitle = "Dragon Ascent League";
        public string globalTitle = "TOP 100 GLOBAL";
        public string globalSubtitle = "World Dragon Ranking";
        [Min(10)] public int leagueTopCount = 50;
        [Min(10)] public int globalTopCount = 100;

        [Header("Weekly Challenge")]
        [Min(1)] public int challengeStageCount = 5;
        [Min(0)] public int challengeChestRewardGems = 100;

        [Header("FTUE Feature Unlock Levels")]
        [Min(1)] public int mapUnlockLevel = 4;
        [Min(1)] public int dailyTaskUnlockLevel = 6;
        [Min(1)] public int luckySpinUnlockLevel = 8;
        [Min(1)] public int koiDexUnlockLevel = 12;
        [Min(1)] public int leagueUnlockLevel = 16;

        public int GetUnlockLevel(FeatureId feature) => feature switch
        {
            FeatureId.Map => Mathf.Max(1, mapUnlockLevel),
            FeatureId.DailyTask => Mathf.Max(1, dailyTaskUnlockLevel),
            FeatureId.LuckySpin => Mathf.Max(1, luckySpinUnlockLevel),
            FeatureId.KoiDex => Mathf.Max(1, koiDexUnlockLevel),
            FeatureId.League => Mathf.Max(1, leagueUnlockLevel),
            _ => 1
        };

        public void PopulateDefaults()
        {
            levelsPerChapter = 15;
            chapterNames = new[]
            {
                "Jade Waterfall",
                "Lotus Valley",
                "Cloud Summit",
                "Golden Gate",
                "Celestial Pond",
                "Dragon Spire",
                "Starlight Reef",
                "Eternal Sanctuary"
            };

            leagueTitle = "LEGEND I";
            leagueSubtitle = "Dragon Ascent League";
            globalTitle = "TOP 100 GLOBAL";
            globalSubtitle = "World Dragon Ranking";
            leagueTopCount = 50;
            globalTopCount = 100;

            challengeStageCount = 5;
            challengeChestRewardGems = 100;
            mapUnlockLevel = 4;
            dailyTaskUnlockLevel = 6;
            luckySpinUnlockLevel = 8;
            koiDexUnlockLevel = 12;
            leagueUnlockLevel = 16;
        }
    }
}
