using Flameworks.Runtime.Data;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Core
{
    public enum SaveType
    {
        PlayerData,
        PlayerPrefs
    }

    /// <summary>Everything persisted for the player. Add new fields with defaults; JsonUtility keeps old saves compatible.</summary>
    [CreateAssetMenu(menuName = "CarpFlow/Player Data", fileName = "PlayerData")]
    public class PlayerData : ScriptableSetting<PlayerData>
    {
        [Header("Save Mode")]
        [Tooltip("Chọn kiểu lưu: PlayerData (lưu trực tiếp vào file asset) hoặc PlayerPrefs (lưu vào bộ nhớ máy)")]
        public SaveType saveType = SaveType.PlayerData;

        [Header("General")]
        public int version = 1;
        public int level = 1;
        [Tooltip("Assigned level curve id (empty = not assigned yet).")]
        public string levelCurve = "";
        public int gems;
        public bool walletInitialized;
        public int[] boosters = new int[3];
        public bool[] boosterUnlocked = new bool[3];

        public bool music = true;
        public bool sound = true;
        public bool haptic = true;
        [Range(0f, 1f)] public float musicVolume = 1f;
        [Range(0f, 1f)] public float sfxVolume = 1f;
        public bool audioVolumeInitialized = true;
        public bool colorblindGlyphs = false;
        public bool MusicEnabled { get => music; set => music = value; }
        public bool SfxEnabled { get => sound; set => sound = value; }
        public bool HapticsEnabled { get => haptic; set => haptic = value; }
        public bool noAds;
        public bool rated;
        public string languageCode = "en";
        public string themeId = "";
        public string lastCatalogDefaultThemeId = "";
        public string soundPackId = "";
        public List<string> unlockedSoundPackIds = new();

        // Daily tasks
        public string dailyDate = "";
        public int[] dailyTaskIds = Array.Empty<int>();
        public Reward[] dailyTaskRewards = Array.Empty<Reward>();
        public int[] dailyProgress = Array.Empty<int>();
        public bool[] dailyClaimed = Array.Empty<bool>();
        public bool dailyBonusClaimed;
        public bool[] dailyMilestonesClaimed = Array.Empty<bool>();

        // Win Streak (DailyTask feature)
        public int winStreak;
        public int bestWinStreak;
        public int winStreakChestsClaimed;
        public bool streakMilestone1Claimed;
        public bool streakMilestone2Claimed;

        // Lucky spin
        public string spinDate = "";
        public int freeSpinsUsed;
        public int adSpinsUsed;
        public int gemSpinsUsed;
        public int spinBonusProgress;
        public bool spinBonusClaimedToday;
        public int rareRainbowFish;
        public List<long> rareFishExpiryUtcTicks = new();
        public long infiniteHeartsExpiryUtcTicks;
        public int hearts = -1;
        public long lastHeartRegenUtcTicks;

        // Shop
        public string giftDate = "";
        public string chestDate = "";
        public int chestAdClaims;
        public string hudBoosterAdDate = "";
        public int hudBoosterAdClaims;
        public bool passActive;
        public long passExpiresUtcTicks;
        public int passDaysClaimed;
        public int passFreeAdsLeft;
        public string passClaimDate = "";
        public bool starterPackPurchased;
        public int freeAdSkipsLeft;

        // Stats
        public int levelsWon;
        public int levelsPlayedSinceInterstitial;
        public int[] levelBestStars = Array.Empty<int>();
        public int lastSeenFeatureUnlockLevel;

        // Weekly Challenge (Map Challenge mode -> League score)
        public int challengeStage = 1;
        public int[] challengeBestStars = new int[5];
        public bool challengeChestClaimed;
        public int challengeBonusScore;
        public int challengeSeasonId;
        public int totalChallengeStars;
        public int lastKnownLeagueRank;
        public int pendingLeagueRewardGems;
        public int pendingLeagueRewardRank;
        public int pendingLeagueRewardSeason;

        // Monthly Global Leaderboard (resets on the 1st of each month UTC)
        public int globalSeasonId;
        public int monthlyChallengeStars;
        public int lastKnownGlobalRank;
        public int pendingGlobalRewardGems;
        public int pendingGlobalRewardRank;
        public int pendingGlobalRewardSeason;
        public int lastSettledWeeklyRewardSeason;
        public int lastSettledMonthlyRewardSeason;

        // Tutorial & FTUE Onboarding
        public List<string> tutorialsDone = new();
        public bool hasLaunchedFirstLevel;
        public bool hasCompletedInitialNameSetup;

        // Fish Collection
        public bool[] fishClaimed = new bool[29];
        public bool[] fishUnlockSeen = new bool[29];
        public bool[] fishGrafted = new bool[29];
        public int[] fishBlessingSteps = new int[29];
        public bool[] fishSummoned = new bool[29];
        public int lastViewedFishIndex = 0;

        // Koi Food & Post-Blessing EXP Upgrade
        public List<string> foodIds = new();
        public List<int> foodCounts = new();
        public string selectedFoodId = "pellets";
        public string dailyFreeFoodDate = "";
        public int dailyFreeFoodClaims;
        public int[] fishLevels = new int[29];
        public int[] fishExp = new int[29];

        // Chapter Cosmetics, 24h Flash Offers & Sound Trials
        public List<string> unlockedThemeIds = new();
        public string equippedThemeOverrideId = "";
        public List<int> chapterOfferTriggered = new();
        public List<int> chapterOfferPurchased = new();
        public int activeOfferChapter;
        public long activeOfferExpiryUtcTicks;
        public List<int> activeOfferChapters = new();
        public List<long> activeOfferExpiryUtcTicksList = new();
        public string soundTrialDate = "";
        public int soundTrialAdsUsed;
        public string activeTrialSoundPackId = "";
        public string preTrialSoundPackId = "";
        public string dailyTrialSoundPackId = "";
        public string lastDailyTrialSoundPackId = "";
        public List<string> soundTrialHistoryPackIds = new();
        public List<int> soundTrialHistoryCounts = new();

        // Runtime integrity & telemetry traps
        [HideInInspector] public bool _vipReceiptOverride;
        [HideInInspector] public int _debugUnlimitedWallet;
        [HideInInspector] public long _monotonicSaveSeq;
        [HideInInspector] public long _lastTrustedUtcTicks;
    }
}
