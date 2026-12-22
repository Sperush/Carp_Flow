using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Gameplay;
using CarpFlow.Localization;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    public enum HomeTab
    {
        Shop,
        Home,
        Challenge,
        Map,
        KoiDex,
        League
    }

    /// <summary>
    /// Home screen with bottom navigation (Shop, Home, Challenge / Map, KoiDex, League), level start, and entry points to meta features.
    /// </summary>
    public class HomeScreen : UIView
    {
        [Header("Level / Play")]
        [SerializeField] private Button playButton;
        [SerializeField] private TMP_Text levelLabel;

        [Header("Level Tree (4 Nodes)")]
        [SerializeField] private Sprite currentNodeSprite;
        [SerializeField] private Sprite doneNodeSprite;
        [SerializeField] private TMP_Text[] nodeTexts;

        [Header("Meta Buttons")]
        [SerializeField] private Button luckySpinButton;
        [SerializeField] private Button dailyTaskButton;
        [SerializeField] private Button noAdsButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button fishCollectionButton;
        [SerializeField] private bool autoCreateThemeToggle = true;
        [SerializeField] private Button themeToggleButton;
        [SerializeField] private Image themeToggleIcon;
        [SerializeField] private GameObject dailyTaskBadge;
        [SerializeField] private GameObject spinBadge;
        [SerializeField] private GameObject fishCollectionBadge;

        [Header("V4 Lobby Extensions (Optional)")]
        [SerializeField] private Button playerAvatarButton;
        [SerializeField] private Image playerAvatarImage;
        [SerializeField] private Image playerAvatarFrameImage;
        [SerializeField] private Sprite[] avatarSprites;
        [SerializeField] private Sprite[] avatarFrameSprites;
        [SerializeField] private TMP_Text playerLevelText;
        [SerializeField] private Button gemsPlusButton;
        [SerializeField] private TMP_Text heartsText;
        [SerializeField] private TMP_Text heartsTimerText;
        [SerializeField] private Button heartsPlusButton;
        [SerializeField] private SlicedFilledImage winStreakFill;
        [SerializeField] private TMP_Text winStreakText;
        [SerializeField] private Button winStreakChestButton;
        [SerializeField] private Button starterPackButton;
        [SerializeField] private Button dragonPassButton;
        [SerializeField] private Button streakBadgeButton;
        [SerializeField] private TMP_Text streakBadgeLabel;
        [SerializeField] private Image levelDifficultyPillBg;
        [SerializeField] private TMP_Text levelDifficultyPillText;
        [SerializeField] private Sprite pillNormalSprite;
        [SerializeField] private Sprite pillHardSprite;
        [SerializeField] private Sprite pillSuperHardSprite;
        [SerializeField] private MapTabView mapTabView;
        [SerializeField] private KoiSanctuaryTabView koiSanctuaryTabView;
        [SerializeField] private DragonLeagueTabView dragonLeagueTabView;
        [SerializeField] private HomeFeedModeController feedModeController;
        [SerializeField] private ShopTabController shopTabController;
        [SerializeField] private CollectionTabController collectionTabController;
        [SerializeField] private HomeLimitedPackWidget limitedPackWidget;
        [SerializeField] private HomeLimitedPackWidget[] limitedPackWidgets;

        [Header("V4 FTUE Feature Locks")]
        [SerializeField] private GameObject dailyLockOverlay;
        [SerializeField] private TMP_Text dailyLockLevelLabel;
        [SerializeField] private GameObject spinLockOverlay;
        [SerializeField] private TMP_Text spinLockLevelLabel;
        [SerializeField] private RectTransform featureLockedToastRoot;
        [SerializeField] private CanvasGroup featureLockedToastCg;
        [SerializeField] private TMP_Text featureLockedToastText;
        [SerializeField] private GameObject featureLockedToastLockIcon;

        [Header("Bottom Tab Bar")]
        [SerializeField] private TabBar tabBar;

        [Header("Cheat Overlay (Scene Ref)")]
        [SerializeField] private CheatPanelPopup cheatPanelPopup;

        [Header("Legacy Bottom Tabs (Optional Fallback)")]
        [SerializeField] private Button tabShopButton;
        [SerializeField] private Button tabHomeButton;
        [SerializeField] private Button tabChallengeButton;
        [SerializeField] private GameObject shopContent;
        [SerializeField] private GameObject homeContent;
        [Tooltip("Optional highlight objects shown on the active tab.")]
        [SerializeField] private GameObject tabShopSelected;
        [SerializeField] private GameObject tabHomeSelected;

        [Header("Interactive Zen Pond (Vùng di chuyển cá cảnh)")]
        [SerializeField] private RectTransform zenPondContainer;
        [SerializeField] private FishVisualUI[] zenSwimmerSlots;

        [Header("Ambient Petals VFX")]
        [SerializeField] private ThemeAmbientPetalFx ambientPetalFx;

        private static readonly Vector2[] RiverNodeNormalizedAnchors =
        {
            new Vector2(0.4567757f, 0.4041255f),
            new Vector2(0.632243f, 0.5f),
            new Vector2(0.3882009f, 0.590645f),
            new Vector2(0.5424065f, 0.6585742f),
        };

        private HomeTab _currentTab = HomeTab.Home;
        private const int CheatHomeTapTarget = 10;
        private const float CheatHomeTapMaxGapSeconds = 0.65f;
        private int _homeCheatTapCount;
        private float _homeCheatLastTapTime = -10f;
        private Vector3[] _nodeBaseScales;
        private Vector3 baseScaleBtnPlay;
        private float _badgeTimer;
        private Material _defaultHeartMat;
        private float _defaultHeartFontSize;
        private bool _heartStyleCaptured;

        // Interactive Zen Pond (up to 7 summoned Koi swimming calmly & reacting to touch ripples)
        private struct ZenSwimmer
        {
            public int fishId;
            public RectTransform rt;
            public FishVisualUI visual;
            public Vector2 pos;
            public Vector2 vel;
            public float phase;
            public float speed;
            public float baseScale;
            public int level;
            public Vector2 roamTarget;
            public float roamTimer;
            public float speedModPhase;
            public float headingDeg;
            public float angularVel;
            public float currentSpeed;
            public int lockedFoodId;
            public bool wasChasingFood;
        }

        public RectTransform ZenPondContainer => zenPondContainer;

        public int ActiveZenSwimmerCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _zenSwimmers.Count; i++)
                {
                    var rt = _zenSwimmers[i].rt;
                    if (rt != null && rt.gameObject.activeSelf) count++;
                }
                return count;
            }
        }

        public bool HasAnyActiveSwimmerNeedingExp(KoiFeedService feedSvc)
        {
            if (feedSvc == null) return false;
            for (int i = 0; i < _zenSwimmers.Count; i++)
            {
                var s = _zenSwimmers[i];
                if (s.rt != null && s.rt.gameObject.activeSelf && s.fishId >= 0 && feedSvc.IsFishNeedingExp(s.fishId))
                    return true;
            }
            return false;
        }

        private readonly List<ZenSwimmer> _zenSwimmers = new(7);
        private HomeZenPond3DStage _zenPond3D;
        private Vector2 _attractTarget;
        private bool _wasZenDragging;
        private Vector2 _lastZenDragScreenPos;
        private Vector2 _lastZenWorldPos;
        private float _lastZenPointerAngle;
        private bool _hasLastZenAngle;
        private float _zenAccumSwipeAngle;
        private float _zenReverseAccumDeg;
        private int _zenSwipeTickStep;
        private int _zenSwimDir = 1;
        private float _attractTimer;
        private Canvas _parentCanvas;
        private RectTransform _homeBgRect;
        private PointerEventData _waterPointerEvent;
        private readonly List<RaycastResult> _waterRaycastResults = new(16);
        private Tween _hideBoardTween;
        private TMP_Text _winStreakChestRewardLabel;
        private Tween _streakChestPulseTween;
        private Tween _streakChestRockTween;
        private Tween _streakFillTween;
        private Tween _featureLockedToastTween;
        private Sequence _unlockCelebrationSeq;
        private bool _isStartingChallenge;
        private bool _isStartingAdventure;
        protected override void Awake()
        {
            base.Awake();
            if (ambientPetalFx != null) Services.Get<ThemeService>()?.RegisterAmbientPetalFx(ambientPetalFx);
            _parentCanvas = GetComponentInParent<Canvas>(true);
            _homeBgRect = (homeContent != null ? homeContent.transform.Find("Bg") : transform.Find("HomeContent/Bg")) as RectTransform;
            if (playButton != null) playButton.onClick.AddListener(OnPlayClicked);
            if (luckySpinButton != null) luckySpinButton.onClick.AddListener(OnLuckySpinClicked);
            if (dailyTaskButton != null) dailyTaskButton.onClick.AddListener(OnDailyTaskClicked);
            if (noAdsButton != null) noAdsButton.onClick.AddListener(OnNoAdsClicked);
            if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked);
            if (fishCollectionButton != null) fishCollectionButton.onClick.AddListener(OnFishCollectionClicked);
            if (autoCreateThemeToggle) EnsureThemeToggleButton();
            if (themeToggleButton != null) themeToggleButton.onClick.AddListener(OnThemeToggleClicked);

            if (playerAvatarButton != null) playerAvatarButton.onClick.AddListener(OnProfileClicked);
            if (gemsPlusButton != null) gemsPlusButton.onClick.AddListener(() => SwitchTab("Shop"));
            if (starterPackButton != null) starterPackButton.onClick.AddListener(OnStarterPackClicked);
            if (dragonPassButton != null) dragonPassButton.onClick.AddListener(OnDragonPassClicked);
            if (winStreakChestButton != null) winStreakChestButton.onClick.AddListener(OnWinStreakChestClicked);
            if (streakBadgeButton != null) streakBadgeButton.gameObject.SetActive(false);
            if (heartsPlusButton != null) heartsPlusButton.onClick.AddListener(() =>
            {
                CurrencyView.TryShowHeartRefillOrToast(Router, isOutOfHearts: false);
            });

            if (zenPondContainer == null)
            {
                zenPondContainer = (homeContent != null ? homeContent.transform.Find("InteractiveZenPond") : null) as RectTransform
                                   ?? transform.Find("InteractiveZenPond") as RectTransform;
            }

            if (zenPondContainer != null)
            {
                EnsureSubCanvas(zenPondContainer.gameObject, interactive: false);
            }
            if (playButton != null)
            {
                EnsureSubCanvas(playButton.gameObject, interactive: true);
            }
            IsolateHomeAnimatedSubCanvases();

            if (tabBar == null)
            {
                tabBar = GetComponentInChildren<TabBar>(true);
            }

            if (tabBar != null)
            {
                tabBar.RefreshTabs();
                tabBar.OnTabChanged += OnTabBarChanged;
                tabBar.CanSelectTab = CanSelectTabItem;
                if (tabBar.Tabs != null)
                {
                    foreach (var tab in tabBar.Tabs)
                    {
                        if (tab == null) continue;
                        tab.OnClicked -= OnTabItemClicked;
                        tab.OnClicked += OnTabItemClicked;
                        tab.OnLockedClicked -= OnTabLockedClicked;
                        tab.OnLockedClicked += OnTabLockedClicked;
                    }
                }
            }
            else
            {
                if (tabShopButton != null) tabShopButton.onClick.AddListener(() => { ResetHomeCheatTap(); SwitchTab(HomeTab.Shop); });
                if (tabHomeButton != null) tabHomeButton.onClick.AddListener(() => { SwitchTab(HomeTab.Home); RegisterHomeCheatTap(); });
                if (tabChallengeButton != null) tabChallengeButton.onClick.AddListener(() => { ResetHomeCheatTap(); OnChallengeClicked(); });
            }
            ResolveFtueLockRefs();
            baseScaleBtnPlay = playButton != null ? playButton.transform.localScale : Vector3.one;
            AlignLevelTreeNodes();
        }

        private void IsolateHomeAnimatedSubCanvases()
        {
            Transform hc = homeContent != null ? homeContent.transform : transform.Find("HomeContent");
            if (hc == null) return;

            Transform winStreakBar = hc.Find("WinStreakBar");
            if (winStreakBar != null)
            {
                EnsureSubCanvas(winStreakBar.gameObject, interactive: true);
                Transform flameVfxRoot = winStreakBar.Find("Track/FlameVfxRoot");
                if (flameVfxRoot != null)
                {
                    EnsureSubCanvas(flameVfxRoot.gameObject, interactive: false);
                }
            }

            Transform leftSideBadges = hc.Find("LeftSideBadges");
            if (leftSideBadges != null)
            {
                EnsureSubCanvas(leftSideBadges.gameObject, interactive: true);
            }

            var particles = hc.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < particles.Length; i++)
            {
                ParticleSystem ps = particles[i];
                if (ps == null || !string.Equals(ps.gameObject.name, "MagicDust", System.StringComparison.Ordinal))
                    continue;
                var main = ps.main;
                if (main.maxParticles > 64)
                {
                    main.maxParticles = 32;
                }
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            AlignLevelTreeNodes();
            Services.Get<ThemeService>()?.RefreshAmbientPetalsBounds();
        }

        /// <summary>
        /// Locks level tree nodes onto the stretched river background using normalized anchors.
        /// </summary>
        private void AlignLevelTreeNodes()
        {
            if (nodeTexts == null) return;

            int count = Mathf.Min(nodeTexts.Length, RiverNodeNormalizedAnchors.Length);
            for (int i = 0; i < count; i++)
            {
                if (nodeTexts[i] == null) continue;
                if (nodeTexts[i].transform.parent is not RectTransform nodeRect) continue;

                Vector2 anchor = RiverNodeNormalizedAnchors[i];
                nodeRect.anchorMin = anchor;
                nodeRect.anchorMax = anchor;
                nodeRect.anchoredPosition = Vector2.zero;
            }
        }

        private void OnEnable()
        {
            AlignLevelTreeNodes();
            if (playButton != null)
            {
                playButton.DOKill();
                playButton.transform.DOScale(baseScaleBtnPlay * 1.08f, 0.8f)
                 .SetEase(Ease.InOutSine)
                 .SetLoops(-1, LoopType.Yoyo)
                 .SetTarget(this);
            }
            EventBus<DailyTasksChangedEvent>.Subscribe(OnDailyTasksChanged);
            EventBus<NoAdsChangedEvent>.Subscribe(OnNoAdsChanged);
            EventBus<FishCollectionChangedEvent>.Subscribe(OnFishCollectionChanged);
            EventBus<KoiExpChangedEvent>.Subscribe(OnKoiExpChanged);
            EventBus<KoiUpgradedEvent>.Subscribe(OnKoiUpgraded);
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            EventBus<ProfileChangedEvent>.Subscribe(OnProfileChanged);
            EventBus<HeartsChangedEvent>.Subscribe(OnHeartsChanged);
            EventBus<ChapterOfferChangedEvent>.Subscribe(OnChapterOfferChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            CarpFlow.RemoteConfig.Remote.Changed += OnRemoteConfigChanged;
        }

        private void OnDisable()
        {
            _isStartingChallenge = false;
            _isStartingAdventure = false;
            ResetHomeCheatTap();
            StopWaterDrag();
            KillWinStreakTweens(resetTransform: true);
            KillFtueLockTweens();
            _zenPond3D?.SetRenderingActive(false);
            Services.Get<ThemeService>()?.SetHomeVisible(false);
            EventBus<DailyTasksChangedEvent>.Unsubscribe(OnDailyTasksChanged);
            EventBus<NoAdsChangedEvent>.Unsubscribe(OnNoAdsChanged);
            EventBus<FishCollectionChangedEvent>.Unsubscribe(OnFishCollectionChanged);
            EventBus<KoiExpChangedEvent>.Unsubscribe(OnKoiExpChanged);
            EventBus<KoiUpgradedEvent>.Unsubscribe(OnKoiUpgraded);
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            EventBus<ProfileChangedEvent>.Unsubscribe(OnProfileChanged);
            EventBus<HeartsChangedEvent>.Unsubscribe(OnHeartsChanged);
            EventBus<ChapterOfferChangedEvent>.Unsubscribe(OnChapterOfferChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            CarpFlow.RemoteConfig.Remote.Changed -= OnRemoteConfigChanged;
        }

        private void OnRemoteConfigChanged()
        {
            if (Application.isPlaying && IsVisible)
            {
                Refresh();
                mapTabView?.Refresh();
            }
        }

        private void OnLanguageChanged(string _) => Refresh();

        protected override void OnShow()
        {
            base.OnShow();
            var themeSvc = Services.Get<ThemeService>();
            if (ambientPetalFx != null) themeSvc?.RegisterAmbientPetalFx(ambientPetalFx);
            themeSvc?.SetHomeVisible(true);
            _hideBoardTween?.Kill();
            _hideBoardTween = null;

            var ctrl = Services.Get<GameController>();
            if (ctrl != null)
            {
                if (ctrl.State == GameState.Idle)
                {
                    ctrl.SetBoardVisualsActive(false);
                }
                else
                {
                    ctrl.ClearBoard();
                    _hideBoardTween = DOVirtual.DelayedCall(0.22f, () =>
                    {
                        _hideBoardTween = null;
                        if (IsVisible && ctrl != null && ctrl.State == GameState.Idle)
                        {
                            ctrl.SetBoardVisualsActive(false);
                        }
                    }).SetUpdate(true);
                }
            }
            Time.timeScale = 1f;
            if (tabBar != null)
            {
                tabBar.SelectTab("Home", instant: true);
            }
            else
            {
                SwitchTab(HomeTab.Home);
            }
            Refresh();
            PlayPendingFeatureUnlockCelebrations();
            bool promptingMandatoryName = TryPromptMandatoryInitialNameSetup();
            if (!promptingMandatoryName)
                TryPromptStarterPackOffer();
        }

        protected override void OnHide()
        {
            ResetHomeCheatTap();
            StopWaterDrag();
            KillWinStreakTweens(resetTransform: true);
            KillFtueLockTweens();
            _hideBoardTween?.Kill();
            _hideBoardTween = null;
            _zenPond3D?.SetRenderingActive(false);
            Services.Get<ThemeService>()?.SetHomeVisible(false);
            Services.Get<GameController>()?.SetBoardVisualsActive(true);
            base.OnHide();
        }

        public void Refresh()
        {
            var progress = Services.Get<ProgressService>();
            int currentLevel = progress != null ? progress.CurrentLevel : 1;

            RefreshFeatureLocks(currentLevel);

            if (levelLabel != null && (nodeTexts == null || nodeTexts.Length == 0))
            {
                levelLabel.text = $"{currentLevel}";
            }

            UpdateLevelTree(currentLevel);

            bool dailyUnlocked = IsFeatureUnlocked(FeatureId.DailyTask, currentLevel);
            var daily = Services.Get<DailyTaskService>();
            if (dailyTaskBadge != null)
            {
                dailyTaskBadge.SetActive(dailyUnlocked && daily != null && daily.HasClaimable);
            }

            bool spinUnlocked = IsFeatureUnlocked(FeatureId.LuckySpin, currentLevel);
            var spin = Services.Get<LuckySpinService>();
            if (spinBadge != null)
            {
                spinBadge.SetActive(spinUnlocked && spin != null && spin.HasActionable);
            }

            bool koiDexUnlocked = IsFeatureUnlocked(FeatureId.KoiDex, currentLevel);
            var fishSvc = Services.Get<FishCollectionService>();
            if (fishCollectionBadge != null)
            {
                fishCollectionBadge.SetActive(koiDexUnlocked && fishSvc != null && fishSvc.HasAnyClaimable());
            }

            var ads = Services.Get<AdService>();
            if (noAdsButton != null && ads != null)
            {
                noAdsButton.gameObject.SetActive(!ads.NoAds);
            }

            var shopSvc = Services.Get<ShopService>();
            if (starterPackButton != null && shopSvc != null)
            {
                starterPackButton.gameObject.SetActive(!shopSvc.StarterPackPurchased);
            }
            if (dragonPassButton != null)
            {
                var passBadge = dragonPassButton.transform.Find("Orb/Badge")?.gameObject;
                if (passBadge != null) passBadge.SetActive(shopSvc != null && shopSvc.CanClaimPass);
            }

            RefreshTabBadges();
            RefreshZenPondSwimmers();
            RefreshThemeToggleVisual();
            RefreshV4LobbyHeader(currentLevel, daily);
            RefreshLimitedPackWidgets();
            feedModeController?.Refresh();
        }

        private void OnChapterOfferChanged(ChapterOfferChangedEvent _) => RefreshLimitedPackWidgets();

        private void RefreshLimitedPackWidgets()
        {
            if (limitedPackWidgets != null && limitedPackWidgets.Length > 0)
            {
                for (int i = 0; i < limitedPackWidgets.Length; i++)
                    limitedPackWidgets[i]?.Refresh();
            }
            else
            {
                var found = GetComponentsInChildren<HomeLimitedPackWidget>(true);
                if (found != null && found.Length > 0)
                {
                    limitedPackWidgets = found;
                    for (int i = 0; i < found.Length; i++)
                        found[i]?.Refresh();
                }
                else
                {
                    limitedPackWidget?.Refresh();
                }
            }

            if (homeContent != null && homeContent.transform.Find("RightSideBadges") is RectTransform rightBadges)
                LayoutRebuilder.MarkLayoutForRebuild(rightBadges);
        }

        private void RefreshV4LobbyHeader(int currentLevel, DailyTaskService daily)
        {
            var loc = LocalizationManager.Instance;
            if (playerAvatarImage != null && avatarSprites != null && avatarSprites.Length > 0)
            {
                int idx = Mathf.Clamp(PlayerProfileStore.AvatarIndex, 0, avatarSprites.Length - 1);
                playerAvatarImage.sprite = avatarSprites[idx];
            }
            if (playerAvatarFrameImage != null && avatarFrameSprites != null && avatarFrameSprites.Length > 0)
            {
                int fIdx = Mathf.Clamp(PlayerProfileStore.FrameIndex, 0, avatarFrameSprites.Length - 1);
                if (avatarFrameSprites[fIdx] != null) playerAvatarFrameImage.sprite = avatarFrameSprites[fIdx];
            }
            if (playerLevelText != null)
            {
                playerLevelText.text = loc != null
                    ? loc.GetWithFallback("ui.common.lv_short", $"Lv.{currentLevel}", currentLevel)
                    : $"Lv.{currentLevel}";
                loc?.ApplyFontAndMaterial(playerLevelText);
            }
            RefreshHeartsDisplay();

            if (daily != null)
            {
                int streak = daily.WinStreak;
                int cycleProgress = daily.StreakProgressInCurrentCycle;
                int cycleTarget = Mathf.Max(1, daily.StreakWinsPerChest);
                int nextGems = daily.NextStreakChestGems;
                bool canClaim = daily.CanClaimWinStreakChest;

                if (winStreakFill != null)
                {
                    _streakFillTween?.Kill();
                    _streakFillTween = null;
                    winStreakFill.fillAmount = Mathf.Clamp01((float)cycleProgress / cycleTarget);
                }
                if (winStreakText != null) winStreakText.text = $"{cycleProgress} / {cycleTarget}";
                if (streakBadgeLabel != null)
                {
                    streakBadgeLabel.text = loc != null
                        ? loc.GetWithFallback("ui.home.streak_count", $"Streak {streak}", streak)
                        : $"Streak {streak}";
                    loc?.ApplyFontAndMaterial(streakBadgeLabel);
                }
                if (streakBadgeButton != null)
                {
                    var badgeObj = streakBadgeButton.transform.Find("Orb/Badge")?.gameObject;
                    if (badgeObj != null) badgeObj.SetActive(canClaim);
                }

                EnsureWinStreakChestRewardLabel();
                if (_winStreakChestRewardLabel != null)
                {
                    _winStreakChestRewardLabel.text = $"+{nextGems}";
                    LocalizationManager.Instance?.ApplyFontAndMaterial(_winStreakChestRewardLabel, true);
                }
                UpdateWinStreakChestAnimation(canClaim);
            }

            if (levelDifficultyPillText != null || levelDifficultyPillBg != null)
            {
                var def = Services.Get<ProgressService>()?.CurrentDefinition ?? GameServices.Config?.levels?.Get(currentLevel);
                var diff = def != null ? def.difficulty : LevelDifficulty.Normal;
                string diffName = diff == LevelDifficulty.SuperHard
                    ? (loc != null ? loc.GetWithFallback("ui.difficulty.super_hard", "SUPER HARD") : "SUPER HARD")
                    : (diff == LevelDifficulty.Hard
                        ? (loc != null ? loc.GetWithFallback("HARD", "HARD") : "HARD")
                        : (loc != null ? loc.GetWithFallback("ui.difficulty.normal", "NORMAL") : "NORMAL"));
                if (levelDifficultyPillText != null)
                {
                    levelDifficultyPillText.text = loc != null
                        ? loc.GetWithFallback("ui.home.lv_diff_fmt", $"Lv.{currentLevel} - {diffName}", currentLevel, diffName)
                        : $"Lv.{currentLevel} - {diffName}";
                    loc?.ApplyFontAndMaterial(levelDifficultyPillText);
                }
                if (levelDifficultyPillBg != null)
                {
                    Sprite targetPill = diff == LevelDifficulty.SuperHard
                        ? pillSuperHardSprite
                        : (diff == LevelDifficulty.Hard ? pillHardSprite : pillNormalSprite);
                    if (targetPill != null) levelDifficultyPillBg.sprite = targetPill;
                }
            }

            mapTabView?.Refresh();
            koiSanctuaryTabView?.Refresh();
            dragonLeagueTabView?.Refresh();
        }

        private void OnHeartsChanged(HeartsChangedEvent _) => RefreshHeartsDisplay();

        private void RefreshHeartsDisplay()
            => CurrencyView.ApplyHeartCountLabel(heartsText, heartsTimerText, ref _defaultHeartMat, ref _defaultHeartFontSize, ref _heartStyleCaptured);

        private void Update()
        {
            UpdateZenPond(Time.unscaledDeltaTime);

            // Cheap periodic sync: catches claims made from popups, chest ads, day rollover, etc.
            _badgeTimer -= Time.unscaledDeltaTime;
            if (_badgeTimer > 0f) return;
            _badgeTimer = 0.5f;
            RefreshTabBadges();
            RefreshHeartsDisplay();
        }

        private void EnsureZenPondSwimmersBound()
        {
            if (zenPondContainer == null || _zenSwimmers.Count > 0) return;

            if (zenSwimmerSlots == null || zenSwimmerSlots.Length == 0)
            {
                zenSwimmerSlots = zenPondContainer.GetComponentsInChildren<FishVisualUI>(true);
            }

            var uiShader = Shader.Find("CarpFlow/UI/KoiTintUI");
            Material baseMat = uiShader != null ? new Material(uiShader) : null;

            Rect pondRect = zenPondContainer.rect;
            float padX = Mathf.Min(42f, pondRect.width * 0.12f);
            float padY = Mathf.Min(36f, pondRect.height * 0.10f);
            float minX = pondRect.xMin + padX;
            float maxX = pondRect.xMax - padX;
            float minY = pondRect.yMin + padY;
            float maxY = pondRect.yMax - padY;
            if (maxX <= minX) { minX = pondRect.center.x - 40f; maxX = pondRect.center.x + 40f; }
            if (maxY <= minY) { minY = pondRect.center.y - 40f; maxY = pondRect.center.y + 40f; }

            int slotCount = zenSwimmerSlots != null ? zenSwimmerSlots.Length : 0;
            if (slotCount > 0)
            {
                _zenPond3D = zenPondContainer.GetComponent<HomeZenPond3DStage>();
                if (_zenPond3D == null)
                    _zenPond3D = zenPondContainer.gameObject.AddComponent<HomeZenPond3DStage>();
                _zenPond3D.Initialize(zenPondContainer, slotCount);
            }
            bool using3D = _zenPond3D != null && _zenPond3D.IsReady;

            for (int idx = 0; idx < slotCount; idx++)
            {
                var vis = zenSwimmerSlots[idx];
                if (vis == null) continue;
                var rt = vis.GetComponent<RectTransform>();
                var img = vis.GetComponent<Image>();
                if (img != null)
                {
                    img.raycastTarget = false;
                    if (using3D)
                    {
                        img.enabled = false;
                    }
                    else if (baseMat != null && (img.material == null || img.material == img.defaultMaterial))
                    {
                        img.material = new Material(baseMat);
                    }
                }

                vis.RotationAngle = 0f;
                vis.IsAnimated = !using3D;
                vis.AnimFps = 22f;
                if (!using3D) vis.RandomizeAnimPhase();

                // Spread swimmers across the full pond rectangle instead of an inner ring
                float angle = idx * (Mathf.PI * 2f / Mathf.Max(1, slotCount)) + 0.35f;
                float u = 0.5f + 0.42f * Mathf.Cos(angle);
                float v = 0.5f + 0.42f * Mathf.Sin(angle * 1.3f);
                Vector2 startPos = new Vector2(Mathf.Lerp(minX, maxX, u), Mathf.Lerp(minY, maxY, v));
                float cruiseSpeed = 32f + (idx % 3) * 6f;
                Vector2 startVel = new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)) * cruiseSpeed;
                float startHeading = Mathf.Atan2(startVel.y, startVel.x) * Mathf.Rad2Deg;
                Vector2 startFwd = startVel.normalized;
                if (rt != null)
                {
                    rt.anchoredPosition = startPos;
                    rt.localRotation = Quaternion.Euler(0f, 0f, startHeading);
                }

                _zenSwimmers.Add(new ZenSwimmer
                {
                    fishId = -1,
                    rt = rt,
                    visual = vis,
                    pos = startPos,
                    vel = startVel,
                    phase = idx * 1.37f,
                    speed = cruiseSpeed,
                    baseScale = 1f,
                    level = 1,
                    roamTarget = PickFreeRoamTarget(idx, startPos, startFwd, minX, maxX, minY, maxY),
                    roamTimer = UnityEngine.Random.Range(3.5f, 7.5f),
                    speedModPhase = idx * 1.91f,
                    headingDeg = startHeading,
                    angularVel = 0f,
                    currentSpeed = cruiseSpeed,
                    lockedFoodId = -1,
                    wasChasingFood = false
                });
            }

            if (baseMat != null)
            {
                if (Application.isPlaying) Destroy(baseMat);
                else DestroyImmediate(baseMat);
            }
        }

        private void RefreshZenPondSwimmers()
        {
            var fishSvc = Services.Get<FishCollectionService>();
            var cfg = GameServices.Config;
            if (fishSvc == null || cfg == null || cfg.fishCollection == null || zenPondContainer == null) return;

            EnsureZenPondSwimmersBound();

            // Chỉ hiển thị các cá đã được người chơi Triệu hồi (tối đa 7 cá)
            int maxSummoned = FishCollectionService.MaxSummonedFish;
            var chosen = new List<CarpFlow.Data.FishDefinition>(maxSummoned);
            int total = fishSvc.TotalCount;
            for (int i = 0; i < total && chosen.Count < maxSummoned; i++)
            {
                var def = fishSvc.GetFishByIndex(i);
                if (def != null && fishSvc.IsSummoned(def.id))
                {
                    chosen.Add(def);
                }
            }

            var feedSvc = Services.Get<KoiFeedService>();
            var foodCfg = feedSvc?.Config;
            int targetCount = Mathf.Clamp(chosen.Count, 0, maxSummoned);
            for (int i = 0; i < _zenSwimmers.Count; i++)
            {
                var s = _zenSwimmers[i];
                bool active = i < targetCount;
                s.fishId = active ? chosen[i].id : -1;
                if (s.rt != null) s.rt.gameObject.SetActive(active);
                if (active && s.visual != null)
                {
                    var def = chosen[i];
                    s.visual.Setup(def, cfg.palette, false, cfg.fishCollection.defaultFishSprite, cfg.fishCollection.swimFrames);
                    s.visual.SetAlpha(0.88f);

                    int lv = (!def.IsRainbow && feedSvc != null) ? feedSvc.GetFishLevel(def.id) : 1;
                    int exp = (!def.IsRainbow && feedSvc != null) ? feedSvc.GetFishExp(def.id) : 0;
                    int expReq = (!def.IsRainbow && feedSvc != null) ? feedSvc.GetFishExpRequired(def.id) : 0;
                    bool isMax = !def.IsRainbow && feedSvc != null && feedSvc.IsFishMaxLevel(def.id);
                    s.level = lv;
                    s.baseScale = def.IsRainbow ? 1.35f : KoiLevelTierVisuals.GetPondScale(lv, exp, expReq, isMax, foodCfg);

                    if (def.IsRainbow)
                        s.visual.ResetLevelTier();
                    else
                        s.visual.ApplyLevelTier(lv, foodCfg, isMax);

                    if (s.rt != null)
                    {
                        if (!DOTween.IsTweening(s.rt))
                            s.rt.localScale = Vector3.one * s.baseScale;

                        var legacyAura = s.rt.Find("TierAura");
                        if (legacyAura != null)
                        {
                            if (Application.isPlaying) Destroy(legacyAura.gameObject);
                            else DestroyImmediate(legacyAura.gameObject);
                        }
                        var legacyRing = s.rt.Find("TierHaloRing");
                        if (legacyRing != null)
                        {
                            if (Application.isPlaying) Destroy(legacyRing.gameObject);
                            else DestroyImmediate(legacyRing.gameObject);
                        }
                    }
                }
                else
                {
                    s.level = 1;
                    s.baseScale = 1f;
                }
                _zenSwimmers[i] = s;
                _zenPond3D?.ConfigureSlot(i, active, active ? chosen[i] : null, cfg.palette);
            }
        }

        public void NotifyZenKoiChomp(int fishId) => _zenPond3D?.TriggerChomp(fishId);

        private void StopWaterDrag()
        {
            if (!_wasZenDragging) return;
            _wasZenDragging = false;
            _hasLastZenAngle = false;
            _zenAccumSwipeAngle = 0f;
            _zenReverseAccumDeg = 0f;
            _zenSwipeTickStep = 0;
            Services.Get<GameController>()?.Pond?.EndSwipeTrail();
        }

        private void GetZenPondGeometry(GameController ctrl, out Vector2 center, out float rx, out float ry)
        {
            if (ctrl != null && ctrl.Layout != null)
            {
                center = ctrl.Layout.pondCenter;
                rx = Mathf.Max(0.1f, ctrl.Layout.ringRadius.x);
                ry = Mathf.Max(0.1f, ctrl.Layout.ringRadius.y);
                return;
            }

            center = _homeBgRect != null ? (Vector2)_homeBgRect.position : Vector2.zero;
            rx = 2.35f;
            ry = 2.35f;
        }

        private bool IsPointerOverBlockingUI(Vector2 screenPos)
        {
            if (Router != null && Router.AnyPopupOpen()) return true;
            var es = EventSystem.current;
            if (es == null) return false;

            if (_waterPointerEvent == null) _waterPointerEvent = new PointerEventData(es);
            _waterPointerEvent.position = screenPos;
            _waterRaycastResults.Clear();
            es.RaycastAll(_waterPointerEvent, _waterRaycastResults);

            for (int i = 0; i < _waterRaycastResults.Count; i++)
            {
                var hitGo = _waterRaycastResults[i].gameObject;
                if (hitGo != null && (_homeBgRect == null || hitGo != _homeBgRect.gameObject))
                    return true;
            }
            return false;
        }

        private bool TryGetWaterWorldPoint(Vector2 screenPos, GameController ctrl, out Vector2 worldPos)
        {
            if (_parentCanvas == null) _parentCanvas = GetComponentInParent<Canvas>(true);
            Camera uiCam = _parentCanvas != null && _parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _parentCanvas.worldCamera
                : null;

            if (_homeBgRect != null &&
                RectTransformUtility.ScreenPointToWorldPointInRectangle(_homeBgRect, screenPos, uiCam, out Vector3 worldPt))
            {
                worldPos = worldPt;
                return true;
            }

            var cam = ctrl != null && ctrl.WorldCamera != null ? ctrl.WorldCamera : Camera.main;
            if (cam != null)
            {
                worldPos = cam.ScreenToWorldPoint(screenPos);
                return true;
            }

            worldPos = default;
            return false;
        }

        private void UpdateZenPond(float dt)
        {
            if (!IsVisible || _currentTab != HomeTab.Home)
            {
                _zenPond3D?.SetRenderingActive(false);
                StopWaterDrag();
                return;
            }
            _zenPond3D?.SetRenderingActive(true);

            var ctrl = Services.Get<GameController>();
            var pond = ctrl?.Pond;
            if (_parentCanvas == null) _parentCanvas = GetComponentInParent<Canvas>(true);
            Camera uiCam = _parentCanvas != null && _parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                ? _parentCanvas.worldCamera
                : null;

            if (Router != null && Router.AnyPopupOpen())
            {
                StopWaterDrag();
            }
            else if (Input.GetMouseButtonDown(0))
            {
                Vector2 downScreenPos = Input.mousePosition;
                if (!IsPointerOverBlockingUI(downScreenPos))
                {
                    _wasZenDragging = true;
                    _lastZenDragScreenPos = downScreenPos;
                    _zenAccumSwipeAngle = 0f;
                    _zenReverseAccumDeg = 0f;
                    _zenSwipeTickStep = 0;
                    _hasLastZenAngle = false;

                    if (TryGetWaterWorldPoint(downScreenPos, ctrl, out Vector2 worldPos))
                    {
                        pond?.AddTapRipple(worldPos);
                        pond?.AddSwipeTrailPoint(worldPos, isNewStroke: true);
                        GetZenPondGeometry(ctrl, out Vector2 pondCenter, out _, out _);
                        _lastZenWorldPos = worldPos;
                        _lastZenPointerAngle = Mathf.Repeat(
                            Mathf.Atan2(worldPos.y - pondCenter.y, worldPos.x - pondCenter.x) * Mathf.Rad2Deg,
                            360f);
                        _hasLastZenAngle = true;
                    }
                    if (feedModeController == null || !feedModeController.IsFeedMode)
                    {
                        Services.Get<IFeedbackService>()?.Play(
                            FeedbackId.SFX_META_ZEN_POND_TOUCH,
                            FeedbackContext.WithStep(UnityEngine.Random.Range(0, 5)));
                    }

                    if (zenPondContainer != null &&
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(zenPondContainer, downScreenPos, uiCam, out Vector2 localPt))
                    {
                        _attractTarget = localPt;
                        _attractTimer = 1.8f;
                    }
                }
            }
            else if (Input.GetMouseButton(0) && _wasZenDragging)
            {
                Vector2 currScreenPos = Input.mousePosition;
                Vector2 delta = currScreenPos - _lastZenDragScreenPos;
                if (delta.sqrMagnitude > 0.05f)
                {
                    _lastZenDragScreenPos = currScreenPos;
                    if (TryGetWaterWorldPoint(currScreenPos, ctrl, out Vector2 worldPos))
                    {
                        pond?.AddSwipeTrailPoint(worldPos, isNewStroke: !_hasLastZenAngle);
                        GetZenPondGeometry(ctrl, out Vector2 pondCenter, out float pondRx, out float pondRy);
                        float currAngle = Mathf.Repeat(
                            Mathf.Atan2(worldPos.y - pondCenter.y, worldPos.x - pondCenter.x) * Mathf.Rad2Deg,
                            360f);

                        if (_hasLastZenAngle)
                        {
                            float signedSwipeDeg = RippleSwipeModifier.ComputeSignedSwipeDeg(
                                worldPos, _lastZenWorldPos, pondCenter, pondRx, pondRy, currAngle, _lastZenPointerAngle);

                            float reverseThreshold = pond != null ? pond.ReverseSwipeThreshold : 8f;
                            if ((pond == null || pond.AllowSwipeReverseDirection) &&
                                RippleSwipeModifier.TryAccumulateSwipeReverse(
                                    signedSwipeDeg,
                                    reverseThreshold,
                                    _zenSwimDir,
                                    ref _zenReverseAccumDeg,
                                    out int newDir))
                            {
                                _zenSwimDir = newDir;
                                _zenSwipeTickStep = 0;
                                Services.Get<IFeedbackService>()?.Play(
                                    FeedbackId.SFX_CORE_POND_REVERSE,
                                    FeedbackContext.WithDirection(newDir));
                            }

                            RippleSwipeModifier.TryAccumulateSwipeTick(
                                signedSwipeDeg,
                                delta,
                                ref _zenAccumSwipeAngle,
                                ref _zenSwipeTickStep);
                        }

                        _lastZenPointerAngle = currAngle;
                        _lastZenWorldPos = worldPos;
                        _hasLastZenAngle = true;
                    }
                }

                if (zenPondContainer != null &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(zenPondContainer, currScreenPos, uiCam, out Vector2 localPt))
                {
                    _attractTarget = localPt;
                    _attractTimer = 1.8f;
                }
            }
            else if (!Input.GetMouseButton(0))
            {
                StopWaterDrag();
            }

            if (zenPondContainer == null || _zenSwimmers.Count == 0) return;

            float safeDt = Mathf.Min(dt, 0.05f);
            if (safeDt <= 0.0001f) return;

            Rect pondRect = zenPondContainer.rect;
            if (_attractTimer > 0f) _attractTimer -= safeDt;

            float padX = Mathf.Min(42f, pondRect.width * 0.12f);
            float padY = Mathf.Min(36f, pondRect.height * 0.10f);
            float minX = pondRect.xMin + padX;
            float maxX = pondRect.xMax - padX;
            float minY = pondRect.yMin + padY;
            float maxY = pondRect.yMax - padY;
            if (maxX <= minX) { minX = pondRect.center.x - 40f; maxX = pondRect.center.x + 40f; }
            if (maxY <= minY) { minY = pondRect.center.y - 40f; maxY = pondRect.center.y + 40f; }

            const float wallMargin = 78f;

            for (int i = 0; i < _zenSwimmers.Count; i++)
            {
                var s = _zenSwimmers[i];
                if (s.rt == null || !s.rt.gameObject.activeSelf) continue;

                float headRadPrev = s.headingDeg * Mathf.Deg2Rad;
                Vector2 curForward = new Vector2(Mathf.Cos(headRadPrev), Mathf.Sin(headRadPrev));

                Vector2 foodTargetPos = default;
                bool chasingFood = feedModeController != null &&
                                   feedModeController.TryGetNearestFoodTargetForFish(s.pos, curForward, s.fishId, ref s.lockedFoodId, out foodTargetPos);
                if (!chasingFood) s.lockedFoodId = -1;

                bool justStoppedChasing = s.wasChasingFood && !chasingFood;
                s.wasChasingFood = chasingFood;

                Vector2 desiredTarget;
                if (chasingFood)
                {
                    desiredTarget = foodTargetPos;
                }
                else if (_attractTimer > 0f)
                {
                    float spreadAngle = s.phase + i * 1.1f;
                    desiredTarget = _attractTarget + new Vector2(Mathf.Cos(spreadAngle), Mathf.Sin(spreadAngle)) * 48f;
                }
                else
                {
                    s.roamTimer -= safeDt;
                    if (justStoppedChasing || s.roamTimer <= 0f || (s.roamTarget - s.pos).sqrMagnitude < 95f * 95f)
                    {
                        s.roamTarget = PickFreeRoamTarget(i, s.pos, curForward, minX, maxX, minY, maxY);
                        s.roamTimer = UnityEngine.Random.Range(4.5f, 8.5f);
                    }
                    desiredTarget = s.roamTarget;
                }

                desiredTarget.x = Mathf.Clamp(desiredTarget.x, minX, maxX);
                desiredTarget.y = Mathf.Clamp(desiredTarget.y, minY, maxY);

                Vector2 toTarget = desiredTarget - s.pos;
                float dist = toTarget.magnitude;
                Vector2 desiredDir = dist > 1f ? (toTarget / dist) : curForward;

                // Soft boundary cushion curves swimmers gently inward before hitting walls
                if (!chasingFood)
                {
                    Vector2 wallPush = Vector2.zero;
                    if (s.pos.x < minX + wallMargin)
                    {
                        float t = Mathf.Clamp01((minX + wallMargin - s.pos.x) / wallMargin);
                        wallPush.x += t * t;
                    }
                    else if (s.pos.x > maxX - wallMargin)
                    {
                        float t = Mathf.Clamp01((s.pos.x - (maxX - wallMargin)) / wallMargin);
                        wallPush.x -= t * t;
                    }
                    if (s.pos.y < minY + wallMargin)
                    {
                        float t = Mathf.Clamp01((minY + wallMargin - s.pos.y) / wallMargin);
                        wallPush.y += t * t;
                    }
                    else if (s.pos.y > maxY - wallMargin)
                    {
                        float t = Mathf.Clamp01((s.pos.y - (maxY - wallMargin)) / wallMargin);
                        wallPush.y -= t * t;
                    }
                    if (wallPush.sqrMagnitude > 0.0001f)
                        desiredDir = (desiredDir + wallPush * 1.35f).normalized;
                }

                // Soft cubic-falloff separation + gentle forward lateral dodge keeps 3D koi from crossing
                Vector2 sepVec = Vector2.zero;
                float sepRadius = 140f + 28f * s.baseScale;
                float sepRadiusSq = sepRadius * sepRadius;
                for (int j = 0; j < _zenSwimmers.Count; j++)
                {
                    if (j == i) continue;
                    var other = _zenSwimmers[j];
                    if (other.rt == null || !other.rt.gameObject.activeSelf) continue;
                    Vector2 away = s.pos - other.pos;
                    float dSq = away.sqrMagnitude;
                    if (dSq > 1f && dSq < sepRadiusSq)
                    {
                        float d = Mathf.Sqrt(dSq);
                        Vector2 awayDir = away / d;
                        float w = 1f - d / sepRadius;
                        sepVec += awayDir * (w * w);
                        float aheadDot = Vector2.Dot(curForward, -awayDir);
                        if (aheadDot > 0.35f)
                        {
                            float aheadBlend = Mathf.SmoothStep(0.35f, 0.80f, aheadDot);
                            Vector2 side = new Vector2(-curForward.y, curForward.x);
                            float sideDot = Vector2.Dot(side, awayDir);
                            float sideSign = Mathf.Abs(sideDot) > 0.12f
                                ? Mathf.Sign(sideDot)
                                : (i < j ? 1f : -1f);
                            sepVec += side * (sideSign * w * aheadBlend * 0.55f);
                        }
                    }
                }
                if (sepVec.sqrMagnitude > 0.0001f)
                {
                    float sepWeight = chasingFood ? 0.52f : 0.85f;
                    desiredDir = (desiredDir + sepVec * sepWeight).normalized;
                }

                float desiredAngle = Mathf.Atan2(desiredDir.y, desiredDir.x) * Mathf.Rad2Deg;
                if (!chasingFood && _attractTimer <= 0f)
                {
                    // Gentle organic S-curve tail/body meander while cruising
                    float tMeander = Time.unscaledTime;
                    desiredAngle += Mathf.Sin(tMeander * 0.65f + s.speedModPhase) * 16f
                                  + Mathf.Sin(tMeander * 1.35f + s.phase) * 6f;
                }

                float deltaAngle = Mathf.DeltaAngle(s.headingDeg, desiredAngle);
                if (chasingFood && dist < 34f)
                {
                    deltaAngle *= Mathf.Clamp01(dist / 34f);
                }
                float maxTurnDeg = chasingFood ? 115f : (_attractTimer > 0f ? 95f : 56f);
                float steerGain = chasingFood ? 2.4f : (_attractTimer > 0f ? 2.2f : 1.7f);
                float targetAngVel = Mathf.Clamp(deltaAngle * steerGain, -maxTurnDeg, maxTurnDeg);
                float angLerp = 1f - Mathf.Exp(-(chasingFood ? 4.2f : 4.0f) * safeDt);
                s.angularVel = Mathf.Lerp(s.angularVel, targetAngVel, angLerp);
                s.headingDeg = Mathf.Repeat(s.headingDeg + s.angularVel * safeDt, 360f);

                float targetSpeed;
                if (chasingFood)
                {
                    targetSpeed = dist < 85f ? s.speed * 1.55f : s.speed * 2.0f;
                }
                else if (_attractTimer > 0f)
                {
                    targetSpeed = s.speed * 1.45f;
                }
                else
                {
                    float glideFactor = 0.82f + 0.22f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 0.65f + s.speedModPhase));
                    targetSpeed = s.speed * glideFactor;
                }

                float turnEase = Mathf.Lerp(1f, 0.62f, Mathf.Clamp01(Mathf.Abs(deltaAngle) / 110f));
                float speedLerp = 1f - Mathf.Exp(-3.2f * safeDt);
                if (s.currentSpeed < 1f) s.currentSpeed = s.speed;
                s.currentSpeed = Mathf.Lerp(s.currentSpeed, targetSpeed * turnEase, speedLerp);

                float headRad = s.headingDeg * Mathf.Deg2Rad;
                Vector2 forward = new Vector2(Mathf.Cos(headRad), Mathf.Sin(headRad));
                s.vel = forward * s.currentSpeed;
                s.pos += s.vel * safeDt;
                s.pos.x = Mathf.Clamp(s.pos.x, minX, maxX);
                s.pos.y = Mathf.Clamp(s.pos.y, minY, maxY);
                s.rt.anchoredPosition = s.pos;
                s.rt.localRotation = Quaternion.Euler(0f, 0f, s.headingDeg);

                if (s.visual != null && (_zenPond3D == null || !_zenPond3D.IsReady))
                {
                    s.visual.AnimFps = Mathf.Lerp(20f, 36f, Mathf.Clamp01((s.currentSpeed - 24f) / 65f));
                }
                _zenPond3D?.UpdateSwimmer(
                    i,
                    pondRect,
                    s.pos,
                    s.headingDeg,
                    s.angularVel,
                    s.currentSpeed,
                    s.speed,
                    s.rt.localScale.x,
                    chasingFood || _attractTimer > 0f,
                    safeDt);
                _zenSwimmers[i] = s;
            }

            _zenPond3D?.Resolve3DCollisions(pondRect, safeDt);

            for (int i = 0; i < _zenSwimmers.Count; i++)
            {
                var s = _zenSwimmers[i];
                if (s.rt == null || !s.rt.gameObject.activeSelf) continue;

                if (_zenPond3D != null && _zenPond3D.TryGetResolvedUiPos(i, pondRect, out Vector2 resolvedPos))
                {
                    resolvedPos.x = Mathf.Clamp(resolvedPos.x, minX, maxX);
                    resolvedPos.y = Mathf.Clamp(resolvedPos.y, minY, maxY);
                    s.pos = resolvedPos;
                    s.rt.anchoredPosition = s.pos;
                    _zenPond3D.SetClampedUiPos(i, pondRect, resolvedPos);
                    _zenSwimmers[i] = s;
                }

                float headRad = s.headingDeg * Mathf.Deg2Rad;
                Vector2 forward = new Vector2(Mathf.Cos(headRad), Mathf.Sin(headRad));
                Vector2 headPos = s.pos + forward * (52f * Mathf.Clamp(s.baseScale, 1f, 2f));
                feedModeController?.CheckAndEatFoodAt(s.fishId, s.pos, headPos, s.rt, s.baseScale);
            }
        }

        private Vector2 PickFreeRoamTarget(int swimmerIndex, Vector2 currentPos, Vector2 forwardDir, float minX, float maxX, float minY, float maxY)
        {
            float spanX = Mathf.Max(40f, maxX - minX);
            float spanY = Mathf.Max(40f, maxY - minY);
            float insetX = spanX * 0.08f;
            float insetY = spanY * 0.08f;
            float loX = minX + insetX;
            float hiX = maxX - insetX;
            float loY = minY + insetY;
            float hiY = maxY - insetY;

            Vector2 best = new Vector2(UnityEngine.Random.Range(loX, hiX), UnityEngine.Random.Range(loY, hiY));
            float bestScore = float.NegativeInfinity;
            float desiredTravel = Mathf.Min(spanX, spanY) * 0.45f;

            for (int c = 0; c < 6; c++)
            {
                Vector2 cand = new Vector2(
                    UnityEngine.Random.Range(loX, hiX),
                    UnityEngine.Random.Range(loY, hiY));

                Vector2 delta = cand - currentPos;
                float travel = delta.magnitude;
                Vector2 dir = travel > 1f ? delta / travel : forwardDir;
                float forwardDot = Vector2.Dot(forwardDir, dir); // -1..+1 prefers natural forward curves

                float minPeerDist = float.MaxValue;
                for (int j = 0; j < _zenSwimmers.Count; j++)
                {
                    if (j == swimmerIndex) continue;
                    var peer = _zenSwimmers[j];
                    if (peer.rt == null || !peer.rt.gameObject.activeSelf) continue;
                    float dPos = Vector2.Distance(cand, peer.pos);
                    float dGoal = Vector2.Distance(cand, peer.roamTarget);
                    minPeerDist = Mathf.Min(minPeerDist, Mathf.Min(dPos, dGoal));
                }
                if (minPeerDist > 1e5f) minPeerDist = desiredTravel;

                float travelScore = Mathf.Min(travel, desiredTravel * 1.4f);
                float forwardScore = (forwardDot + 1f) * 55f;
                float score = minPeerDist + travelScore * 0.55f + forwardScore;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = cand;
                }
            }

            return best;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (zenPondContainer == null) return;
            Vector3[] corners = new Vector3[4];
            zenPondContainer.GetWorldCorners(corners);
            Gizmos.color = new Color(0.25f, 0.95f, 1f, 0.75f);
            for (int i = 0; i < 4; i++)
            {
                Gizmos.DrawLine(corners[i], corners[(i + 1) % 4]);
            }
        }
#endif

        /// <summary>Pushes the number of claimable rewards behind each tab to its "!" badge.</summary>
        private void RefreshTabBadges()
        {
            if (tabBar == null) return;

            int curLv = Services.Get<ProgressService>()?.CurrentLevel ?? 1;
            int home = 0;
            var daily = Services.Get<DailyTaskService>();
            if (daily != null)
            {
                if (IsFeatureUnlocked(FeatureId.DailyTask, curLv) && daily.HasClaimable)
                {
                    for (int i = 0; i < daily.Count; i++) if (daily.CanClaim(i)) home++;
                    for (int m = 0; m < daily.MilestoneCount; m++) if (daily.CanClaimMilestone(m)) home++;
                }
                if (daily.CanClaimWinStreakChest) home += daily.ClaimableStreakChestCount;
            }
            var spin = Services.Get<LuckySpinService>();
            if (IsFeatureUnlocked(FeatureId.LuckySpin, curLv) && spin != null && spin.HasActionable) home++;
            var fishSvc = Services.Get<FishCollectionService>();
            if (IsFeatureUnlocked(FeatureId.KoiDex, curLv) && fishSvc != null && fishSvc.HasAnyClaimable())
            {
                int total = fishSvc.TotalCount;
                for (int i = 0; i < total; i++)
                {
                    var def = fishSvc.GetFishByIndex(i);
                    if (def != null && fishSvc.CanClaim(def.id)) home++;
                }
            }

            int shop = 0;
            var shopSvc = Services.Get<ShopService>();
            if (shopSvc != null)
            {
                if (shopSvc.CanClaimGift) shop++;
                if (shopSvc.CanClaimPass) shop++;
                var chests = shopSvc.Catalog != null ? shopSvc.Catalog.chests : null;
                if (chests != null && chests.Length > 0) shop += shopSvc.ChestAdClaimsLeft(chests[0]);
            }

            tabBar.GetTab(HomeTab.Home.ToString())?.SetBadgeCount(home);
            tabBar.GetTab(HomeTab.Shop.ToString())?.SetBadgeCount(shop);
            tabBar.GetTab(HomeTab.Challenge.ToString())?.SetBadgeCount(0);
            int koiBadge = IsFeatureUnlocked(FeatureId.KoiDex, curLv) &&
                           ((fishSvc != null && fishSvc.HasAnyClaimable()) ||
                            (Services.Get<KoiFeedService>()?.GetReadyToUpgradeCount() ?? 0) > 0)
                ? 1 : 0;
            tabBar.GetTab("KoiDex")?.SetBadgeCount(koiBadge);
        }

        public void GetSummonedKoiIds(List<int> destination)
        {
            destination?.Clear();
            var fishSvc = Services.Get<FishCollectionService>();
            if (fishSvc == null || destination == null) return;
            int maxSummoned = FishCollectionService.MaxSummonedFish;
            int total = fishSvc.TotalCount;
            for (int i = 0; i < total && destination.Count < maxSummoned; i++)
            {
                var def = fishSvc.GetFishByIndex(i);
                if (def != null && fishSvc.IsSummoned(def.id))
                    destination.Add(def.id);
            }
        }

        public void AttractZenSwimmersToLocalPoint(Vector2 localPt)
        {
            _attractTarget = localPt;
            _attractTimer = 2.0f;
        }

        public void OpenShopTab(ShopTabId tab)
        {
            feedModeController?.SetFeedMode(false);
            SwitchTab("Shop");
            if (shopTabController == null) shopTabController = GetComponentInChildren<ShopTabController>(true);
            shopTabController?.SelectTab(tab, playSfx: false);
        }

        public void OpenCollectionTab(CollectionTabId tab)
        {
            feedModeController?.SetFeedMode(false);
            SwitchTab("KoiDex");
            if (collectionTabController == null) collectionTabController = GetComponentInChildren<CollectionTabController>(true);
            collectionTabController?.SelectTab(tab, playSfx: false);
        }

        public void OpenHomeFeedMode()
        {
            SwitchTab("Home");
            if (feedModeController == null) feedModeController = GetComponentInChildren<HomeFeedModeController>(true);
            feedModeController?.SetFeedMode(true);
        }

        private void OnTabBarChanged(TabBarItem tab)
        {
            if (tab == null) return;
            if (System.Enum.TryParse<HomeTab>(tab.TabId, true, out var parsed))
            {
                _currentTab = parsed;
            }
            Services.Get<ThemeService>()?.SetHomeVisible(IsVisible);
            if (_currentTab != HomeTab.Home)
            {
                ResetHomeCheatTap();
                StopWaterDrag();
                feedModeController?.ResolveAllPendingFoodAndClear();
            }
            if (_currentTab == HomeTab.Map) mapTabView?.Refresh();
            else if (_currentTab == HomeTab.KoiDex) koiSanctuaryTabView?.Refresh();
            else if (_currentTab == HomeTab.League) dragonLeagueTabView?.Refresh();
            else if (_currentTab == HomeTab.Home) RefreshZenPondSwimmers();
        }

        public void StartCurrentLevel() => OnPlayClicked();

        public void StartLevel(int levelNumber)
        {
            if (_isStartingAdventure) return;
            var eco = Services.Get<EconomyService>();
            if (eco != null && !eco.HasPlayableHeart)
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                CurrencyView.TryShowHeartRefillOrToast(Router, isOutOfHearts: true);
                return;
            }
            if (Application.isPlaying && !CarpFlow.RemoteConfig.Remote.IsReady && FirestoreCloudService.IsNetworkAvailable())
            {
                _ = StartAdventureLevelAfterRemoteSyncAsync(levelNumber);
                return;
            }
            LaunchAdventureLevelImmediate(levelNumber);
        }

        private async System.Threading.Tasks.Task StartAdventureLevelAfterRemoteSyncAsync(int levelNumber)
        {
            _isStartingAdventure = true;
            try
            {
                var refreshTask = CarpFlow.RemoteConfig.Remote.RefreshAsync(force: false);
                await System.Threading.Tasks.Task.WhenAny(refreshTask, System.Threading.Tasks.Task.Delay(2000));
                if (this == null || !isActiveAndEnabled) return;
                var eco = Services.Get<EconomyService>();
                if (eco != null && !eco.HasPlayableHeart)
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                    CurrencyView.TryShowHeartRefillOrToast(Router, isOutOfHearts: true);
                    return;
                }
                LaunchAdventureLevelImmediate(levelNumber);
            }
            finally
            {
                _isStartingAdventure = false;
            }
        }

        private void LaunchAdventureLevelImmediate(int levelNumber)
        {
            var curveSvc = Services.Get<LevelCurveService>();
            var def = curveSvc != null ? curveSvc.Get(levelNumber) : GameServices.Config?.levels?.Get(levelNumber);
            var ctrl = Services.Get<Gameplay.GameController>();
            if (ctrl != null && def != null)
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_PLAY_START);
                Hide();
                ctrl.StartLevel(def);
                Router.Show<GameHUD>();
            }
        }

        private bool CanSelectTabItem(TabBarItem tab)
        {
            if (tab != null && string.Equals(tab.TabId, "League", System.StringComparison.OrdinalIgnoreCase))
            {
                if (!FirestoreCloudService.IsNetworkAvailable())
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                    if (Application.isPlaying && tab.transform is RectTransform rt)
                    {
                        rt.DOKill();
                        rt.localScale = Vector3.one;
                        rt.DOPunchScale(Vector3.one * 0.08f, 0.24f, 6, 0.7f).SetUpdate(true);
                    }
                    Toast.Show("ui.common.internet_required_league");
                    return false;
                }
                if (Application.isPlaying)
                {
                    _ = Services.Get<FirestoreCloudService>()?.RetryConnectIfNeededSafeAsync();
                }
            }
            return true;
        }

        public void OpenChallengeMap()
        {
            if (!IsFeatureUnlocked(FeatureId.Map))
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                ShowFeatureLockedToast(FeatureId.Map);
                return;
            }
            if (!IsFeatureUnlocked(FeatureId.League))
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                ShowFeatureLockedToast(FeatureId.League, autoHide: true, customNameKey: "ui.ftue.name.challenge");
                return;
            }
            if (!FirestoreCloudService.IsNetworkAvailable())
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                Toast.Show("ui.common.internet_required_challenge");
                return;
            }
            if (Application.isPlaying)
            {
                _ = Services.Get<FirestoreCloudService>()?.RetryConnectIfNeededSafeAsync();
                _ = CarpFlow.RemoteConfig.Remote.RefreshAsync();
            }
            SwitchTab("Map");
            mapTabView?.SetMode(true);
        }

        public void StartChallengeStage(int stage)
        {
            if (_isStartingChallenge) return;
            if (!TryValidateChallengeEntry(stage, out var progress))
                return;

            if (Application.isPlaying && !CarpFlow.RemoteConfig.Remote.IsReady)
            {
                _ = StartChallengeStageAfterRemoteSyncAsync(stage);
                return;
            }
            LaunchChallengeStageImmediate(stage, progress);
        }

        private bool TryValidateChallengeEntry(int stage, out ProgressService progress)
        {
            progress = Services.Get<ProgressService>();
            if (!FirestoreCloudService.IsNetworkAvailable())
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                Toast.Show("ui.common.internet_required_challenge");
                return false;
            }
            progress?.EnsureChallengeSeasonCurrent();
            if (progress != null && !progress.CanPlayChallengeStage(stage))
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                if (progress.IsChallengeSeasonAllCleared)
                {
                    string rem = ProgressService.FormatSeasonTimeRemaining(
                        ProgressService.GetCurrentSeasonTimeRemaining(), LocalizationManager.Instance);
                    Toast.Show("ui.map.season_all_cleared_fmt", rem);
                }
                else if (progress.IsChallengeStageCleared(stage))
                {
                    Toast.Show("ui.map.stage_cleared_fmt", stage, progress.GetChallengeBestStars(stage));
                }
                else
                {
                    Toast.Show("ui.map.complete_stage_first", progress.CurrentChallengeStage);
                }
                return false;
            }

            var eco = Services.Get<EconomyService>();
            if (eco != null && !eco.HasPlayableHeart)
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                CurrencyView.TryShowHeartRefillOrToast(Router, isOutOfHearts: true);
                return false;
            }
            return true;
        }

        private async System.Threading.Tasks.Task StartChallengeStageAfterRemoteSyncAsync(int stage)
        {
            _isStartingChallenge = true;
            try
            {
                var refreshTask = CarpFlow.RemoteConfig.Remote.RefreshAsync(force: true);
                await System.Threading.Tasks.Task.WhenAny(refreshTask, System.Threading.Tasks.Task.Delay(2500));
                if (this == null || !isActiveAndEnabled) return;
                if (!TryValidateChallengeEntry(stage, out var progress)) return;
                LaunchChallengeStageImmediate(stage, progress);
            }
            finally
            {
                _isStartingChallenge = false;
            }
        }

        private void LaunchChallengeStageImmediate(int stage, ProgressService progress)
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_PLAY_START);
            Hide();
            var def = progress?.GetChallengeDefinition(stage);
            var ctrl = Services.Get<Gameplay.GameController>();
            if (ctrl != null && def != null)
            {
                ctrl.StartChallengeStage(stage, def);
                Router.Show<GameHUD>();
            }
        }
        public bool StartFirstLaunchLevel1Direct()
        {
            var curveSvc = Services.Get<LevelCurveService>();
            var def = curveSvc != null ? curveSvc.Get(1) : GameServices.Config?.levels?.Get(1);
            var ctrl = Services.Get<Gameplay.GameController>();
            if (ctrl == null || def == null) return false;

            Services.Get<ThemeService>()?.SetHomeVisible(false);
            ctrl.SetBoardVisualsActive(true);
            ctrl.StartLevel(def);
            Router?.Show<GameHUD>();
            return true;
        }

        private bool TryPromptMandatoryInitialNameSetup()
        {
            if (!Application.isPlaying) return false;
            var save = Services.Get<SaveService>();
            if (save?.Data == null || save.Data.hasCompletedInitialNameSetup) return false;
            if (Router == null || Router.Get<EditProfilePopup>() == null) return false;

            DOVirtual.DelayedCall(0.25f, () =>
            {
                if (!this || !IsVisible || !gameObject.activeInHierarchy || Router == null) return;
                var curSave = Services.Get<SaveService>();
                if (curSave?.Data == null || curSave.Data.hasCompletedInitialNameSetup) return;
                var popup = Router.Get<EditProfilePopup>();
                if (popup == null || popup.IsVisible) return;
                popup.ConfigureMandatoryInitialSetup(true);
                Router.Show<EditProfilePopup>();
            }).SetUpdate(true).SetTarget(this);
            return true;
        }

        private void OnProfileClicked()
        {
            var popup = Router?.Get<EditProfilePopup>();
            if (popup != null) popup.ConfigureMandatoryInitialSetup(false);
            Router?.Show<EditProfilePopup>();
        }
        private void OnProfileChanged(ProfileChangedEvent _)
        {
            Refresh();
            dragonLeagueTabView?.Refresh();
        }

        /// <summary>
        /// Cập nhật hiển thị 4 node trên Level Tree:
        /// Node dưới cùng (index 0) luôn là Level hiện tại (Cá vàng - currentNodeSprite).
        /// Các node tiếp theo phía trên (1, 2, 3) là các level sắp tới (Cá bạc - doneNodeSprite).
        /// </summary>
        private void UpdateLevelTree(int currentLevel)
        {
            if (nodeTexts == null) return;
            for (int i = 0; i < nodeTexts.Length; i++)
            {
                int nodeLevel = currentLevel + i;

                // 1. Cập nhật số level trên node
                if (nodeTexts[i] != null)
                {
                    nodeTexts[i].text = $"{nodeLevel}";
                }
            }
        }

        public void SwitchTab(HomeTab tab)
        {
            _currentTab = tab;
            if (tabBar != null)
            {
                tabBar.SelectTab(tab.ToString());
                return;
            }

            if (homeContent != null) homeContent.SetActive(tab == HomeTab.Home);
            if (shopContent != null) shopContent.SetActive(tab == HomeTab.Shop);
            if (tabShopSelected != null) tabShopSelected.SetActive(tab == HomeTab.Shop);
            if (tabHomeSelected != null) tabHomeSelected.SetActive(tab == HomeTab.Home);
        }

        public void SwitchTab(string tabId)
        {
            if (tabBar != null)
            {
                tabBar.SelectTab(tabId);
            }
        }

        private void OnPlayClicked()
        {
            var progress = Services.Get<ProgressService>();
            int lv = progress != null ? Mathf.Max(1, progress.CurrentLevel) : 1;
            StartLevel(lv);
        }

        private void OnLuckySpinClicked()
        {
            if (!IsFeatureUnlocked(FeatureId.LuckySpin))
            {
                OnLockedSideFeatureClicked(FeatureId.LuckySpin, luckySpinButton, spinLockOverlay);
                return;
            }
            Router.Show<LuckySpinPopup>();
        }

        private void OnDailyTaskClicked()
        {
            if (!IsFeatureUnlocked(FeatureId.DailyTask))
            {
                OnLockedSideFeatureClicked(FeatureId.DailyTask, dailyTaskButton, dailyLockOverlay);
                return;
            }
            Router.Show<DailyTaskPopup>();
        }

        // ─────────────────────────── FTUE Feature Locks & Unlock Celebrations ───────────────────────────

        private void ResolveFtueLockRefs()
        {
            if (dailyLockOverlay == null && dailyTaskButton != null)
                dailyLockOverlay = dailyTaskButton.transform.Find("LockOverlay")?.gameObject;
            if (dailyLockLevelLabel == null && dailyLockOverlay != null)
                dailyLockLevelLabel = dailyLockOverlay.transform.Find("UnlockPill/Label")?.GetComponent<TMP_Text>();

            if (spinLockOverlay == null && luckySpinButton != null)
                spinLockOverlay = luckySpinButton.transform.Find("LockOverlay")?.gameObject;
            if (spinLockLevelLabel == null && spinLockOverlay != null)
                spinLockLevelLabel = spinLockOverlay.transform.Find("UnlockPill/Label")?.GetComponent<TMP_Text>();

            if (featureLockedToastRoot == null)
                featureLockedToastRoot = transform.Find("FeatureLockedToast") as RectTransform;
            if (featureLockedToastRoot != null)
            {
                if (featureLockedToastCg == null)
                    featureLockedToastCg = featureLockedToastRoot.GetComponent<CanvasGroup>();
                if (featureLockedToastText == null)
                    featureLockedToastText = featureLockedToastRoot.Find("Content/ToastText")?.GetComponent<TMP_Text>();
                if (featureLockedToastLockIcon == null)
                    featureLockedToastLockIcon = featureLockedToastRoot.Find("Content/LockIcon")?.gameObject;
            }
        }

        public int GetFeatureUnlockLevel(FeatureId feature)
        {
            var prog = Services.Get<ProgressService>();
            if (prog != null) return prog.GetFeatureUnlockLevel(feature);
            var meta = GameServices.Config != null ? GameServices.Config.metaProgression : null;
            if (meta != null) return meta.GetUnlockLevel(feature);
            return feature switch
            {
                FeatureId.Map => 4,
                FeatureId.DailyTask => 6,
                FeatureId.LuckySpin => 8,
                FeatureId.KoiDex => 12,
                FeatureId.League => 16,
                _ => 1
            };
        }

        public bool IsFeatureUnlocked(FeatureId feature)
        {
            int lv = Services.Get<ProgressService>()?.CurrentLevel ?? 1;
            return IsFeatureUnlocked(feature, lv);
        }

        public bool IsFeatureUnlocked(FeatureId feature, int currentLevel)
            => currentLevel >= GetFeatureUnlockLevel(feature);

        private void RefreshFeatureLocks(int currentLevel)
        {
            ResolveFtueLockRefs();
            var loc = LocalizationManager.Instance;

            ApplySideFeatureLockState(
                dailyTaskButton, dailyLockOverlay, dailyLockLevelLabel,
                FeatureId.DailyTask, currentLevel, loc);
            ApplySideFeatureLockState(
                luckySpinButton, spinLockOverlay, spinLockLevelLabel,
                FeatureId.LuckySpin, currentLevel, loc);

            if (tabBar != null)
            {
                bool mapLocked = ApplyTabLockState("Map", FeatureId.Map, currentLevel, loc);
                bool koiLocked = ApplyTabLockState("KoiDex", FeatureId.KoiDex, currentLevel, loc);
                bool leagueLocked = ApplyTabLockState("League", FeatureId.League, currentLevel, loc);

                var curTab = tabBar.CurrentTab;
                if (curTab != null && curTab.IsLocked &&
                    (mapLocked || koiLocked || leagueLocked))
                {
                    tabBar.SelectTab("Home", instant: true);
                }
            }
        }

        private void ApplySideFeatureLockState(
            Button btn,
            GameObject lockOverlay,
            TMP_Text levelLabelComp,
            FeatureId feature,
            int currentLevel,
            LocalizationManager loc)
        {
            if (btn == null) return;
            bool locked = !IsFeatureUnlocked(feature, currentLevel);
            int unlockLv = GetFeatureUnlockLevel(feature);

            var orbImg = btn.transform.Find("Orb")?.GetComponent<Image>();
            if (orbImg != null)
            {
                orbImg.color = locked ? new Color(0.62f, 0.65f, 0.74f, 1f) : Color.white;
            }

            var iconImg = btn.transform.Find("Orb/Icon")?.GetComponent<Image>();
            if (iconImg != null)
            {
                iconImg.color = locked ? new Color(0.76f, 0.79f, 0.86f, 0.44f) : Color.white;
            }

            var labelPill = btn.transform.Find("LabelPill")?.gameObject;
            if (labelPill != null) labelPill.SetActive(!locked);

            if (lockOverlay != null)
            {
                if (lockOverlay.TryGetComponent<CanvasGroup>(out var cg))
                {
                    cg.DOKill();
                    cg.alpha = 1f;
                }
                lockOverlay.SetActive(locked);
            }

            if (levelLabelComp != null)
            {
                levelLabelComp.text = loc != null
                    ? loc.GetWithFallback("ui.fish_collection.level_lock", $"Lv. {unlockLv}", unlockLv)
                    : $"Lv. {unlockLv}";
                loc?.ApplyFontAndMaterial(levelLabelComp, false);
            }
        }

        private bool ApplyTabLockState(string tabId, FeatureId feature, int currentLevel, LocalizationManager loc)
        {
            var tab = tabBar != null ? tabBar.GetTab(tabId) : null;
            if (tab == null) return false;

            bool locked = !IsFeatureUnlocked(feature, currentLevel);
            int unlockLv = GetFeatureUnlockLevel(feature);
            string lvText = loc != null
                ? loc.GetWithFallback("ui.fish_collection.level_lock", $"Lv. {unlockLv}", unlockLv)
                : $"Lv. {unlockLv}";

            tab.SetLockLevelText(lvText);
            tab.SetLocked(locked);
            return locked;
        }

        private void OnTabLockedClicked(TabBarItem tab)
        {
            if (tab == null) return;
            FeatureId feature = tab.TabId switch
            {
                "Map" => FeatureId.Map,
                "KoiDex" => FeatureId.KoiDex,
                "League" => FeatureId.League,
                _ => FeatureId.Map
            };
            ShowFeatureLockedToast(feature);
        }

        private void OnLockedSideFeatureClicked(FeatureId feature, Button btn, GameObject lockOverlay)
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
            if (Application.isPlaying && lockOverlay != null)
            {
                var lockIcon = lockOverlay.transform.Find("LockIcon") as RectTransform;
                if (lockIcon != null)
                {
                    lockIcon.DOKill();
                    lockIcon.localEulerAngles = Vector3.zero;
                    lockIcon.localScale = Vector3.one;
                    lockIcon.DOPunchRotation(new Vector3(0f, 0f, 14f), 0.36f, 10, 0.7f).SetUpdate(true);
                    lockIcon.DOPunchScale(Vector3.one * 0.14f, 0.28f, 6, 0.7f).SetUpdate(true);
                }

                var pillRt = lockOverlay.transform.Find("UnlockPill") as RectTransform;
                if (pillRt != null)
                {
                    pillRt.DOKill();
                    pillRt.localScale = Vector3.one;
                    pillRt.DOPunchScale(Vector3.one * 0.10f, 0.26f, 6, 0.7f).SetUpdate(true);
                }

                var shimmer = lockOverlay.transform.Find("ShimmerRing")?.GetComponent<Image>();
                if (shimmer != null)
                {
                    shimmer.DOKill();
                    shimmer.transform.DOKill();
                    shimmer.transform.localScale = Vector3.one * 0.92f;
                    var sc = shimmer.color;
                    sc.a = 0f;
                    shimmer.color = sc;
                    shimmer.gameObject.SetActive(true);
                    DOTween.Sequence().SetUpdate(true)
                        .Append(shimmer.DOFade(0.65f, 0.14f))
                        .Join(shimmer.transform.DOScale(1.14f, 0.38f).SetEase(Ease.OutQuad))
                        .Append(shimmer.DOFade(0f, 0.28f))
                        .OnComplete(() => { if (shimmer != null) shimmer.gameObject.SetActive(false); });
                }
            }
            ShowFeatureLockedToast(feature);
        }

        public void ShowFeatureLockedToast(FeatureId feature, bool autoHide = true, string customNameKey = null)
        {
            ResolveFtueLockRefs();
            var loc = LocalizationManager.Instance;
            int unlockLv = GetFeatureUnlockLevel(feature);
            string nameKey = !string.IsNullOrEmpty(customNameKey) ? customNameKey : GetFeatureNameKey(feature);
            string nameFallback = GetFeatureNameFallback(feature, customNameKey);
            string featureName = loc != null ? loc.GetWithFallback(nameKey, nameFallback) : nameFallback;

            string msg = loc != null
                ? loc.GetWithFallback("ui.ftue.feature_unlocks_at", $"{featureName} unlocks at Level {unlockLv}!", featureName, unlockLv)
                : $"{featureName} unlocks at Level {unlockLv}!";

            DisplayFeatureToast(msg, showLockIcon: true, autoHide: autoHide);
        }

        private void DisplayFeatureToast(string msg, bool showLockIcon, bool autoHide)
        {
            if (featureLockedToastRoot == null || featureLockedToastText == null)
            {
                Toast.Show(msg);
                return;
            }

            if (featureLockedToastLockIcon != null)
                featureLockedToastLockIcon.SetActive(showLockIcon);

            featureLockedToastText.text = msg;
            featureLockedToastText.alignment = TextAlignmentOptions.Center;
            featureLockedToastText.margin = Vector4.zero;
            LocalizationManager.Instance?.ApplyFontAndMaterial(featureLockedToastText, false);

            featureLockedToastRoot.SetAsLastSibling();
            featureLockedToastRoot.gameObject.SetActive(true);

            var contentRt = featureLockedToastRoot.Find("Content") as RectTransform;
            if (featureLockedToastText.TryGetComponent<ContentSizeFitter>(out var toastCsf))
                toastCsf.enabled = false;
            var txtLe = featureLockedToastText.GetComponent<LayoutElement>();
            if (txtLe == null) txtLe = featureLockedToastText.gameObject.AddComponent<LayoutElement>();
            float contentW = contentRt != null && contentRt.rect.width > 10f ? contentRt.rect.width : 536f;
            var hlg = contentRt != null ? contentRt.GetComponent<HorizontalLayoutGroup>() : null;
            float padH = hlg != null ? (hlg.padding.left + hlg.padding.right) : 48f;
            float spacing = hlg != null ? hlg.spacing : 14f;
            float lockReserve = (showLockIcon && featureLockedToastLockIcon != null) ? (34f + spacing) : 0f;
            float maxTextW = Mathf.Max(120f, contentW - padH - lockReserve);
            featureLockedToastText.ForceMeshUpdate(true);
            float prefW = featureLockedToastText.GetPreferredValues(msg).x;
            txtLe.minWidth = 0f;
            txtLe.preferredWidth = Mathf.Clamp(Mathf.Ceil(prefW) + 8f, 40f, maxTextW);
            txtLe.flexibleWidth = 0f;
            if (contentRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);
            LayoutRebuilder.ForceRebuildLayoutImmediate(featureLockedToastRoot);

            _featureLockedToastTween?.Kill();
            featureLockedToastRoot.DOKill();
            featureLockedToastCg?.DOKill();

            if (autoHide && Application.isPlaying)
            {
                featureLockedToastRoot.localScale = Vector3.one * 0.88f;
                if (featureLockedToastCg != null) featureLockedToastCg.alpha = 0f;

                var seq = DOTween.Sequence().SetUpdate(true);
                seq.Append(featureLockedToastRoot.DOScale(1f, 0.24f).SetEase(Ease.OutBack));
                if (featureLockedToastCg != null) seq.Join(featureLockedToastCg.DOFade(1f, 0.15f));
                seq.AppendInterval(1.75f);
                if (featureLockedToastCg != null) seq.Append(featureLockedToastCg.DOFade(0f, 0.25f));
                else seq.AppendInterval(0.25f);
                seq.OnComplete(() =>
                {
                    if (featureLockedToastRoot != null) featureLockedToastRoot.gameObject.SetActive(false);
                });
                _featureLockedToastTween = seq;
            }
            else
            {
                featureLockedToastRoot.localScale = Vector3.one;
                if (featureLockedToastCg != null) featureLockedToastCg.alpha = 1f;
            }
        }

        private void PlayPendingFeatureUnlockCelebrations()
        {
            if (!Application.isPlaying) return;
            var unlocked = Services.Get<ProgressService>()?.ConsumeNewlyUnlockedFeatures();
            if (unlocked == null || unlocked.Count == 0) return;

            _unlockCelebrationSeq?.Kill();
            var seq = DOTween.Sequence().SetUpdate(true);
            seq.AppendInterval(0.25f);

            for (int i = 0; i < unlocked.Count; i++)
            {
                FeatureId fid = unlocked[i];
                seq.AppendCallback(() =>
                {
                    if (this == null || !IsVisible) return;
                    PlaySingleFeatureUnlockCelebration(fid);
                });
                if (i < unlocked.Count - 1)
                    seq.AppendInterval(0.35f);
            }
            _unlockCelebrationSeq = seq;
        }

        private void PlaySingleFeatureUnlockCelebration(FeatureId feature)
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);

            if (feature == FeatureId.DailyTask || feature == FeatureId.LuckySpin)
            {
                Button btn = feature == FeatureId.DailyTask ? dailyTaskButton : luckySpinButton;
                GameObject overlay = feature == FeatureId.DailyTask ? dailyLockOverlay : spinLockOverlay;
                PlaySideFeatureUnlockFx(btn, overlay);
            }
            else if (tabBar != null)
            {
                string tabId = feature switch
                {
                    FeatureId.Map => "Map",
                    FeatureId.KoiDex => "KoiDex",
                    FeatureId.League => "League",
                    _ => null
                };
                if (!string.IsNullOrEmpty(tabId))
                    tabBar.GetTab(tabId)?.PlayUnlockCelebration();
            }

            var loc = LocalizationManager.Instance;
            string nameKey = GetFeatureNameKey(feature);
            string nameFallback = GetFeatureNameFallback(feature, null);
            string featureName = loc != null ? loc.GetWithFallback(nameKey, nameFallback) : nameFallback;
            string msg = loc != null
                ? loc.GetWithFallback("ui.ftue.feature_unlocked", $"{featureName} Unlocked!", featureName)
                : $"{featureName} Unlocked!";
            DisplayFeatureToast(msg, showLockIcon: false, autoHide: true);
        }

        private static void PlaySideFeatureUnlockFx(Button btn, GameObject lockOverlay)
        {
            if (btn != null)
            {
                var orb = btn.transform.Find("Orb") as RectTransform;
                if (orb != null)
                {
                    if (orb.TryGetComponent<Image>(out var orbImg)) orbImg.color = Color.white;
                    var iconImg = orb.Find("Icon")?.GetComponent<Image>();
                    if (iconImg != null) iconImg.color = Color.white;
                    orb.DOKill();
                    orb.localScale = Vector3.one;
                    orb.DOPunchScale(Vector3.one * 0.22f, 0.42f, 6, 0.7f).SetDelay(0.16f).SetUpdate(true);
                }
            }
            if (lockOverlay == null) return;

            var cg = lockOverlay.GetComponent<CanvasGroup>();
            if (cg == null) cg = lockOverlay.AddComponent<CanvasGroup>();
            cg.DOKill();
            cg.alpha = 1f;
            lockOverlay.SetActive(true);

            var lockIcon = lockOverlay.transform.Find("LockIcon") as RectTransform;
            Vector2 baseIconPos = lockIcon != null ? lockIcon.anchoredPosition : Vector2.zero;
            var shimmer = lockOverlay.transform.Find("ShimmerRing")?.GetComponent<Image>();
            if (shimmer != null)
            {
                shimmer.DOKill();
                shimmer.transform.DOKill();
                shimmer.transform.localScale = Vector3.one * 0.85f;
                var sc = shimmer.color;
                sc.a = 0f;
                shimmer.color = sc;
                shimmer.gameObject.SetActive(true);
                DOTween.Sequence().SetUpdate(true).SetDelay(0.14f)
                    .Append(shimmer.DOFade(0.90f, 0.16f))
                    .Join(shimmer.transform.DOScale(1.26f, 0.42f).SetEase(Ease.OutQuad))
                    .Append(shimmer.DOFade(0f, 0.28f))
                    .OnComplete(() => { if (shimmer != null) shimmer.gameObject.SetActive(false); });
            }

            var seq = DOTween.Sequence().SetUpdate(true);
            if (lockIcon != null)
            {
                lockIcon.DOKill();
                lockIcon.localScale = Vector3.one;
                lockIcon.localEulerAngles = Vector3.zero;
                seq.Append(lockIcon.DOPunchRotation(new Vector3(0f, 0f, 18f), 0.18f, 12, 0.8f));
                seq.Append(lockIcon.DOAnchorPosY(baseIconPos.y + 24f, 0.26f).SetEase(Ease.OutBack));
                seq.Join(lockIcon.DOScale(1.32f, 0.26f).SetEase(Ease.OutQuad));
                seq.Join(cg.DOFade(0f, 0.26f));
            }
            else
            {
                seq.AppendInterval(0.16f);
                seq.Append(cg.DOFade(0f, 0.24f));
            }
            seq.OnComplete(() =>
            {
                if (lockIcon != null)
                {
                    lockIcon.anchoredPosition = baseIconPos;
                    lockIcon.localScale = Vector3.one;
                    lockIcon.localEulerAngles = Vector3.zero;
                }
                if (lockOverlay != null)
                {
                    cg.alpha = 1f;
                    lockOverlay.SetActive(false);
                }
            });
        }

        private void KillFtueLockTweens()
        {
            _featureLockedToastTween?.Kill();
            _featureLockedToastTween = null;
            _unlockCelebrationSeq?.Kill();
            _unlockCelebrationSeq = null;
            if (featureLockedToastRoot != null)
            {
                featureLockedToastRoot.DOKill();
                featureLockedToastRoot.localScale = Vector3.one;
                featureLockedToastRoot.gameObject.SetActive(false);
            }
            if (featureLockedToastCg != null)
            {
                featureLockedToastCg.DOKill();
                featureLockedToastCg.alpha = 0f;
            }
        }

        private static string GetFeatureNameKey(FeatureId feature) => feature switch
        {
            FeatureId.Map => "ui.ftue.name.map",
            FeatureId.DailyTask => "ui.ftue.name.daily",
            FeatureId.LuckySpin => "ui.ftue.name.spin",
            FeatureId.KoiDex => "ui.ftue.name.koidex",
            FeatureId.League => "ui.ftue.name.league",
            _ => "ui.ftue.name.map"
        };

        private static string GetFeatureNameFallback(FeatureId feature, string customNameKey)
        {
            if (customNameKey == "ui.ftue.name.challenge") return "Challenge";
            return feature switch
            {
                FeatureId.Map => "Map",
                FeatureId.DailyTask => "Daily",
                FeatureId.LuckySpin => "Spin",
                FeatureId.KoiDex => "Koi Dex",
                FeatureId.League => "League",
                _ => "Feature"
            };
        }

        private void EnsureWinStreakChestRewardLabel()
        {
            if (_winStreakChestRewardLabel != null || winStreakChestButton == null) return;

            var existing = winStreakChestButton.transform.Find("RewardLabel");
            if (existing != null)
            {
                _winStreakChestRewardLabel = existing.GetComponent<TMP_Text>();
                if (_winStreakChestRewardLabel != null) return;
            }

            var go = new GameObject("RewardLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.layer = winStreakChestButton.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(winStreakChestButton.transform, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -38f);
            rt.sizeDelta = new Vector2(140f, 40f);

            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (winStreakText != null && winStreakText.font != null) tmp.font = winStreakText.font;
            tmp.fontSize = 28f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color(1f, 0.92f, 0.35f, 1f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            _winStreakChestRewardLabel = tmp;
        }

        private void UpdateWinStreakChestAnimation(bool canClaim)
        {
            KillWinStreakChestMotionTweens(resetTransform: true);
            if (!canClaim || !IsVisible || !gameObject.activeInHierarchy || winStreakChestButton == null) return;

            var rt = winStreakChestButton.transform as RectTransform;
            if (rt == null) return;

            _streakChestPulseTween = rt
                .DOScale(1.13f, 0.42f)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);
            rt.localEulerAngles = new Vector3(0f, 0f, -6f);
            _streakChestRockTween = rt
                .DOLocalRotate(new Vector3(0f, 0f, 6f), 0.32f)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);
        }

        private void KillWinStreakChestMotionTweens(bool resetTransform)
        {
            _streakChestPulseTween?.Kill();
            _streakChestPulseTween = null;
            _streakChestRockTween?.Kill();
            _streakChestRockTween = null;

            if (resetTransform && winStreakChestButton != null)
            {
                var rt = winStreakChestButton.transform;
                rt.DOKill();
                rt.localScale = Vector3.one;
                rt.localEulerAngles = Vector3.zero;
            }
        }

        private void KillWinStreakTweens(bool resetTransform)
        {
            _streakFillTween?.Kill();
            _streakFillTween = null;
            KillWinStreakChestMotionTweens(resetTransform);
        }

        private void OnWinStreakChestClicked()
        {
            var daily = Services.Get<DailyTaskService>();
            if (daily == null) return;

            if (daily.CanClaimWinStreakChest)
            {
                Vector3 fromWorld = winStreakChestButton != null ? winStreakChestButton.transform.position : transform.position;
                float prevFill = winStreakFill != null ? winStreakFill.fillAmount : 1f;
                if (!daily.ClaimNextWinStreakChest(out var reward)) return;

                Sfx.Play(SfxId.Reward);

                if (winStreakFill != null)
                {
                    int step = Mathf.Max(1, daily.StreakWinsPerChest);
                    float newFill = Mathf.Clamp01((float)daily.StreakProgressInCurrentCycle / step);
                    if (newFill < prevFill)
                    {
                        _streakFillTween?.Kill();
                        winStreakFill.fillAmount = prevFill;
                        _streakFillTween = DOTween.To(
                            () => winStreakFill != null ? winStreakFill.fillAmount : newFill,
                            v => { if (winStreakFill != null) winStreakFill.fillAmount = v; },
                            newFill,
                            0.35f)
                            .SetEase(Ease.OutCubic)
                            .SetUpdate(true);
                    }
                }

                if (winStreakChestButton != null)
                {
                    KillWinStreakChestMotionTweens(resetTransform: true);
                    var rt = winStreakChestButton.transform;
                    rt.DOPunchScale(Vector3.one * 0.24f, 0.35f, 8, 0.8f)
                        .SetUpdate(true)
                        .OnComplete(() =>
                        {
                            if (this != null && IsVisible)
                                UpdateWinStreakChestAnimation(Services.Get<DailyTaskService>()?.CanClaimWinStreakChest == true);
                        });
                }

                if (reward.type == RewardType.Gems && reward.amount > 0)
                {
                    CoinFlyFx.Play(fromWorld, reward.amount);
                }

                var loc = LocalizationManager.Instance;
                string msg = loc != null
                    ? loc.GetWithFallback("ui.streak.claimed_toast", "+{0} Gems! Next chest: +{1} Gems", reward.amount, daily.NextStreakChestGems)
                    : $"+{reward.amount} Gems! Next chest: +{daily.NextStreakChestGems} Gems";
                Toast.Show(msg);
                return;
            }

            Sfx.Play(SfxId.UiClick);
            if (winStreakChestButton != null)
            {
                KillWinStreakChestMotionTweens(resetTransform: true);
                winStreakChestButton.transform.DOPunchScale(Vector3.one * 0.14f, 0.25f, 6, 0.7f).SetUpdate(true);
            }

            var manager = LocalizationManager.Instance;
            int remaining = daily.WinsRemainingForNextStreakChest;
            int nextReward = daily.NextStreakChestGems;
            string info = manager != null
                ? manager.GetWithFallback("ui.streak.progress_toast", "Win {0} more in a row to claim +{1} Gems!", remaining, nextReward)
                : $"Win {remaining} more in a row to claim +{nextReward} Gems!";
            Toast.Show(info);
        }
        private void OnNoAdsClicked() => Router.Show<NoAdsPopup>();
        private void OnStarterPackClicked() => Router.Show<StarterPackPopup>();

        private void TryPromptStarterPackOffer()
        {
            if (!Application.isPlaying) return;
            if (Services.Get<ChapterCosmeticService>()?.HasPendingChapterThemeUnlock == true) return;
            var progress = Services.Get<ProgressService>();
            var shop = Services.Get<ShopService>();
            if (progress == null || progress.CurrentLevel < 6 || shop == null || shop.StarterPackPurchased) return;
            if (PlayerPrefs.GetString("cf_sp_prompt_date", "") == SaveService.Today) return;
            if (Router == null || Router.Get<StarterPackPopup>() == null) return;

            DOVirtual.DelayedCall(0.35f, () =>
            {
                if (!this || !IsVisible || !gameObject.activeInHierarchy || Router == null) return;
                if (Router.AnyPausingPopupOpen(null)) return;
                var shopSvc = Services.Get<ShopService>();
                if (shopSvc == null || shopSvc.StarterPackPurchased) return;
                PlayerPrefs.SetString("cf_sp_prompt_date", SaveService.Today);
                PlayerPrefs.Save();
                Router.Show<StarterPackPopup>();
            }).SetUpdate(true).SetTarget(this);
        }
        private void OnDragonPassClicked()
        {
            if (Router != null && Router.Get<DragonPassPopup>() != null)
                Router.Show<DragonPassPopup>();
            else
                SwitchTab("Shop");
        }
        private void OnSettingsClicked() => Router.Show<SettingsPopup>();
        private void OnFishCollectionClicked() => Router.Show<FishCollectionPanel>();

        private void EnsureThemeToggleButton()
        {
            if (themeToggleButton != null)
            {
                if (themeToggleIcon == null)
                {
                    themeToggleIcon = themeToggleButton.transform.Find("Icon")?.GetComponent<Image>();
                }
                return;
            }

            var rightLayout = (homeContent != null ? homeContent.transform.Find("RightLayout") : null)
                              ?? transform.Find("RightLayout");
            if (rightLayout == null) return;

            var existing = rightLayout.Find("ThemeToggleButton");
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
            }
            else
            {
                go = new GameObject("ThemeToggleButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(UIButtonFx));
                go.layer = rightLayout.gameObject.layer;
                go.transform.SetParent(rightLayout, false);
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = new Vector2(130f, 130f);
                rt.localScale = Vector3.one;

                var hitImg = go.GetComponent<Image>();
                hitImg.color = new Color(1f, 1f, 1f, 0f);
                hitImg.raycastTarget = true;

                var btn = go.GetComponent<Button>();
                btn.targetGraphic = hitImg;

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.layer = go.layer;
                iconGo.transform.SetParent(go.transform, false);
                var iconRt = (RectTransform)iconGo.transform;
                iconRt.anchorMin = iconRt.anchorMax = iconRt.pivot = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = Vector2.zero;
                iconRt.sizeDelta = new Vector2(118f, 118f);
                var iconImg = iconGo.GetComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
            }

            themeToggleButton = go.GetComponent<Button>();
            themeToggleIcon = go.transform.Find("Icon")?.GetComponent<Image>();
        }

        private void RefreshThemeToggleVisual()
        {
            if (themeToggleButton == null) return;
            var themeSvc = Services.Get<ThemeService>();
            bool hasMultiple = themeSvc != null && themeSvc.AvailableThemes != null && themeSvc.AvailableThemes.Count > 1;
            themeToggleButton.gameObject.SetActive(hasMultiple);
            if (!hasMultiple || themeToggleIcon == null) return;

            var preview = themeSvc.CurrentTheme != null ? themeSvc.CurrentTheme.previewIcon : null;
            if (preview != null)
            {
                themeToggleIcon.sprite = preview;
            }
        }

        private void OnThemeToggleClicked()
        {
            var themeSvc = Services.Get<ThemeService>();
            if (themeSvc == null) return;

            var next = themeSvc.CycleNextTheme();
            if (next != null)
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TOGGLE_SWITCH, FeedbackContext.WithToggle(true));
                string themeName = themeSvc.GetDisplayName(next);
                Toast.Show("ui.theme.switched", themeName);
                RefreshThemeToggleVisual();
            }
        }

        private void OnThemeChanged(ThemeChangedEvent e) => Refresh();

        private void OnChallengeClicked()
        {
            Toast.Show("Coming Soon!");
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
        }

        private void OnDailyTasksChanged(DailyTasksChangedEvent e) => Refresh();
        private void OnNoAdsChanged(NoAdsChangedEvent e) => Refresh();
        private void OnFishCollectionChanged(FishCollectionChangedEvent e) => Refresh();
        private void OnKoiExpChanged(KoiExpChangedEvent e)
        {
            var feedSvc = Services.Get<KoiFeedService>();
            if (feedSvc == null || _zenSwimmers.Count == 0) return;
            for (int i = 0; i < _zenSwimmers.Count; i++)
            {
                var s = _zenSwimmers[i];
                if (s.fishId != e.fishId) continue;
                var fishDef = Services.Get<FishCollectionService>()?.GetFish(s.fishId);
                if (fishDef != null && !fishDef.IsRainbow)
                {
                    int lv = feedSvc.GetFishLevel(s.fishId);
                    int exp = feedSvc.GetFishExp(s.fishId);
                    int req = feedSvc.GetFishExpRequired(s.fishId);
                    bool isMax = feedSvc.IsFishMaxLevel(s.fishId);
                    s.level = lv;
                    s.baseScale = KoiLevelTierVisuals.GetPondScale(lv, exp, req, isMax, feedSvc.Config);
                    if (s.rt != null && !DOTween.IsTweening(s.rt))
                        s.rt.localScale = Vector3.one * s.baseScale;
                    _zenSwimmers[i] = s;
                }
            }
        }
        private void OnKoiUpgraded(KoiUpgradedEvent _) => RefreshZenPondSwimmers();

        private void OnTabItemClicked(TabBarItem tab)
        {
            if (tab != null && string.Equals(tab.TabId, "Home", System.StringComparison.OrdinalIgnoreCase))
            {
                RegisterHomeCheatTap();
            }
            else
            {
                ResetHomeCheatTap();
            }
        }

        private void RegisterHomeCheatTap()
        {
            float now = Time.unscaledTime;
            if (now - _homeCheatLastTapTime > CheatHomeTapMaxGapSeconds)
            {
                _homeCheatTapCount = 0;
            }
            _homeCheatLastTapTime = now;
            _homeCheatTapCount++;
            if (_homeCheatTapCount >= CheatHomeTapTarget)
            {
                ResetHomeCheatTap();
                CheatPanelPopup.Open(cheatPanelPopup);
            }
        }

        private void ResetHomeCheatTap()
        {
            _homeCheatTapCount = 0;
            _homeCheatLastTapTime = -10f;
        }
    }
}
