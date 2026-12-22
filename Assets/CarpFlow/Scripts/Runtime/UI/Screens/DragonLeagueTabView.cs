using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using Firebase.Firestore;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Dragon League leaderboard tab matching Figma 15 (League Top 50) & Figma 20
    /// (Global Top 100 + Outside-Top-100 pinned player dock) synced to <see cref="PlayerProfileStore"/>.
    /// </summary>
    public class DragonLeagueTabView : MonoBehaviour
    {
        private struct Entry
        {
            public int rank;
            public string name;
            public int score;
            public string prize;
            public int avatarIndex;
            public int frameIndex;
            public bool isYou;
            public int tieOrder;
        }

        [Header("Banner")]
        [SerializeField] private TMP_Text leagueTitleText;
        [SerializeField] private TMP_Text leagueSubtitleText;
        [SerializeField] private TMP_Text seasonTimerText;
        [SerializeField] private Button infoButton;
        [SerializeField] private GameObject tierTrackGroup;
        [SerializeField] private GameObject globalStatusPill;
        [SerializeField] private TMP_Text globalStatusText;

        [Header("Mode Switcher")]
        [SerializeField] private Button leagueModeBtn;
        [SerializeField] private Button globalModeBtn;
        [SerializeField] private Image leagueModeBg;
        [SerializeField] private Image globalModeBg;
        [SerializeField] private TMP_Text leagueModeLabel;
        [SerializeField] private TMP_Text globalModeLabel;

        [Header("Top 3 Podium (0=#1, 1=#2, 2=#3)")]
        [SerializeField] private TMP_Text[] podiumNames;
        [SerializeField] private TMP_Text[] podiumScores;
        [SerializeField] private TMP_Text[] podiumPrizes;
        [SerializeField] private Image[] podiumAvatars;

        [Header("Top N Scroll List")]
        [SerializeField] private TMP_Text topNHeaderText;
        [SerializeField] private ScrollRect rankScrollRect;
        [SerializeField] private RectTransform rankScrollViewport;
        [SerializeField] private RectTransform rankListContent;
        [SerializeField] private GameObject rowTemplate;
        [SerializeField] private RectTransform listBottomScrollFade;

        [Header("Pinned Outside-Top-N Dock")]
        [SerializeField] private GameObject pinnedMyRankDock;
        [SerializeField] private TMP_Text pinnedRankBadgeText;
        [SerializeField] private Image pinnedAvatarImage;
        [SerializeField] private TMP_Text pinnedNameText;
        [SerializeField] private TMP_Text pinnedScoreText;
        [SerializeField] private TMP_Text pinnedGapDeltaText;
        [SerializeField] private TMP_Text pinnedGapTargetText;

        [Header("Challenge CTA")]
        [SerializeField] private Button playChallengeFloatingBtn;
        [SerializeField] private Button playChallengePinnedBtn;
        [SerializeField] private HomeScreen homeScreen;

        [Header("Legacy Fixed Rows (Fallback)")]
        [SerializeField] private Image[] rowBackgrounds;
        [SerializeField] private TMP_Text[] rowRanks;
        [SerializeField] private TMP_Text[] rowNames;
        [SerializeField] private TMP_Text[] rowSubtitles;
        [SerializeField] private TMP_Text[] rowScores;
        [SerializeField] private Image[] rowAvatars;
        [SerializeField] private GameObject[] youBadges;
        [SerializeField] private GameObject[] promotingBadges;

        [Header("Assets")]
        [SerializeField] private Sprite[] avatarSprites;
        [SerializeField] private Sprite regularRowSprite;
        [SerializeField] private Sprite youRowSprite;

        [Header("V4 Styling")]
        [SerializeField] private Sprite activeModeTabSprite;
        [SerializeField] private Sprite dimRowSprite;
        [SerializeField] private Image[] rowScorePillBgs;
        [SerializeField] private Sprite scorePillNormalSprite;
        [SerializeField] private Sprite scorePillYouSprite;
        [SerializeField] private Sprite rivalAvatarFrameSprite;
        [SerializeField] private Sprite youAvatarFrameSprite;
        [SerializeField] private Sprite[] avatarFrameSprites;
        [SerializeField] private Image pinnedAvatarFrameImage;

        private sealed class PooledRow
        {
            public GameObject go;
            public RectTransform rt;
            public LayoutElement layout;
            public Image bg;
            public TMP_Text rankTxt;
            public Image avatarFrame;
            public Image avatarFrameOverlay;
            public Image avatarPortrait;
            public GameObject youBadge;
            public TMP_Text nameTxt;
            public TMP_Text prizeTxt;
            public Image scorePillBg;
            public TMP_Text scoreTxt;
        }

        private static readonly string[] FillerNames =
        {
            "Minh Hoàng", "さくら龍", "용왕코이", "锦鲤化龙", "DragonMaster",
            "Ngọc Ánh", "ハルト", "하늘잉어", "青莲剑", "AquaZen",
            "Tuấn Kiệt", "錦鯉侍", "민수별", "小龙人", "LotusBlade",
            "Thảo Nguyên", "ユイ花", "서연꽃", "星辰海", "CoralKing",
            "Bảo Trâm", "レン波", "지훈파도", "錦鯉王", "KoiWhisperer",
            "Đức Anh", "ミカ月", "유나달", "雲夢澤", "JadeWave"
        };

        private static readonly Color RankYouColor = new Color(0.271f, 0.110f, 0f, 1f);
        private static readonly Color RankTopColor = new Color(0.682f, 0.878f, 1f, 1f);
        private static readonly Color RankDimColor = new Color(0.498f, 0.635f, 0.780f, 1f);
        private static readonly Color NameYouColor = new Color(0.169f, 0.063f, 0f, 1f);
        private static readonly Color NameDimColor = new Color(0.808f, 0.886f, 0.969f, 1f);
        private static readonly Color PrizeYouColor = new Color(0.290f, 0.118f, 0f, 1f);
        private static readonly Color PrizeGoldColor = new Color(1f, 0.851f, 0.349f, 1f);
        private static readonly Color ScoreYouColor = new Color(1f, 0.961f, 0.769f, 1f);
        private static readonly Color ScoreDimColor = new Color(0.745f, 0.839f, 0.941f, 1f);

        private static readonly object CloudCacheLock = new object();
        private static List<CloudLeaderboardEntry> _cachedLeagueCloud;
        private static List<CloudLeaderboardEntry> _cachedGlobalCloud;
        private static string _cachedLeagueSeasonId;
        private static string _cachedGlobalSeasonId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ClearCloudCache()
        {
            lock (CloudCacheLock)
            {
                _cachedLeagueCloud = null;
                _cachedGlobalCloud = null;
                _cachedLeagueSeasonId = null;
                _cachedGlobalSeasonId = null;
            }
        }

        public void OnCloudResetTriggered()
        {
            ClearCloudCache();
            StopCloudListener();
            Refresh();
            if (isActiveAndEnabled && Application.isPlaying)
                _ = StartCloudListenerAsync(_isGlobal);
        }

        private readonly List<PooledRow> _rowPool = new List<PooledRow>();
        private bool _poolInitialized;
        private bool _isGlobal;
        private int _cloudFetchVersion;
        private ListenerRegistration _activeListener;
        private volatile bool _cloudDirty;
        private float _seasonTimerRefreshAccum;
        private float _offlineCheckAccum;
        private bool _inboxClaimInFlight;

        private void Awake()
        {
            UIView.EnsureSubCanvas(gameObject, interactive: true);
            if (homeScreen == null) homeScreen = GetComponentInParent<HomeScreen>(true);
            if (leagueModeBtn != null) leagueModeBtn.onClick.AddListener(() => SetMode(false));
            if (globalModeBtn != null) globalModeBtn.onClick.AddListener(() => SetMode(true));
            if (infoButton != null) infoButton.onClick.AddListener(OnInfoClicked);
            if (playChallengeFloatingBtn != null) playChallengeFloatingBtn.onClick.AddListener(OnChallengeButtonClicked);
            if (playChallengePinnedBtn != null) playChallengePinnedBtn.onClick.AddListener(OnChallengeButtonClicked);
        }

        private void OnEnable()
        {
            EventBus<ProfileChangedEvent>.Subscribe(OnProfileChanged);
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            if (Application.isPlaying)
            {
                var cloud = Services.Get<FirestoreCloudService>();
                if (cloud != null) cloud.CloudStateChanged += OnCloudStateChanged;
            }
            Refresh();
            if (Application.isPlaying)
            {
                _ = StartCloudListenerAsync(_isGlobal);
                _ = TryClaimServerInboxAsync();
            }
        }

        private async Task TryClaimServerInboxAsync()
        {
            if (_inboxClaimInFlight || !Application.isPlaying) return;
            var cloud = Services.Get<FirestoreCloudService>();
            var progress = Services.Get<ProgressService>();
            if (cloud == null || progress == null) return;

            _inboxClaimInFlight = true;
            try
            {
                await cloud.FetchServerSeasonClockMetadataAsync();
                var credited = await cloud.ClaimServerInboxRewardsAsync(progress);
                if (this == null || !isActiveAndEnabled || credited == null || credited.Count == 0)
                    return;

                var loc = LocalizationManager.Instance;
                int totalGems = 0;
                string popupMsg = null;

                for (int i = 0; i < credited.Count; i++)
                {
                    var item = credited[i];
                    bool isGlobal = string.Equals(item.Kind, "global_monthly", StringComparison.OrdinalIgnoreCase);
                    string msg;
                    if (isGlobal)
                    {
                        int y = item.SeasonNumber / 100;
                        int m = item.SeasonNumber % 100;
                        string monthLabel = $"{y:D4}-{m:D2}";
                        msg = loc != null
                            ? loc.GetWithFallback("ui.league.global_reward_claimed_fmt", $"Global {monthLabel} Reward (Rank #{item.Rank}): +{item.Gems} Gems!", monthLabel, item.Rank, item.Gems)
                            : $"Global {monthLabel} Reward (Rank #{item.Rank}): +{item.Gems} Gems!";
                    }
                    else
                    {
                        msg = loc != null
                            ? loc.GetWithFallback("ui.league.season_reward_claimed_fmt", $"Season {item.SeasonNumber} Reward (Rank #{item.Rank}): +{item.Gems} Gems!", item.SeasonNumber, item.Rank, item.Gems)
                            : $"Season {item.SeasonNumber} Reward (Rank #{item.Rank}): +{item.Gems} Gems!";
                    }

                    Toast.Show(msg);
                    totalGems += item.Gems;
                    popupMsg = string.IsNullOrEmpty(popupMsg) ? msg : $"{popupMsg}\n{msg}";
                }

                if (totalGems > 0)
                {
                    var router = Services.Get<UIRouter>();
                    var rewardPopup = router?.Get<RewardInfoPopup>();
                    if (rewardPopup != null)
                    {
                        rewardPopup.Setup(new Reward(RewardType.Gems, totalGems), popupMsg);
                        router.Show<RewardInfoPopup>();
                    }
                }

                Refresh();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DragonLeagueTabView] Server inbox claim failed: {ex.Message}");
            }
            finally
            {
                _inboxClaimInFlight = false;
            }
        }

        private void OnDisable()
        {
            EventBus<ProfileChangedEvent>.Unsubscribe(OnProfileChanged);
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            if (Application.isPlaying)
            {
                var cloud = Services.Get<FirestoreCloudService>();
                if (cloud != null) cloud.CloudStateChanged -= OnCloudStateChanged;
            }
            StopCloudListener();
        }

        private void OnDestroy() => StopCloudListener();

        private void Update()
        {
            if (Application.isPlaying)
            {
                _offlineCheckAccum += Time.unscaledDeltaTime;
                if (_offlineCheckAccum >= 1.5f)
                {
                    _offlineCheckAccum = 0f;
                    if (!FirestoreCloudService.IsNetworkAvailable())
                    {
                        Toast.Show("ui.common.internet_required_league");
                        homeScreen?.SwitchTab("Home");
                        return;
                    }
                }
            }

            if (_cloudDirty)
            {
                _cloudDirty = false;
                Refresh();
            }

            _seasonTimerRefreshAccum += Time.unscaledDeltaTime;
            if (_seasonTimerRefreshAccum >= 15f)
            {
                _seasonTimerRefreshAccum = 0f;
                if (seasonTimerText != null)
                {
                    var loc = LocalizationManager.Instance;
                    TimeSpan rem = _isGlobal
                        ? ProgressService.GetCurrentMonthlySeasonTimeRemaining()
                        : ProgressService.GetCurrentSeasonTimeRemaining();
                    seasonTimerText.text = ProgressService.FormatSeasonTimeRemaining(rem, loc);
                    loc?.ApplyFontAndMaterial(seasonTimerText);
                }
            }
        }

        private Sprite GetFrameSprite(int frameIndex, bool isYou)
        {
            Sprite fallback = isYou ? youAvatarFrameSprite : rivalAvatarFrameSprite;
            if (avatarFrameSprites == null || avatarFrameSprites.Length == 0) return fallback;
            int idx = Mathf.Clamp(frameIndex, 0, avatarFrameSprites.Length - 1);
            return avatarFrameSprites[idx] != null ? avatarFrameSprites[idx] : fallback;
        }

        private Sprite GetEquippedPlayerFrameSprite()
            => GetFrameSprite(PlayerProfileStore.FrameIndex, isYou: true);

        private static int ComputeFallbackRivalFrameIndex(string uid, int highestLevel)
        {
            // Deterministic FNV-1a hash (stable across IL2CPP/Mono sessions) for legacy entries without frameId.
            uint hash = 2166136261u;
            if (!string.IsNullOrEmpty(uid))
            {
                for (int i = 0; i < uid.Length; i++)
                {
                    hash ^= uid[i];
                    hash *= 16777619u;
                }
            }
            int maxPool = highestLevel >= 46 ? 7 : (highestLevel >= 31 ? 6 : (highestLevel >= 16 ? 5 : (highestLevel >= 10 ? 4 : 3)));
            int maxFrames = Mathf.Max(1, PlayerProfileStore.FrameCount);
            return (int)(hash % (uint)Mathf.Min(maxPool, maxFrames));
        }

        private void OnLanguageChanged(string _) => Refresh();

        private void OnProfileChanged(ProfileChangedEvent _) => Refresh();
        private void OnThemeChanged(ThemeChangedEvent _) => Refresh();

        private void OnCloudStateChanged()
        {
            if (this == null || !isActiveAndEnabled) return;
            _cloudDirty = true;
            if (Application.isPlaying && _activeListener == null)
                _ = StartCloudListenerAsync(_isGlobal);
        }

        private void StopCloudListener()
        {
            if (_activeListener == null) return;
            try
            {
                _activeListener.Stop();
                _activeListener.Dispose();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DragonLeagueTabView] Error stopping listener: {ex.Message}");
            }
            _activeListener = null;
        }

        private async Task StartCloudListenerAsync(bool isGlobal)
        {
            int ver = ++_cloudFetchVersion;
            StopCloudListener();
            if (!Application.isPlaying) return;

            var cloud = Services.Get<FirestoreCloudService>();
            if (cloud == null) return;

            var metaCfg = GameServices.Config != null ? GameServices.Config.metaProgression : null;
            string seasonId = FirestoreCloudService.GetSeasonId(isGlobal, metaCfg);
            int topN = isGlobal
                ? (metaCfg != null && metaCfg.globalTopCount >= 10 ? metaCfg.globalTopCount : 100)
                : (metaCfg != null && metaCfg.leagueTopCount >= 10 ? metaCfg.leagueTopCount : 50);
            topN = Mathf.Clamp(topN, 1, 100);

            try
            {
                // Ensure anonymous UID is resolved before the first snapshot arrives so self-entry dedup never races.
                if (FirestoreCloudService.IsNetworkAvailable())
                    await cloud.EnsureInitializedAsync();

                var reg = await cloud.ListenSeasonLeaderboardAsync(
                    seasonId,
                    topN,
                    entries =>
                    {
                        lock (CloudCacheLock)
                        {
                            if (isGlobal)
                            {
                                _cachedGlobalCloud = entries;
                                _cachedGlobalSeasonId = seasonId;
                            }
                            else
                            {
                                _cachedLeagueCloud = entries;
                                _cachedLeagueSeasonId = seasonId;
                            }
                        }
                        _cloudDirty = true;
                    },
                    ex => Debug.LogWarning($"[DragonLeagueTabView] Realtime listener error: {ex.Message}"));

                if (this == null || !isActiveAndEnabled || ver != _cloudFetchVersion)
                {
                    if (reg != null)
                    {
                        reg.Stop();
                        reg.Dispose();
                    }
                    return;
                }

                _activeListener = reg;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[DragonLeagueTabView] Failed to attach realtime listener: {ex.Message}");
            }
        }

        private ThemeDefinition GetActiveV4Theme()
        {
            if (!ThemeService.IsV4Scene(gameObject.scene)) return null;
            return Services.Get<ThemeService>()?.CurrentV4Theme;
        }

        public void ApplyV4ThemeColors(ThemeDefinition theme)
        {
            if (theme == null) return;
            bool isSeasonal = theme.isV4Theme && !theme.isDefaultTheme;
            if (leagueSubtitleText != null) leagueSubtitleText.color = theme.v4SecondaryTextColor;
            if (topNHeaderText != null) topNHeaderText.color = theme.v4SectionHeaderColor;
            if (podiumScores != null && podiumScores.Length > 1 && podiumScores[1] != null)
            {
                podiumScores[1].color = isSeasonal ? Color.white : new Color32(184, 227, 255, 255);
            }
            UpdateModeSwitcherVisuals(theme);

            Color rankTop = isSeasonal ? theme.v4MutedTextColor : RankTopColor;
            Color rankDim = isSeasonal ? theme.v4DisabledTextColor : RankDimColor;
            Color nameDim = isSeasonal ? theme.v4SecondaryTextColor : NameDimColor;
            Color scoreDim = isSeasonal ? theme.v4MutedTextColor : ScoreDimColor;

            if (rankListContent != null)
            {
                for (int i = 0; i < rankListContent.childCount; i++)
                {
                    Transform ch = rankListContent.GetChild(i);
                    var yb = ch.Find("NameRow/YouBadge");
                    if (yb != null && yb.gameObject.activeSelf) continue;

                    var rTxt = ch.Find("Rank")?.GetComponent<TMP_Text>();
                    int rk = i + 4;
                    if (rTxt != null) int.TryParse(rTxt.text, out rk);
                    bool isDim = rk >= 5;
                    if (rTxt != null) rTxt.color = isDim ? rankDim : rankTop;

                    var nTxt = ch.Find("NameRow/Name")?.GetComponent<TMP_Text>();
                    if (nTxt != null) nTxt.color = isDim ? nameDim : Color.white;

                    var sTxt = ch.Find("ScorePill/Score")?.GetComponent<TMP_Text>();
                    if (sTxt != null) sTxt.color = isDim ? scoreDim : Color.white;
                }
            }
        }

        public void SetMode(bool global)
        {
            if (Application.isPlaying && !FirestoreCloudService.IsNetworkAvailable())
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                Toast.Show("ui.common.internet_required_league");
                homeScreen?.SwitchTab("Home");
                return;
            }
            if (_isGlobal == global)
            {
                Refresh();
                return;
            }
            _isGlobal = global;
            if (Application.isPlaying)
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_SWITCH);
            Refresh();
            if (Application.isPlaying)
                _ = StartCloudListenerAsync(_isGlobal);
            if (rankScrollRect != null)
                rankScrollRect.verticalNormalizedPosition = 1f;
        }

        public void Refresh()
        {
            var loc = LocalizationManager.Instance;
            var metaCfg = GameServices.Config != null ? GameServices.Config.metaProgression : null;
            var progress = Services.Get<ProgressService>();
            progress?.EnsureChallengeSeasonCurrent();

            if (Application.isPlaying && progress != null)
            {
                int totalPopupGems = 0;
                string popupMsg = null;

                if (progress.TryClaimPendingSeasonReward(out int endedSeason, out int endedRank, out int rewardGems))
                {
                    string msg = loc != null
                        ? loc.GetWithFallback("ui.league.season_reward_claimed_fmt", $"Season {endedSeason} Reward (Rank #{endedRank}): +{rewardGems} Gems!", endedSeason, endedRank, rewardGems)
                        : $"Season {endedSeason} Reward (Rank #{endedRank}): +{rewardGems} Gems!";
                    Toast.Show(msg);
                    totalPopupGems += rewardGems;
                    popupMsg = msg;
                }

                if (progress.TryClaimPendingGlobalReward(out int endedMonth, out int endedGlobalRank, out int globalRewardGems))
                {
                    int gYear = endedMonth / 100;
                    int gMonth = endedMonth % 100;
                    string monthLabel = $"{gYear:D4}-{gMonth:D2}";
                    string gMsg = loc != null
                        ? loc.GetWithFallback("ui.league.global_reward_claimed_fmt", $"Global {monthLabel} Reward (Rank #{endedGlobalRank}): +{globalRewardGems} Gems!", monthLabel, endedGlobalRank, globalRewardGems)
                        : $"Global {monthLabel} Reward (Rank #{endedGlobalRank}): +{globalRewardGems} Gems!";
                    Toast.Show(gMsg);
                    totalPopupGems += globalRewardGems;
                    popupMsg = string.IsNullOrEmpty(popupMsg) ? gMsg : $"{popupMsg}\n{gMsg}";
                }

                if (totalPopupGems > 0)
                {
                    var router = Services.Get<UIRouter>();
                    var rewardPopup = router?.Get<RewardInfoPopup>();
                    if (rewardPopup != null)
                    {
                        rewardPopup.Setup(new Reward(RewardType.Gems, totalPopupGems), popupMsg);
                        router.Show<RewardInfoPopup>();
                    }
                }
            }

            int level = progress != null ? progress.CurrentLevel : 1;
            string myName = PlayerProfileStore.PlayerName;
            int myAvatar = PlayerProfileStore.AvatarIndex;
            int myFrame = PlayerProfileStore.FrameIndex;

            int leagueScore = ComputePlayerScore(metaCfg, isGlobal: false, level);
            int globalScore = ComputePlayerScore(metaCfg, isGlobal: true, level);
            int lifetimeStars = progress != null ? progress.TotalChallengeStars : 0;
            int myScore = _isGlobal ? globalScore : leagueScore;

            ProgressService.GetLeagueTierInfo(
                lifetimeStars,
                out _,
                out string tierKey,
                out string tierUpperFb,
                out string tierShortFb,
                out int nextTierThreshold);

            string leagueTitle = loc != null ? loc.GetWithFallback(tierKey, tierUpperFb) : tierUpperFb;
            string shortTier = loc != null ? loc.GetWithFallback($"{tierKey}_short", tierShortFb) : tierShortFb;

            int topN = _isGlobal
                ? (metaCfg != null && metaCfg.globalTopCount >= 10 ? metaCfg.globalTopCount : 100)
                : (metaCfg != null && metaCfg.leagueTopCount >= 10 ? metaCfg.leagueTopCount : 50);

            string myUid = Application.isPlaying ? Services.Get<FirestoreCloudService>()?.CurrentUid : null;
            int globalTopN = metaCfg != null && metaCfg.globalTopCount >= 10 ? metaCfg.globalTopCount : 100;
            int globalCutoff = 1;
            BuildEffectiveLeaderboard(
                metaCfg,
                isGlobal: true,
                topCount: globalTopN,
                cutoffOverride: globalCutoff,
                myUid: myUid,
                myName: myName,
                myAvatar: myAvatar,
                myFrame: myFrame,
                myScore: globalScore,
                out int myGlobalRank,
                out _);

            if (leagueTitleText != null)
            {
                string rawGlobalTitle = metaCfg != null && !string.IsNullOrEmpty(metaCfg.globalTitle) ? metaCfg.globalTitle : "TOP 100 GLOBAL";
                leagueTitleText.text = _isGlobal
                    ? (loc != null ? loc.GetWithFallback("ui.league.top_global_title", rawGlobalTitle) : rawGlobalTitle)
                    : leagueTitle;
                loc?.ApplyFontAndMaterial(leagueTitleText);
            }
            if (leagueSubtitleText != null)
            {
                string rawGSub = metaCfg != null && !string.IsNullOrEmpty(metaCfg.globalSubtitle) ? metaCfg.globalSubtitle : "World Dragon Ranking";
                string rawLSub = metaCfg != null && !string.IsNullOrEmpty(metaCfg.leagueSubtitle) ? metaCfg.leagueSubtitle : "Dragon Ascent League";
                leagueSubtitleText.text = _isGlobal
                    ? (loc != null ? loc.GetWithFallback("ui.league.world_subtitle", rawGSub) : rawGSub)
                    : (loc != null ? loc.GetWithFallback("ui.league.ascent_subtitle", rawLSub) : rawLSub);
                loc?.ApplyFontAndMaterial(leagueSubtitleText);
            }
            if (seasonTimerText != null)
            {
                TimeSpan rem = _isGlobal
                    ? ProgressService.GetCurrentMonthlySeasonTimeRemaining()
                    : ProgressService.GetCurrentSeasonTimeRemaining();
                seasonTimerText.text = ProgressService.FormatSeasonTimeRemaining(rem, loc);
                loc?.ApplyFontAndMaterial(seasonTimerText);
            }

            if (tierTrackGroup != null) tierTrackGroup.SetActive(!_isGlobal);
            if (tierTrackGroup != null)
            {
                var tierLbl = tierTrackGroup.transform.Find("TierLabel")?.GetComponent<TMP_Text>();
                if (tierLbl != null)
                {
                    if (nextTierThreshold > 0)
                    {
                        ProgressService.GetLeagueTierInfo(nextTierThreshold, out _, out string nextKey, out string nextUpper, out _, out _);
                        string nextName = loc != null ? loc.GetWithFallback(nextKey, nextUpper) : nextUpper;
                        tierLbl.text = loc != null
                            ? loc.GetWithFallback("ui.league.tier_progress_fmt", $"NEXT: {nextName} ({lifetimeStars}/{nextTierThreshold} ★)", nextName, lifetimeStars, nextTierThreshold)
                            : $"NEXT: {nextName} ({lifetimeStars}/{nextTierThreshold} ★)";
                    }
                    else
                    {
                        tierLbl.text = loc != null ? loc.GetWithFallback("ui.league.max_tier", "MAX TIER") : "MAX TIER";
                    }
                    loc?.ApplyFontAndMaterial(tierLbl);
                }
            }
            if (globalStatusPill != null) globalStatusPill.SetActive(_isGlobal);
            if (globalStatusText != null)
            {
                string globalRankStr = myGlobalRank > 0 ? $"#{myGlobalRank}" : "-";
                globalStatusText.text = loc != null
                    ? loc.GetWithFallback("ui.league.rank_status_fmt", $"{shortTier}  -  Rank {globalRankStr}", shortTier, myGlobalRank > 0 ? myGlobalRank.ToString() : "-")
                    : $"{shortTier}  -  Rank {globalRankStr}";
                loc?.ApplyFontAndMaterial(globalStatusText);
            }

            if (leagueModeLabel != null && loc != null)
            {
                leagueModeLabel.text = loc.GetWithFallback("ui.league.tab_league", "League");
                loc.ApplyFontAndMaterial(leagueModeLabel);
            }
            if (globalModeLabel != null && loc != null)
            {
                globalModeLabel.text = loc.GetWithFallback("ui.league.tab_global", "Global");
                loc.ApplyFontAndMaterial(globalModeLabel);
            }

            var activeTheme = GetActiveV4Theme();
            bool isSeasonal = activeTheme != null && activeTheme.isV4Theme && !activeTheme.isDefaultTheme;
            if (leagueSubtitleText != null && activeTheme != null)
                leagueSubtitleText.color = activeTheme.v4SecondaryTextColor;
            if (topNHeaderText != null)
            {
                topNHeaderText.text = _isGlobal
                    ? (loc != null ? loc.GetWithFallback("ui.league.top_global_header", $"TOP {topN} GLOBAL", topN) : $"TOP {topN} GLOBAL")
                    : (loc != null ? loc.GetWithFallback("ui.league.top_players_header", $"TOP {topN} PLAYERS", topN) : $"TOP {topN} PLAYERS");
                loc?.ApplyFontAndMaterial(topNHeaderText);
                if (activeTheme != null) topNHeaderText.color = activeTheme.v4SectionHeaderColor;
            }

            if (playChallengeFloatingBtn != null && loc != null)
            {
                var lbl = playChallengeFloatingBtn.transform.Find("ContentRow/Label")?.GetComponent<TMP_Text>();
                if (lbl != null)
                {
                    lbl.text = loc.GetWithFallback("ui.league.challenge_btn", "CHALLENGE");
                    loc.ApplyFontAndMaterial(lbl);
                }
            }
            if (playChallengePinnedBtn != null && loc != null)
            {
                var lbl = playChallengePinnedBtn.transform.Find("ContentRow/Label")?.GetComponent<TMP_Text>();
                if (lbl != null)
                {
                    lbl.text = loc.GetWithFallback("ui.league.challenge_btn", "CHALLENGE");
                    loc.ApplyFontAndMaterial(lbl);
                }
            }

            UpdateModeSwitcherVisuals(activeTheme);

            int cutoffScore = 1;
            List<Entry> table = BuildEffectiveLeaderboard(
                metaCfg,
                _isGlobal,
                topN,
                cutoffScore,
                myUid,
                myName,
                myAvatar,
                myFrame,
                myScore,
                out int myRank,
                out bool isOutsideTopN);

            if (Application.isPlaying && !_isGlobal && leagueScore > 0 && myRank > 0)
            {
                progress?.RecordObservedLeagueRank(myRank);
            }
            if (Application.isPlaying && globalScore > 0 && myGlobalRank > 0)
            {
                progress?.RecordObservedGlobalRank(myGlobalRank);
            }

            // Populate Top 3 podiums (clear unused slots cleanly when < 3 real players)
            for (int i = 0; i < 3; i++)
            {
                bool hasSlot = i < table.Count;
                if (hasSlot)
                {
                    var p = table[i];
                    if (podiumNames != null && i < podiumNames.Length && podiumNames[i] != null)
                    {
                        podiumNames[i].richText = false;
                        podiumNames[i].text = p.name;
                        loc?.ApplyPlayerNameFont(podiumNames[i], p.name);
                    }
                    if (podiumScores != null && i < podiumScores.Length && podiumScores[i] != null)
                    {
                        podiumScores[i].text = FormatScore(p.score);
                        if (i == 1 && activeTheme != null)
                            podiumScores[i].color = isSeasonal ? Color.white : new Color32(184, 227, 255, 255);
                    }
                    if (podiumPrizes != null && i < podiumPrizes.Length && podiumPrizes[i] != null)
                        podiumPrizes[i].text = p.prize;
                    if (podiumAvatars != null && i < podiumAvatars.Length && podiumAvatars[i] != null)
                    {
                        if (avatarSprites != null && avatarSprites.Length > 0)
                            podiumAvatars[i].sprite = avatarSprites[Mathf.Clamp(p.avatarIndex, 0, avatarSprites.Length - 1)];
                        podiumAvatars[i].color = Color.white;
                    }
                }
                else
                {
                    if (podiumNames != null && i < podiumNames.Length && podiumNames[i] != null)
                        podiumNames[i].text = "---";
                    if (podiumScores != null && i < podiumScores.Length && podiumScores[i] != null)
                        podiumScores[i].text = "-";
                    if (podiumPrizes != null && i < podiumPrizes.Length && podiumPrizes[i] != null)
                        podiumPrizes[i].text = GetPodiumPrizeLabel(metaCfg, _isGlobal, i + 1);
                    if (podiumAvatars != null && i < podiumAvatars.Length && podiumAvatars[i] != null)
                        podiumAvatars[i].color = new Color(1f, 1f, 1f, 0.25f);
                }
            }

            // Populate scroll list (#4 .. #topN) or legacy fallback rows
            int scrollRowCount = Mathf.Max(0, table.Count - 3);
            if (rowTemplate != null && rankListContent != null)
            {
                EnsureRowPoolInitialized();
                while (_rowPool.Count < scrollRowCount)
                    _rowPool.Add(CreatePooledRow());

                for (int i = 0; i < _rowPool.Count; i++)
                {
                    PooledRow pr = _rowPool[i];
                    bool active = i < scrollRowCount;
                    pr.go.SetActive(active);
                    if (!active) continue;

                    Entry r = table[3 + i];
                    ApplyRowVisual(pr, r);
                }
            }
            else if (rowBackgrounds != null && rowBackgrounds.Length > 0)
            {
                for (int i = 0; i < rowBackgrounds.Length; i++)
                {
                    bool active = i < scrollRowCount;
                    if (rowBackgrounds[i] != null) rowBackgrounds[i].gameObject.SetActive(active);
                    if (active) ApplyLegacyRow(i, table[3 + i]);
                }
            }

            // Update PinnedMyRankDock + floating CHALLENGE button + scroll bottom inset
            // Always show PinnedMyRankDock for the player so their rank is immediately visible without scrolling.
            bool showPinnedDock = pinnedMyRankDock != null;
            if (pinnedMyRankDock != null)
                pinnedMyRankDock.SetActive(showPinnedDock);
            if (playChallengeFloatingBtn != null)
                playChallengeFloatingBtn.gameObject.SetActive(!showPinnedDock);

            if (showPinnedDock)
            {
                if (pinnedRankBadgeText != null) pinnedRankBadgeText.text = myRank > 0 ? $"#{myRank}" : "-";
                if (pinnedNameText != null)
                {
                    pinnedNameText.richText = false;
                    pinnedNameText.text = myName;
                    loc?.ApplyPlayerNameFont(pinnedNameText, myName);
                }
                if (pinnedScoreText != null) pinnedScoreText.text = FormatScore(myScore);

                var gapPillRt = pinnedMyRankDock.transform.Find("MyRankCard_Outside/GapHintPill") as RectTransform;
                var upArrowGo = gapPillRt != null ? gapPillRt.Find("UpArrowIcon")?.gameObject : null;
                bool isLeader = !isOutsideTopN && myRank <= 1;

                if (upArrowGo != null) upArrowGo.SetActive(!isLeader);
                if (pinnedGapDeltaText != null) pinnedGapDeltaText.gameObject.SetActive(!isLeader);

                if (isOutsideTopN)
                {
                    bool tableHasRoom = table.Count < topN;
                    int targetRank = tableHasRoom ? table.Count + 1 : topN;
                    int lastScore = table.Count > 0 ? table[table.Count - 1].score : cutoffScore;
                    int gap = tableHasRoom ? Mathf.Max(1, cutoffScore - myScore) : Mathf.Max(1, lastScore - myScore);
                    if (pinnedGapDeltaText != null) pinnedGapDeltaText.text = $"+{FormatScore(gap)}";
                    if (pinnedGapTargetText != null)
                    {
                        pinnedGapTargetText.text = loc != null
                            ? (tableHasRoom
                                ? loc.GetWithFallback("ui.league.to_rank_fmt", $"to #{targetRank}", targetRank)
                                : loc.GetWithFallback("ui.league.to_top_fmt", $"to Top {topN}", topN))
                            : (tableHasRoom ? $"to #{targetRank}" : $"to Top {topN}");
                        loc?.ApplyFontAndMaterial(pinnedGapTargetText);
                    }
                }
                else if (myRank > 1)
                {
                    int nextRank = myRank - 1;
                    int nextScore = (nextRank - 1 >= 0 && nextRank - 1 < table.Count) ? table[nextRank - 1].score : myScore;
                    int gap = Mathf.Max(1, nextScore - myScore);
                    if (pinnedGapDeltaText != null) pinnedGapDeltaText.text = $"+{FormatScore(gap)}";
                    if (pinnedGapTargetText != null)
                    {
                        pinnedGapTargetText.text = loc != null
                            ? loc.GetWithFallback("ui.league.to_rank_fmt", $"to #{nextRank}", nextRank)
                            : $"to #{nextRank}";
                        loc?.ApplyFontAndMaterial(pinnedGapTargetText);
                    }
                }
                else if (pinnedGapTargetText != null)
                {
                    pinnedGapTargetText.text = loc != null
                        ? loc.GetWithFallback("ui.league.rank_leader", "TOP #1")
                        : "TOP #1";
                    loc?.ApplyFontAndMaterial(pinnedGapTargetText);
                }

                if (pinnedGapDeltaText != null && !isLeader)
                    loc?.ApplyFontAndMaterial(pinnedGapDeltaText);
                if (gapPillRt != null)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(gapPillRt);

                if (loc != null)
                {
                    var youLbl = pinnedMyRankDock.transform.Find("MyRankCard_Outside/YouBadge/Label")?.GetComponent<TMP_Text>();
                    if (youLbl != null)
                    {
                        youLbl.text = loc.GetWithFallback("ui.league.you", "YOU");
                        loc.ApplyFontAndMaterial(youLbl);
                    }
                }
                if (pinnedAvatarImage != null && avatarSprites != null && avatarSprites.Length > 0)
                {
                    pinnedAvatarImage.sprite = avatarSprites[Mathf.Clamp(myAvatar, 0, avatarSprites.Length - 1)];
                    pinnedAvatarImage.preserveAspect = true;
                }
                if (pinnedAvatarFrameImage != null)
                {
                    Sprite eqFrame = GetEquippedPlayerFrameSprite();
                    if (eqFrame != null)
                    {
                        pinnedAvatarFrameImage.sprite = eqFrame;
                        pinnedAvatarFrameImage.type = Image.Type.Simple;
                        pinnedAvatarFrameImage.preserveAspect = true;
                        if (pinnedAvatarImage != null)
                        {
                            var prt = pinnedAvatarImage.rectTransform;
                            prt.offsetMin = new Vector2(15f, 15f);
                            prt.offsetMax = new Vector2(-15f, -15f);
                        }
                        var slotBg = pinnedAvatarFrameImage.transform.parent != null
                            ? pinnedAvatarFrameImage.transform.parent.GetComponent<Image>()
                            : null;
                        if (slotBg != null) slotBg.enabled = false;
                    }
                }
            }

            var safeLayout = GetComponentInParent<HomeSafeAreaLayout>();
            float bottomPad = safeLayout != null ? safeLayout.CurrentBottomPad : 0f;

            if (rankScrollRect != null)
            {
                var scrollRt = rankScrollRect.transform as RectTransform;
                if (scrollRt != null)
                {
                    Vector2 min = scrollRt.offsetMin;
                    min.y = (showPinnedDock ? 500f : 184f) + bottomPad;
                    scrollRt.offsetMin = min;
                }
            }
            if (listBottomScrollFade != null)
            {
                Vector2 pos = listBottomScrollFade.anchoredPosition;
                pos.y = (showPinnedDock ? 500f : 184f) + bottomPad;
                listBottomScrollFade.anchoredPosition = pos;
                Vector2 sz = listBottomScrollFade.sizeDelta;
                sz.y = showPinnedDock ? 97f : 228f;
                listBottomScrollFade.sizeDelta = sz;
            }
        }

        private void UpdateModeSwitcherVisuals(ThemeDefinition themeOverride = null)
        {
            var theme = themeOverride ?? GetActiveV4Theme();
            bool isSeasonal = theme != null && theme.isV4Theme && !theme.isDefaultTheme;
            if (activeModeTabSprite != null)
            {
                if (leagueModeBg != null)
                {
                    leagueModeBg.sprite = activeModeTabSprite;
                    leagueModeBg.color = !_isGlobal ? Color.white : new Color(1f, 1f, 1f, 0f);
                }
                if (globalModeBg != null)
                {
                    globalModeBg.sprite = activeModeTabSprite;
                    globalModeBg.color = _isGlobal ? Color.white : new Color(1f, 1f, 1f, 0f);
                }
            }
            else
            {
                Color activeBg = new Color(0.98f, 0.72f, 0.12f, 1f);
                Color inactiveBg = new Color(0.06f, 0.16f, 0.36f, 0.9f);
                if (leagueModeBg != null) leagueModeBg.color = !_isGlobal ? activeBg : inactiveBg;
                if (globalModeBg != null) globalModeBg.color = _isGlobal ? activeBg : inactiveBg;
            }
            Color inactiveLbl = isSeasonal ? theme.v4MutedTextColor : new Color(0.682f, 0.843f, 0.969f, 1f);
            if (leagueModeLabel != null) leagueModeLabel.color = !_isGlobal ? Color.white : inactiveLbl;
            if (globalModeLabel != null) globalModeLabel.color = _isGlobal ? Color.white : inactiveLbl;
        }

        private void EnsureRowPoolInitialized()
        {
            if (_poolInitialized) return;
            _poolInitialized = true;
            rowTemplate.SetActive(false);

            for (int i = 0; i < rankListContent.childCount; i++)
            {
                Transform ch = rankListContent.GetChild(i);
                if (ch.gameObject == rowTemplate) continue;
                PooledRow row = BindPooledRow(ch.gameObject);
                if (row != null) _rowPool.Add(row);
            }
        }

        private PooledRow CreatePooledRow()
        {
            GameObject go = Instantiate(rowTemplate, rankListContent, false);
            go.name = $"Row_{_rowPool.Count}";
            return BindPooledRow(go);
        }

        private PooledRow BindPooledRow(GameObject go)
        {
            if (go == null) return null;
            Transform t = go.transform;
            Transform avFrameTr = t.Find("AvatarFrame");
            Transform overlayTr = avFrameTr != null ? avFrameTr.Find("FrameOverlay") : null;
            if (avFrameTr != null && overlayTr == null)
            {
                var ovGo = new GameObject("FrameOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                overlayTr = ovGo.transform;
                overlayTr.SetParent(avFrameTr, false);
                var ovRt = (RectTransform)overlayTr;
                ovRt.anchorMin = Vector2.zero;
                ovRt.anchorMax = Vector2.one;
                ovRt.offsetMin = Vector2.zero;
                ovRt.offsetMax = Vector2.zero;
                var ovImg = ovGo.GetComponent<Image>();
                ovImg.raycastTarget = false;
                ovImg.preserveAspect = true;
                ovImg.type = Image.Type.Simple;
            }
            if (overlayTr != null) overlayTr.SetAsLastSibling();

            return new PooledRow
            {
                go = go,
                rt = t as RectTransform,
                layout = go.GetComponent<LayoutElement>(),
                bg = go.GetComponent<Image>(),
                rankTxt = t.Find("Rank")?.GetComponent<TMP_Text>(),
                avatarFrame = avFrameTr != null ? avFrameTr.GetComponent<Image>() : null,
                avatarFrameOverlay = overlayTr != null ? overlayTr.GetComponent<Image>() : null,
                avatarPortrait = avFrameTr != null ? avFrameTr.Find("Portrait")?.GetComponent<Image>() : null,
                youBadge = t.Find("NameRow/YouBadge")?.gameObject,
                nameTxt = t.Find("NameRow/Name")?.GetComponent<TMP_Text>(),
                prizeTxt = t.Find("Prize")?.GetComponent<TMP_Text>(),
                scorePillBg = t.Find("ScorePill")?.GetComponent<Image>(),
                scoreTxt = t.Find("ScorePill/Score")?.GetComponent<TMP_Text>(),
            };
        }

        private void ApplyRowVisual(PooledRow pr, Entry r)
        {
            var theme = GetActiveV4Theme();
            bool isSeasonal = theme != null && theme.isV4Theme && !theme.isDefaultTheme;
            Color rankTop = isSeasonal ? theme.v4MutedTextColor : RankTopColor;
            Color rankDim = isSeasonal ? theme.v4DisabledTextColor : RankDimColor;
            Color nameDim = isSeasonal ? theme.v4SecondaryTextColor : NameDimColor;
            Color scoreDim = isSeasonal ? theme.v4MutedTextColor : ScoreDimColor;

            bool isDim = !r.isYou && r.rank >= 5;
            float rowH = r.isYou ? 140f : 132f;
            if (pr.rt != null)
            {
                Vector2 sd = pr.rt.sizeDelta;
                sd.y = rowH;
                pr.rt.sizeDelta = sd;
            }
            if (pr.layout != null) pr.layout.preferredHeight = rowH;

            if (pr.bg != null)
            {
                pr.bg.sprite = r.isYou
                    ? youRowSprite
                    : (isDim && dimRowSprite != null ? dimRowSprite : regularRowSprite);
            }
            if (pr.rankTxt != null)
            {
                pr.rankTxt.text = r.rank.ToString();
                pr.rankTxt.fontSize = r.isYou ? 40f : 35f;
                pr.rankTxt.fontSizeMax = r.isYou ? 40f : 35f;
                pr.rankTxt.color = r.isYou ? RankYouColor : (isDim ? rankDim : rankTop);
            }
            if (pr.avatarFrame != null)
            {
                float avSz = r.isYou ? 97f : 92f;
                pr.avatarFrame.rectTransform.sizeDelta = new Vector2(avSz, avSz);

                Sprite frameSpr = GetFrameSprite(r.frameIndex, r.isYou);
                if (frameSpr != null && pr.avatarFrameOverlay != null)
                {
                    pr.avatarFrame.enabled = false;
                    pr.avatarFrameOverlay.gameObject.SetActive(true);
                    pr.avatarFrameOverlay.sprite = frameSpr;
                    pr.avatarFrameOverlay.type = Image.Type.Simple;
                    pr.avatarFrameOverlay.preserveAspect = true;
                    pr.avatarFrameOverlay.color = Color.white;
                    if (pr.avatarPortrait != null)
                    {
                        float inset = r.isYou ? 16f : 15f;
                        var prt = pr.avatarPortrait.rectTransform;
                        prt.offsetMin = new Vector2(inset, inset);
                        prt.offsetMax = new Vector2(-inset, -inset);
                    }
                }
                else
                {
                    pr.avatarFrame.enabled = true;
                    Sprite fallbackFrame = r.isYou ? (youAvatarFrameSprite ?? rivalAvatarFrameSprite) : rivalAvatarFrameSprite;
                    if (fallbackFrame != null) pr.avatarFrame.sprite = fallbackFrame;
                    if (pr.avatarFrameOverlay != null)
                        pr.avatarFrameOverlay.gameObject.SetActive(false);
                    if (pr.avatarPortrait != null)
                    {
                        var prt = pr.avatarPortrait.rectTransform;
                        prt.offsetMin = new Vector2(8f, 8f);
                        prt.offsetMax = new Vector2(-8f, -8f);
                    }
                }
            }
            if (pr.avatarPortrait != null && avatarSprites != null && avatarSprites.Length > 0)
            {
                pr.avatarPortrait.sprite = avatarSprites[Mathf.Clamp(r.avatarIndex, 0, avatarSprites.Length - 1)];
                pr.avatarPortrait.preserveAspect = true;
            }
            if (pr.youBadge != null)
            {
                pr.youBadge.SetActive(r.isYou);
                if (r.isYou)
                {
                    var mgr = LocalizationManager.Instance;
                    var youLbl = pr.youBadge.transform.Find("Label")?.GetComponent<TMP_Text>();
                    if (youLbl != null && mgr != null)
                    {
                        youLbl.text = mgr.GetWithFallback("ui.league.you", "YOU");
                        mgr.ApplyFontAndMaterial(youLbl);
                    }
                }
            }
            if (pr.nameTxt != null)
            {
                pr.nameTxt.richText = false;
                pr.nameTxt.text = r.name;
                LocalizationManager.Instance?.ApplyPlayerNameFont(pr.nameTxt, r.name);
                pr.nameTxt.fontSize = r.isYou ? 31f : 30f;
                pr.nameTxt.fontSizeMax = r.isYou ? 31f : 30f;
                pr.nameTxt.color = r.isYou ? NameYouColor : (isDim ? nameDim : Color.white);
            }
            if (pr.prizeTxt != null)
            {
                pr.prizeTxt.text = r.prize;
                pr.prizeTxt.color = r.isYou ? PrizeYouColor : PrizeGoldColor;
            }
            if (pr.scorePillBg != null)
            {
                Sprite sp = r.isYou ? scorePillYouSprite : scorePillNormalSprite;
                if (sp != null) pr.scorePillBg.sprite = sp;
                pr.scorePillBg.rectTransform.sizeDelta = r.isYou ? new Vector2(184f, 61f) : new Vector2(180f, 57f);
            }
            if (pr.scoreTxt != null)
            {
                pr.scoreTxt.text = FormatScore(r.score);
                pr.scoreTxt.fontSize = r.isYou ? 29f : 28f;
                pr.scoreTxt.fontSizeMax = r.isYou ? 29f : 28f;
                pr.scoreTxt.color = r.isYou ? ScoreYouColor : (isDim ? scoreDim : Color.white);
            }
        }

        private void ApplyLegacyRow(int i, Entry r)
        {
            var theme = GetActiveV4Theme();
            bool isSeasonal = theme != null && theme.isV4Theme && !theme.isDefaultTheme;
            Color rankTop = isSeasonal ? theme.v4MutedTextColor : RankTopColor;
            Color rankDim = isSeasonal ? theme.v4DisabledTextColor : RankDimColor;
            Color nameDim = isSeasonal ? theme.v4SecondaryTextColor : NameDimColor;
            Color scoreDim = isSeasonal ? theme.v4MutedTextColor : ScoreDimColor;

            bool isDim = !r.isYou && r.rank >= 5;
            if (rowBackgrounds != null && i < rowBackgrounds.Length && rowBackgrounds[i] != null)
                rowBackgrounds[i].sprite = r.isYou ? youRowSprite : (isDim && dimRowSprite != null ? dimRowSprite : regularRowSprite);
            if (rowRanks != null && i < rowRanks.Length && rowRanks[i] != null)
            {
                rowRanks[i].text = r.rank.ToString();
                rowRanks[i].color = r.isYou ? RankYouColor : (isDim ? rankDim : rankTop);
            }
            if (rowNames != null && i < rowNames.Length && rowNames[i] != null)
            {
                rowNames[i].richText = false;
                rowNames[i].text = r.name;
                LocalizationManager.Instance?.ApplyPlayerNameFont(rowNames[i], r.name);
                rowNames[i].color = r.isYou ? NameYouColor : (isDim ? nameDim : Color.white);
            }
            if (rowSubtitles != null && i < rowSubtitles.Length && rowSubtitles[i] != null)
            {
                rowSubtitles[i].text = r.prize;
                rowSubtitles[i].color = r.isYou ? PrizeYouColor : PrizeGoldColor;
            }
            if (rowScores != null && i < rowScores.Length && rowScores[i] != null)
            {
                rowScores[i].text = FormatScore(r.score);
                rowScores[i].color = r.isYou ? ScoreYouColor : (isDim ? scoreDim : Color.white);
            }
            if (rowScorePillBgs != null && i < rowScorePillBgs.Length && rowScorePillBgs[i] != null)
            {
                var sp = r.isYou ? scorePillYouSprite : scorePillNormalSprite;
                if (sp != null) rowScorePillBgs[i].sprite = sp;
            }
            if (rowAvatars != null && i < rowAvatars.Length && rowAvatars[i] != null &&
                avatarSprites != null && avatarSprites.Length > 0)
            {
                rowAvatars[i].sprite = avatarSprites[Mathf.Clamp(r.avatarIndex, 0, avatarSprites.Length - 1)];
            }
            if (youBadges != null && i < youBadges.Length && youBadges[i] != null)
                youBadges[i].SetActive(r.isYou);
            if (promotingBadges != null && i < promotingBadges.Length && promotingBadges[i] != null)
                promotingBadges[i].SetActive(false);
        }

        public static void GetPlayerLeagueSummary(
            out string tierLabel,
            out int rank,
            out int score,
            out string seasonTimer,
            out int seasonNumber)
        {
            var metaCfg = GameServices.Config != null ? GameServices.Config.metaProgression : null;
            var progress = Services.Get<ProgressService>();
            progress?.EnsureChallengeSeasonCurrent();

            var loc = LocalizationManager.Instance;
            int totalStars = progress != null ? progress.TotalChallengeStars : 0;
            ProgressService.GetLeagueTierInfo(totalStars, out _, out string tierKey, out _, out string tierShortFb, out _);
            tierLabel = loc != null ? loc.GetWithFallback($"{tierKey}_short", tierShortFb) : tierShortFb;

            score = ComputePlayerScore(metaCfg, isGlobal: false, progress != null ? progress.CurrentLevel : 1);
            int topN = metaCfg != null && metaCfg.leagueTopCount >= 10 ? metaCfg.leagueTopCount : 50;
            string myUid = Application.isPlaying ? Services.Get<FirestoreCloudService>()?.CurrentUid : null;
            BuildEffectiveLeaderboard(
                metaCfg,
                isGlobal: false,
                topCount: topN,
                cutoffOverride: 1,
                myUid: myUid,
                myName: PlayerProfileStore.PlayerName,
                myAvatar: PlayerProfileStore.AvatarIndex,
                myFrame: PlayerProfileStore.FrameIndex,
                myScore: score,
                out rank,
                out _);
            seasonTimer = ProgressService.FormatSeasonTimeRemaining(
                ProgressService.GetCurrentSeasonTimeRemaining(), loc);
            seasonNumber = ProgressService.GetCurrentWeeklySeasonNumber();
        }

        public static int ComputeCurrentPlayerScore(bool isGlobal)
        {
            var metaCfg = GameServices.Config != null ? GameServices.Config.metaProgression : null;
            int level = Services.Get<ProgressService>()?.CurrentLevel ?? 1;
            return ComputePlayerScore(metaCfg, isGlobal, level);
        }

        private static List<Entry> BuildEffectiveLeaderboard(
            MetaProgressionConfig cfg,
            bool isGlobal,
            int topCount,
            int cutoffOverride,
            string myUid,
            string myName,
            int myAvatar,
            int myFrame,
            int myScore,
            out int myRank,
            out bool isOutsideTopN)
        {
            if (!Application.isPlaying)
            {
                List<Entry> seeded = BuildSeededLeaderboard(cfg, isGlobal, topCount, cutoffOverride);
                myRank = myScore > 0 ? ComputePlayerRankEstimate(myScore, seeded, topCount, cutoffOverride) : 0;
                isOutsideTopN = myRank <= 0 || myRank > topCount;
                if (!isOutsideTopN)
                {
                    var youEntry = new Entry
                    {
                        rank = myRank,
                        name = myName,
                        score = myScore,
                        prize = GetPrizeForRank(isGlobal, myRank, seeded),
                        avatarIndex = myAvatar,
                        frameIndex = myFrame,
                        isYou = true
                    };
                    int insertIdx = Mathf.Clamp(myRank - 1, 0, seeded.Count);
                    seeded.Insert(insertIdx, youEntry);
                    if (seeded.Count > topCount) seeded.RemoveAt(seeded.Count - 1);
                    for (int i = 0; i < seeded.Count; i++)
                    {
                        var e = seeded[i];
                        e.rank = i + 1;
                        seeded[i] = e;
                    }
                }
                return seeded;
            }

            string expectedSeasonId = FirestoreCloudService.GetSeasonId(isGlobal, cfg);
            List<CloudLeaderboardEntry> cloudSnapshot = null;
            lock (CloudCacheLock)
            {
                List<CloudLeaderboardEntry> src = isGlobal
                    ? (_cachedGlobalSeasonId == expectedSeasonId ? _cachedGlobalCloud : null)
                    : (_cachedLeagueSeasonId == expectedSeasonId ? _cachedLeagueCloud : null);
                if (src != null) cloudSnapshot = new List<CloudLeaderboardEntry>(src);
            }

            var table = new List<Entry>(topCount);
            var seenUids = new HashSet<string>(StringComparer.Ordinal);
            bool foundSelf = false;
            string safeMyName = string.IsNullOrWhiteSpace(myName) ? "Player" : PlayerNameValidator.NormalizeUnicode(myName);

            if (cloudSnapshot != null)
            {
                for (int i = 0; i < cloudSnapshot.Count; i++)
                {
                    CloudLeaderboardEntry c = cloudSnapshot[i];
                    if (c == null || c.Score <= 0L) continue;

                    if (!string.IsNullOrEmpty(c.Uid) && !seenUids.Add(c.Uid))
                        continue;

                    bool isYou = !string.IsNullOrEmpty(myUid) && string.Equals(c.Uid, myUid, StringComparison.Ordinal);
                    if (isYou)
                    {
                        foundSelf = true;
                        // Never re-surface a stale cloud score when local player has 0 points (e.g. post-reset).
                        if (myScore <= 0) continue;

                        table.Add(new Entry
                        {
                            name = safeMyName,
                            score = myScore,
                            avatarIndex = myAvatar,
                            frameIndex = myFrame,
                            isYou = true,
                            tieOrder = i
                        });
                        continue;
                    }

                    int rivalFrame = !string.IsNullOrWhiteSpace(c.FrameId)
                        ? FirestoreCloudService.ParseFrameIndex(c.FrameId, 0)
                        : ComputeFallbackRivalFrameIndex(c.Uid, c.HighestLevel);
                    string rivalName = PlayerNameValidator.NormalizeUnicode(string.IsNullOrWhiteSpace(c.DisplayName) ? "Player" : c.DisplayName.Trim());
                    table.Add(new Entry
                    {
                        name = rivalName,
                        score = (int)Math.Min(int.MaxValue, c.Score),
                        avatarIndex = FirestoreCloudService.ParseAvatarIndex(c.AvatarId, 0),
                        frameIndex = rivalFrame,
                        isYou = false,
                        tieOrder = i
                    });
                }
            }

            if (!foundSelf && myScore > 0)
            {
                bool qualifiesForTable = table.Count < topCount || myScore >= table[table.Count - 1].score;
                if (qualifiesForTable)
                {
                    table.Add(new Entry
                    {
                        name = safeMyName,
                        score = myScore,
                        avatarIndex = myAvatar,
                        frameIndex = myFrame,
                        isYou = true,
                        tieOrder = int.MaxValue
                    });
                }
            }

            table.Sort((a, b) =>
            {
                int cmp = b.score.CompareTo(a.score);
                return cmp != 0 ? cmp : a.tieOrder.CompareTo(b.tieOrder);
            });
            if (table.Count > topCount)
                table.RemoveRange(topCount, table.Count - topCount);

            myRank = myScore > 0 ? topCount + 1 : 0;
            isOutsideTopN = true;
            for (int i = 0; i < table.Count; i++)
            {
                Entry e = table[i];
                e.rank = i + 1;
                e.prize = e.rank <= 3
                    ? GetPodiumPrizeLabel(cfg, isGlobal, e.rank)
                    : GetPrizeForRank(isGlobal, e.rank, null);
                table[i] = e;
                if (e.isYou)
                {
                    myRank = e.rank;
                    isOutsideTopN = false;
                }
            }

            return table;
        }

        private static string GetPodiumPrizeLabel(MetaProgressionConfig cfg, bool isGlobal, int rank)
        {
            int reward = isGlobal ? ProgressService.GetMonthlyGlobalGemReward(rank) : ProgressService.GetWeeklyLeagueGemReward(rank);
            return reward.ToString("N0", CultureInfo.InvariantCulture);
        }

        private static int ComputePlayerScore(MetaProgressionConfig cfg, bool isGlobal, int level)
        {
            var progress = Services.Get<ProgressService>();
            if (progress == null) return 0;
            return isGlobal ? progress.MonthlyChallengeStars : progress.WeeklyChallengeStars;
        }

        private static List<Entry> BuildSeededLeaderboard(MetaProgressionConfig cfg, bool isGlobal, int topCount, int cutoffOverride)
        {
            var list = new List<Entry>(topCount);
            if (isGlobal)
            {
                list.Add(new Entry { rank = 1, name = "Minh Hoàng", score = 54, prize = "1,500", avatarIndex = 5, frameIndex = 7 });
                list.Add(new Entry { rank = 2, name = "さくら龍", score = 51, prize = "900", avatarIndex = 7, frameIndex = 2 });
                list.Add(new Entry { rank = 3, name = "용왕코이", score = 48, prize = "550", avatarIndex = 1, frameIndex = 3 });
                list.Add(new Entry { rank = 4, name = "锦鲤化龙", score = 45, prize = "+350", avatarIndex = 6, frameIndex = 6 });
                list.Add(new Entry { rank = 5, name = "DragonMaster", score = 42, prize = "+350", avatarIndex = 3, frameIndex = 5 });
            }
            else
            {
                list.Add(new Entry { rank = 1, name = "Minh Hoàng", score = 15, prize = "600", avatarIndex = 5, frameIndex = 7 });
                list.Add(new Entry { rank = 2, name = "さくら龍", score = 14, prize = "350", avatarIndex = 7, frameIndex = 2 });
                list.Add(new Entry { rank = 3, name = "용왕코이", score = 13, prize = "200", avatarIndex = 1, frameIndex = 3 });
                list.Add(new Entry { rank = 4, name = "锦鲤化龙", score = 12, prize = "+150", avatarIndex = 6, frameIndex = 6 });
                list.Add(new Entry { rank = 5, name = "DragonMaster", score = 11, prize = "+150", avatarIndex = 3, frameIndex = 5 });
            }

            int seedEndScore = list[list.Count - 1].score;
            int remaining = Mathf.Max(0, topCount - list.Count);
            for (int k = 0; k < remaining; k++)
            {
                int r = list.Count + 1;
                int score = isGlobal
                    ? Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(seedEndScore - 1, 1, (float)k / Mathf.Max(1, remaining - 1))))
                    : Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(seedEndScore - 1, 1, (float)k / Mathf.Max(1, remaining - 1))));
                string nm = FillerNames[(r + (isGlobal ? 5 : 0)) % FillerNames.Length];
                if (r > 12) nm = $"{nm}_{r}";
                int reward = isGlobal ? ProgressService.GetMonthlyGlobalGemReward(r) : ProgressService.GetWeeklyLeagueGemReward(r);
                string pr = $"+{reward}";
                int av = 1 + ((r * 3) % 7);
                int fr = r % Mathf.Max(1, PlayerProfileStore.FrameCount);
                list.Add(new Entry { rank = r, name = nm, score = score, prize = pr, avatarIndex = av, frameIndex = fr });
            }

            return list;
        }

        private static int ComputePlayerRankEstimate(int myScore, List<Entry> table, int topN, int cutoffScore)
        {
            for (int i = 0; i < table.Count; i++)
            {
                if (myScore >= table[i].score)
                    return i + 1;
            }
            return topN + 1 + Mathf.Max(0, (table.Count > 0 ? table[table.Count - 1].score : cutoffScore) - myScore);
        }

        private static string GetPrizeForRank(bool isGlobal, int rank, List<Entry> table)
        {
            int reward = isGlobal ? ProgressService.GetMonthlyGlobalGemReward(rank) : ProgressService.GetWeeklyLeagueGemReward(rank);
            return $"+{reward}";
        }

        private static string LocalizeTierTitle(string title, bool upper, LocalizationManager loc)
        {
            if (loc != null && (string.IsNullOrEmpty(title) || title.Trim().Equals("LEGEND I", StringComparison.OrdinalIgnoreCase)))
            {
                return upper
                    ? loc.GetWithFallback("ui.league.tier_legend_i", "LEGEND I")
                    : loc.GetWithFallback("ui.league.tier_legend_i_short", "Legend I");
            }
            return upper ? (string.IsNullOrEmpty(title) ? "LEGEND I" : title) : FormatTierLabel(title);
        }

        private static string FormatTierLabel(string title)
        {
            if (string.IsNullOrEmpty(title)) return "Legend I";
            string[] parts = title.Trim().Split(' ');
            for (int i = 0; i < parts.Length; i++)
            {
                string p = parts[i];
                if (string.IsNullOrEmpty(p)) continue;
                bool isRoman = p == "I" || p == "II" || p == "III" || p == "IV" || p == "V";
                if (!isRoman && p.Length > 1)
                    parts[i] = char.ToUpperInvariant(p[0]) + p.Substring(1).ToLowerInvariant();
            }
            return string.Join(" ", parts);
        }

        private static string LocalizeSeasonTimer(string raw, LocalizationManager loc)
        {
            if (loc == null || string.IsNullOrEmpty(raw)) return raw ?? string.Empty;
            string[] parts = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && parts[0].EndsWith("d", StringComparison.OrdinalIgnoreCase) && parts[1].EndsWith("h", StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(parts[0].Substring(0, parts[0].Length - 1), out int d) &&
                    int.TryParse(parts[1].Substring(0, parts[1].Length - 1), out int h))
                {
                    return loc.GetWithFallback("ui.common.duration_dh_fmt", raw, d, h);
                }
            }
            return raw;
        }

        private static string FormatScore(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

        private void OnChallengeButtonClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            homeScreen?.OpenChallengeMap();
        }

        private void OnInfoClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            Toast.Show(_isGlobal ? "ui.league.info_global" : "ui.league.info_league");
        }
    }
}
