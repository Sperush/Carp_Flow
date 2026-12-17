namespace CarpFlow
{
    // Event payloads for EventBus<T>. Keep them small immutable structs.

    /// <summary>delta &gt; 0 = earned, &lt; 0 = spent. placement: see <see cref="Placements"/>.</summary>
    public struct GemsChangedEvent { public int value; public int delta; public string placement; }
    public struct HeartsChangedEvent { public int delta; public int value; public string placement; public bool track; }
    public struct BoosterCountChangedEvent { public BoosterId id; public int count; public int delta; public string placement; }
    public struct SettingsChangedEvent { }
    public struct LanguageChangedEvent { public string languageCode; }
    public struct ThemeChangedEvent { public string themeId; }
    public struct NoAdsChangedEvent { public bool noAds; }

    public struct LevelStartedEvent { public int level; public bool isChallenge; public int challengeStage; public int seasonId; }
    public struct LevelWonEvent { public int level; public int stars; public int gems; public bool isChallenge; public int challengeStage; }
    public struct LevelFailedEvent { public int level; }
    public struct LevelRevivedEvent { public int level; public int extraCapacity; }
    /// <summary>Raised when the active level curve is first resolved (from = null) or changes.</summary>
    public struct LevelCurveChangedEvent { public string from; public string to; }

    public struct FishReleasedEvent { }
    public struct FishAscendedEvent { public KoiColor color; }
    public struct TaskCompletedEvent { public int taskIndex; }
    public struct BoosterUsedEvent { public BoosterId id; }
    public struct PondChangedEvent { public int count; public int capacity; }
    public struct RewardedAdWatchedEvent { public string placement; public bool viaPassSkip; }
    public struct AdInterstitialEvent { public string placement; public bool shown; public string reason; }
    public struct AdNotReadyEvent { public string format; public string placement; }
    public struct LuckySpinUsedEvent { public bool viaAd; public bool viaGems; public int segment; }
    public struct DailyTasksChangedEvent { }

    public struct BoosterActivatedEvent { public BoosterId id; }
    /// <summary>A booster target was picked. target: "s{slot}" (task slot) or "p{index}" (pond fish).</summary>
    public struct BoosterTargetEvent { public BoosterId id; public string target; }

    public enum LaneTapResult { Released, Locked, PondFull, NotReady }
    /// <summary>Every lane tap by the player (also rejected ones), used by the action log / replay.</summary>
    public struct LaneTappedEvent { public int lane; public LaneTapResult result; }

    /// <summary>Game speed changed (x1 / x2).</summary>
    public struct GameSpeedChangedEvent { public bool fast; }

    /// <summary>App went to background (paused = true) or came back.</summary>
    public struct AppPausedEvent { public bool paused; }
    public struct BoosterFinishedEvent { public BoosterId id; public bool applied; }
    public struct PondFullWarningEvent { }
    /// <summary>dangerLevel: 0 = Normal, 1 = Only 1 slot left in pond (heartbeat), 2 = Pond full &amp; in LoseGrace countdown.</summary>
    public struct PondDangerStateChangedEvent { public int dangerLevel; public float loseProgress; }
    public struct ToastEvent { public string message; }

    // ----- Meta / monetization (consumed by analytics, free for any other listener)
    public struct IapPurchaseEvent { public string productId; public bool success; public string message; }
    public struct ChestOpenedEvent { public string chest; public bool viaAd; public Reward reward; }
    public struct DailyTaskClaimedEvent { public string task; public bool bonus; public Reward reward; }
    public struct FishCollectionActionEvent { public int fishId; public string action; }
    public struct TutorialCompletedEvent { public string id; public bool skipped; }
    /// <summary>Raised when any tutorial starts or stops actively presenting (pauses gameplay clock/lose/hint timers).</summary>
    public struct TutorialStateChangedEvent { public bool active; }

    // ----- Meta Expansion (Food, Upgrades, Chapter Cosmetics, Sound Packs)
    public struct KoiFoodChangedEvent { public string foodId; public int totalBagCount; }
    public struct KoiExpChangedEvent { public int fishId; public int exp; public int level; }
    public struct KoiUpgradedEvent { public int fishId; public int newLevel; }
    public struct ChapterOfferChangedEvent { public int chapterNumber; }
    public struct CosmeticCollectionChangedEvent { }
    public struct HomeFeedModeChangedEvent { public bool feedMode; }
    public struct KoiFoodAcquiredEvent { public string foodId; public int amount; public string method; }
    public struct KoiFedEvent { public string foodId; public int fishCount; public int expTotal; }
    public struct ChapterOfferTrackedEvent { public string action; public int chapter; public string tier; public string themeId; }
    public struct CosmeticTrackedEvent { public string type; public string action; public string itemId; }
    public struct DailyGiftClaimedEvent { public Reward reward; }
    public struct DragonPassClaimedEvent { public int day; public Reward reward; }
    public struct ChallengeChestClaimedEvent { public int seasonId; public int gems; }
    public struct LeagueRewardClaimedEvent { public string board; public int seasonId; public int rank; public int gems; }
    public struct RateUsSubmittedEvent { public int stars; public bool redirectedStore; }
    public struct FeatureUnlockedEvent { public string feature; public int level; }

    // ----- UI
    public struct UiButtonClickedEvent { public string button; public string screen; }
    public struct ScreenShownEvent { public string screen; }

    // ----- Challenge Surprise Events
    public struct ChallengeEventStartedEvent
    {
        public ChallengeEventKind kind;
        public float duration;
        public int targetSteps;
        public int sealedLaneIndex;
        public int requiredSwimDirection;
        public UnityEngine.Vector3 worldPos;
        public CarpFlow.Data.ChallengeEventHudMeta hudMeta;
        public CarpFlow.Data.ChallengeEventTutorialMeta tutorialMeta;
    }

    public struct ChallengeEventTutorialStateChangedEvent
    {
        public bool active;
        public ChallengeEventKind kind;
    }

    public struct ChallengeEventProgressEvent
    {
        public ChallengeEventKind kind;
        public int currentStep;
        public int targetSteps;
        public float remainingTime;
        public UnityEngine.Vector3 worldPos;
        public bool isStepChange;
    }

    public struct ChallengeEventEndedEvent
    {
        public ChallengeEventKind kind;
        public bool resolvedEarly;
        public float rewardDuration;
        public int rewardStacks;
        public UnityEngine.Vector3 worldPos;
    }

    public struct ChallengeGateBounceEvent
    {
        public UnityEngine.Vector3 worldPos;
    }

    public struct ChallengeFrostSectorsUpdatedEvent
    {
        public float[] sectors;
        public UnityEngine.Vector3 worldPos;
    }
}
