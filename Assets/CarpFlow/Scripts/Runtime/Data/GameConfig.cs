using UnityEngine;

namespace CarpFlow
{
    /// <summary>Single root config referenced by the bootstrapper. Every tunable lives in one of these assets.</summary>
    [CreateAssetMenu(menuName = "CarpFlow/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        public KoiPalette palette;
        [Tooltip("Default level curve (id \"default\").")]
        public LevelDatabase levels;
        [Tooltip("Alternative level curves for A/B tests, picked by Remote Config key 'level_curve'.")]
        public System.Collections.Generic.List<LevelCurve> levelCurves = new();
        public BoosterConfig boosters;
        public EconomyConfig economy;
        public AudioCatalog audio;
        [Tooltip("Event-Driven Audio & Haptics manifest config (ScriptableObject + JSON). Menu: CarpFlow > Audio & Haptics Config.")]
        public FeedbackConfig feedback;
        [Tooltip("Collection of complete Sound & Music packs switchable via Config (or future Shop).")]
        public SoundPackCatalog soundPacks;
        public VfxCatalog vfx;
        public DailyTaskConfig dailyTasks;
        public LuckySpinConfig luckySpin;
        public ShopCatalog shop;
        public Tutorial.TutorialConfig tutorials;
        public Data.FishCollectionConfig fishCollection;
        public Data.KoiFoodConfig koiFood;
        public Data.ChapterMonetizationConfig chapterMonetization;
        public ProfileConfig profile;
        public MetaProgressionConfig metaProgression;
        public Data.ChallengeEventConfig challengeEvents;

        [Header("Themes")]
        public ThemeCatalog themes;
        [Tooltip("V4 Seasonal Theme Catalog (Default, Tết, Christmas, Halloween). Switch active V4 theme using the buttons in GameConfig or ThemeCatalog_V4 Inspector.")]
        public ThemeCatalog v4Themes;

        [Header("Lane mechanic prefabs")]
        public Gameplay.CaveView cavePrefab;
        public Gameplay.BambooView bambooPrefab;

        [Header("Shared art")]
        public Sprite koiSprite;
        public Sprite cloudSprite;
        public Sprite dragonSprite;
        public Sprite gemIcon;
        public Material koiMaterial;
        public TMPro.TMP_FontAsset font;

        [Header("Analytics")]
        [Tooltip("Where tracking is sent (Firebase / Console) and which events are disabled. Menu: CarpFlow > Analytics Config.")]
        public Analytics.AnalyticsConfig analytics;

        [Header("Remote Config")]
        [Tooltip("Inspector layer for Remote Config (Local / Override values). Menu: CarpFlow > Remote Config.")]
        public RemoteConfig.RemoteConfigAsset remoteConfig;

        [Header("Feature unlocks")]
        public int challengeUnlockLevel = 50;

        public string appVersion = "v1.0.0";

        [Header("Loading")]
        public float durationLoading = 2f;
    }
}
