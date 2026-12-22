using System;
using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.Localization;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Scene-driven TOP-anchored cheat popup opened by tapping the Home tab button 10 times consecutively.
    /// All UI elements live directly in the scene under Canvas/CheatPanelPopup (zero runtime UI instantiation).
    /// </summary>
    public sealed class CheatPanelPopup : UIView
    {
        public enum CheatTab
        {
            Theme = 0,
            Sfx = 1,
            Buff = 2,
            Meta = 3,
        }

        [Serializable]
        public struct ThemeButtonSlot
        {
            public string themeId;
            public Button button;
            public Image background;
            public TMP_Text label;
        }

        [Serializable]
        public struct SoundPackButtonSlot
        {
            public string packId;
            public Button button;
            public Image background;
            public TMP_Text label;
        }

        private const float StatusRefreshInterval = 0.35f;
        private const float ScrimOpenGraceSeconds = 0.8f;
        private const float ScrimSpamExtendSeconds = 0.45f;

        private static readonly Color CardColor = new Color(0.12f, 0.17f, 0.28f, 0.95f);
        private static readonly Color ActiveAccentColor = new Color(0.05f, 0.65f, 0.91f, 1f);
        private static readonly Color PositiveColor = new Color(0.08f, 0.58f, 0.38f, 1f);
        private static readonly Color DangerColor = new Color(0.75f, 0.18f, 0.22f, 1f);
        private static readonly Color WarningColor = new Color(0.80f, 0.48f, 0.10f, 1f);
        private static readonly Color MutedTextColor = new Color(0.68f, 0.78f, 0.90f, 1f);

        [Header("Root / Chrome")]
        [SerializeField] private Canvas overrideCanvas;
        [SerializeField] private int topSortingOrder = 90;
        [SerializeField] private Button scrimButton;
        [SerializeField] private RectTransform topPanelRect;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Button closeButton;
        [SerializeField] private ScrollRect scrollRect;

        [Header("Category Tabs (0:Theme, 1:Sfx, 2:Buff, 3:Meta)")]
        [SerializeField] private Button[] tabButtons;
        [SerializeField] private Image[] tabBackgrounds;
        [SerializeField] private TMP_Text[] tabLabels;
        [SerializeField] private GameObject[] tabPages;

        [Header("Theme Tab")]
        [SerializeField] private TMP_Text activeThemeHeader;
        [SerializeField] private ThemeButtonSlot[] themeButtons;
        [SerializeField] private Button cycleThemeButton;
        [SerializeField] private Button reApplyThemeButton;
        [SerializeField] private Button petalsOnButton;
        [SerializeField] private Button petalsOffButton;

        [Header("SFX Tab - Toggles & Test Cues")]
        [SerializeField] private Button toggleBgmButton;
        [SerializeField] private Image toggleBgmBg;
        [SerializeField] private TMP_Text toggleBgmLabel;
        [SerializeField] private Button toggleSfxButton;
        [SerializeField] private Image toggleSfxBg;
        [SerializeField] private TMP_Text toggleSfxLabel;
        [SerializeField] private Button toggleHapticButton;
        [SerializeField] private Image toggleHapticBg;
        [SerializeField] private TMP_Text toggleHapticLabel;
        [SerializeField] private Button sfxTapButton;
        [SerializeField] private Button sfxAscendButton;
        [SerializeField] private Button sfxRewardButton;
        [SerializeField] private Button sfxWinButton;
        [SerializeField] private Button sfxStormButton;
        [SerializeField] private Button sfxStartButton;

        [Header("SFX Tab - Sound Packs")]
        [SerializeField] private TMP_Text soundPacksHeader;
        [SerializeField] private Button unlockAllPacksButton;
        [SerializeField] private SoundPackButtonSlot[] soundPackButtons;

        [Header("Buff Tab - Gems")]
        [SerializeField] private TMP_Text gemsHeader;
        [SerializeField] private Button gems500Button;
        [SerializeField] private Button gems5000Button;
        [SerializeField] private Button gems50000Button;
        [SerializeField] private Button gemsResetButton;

        [Header("Buff Tab - Boosters")]
        [SerializeField] private TMP_Text boostersHeader;
        [SerializeField] private Button boostAll10Button;
        [SerializeField] private Button boostStorm5Button;
        [SerializeField] private Button boostRainbow5Button;
        [SerializeField] private Button boostVortex5Button;

        [Header("Buff Tab - Hearts & Pond")]
        [SerializeField] private TMP_Text heartsBuffHeader;
        [SerializeField] private Button hearts30mButton;
        [SerializeField] private Button hearts24hButton;
        [SerializeField] private Button heartsClearButton;
        [SerializeField] private Button rainbowBuffAddButton;
        [SerializeField] private Button rainbowBuffClearButton;

        [Header("Buff Tab - VIP & Speed")]
        [SerializeField] private TMP_Text vipSpeedHeader;
        [SerializeField] private Button toggleNoAdsButton;
        [SerializeField] private Image toggleNoAdsBg;
        [SerializeField] private TMP_Text toggleNoAdsLabel;
        [SerializeField] private Button toggleDragonPassButton;
        [SerializeField] private Image toggleDragonPassBg;
        [SerializeField] private TMP_Text toggleDragonPassLabel;
        [SerializeField] private Button toggleStarterPackButton;
        [SerializeField] private Image toggleStarterPackBg;
        [SerializeField] private TMP_Text toggleStarterPackLabel;
        [SerializeField] private Button addFreeAdSkipsButton;
        [SerializeField] private Button speed1xButton;
        [SerializeField] private Image speed1xBg;
        [SerializeField] private Button speed2xButton;
        [SerializeField] private Image speed2xBg;
        [SerializeField] private Button speed3xButton;
        [SerializeField] private Image speed3xBg;

        [Header("Meta Tab - Level, Streak, Koi & Save")]
        [SerializeField] private TMP_Text levelHeader;
        [SerializeField] private Button lvMinus10Button;
        [SerializeField] private Button lvMinus1Button;
        [SerializeField] private Button lvPlus1Button;
        [SerializeField] private Button lvPlus5Button;
        [SerializeField] private Button lvPlus10Button;
        [SerializeField] private Button lvSet1Button;
        [SerializeField] private Button lvUnlockAllButton;
        [SerializeField] private TMP_Text streakHeader;
        [SerializeField] private Button streakPlus1Button;
        [SerializeField] private Button streakPlus5Button;
        [SerializeField] private Button streakResetButton;
        [SerializeField] private TMP_Text koiHeader;
        [SerializeField] private Button koiUnlockAllButton;
        [SerializeField] private Button koiSummonMaxButton;
        [SerializeField] private Button completeDailyButton;
        [SerializeField] private Button resetDailyButton;
        [SerializeField] private Button resetSpinButton;
        [SerializeField] private Button resetSaveButton;
        [SerializeField] private Image resetSaveBg;
        [SerializeField] private TMP_Text resetSaveLabel;

        [Header("Meta Tab - V4 Food, EXP & Offers")]
        [SerializeField] private Button addFood20Button;
        [SerializeField] private Button addExp100Button;
        [SerializeField] private Button triggerCh2OfferButton;
        [SerializeField] private Button triggerThemeUnlockButton;

        private static CheatPanelPopup _instance;

        private bool _buttonsBound;
        private CheatTab _activeTab = CheatTab.Theme;
        private float _statusTimer;
        private float _fpsSmoothed = 60f;
        private float _resetConfirmUntil = -1f;
        private float _scrimUnlockTime;
        private float _baseTopPanelTopOffset = -28f;
        private bool _capturedBaseOffset;

        public static bool IsOpen
        {
            get
            {
                var inst = ResolveInstance();
                return inst != null && inst.IsVisible;
            }
        }

        public static void Toggle(CheatPanelPopup explicitTarget = null)
        {
            var target = explicitTarget != null ? explicitTarget : ResolveInstance();
            if (target == null)
            {
                Debug.LogWarning("[CheatPanelPopup] No CheatPanelPopup found in the active scene.");
                return;
            }
            if (target.IsVisible) target.Hide();
            else target.Show();
        }

        public static void Open(CheatPanelPopup explicitTarget = null)
        {
            var target = explicitTarget != null ? explicitTarget : ResolveInstance();
            if (target == null)
            {
                Debug.LogWarning("[CheatPanelPopup] No CheatPanelPopup found in the active scene.");
                return;
            }
            if (!target.IsVisible) target.Show();
        }

        public static void Close(CheatPanelPopup explicitTarget = null)
        {
            var target = explicitTarget != null ? explicitTarget : ResolveInstance();
            if (target != null && target.IsVisible) target.Hide();
        }

        private static CheatPanelPopup ResolveInstance()
        {
            if (_instance != null) return _instance;
            var router = Services.Get<UIRouter>();
            if (router != null)
            {
                _instance = router.Get<CheatPanelPopup>();
                if (_instance != null) return _instance;
            }
            _instance = FindFirstObjectByType<CheatPanelPopup>(FindObjectsInactive.Include);
            return _instance;
        }

        protected override void Awake()
        {
            base.Awake();
            if (_instance == null) _instance = this;
            CaptureBaseOffset();
            EnsureOverrideSorting();
            BindButtonsOnce();
        }

        private void OnEnable()
        {
            if (_instance == null) _instance = this;
            EnsureOverrideSorting();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (IsVisible) ApplyTopSafeAreaOffset();
        }

        private void Update()
        {
            if (!IsVisible) return;

            float dt = Time.unscaledDeltaTime;
            if (dt > 0.0001f)
            {
                _fpsSmoothed = Mathf.Lerp(_fpsSmoothed, 1f / dt, 0.12f);
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                Hide();
                return;
            }

            if (_resetConfirmUntil > 0f && Time.unscaledTime > _resetConfirmUntil)
            {
                _resetConfirmUntil = -1f;
                RefreshMetaVisuals();
            }

            _statusTimer -= dt;
            if (_statusTimer <= 0f)
            {
                _statusTimer = StatusRefreshInterval;
                RefreshStatusBar();
            }
        }

        protected override void OnShow()
        {
            base.OnShow();
            _resetConfirmUntil = -1f;
            _scrimUnlockTime = Time.unscaledTime + ScrimOpenGraceSeconds;
            EnsureOverrideSorting();
            ApplyTopSafeAreaOffset();
            SelectTab(_activeTab);
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_POPUP_OPEN);
        }

        protected override void OnHide()
        {
            _resetConfirmUntil = -1f;
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_POPUP_CLOSE);
            base.OnHide();
        }

        private void CaptureBaseOffset()
        {
            if (_capturedBaseOffset || topPanelRect == null) return;
            _baseTopPanelTopOffset = topPanelRect.offsetMax.y;
            _capturedBaseOffset = true;
        }

        private void EnsureOverrideSorting()
        {
            if (overrideCanvas == null) overrideCanvas = GetComponent<Canvas>();
            if (overrideCanvas != null)
            {
                overrideCanvas.overrideSorting = true;
                overrideCanvas.sortingOrder = topSortingOrder;
            }
        }

        private void ApplyTopSafeAreaOffset()
        {
            if (topPanelRect == null) return;
            CaptureBaseOffset();

            var parentRt = topPanelRect.parent as RectTransform;
            float canvasH = parentRt != null && parentRt.rect.height > 1f ? parentRt.rect.height : 1852f;
            float topSafeCanvas = 0f;
            if (Screen.height > 0)
            {
                float topSafePx = Mathf.Max(0f, Screen.height - Screen.safeArea.yMax);
                topSafeCanvas = (topSafePx / Screen.height) * canvasH;
            }

            float targetHeight = Mathf.Min(Mathf.Abs(topPanelRect.sizeDelta.y > 0f ? topPanelRect.sizeDelta.y : 1020f), canvasH * 0.65f);
            float topY = _baseTopPanelTopOffset - topSafeCanvas;
            topPanelRect.anchoredPosition = new Vector2(0f, topY);
            topPanelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, targetHeight);
        }

        // ------------------------------------------------------------------
        // Button Binding (scene references only)
        // ------------------------------------------------------------------

        private void OnScrimClicked()
        {
            float now = Time.unscaledTime;
            if (now < _scrimUnlockTime)
            {
                _scrimUnlockTime = Mathf.Max(_scrimUnlockTime, now + ScrimSpamExtendSeconds);
                return;
            }
            Hide();
        }

        private void BindButtonsOnce()
        {
            if (_buttonsBound) return;
            _buttonsBound = true;

            if (scrimButton != null) scrimButton.onClick.AddListener(OnScrimClicked);
            if (closeButton != null) closeButton.onClick.AddListener(Hide);

            if (tabButtons != null)
            {
                for (int i = 0; i < tabButtons.Length; i++)
                {
                    if (tabButtons[i] == null) continue;
                    CheatTab tab = (CheatTab)i;
                    tabButtons[i].onClick.AddListener(() => SelectTab(tab));
                }
            }

            BindThemeButtons();
            BindSfxButtons();
            BindBuffButtons();
            BindMetaButtons();
        }

        private void BindThemeButtons()
        {
            if (themeButtons != null)
            {
                for (int i = 0; i < themeButtons.Length; i++)
                {
                    var slot = themeButtons[i];
                    if (slot.button == null) continue;
                    string id = slot.themeId;
                    slot.button.onClick.AddListener(() => OnSelectThemeClicked(id));
                }
            }

            if (cycleThemeButton != null) cycleThemeButton.onClick.AddListener(OnCycleThemeClicked);
            if (reApplyThemeButton != null) reApplyThemeButton.onClick.AddListener(() =>
            {
                Services.Get<ThemeService>()?.ApplyToAllLoadedScenes();
                FeedbackTap();
                NotifyHomeAndSelf("Re-applied Theme");
            });
            if (petalsOnButton != null) petalsOnButton.onClick.AddListener(() =>
            {
                Services.Get<ThemeService>()?.SetHomeVisible(true);
                FeedbackTap();
                ShowNotice("Ambient Petals ON");
            });
            if (petalsOffButton != null) petalsOffButton.onClick.AddListener(() =>
            {
                Services.Get<ThemeService>()?.SetHomeVisible(false);
                FeedbackTap();
                ShowNotice("Ambient Petals OFF");
            });
        }

        private void BindSfxButtons()
        {
            if (toggleBgmButton != null) toggleBgmButton.onClick.AddListener(() =>
            {
                var fb = Services.Get<IFeedbackService>();
                if (fb == null) return;
                fb.SetBgmEnabled(!fb.IsBgmEnabled);
                NotifyHomeAndSelf($"BGM -> {(fb.IsBgmEnabled ? "ON" : "OFF")}");
            });
            if (toggleSfxButton != null) toggleSfxButton.onClick.AddListener(() =>
            {
                var fb = Services.Get<IFeedbackService>();
                if (fb == null) return;
                fb.SetSfxEnabled(!fb.IsSfxEnabled);
                NotifyHomeAndSelf($"SFX -> {(fb.IsSfxEnabled ? "ON" : "OFF")}");
            });
            if (toggleHapticButton != null) toggleHapticButton.onClick.AddListener(() =>
            {
                var fb = Services.Get<IFeedbackService>();
                if (fb == null) return;
                fb.SetHapticsEnabled(!fb.IsHapticsEnabled);
                NotifyHomeAndSelf($"Haptic -> {(fb.IsHapticsEnabled ? "ON" : "OFF")}");
            });

            if (sfxTapButton != null) sfxTapButton.onClick.AddListener(() => Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP));
            if (sfxAscendButton != null) sfxAscendButton.onClick.AddListener(() => Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_CORE_DRAGON_ASCEND));
            if (sfxRewardButton != null) sfxRewardButton.onClick.AddListener(() => Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP));
            if (sfxWinButton != null) sfxWinButton.onClick.AddListener(() => Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_RESULT_WIN_FANFARE));
            if (sfxStormButton != null) sfxStormButton.onClick.AddListener(() => Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_BOOST_DRAGON_STORM));
            if (sfxStartButton != null) sfxStartButton.onClick.AddListener(() => Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_CORE_LEVEL_START));

            if (unlockAllPacksButton != null) unlockAllPacksButton.onClick.AddListener(OnUnlockAllPacksClicked);

            if (soundPackButtons != null)
            {
                for (int i = 0; i < soundPackButtons.Length; i++)
                {
                    var slot = soundPackButtons[i];
                    if (slot.button == null) continue;
                    string id = slot.packId;
                    slot.button.onClick.AddListener(() => OnSelectSoundPackClicked(id));
                }
            }
        }

        private void BindBuffButtons()
        {
            if (gems500Button != null) gems500Button.onClick.AddListener(() => AddGemsCheat(500));
            if (gems5000Button != null) gems5000Button.onClick.AddListener(() => AddGemsCheat(5000));
            if (gems50000Button != null) gems50000Button.onClick.AddListener(() => AddGemsCheat(50000));
            if (gemsResetButton != null) gemsResetButton.onClick.AddListener(() =>
            {
                var eco = Services.Get<EconomyService>();
                int cur = eco != null ? eco.Gems : 0;
                if (cur > 0) eco?.AddGems(-cur, "cheat");
                FeedbackTap();
                NotifyHomeAndSelf("Gems = 0");
            });

            if (boostAll10Button != null) boostAll10Button.onClick.AddListener(() =>
            {
                UnlockAllBoostersInSave();
                var eco = Services.Get<EconomyService>();
                eco?.AddBooster(BoosterId.DragonStorm, 10, "cheat");
                eco?.AddBooster(BoosterId.RainbowFish, 10, "cheat");
                eco?.AddBooster(BoosterId.Vortex, 10, "cheat");
                FeedbackReward();
                NotifyHomeAndSelf("+10 All Boosters");
            });
            if (boostStorm5Button != null) boostStorm5Button.onClick.AddListener(() => AddBoosterCheat(BoosterId.DragonStorm, 5, "Dragon Storm"));
            if (boostRainbow5Button != null) boostRainbow5Button.onClick.AddListener(() => AddBoosterCheat(BoosterId.RainbowFish, 5, "Rainbow Fish"));
            if (boostVortex5Button != null) boostVortex5Button.onClick.AddListener(() => AddBoosterCheat(BoosterId.Vortex, 5, "Vortex"));

            if (hearts30mButton != null) hearts30mButton.onClick.AddListener(() =>
            {
                Services.Get<EconomyService>()?.Grant(new Reward(RewardType.InfiniteHearts, 30), "cheat");
                FeedbackReward();
                NotifyHomeAndSelf("+30m Infinite Hearts");
            });
            if (hearts24hButton != null) hearts24hButton.onClick.AddListener(() =>
            {
                Services.Get<EconomyService>()?.Grant(new Reward(RewardType.InfiniteHearts, 1440), "cheat");
                FeedbackReward();
                NotifyHomeAndSelf("+24h Infinite Hearts");
            });
            if (heartsClearButton != null) heartsClearButton.onClick.AddListener(() =>
            {
                MutateSave(d => d.infiniteHeartsExpiryUtcTicks = 0);
                EventBus<HeartsChangedEvent>.Raise(default);
                FeedbackTap();
                NotifyHomeAndSelf("Cleared Inf Hearts");
            });
            if (rainbowBuffAddButton != null) rainbowBuffAddButton.onClick.AddListener(() =>
            {
                Services.Get<EconomyService>()?.Grant(new Reward(RewardType.RareRainbowFish, 1), "cheat");
                FeedbackReward();
                NotifyHomeAndSelf("+1 Pond Capacity Buff");
            });
            if (rainbowBuffClearButton != null) rainbowBuffClearButton.onClick.AddListener(() =>
            {
                MutateSave(d =>
                {
                    d.rareFishExpiryUtcTicks?.Clear();
                    d.rareRainbowFish = 0;
                });
                EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(-1));
                FeedbackTap();
                NotifyHomeAndSelf("Cleared Rainbow Buff");
            });

            if (toggleNoAdsButton != null) toggleNoAdsButton.onClick.AddListener(OnToggleNoAdsClicked);
            if (toggleDragonPassButton != null) toggleDragonPassButton.onClick.AddListener(OnToggleDragonPassClicked);
            if (toggleStarterPackButton != null) toggleStarterPackButton.onClick.AddListener(OnToggleStarterPackClicked);
            if (addFreeAdSkipsButton != null) addFreeAdSkipsButton.onClick.AddListener(() =>
            {
                MutateSave(d => d.freeAdSkipsLeft += 10);
                FeedbackReward();
                NotifyHomeAndSelf("+10 Free Ad Skips");
            });

            if (speed1xButton != null) speed1xButton.onClick.AddListener(() => SetSpeedCheat(1f));
            if (speed2xButton != null) speed2xButton.onClick.AddListener(() => SetSpeedCheat(2f));
            if (speed3xButton != null) speed3xButton.onClick.AddListener(() => SetSpeedCheat(3f));
        }

        private void BindMetaButtons()
        {
            if (lvMinus10Button != null) lvMinus10Button.onClick.AddListener(() => SetLevelDelta(-10));
            if (lvMinus1Button != null) lvMinus1Button.onClick.AddListener(() => SetLevelDelta(-1));
            if (lvPlus1Button != null) lvPlus1Button.onClick.AddListener(() => SetLevelDelta(1));
            if (lvPlus5Button != null) lvPlus5Button.onClick.AddListener(() => SetLevelDelta(5));
            if (lvPlus10Button != null) lvPlus10Button.onClick.AddListener(() => SetLevelDelta(10));
            if (lvSet1Button != null) lvSet1Button.onClick.AddListener(() => SetExactLevel(1));
            if (lvUnlockAllButton != null) lvUnlockAllButton.onClick.AddListener(() => SetExactLevel(20));

            if (streakPlus1Button != null) streakPlus1Button.onClick.AddListener(() => AddStreakCheat(1));
            if (streakPlus5Button != null) streakPlus5Button.onClick.AddListener(() => AddStreakCheat(5));
            if (streakResetButton != null) streakResetButton.onClick.AddListener(() =>
            {
                MutateSave(d =>
                {
                    d.winStreak = 0;
                    d.winStreakChestsClaimed = 0;
                });
                EventBus<DailyTasksChangedEvent>.Raise(default);
                FeedbackTap();
                NotifyHomeAndSelf("Win Streak = 0");
            });

            if (koiUnlockAllButton != null) koiUnlockAllButton.onClick.AddListener(() => UnlockAndClaimAllKoi(Services.Get<FishCollectionService>()));
            if (koiSummonMaxButton != null) koiSummonMaxButton.onClick.AddListener(() => SummonMaxKoi(Services.Get<FishCollectionService>()));

            if (completeDailyButton != null) completeDailyButton.onClick.AddListener(() => CompleteAllDailyTasks(Services.Get<DailyTaskService>()));
            if (resetDailyButton != null) resetDailyButton.onClick.AddListener(() =>
            {
                MutateSave(d =>
                {
                    d.dailyDate = string.Empty;
                    d.giftDate = string.Empty;
                    d.chestDate = string.Empty;
                    d.chestAdClaims = 0;
                    d.dailyBonusClaimed = false;
                });
                Services.Get<DailyTaskService>()?.Refresh();
                EventBus<DailyTasksChangedEvent>.Raise(default);
                FeedbackTap();
                NotifyHomeAndSelf("Reset Daily & Gift");
            });
            if (resetSpinButton != null) resetSpinButton.onClick.AddListener(() =>
            {
                MutateSave(d =>
                {
                    d.spinDate = string.Empty;
                    d.freeSpinsUsed = 0;
                    d.adSpinsUsed = 0;
                    d.gemSpinsUsed = 0;
                    d.spinBonusProgress = 0;
                    d.spinBonusClaimedToday = false;
                });
                FeedbackTap();
                NotifyHomeAndSelf("Reset Lucky Spin");
            });

            if (resetSaveButton != null) resetSaveButton.onClick.AddListener(OnResetSaveClicked);

            if (addFood20Button != null) addFood20Button.onClick.AddListener(() =>
            {
                var feed = Services.Get<KoiFeedService>();
                if (feed?.Config?.foods != null)
                {
                    foreach (var f in feed.Config.foods)
                        if (f != null) feed.AddFood(f.foodId, 20);
                }
                FeedbackReward();
                NotifyHomeAndSelf("+20 All Koi Food");
            });
            if (addExp100Button != null) addExp100Button.onClick.AddListener(() =>
            {
                Services.Get<KoiFeedService>()?.DebugAddExpToAllBlessed(100);
                FeedbackReward();
                NotifyHomeAndSelf("+100 EXP All Koi");
            });
            if (triggerCh2OfferButton != null) triggerCh2OfferButton.onClick.AddListener(() =>
            {
                var cos = Services.Get<ChapterCosmeticService>();
                if (cos != null && cos.DebugTriggerChapterOffer(2))
                {
                    Hide();
                    var router = Services.Get<UIRouter>();
                    router?.Get<ChapterClearPopup>()?.Setup(2);
                    router?.Show<ChapterClearPopup>();
                }
            });
            if (triggerThemeUnlockButton != null) triggerThemeUnlockButton.onClick.AddListener(() =>
            {
                var cos = Services.Get<ChapterCosmeticService>();
                var themeSvc = Services.Get<ThemeService>();
                string curId = themeSvc != null ? themeSvc.CurrentV4ThemeId : "default";
                int targetCh = curId switch
                {
                    "halloween" => 3,
                    "christmas" => 4,
                    _ => 2
                };
                cos?.QueueThemeUnlockPreview(targetCh);
                Hide();
                Router?.Show<HomeScreen>();
                var pop = Router?.Get<ThemeUnlockedPopup>();
                if (pop != null)
                {
                    pop.Setup(targetCh);
                    Router.Show<ThemeUnlockedPopup>();
                }
            });
        }

        // ------------------------------------------------------------------
        // Tab Switching & Visual Refresh
        // ------------------------------------------------------------------

        public void SelectTab(CheatTab tab)
        {
            _activeTab = tab;
            int tabIdx = (int)tab;

            if (tabPages != null)
            {
                for (int i = 0; i < tabPages.Length; i++)
                {
                    if (tabPages[i] != null) tabPages[i].SetActive(i == tabIdx);
                }
            }

            if (tabBackgrounds != null)
            {
                for (int i = 0; i < tabBackgrounds.Length; i++)
                {
                    if (tabBackgrounds[i] != null) tabBackgrounds[i].color = i == tabIdx ? ActiveAccentColor : CardColor;
                }
            }

            if (tabLabels != null)
            {
                for (int i = 0; i < tabLabels.Length; i++)
                {
                    if (tabLabels[i] != null) tabLabels[i].color = i == tabIdx ? Color.white : MutedTextColor;
                }
            }

            RefreshAllVisuals();
            if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
            RebuildLayout();
        }

        private void RefreshAllVisuals()
        {
            RefreshStatusBar();
            RefreshThemeVisuals();
            RefreshSfxVisuals();
            RefreshBuffVisuals();
            RefreshMetaVisuals();
        }

        private void RefreshStatusBar()
        {
            if (statusText == null) return;
            var progress = Services.Get<ProgressService>();
            var eco = Services.Get<EconomyService>();
            var themeSvc = Services.Get<ThemeService>();
            var fb = Services.Get<IFeedbackService>();

            int lv = progress != null ? progress.CurrentLevel : 1;
            int gems = eco != null ? eco.Gems : 0;
            bool isV4 = ThemeService.IsV4Scene(SceneManager.GetActiveScene());
            string themeId = themeSvc != null ? (isV4 ? themeSvc.CurrentV4ThemeId : themeSvc.CurrentThemeId) : "-";
            string packId = fb != null ? fb.ActiveSoundPackId : "-";
            int fps = Mathf.RoundToInt(_fpsSmoothed);

            statusText.text = $"Lv.{lv}  |  {gems} Gems  |  Theme:{themeId}  |  SFX:{packId}  |  {fps} FPS";
        }

        private void RefreshThemeVisuals()
        {
            var themeSvc = Services.Get<ThemeService>();
            bool isV4 = ThemeService.IsV4Scene(SceneManager.GetActiveScene()) &&
                        themeSvc != null && themeSvc.AvailableV4Themes != null && themeSvc.AvailableV4Themes.Count > 0;
            string currentId = themeSvc != null ? (isV4 ? themeSvc.CurrentV4ThemeId : themeSvc.CurrentThemeId) : "-";
            string currentName = themeSvc != null ? themeSvc.GetDisplayName(isV4 ? themeSvc.CurrentV4Theme : themeSvc.CurrentTheme) : "-";

            if (activeThemeHeader != null)
            {
                activeThemeHeader.text = $"ACTIVE THEME ({(isV4 ? "V4" : "Legacy")}): {currentName} [{currentId}]";
            }

            if (themeButtons == null) return;
            for (int i = 0; i < themeButtons.Length; i++)
            {
                var slot = themeButtons[i];
                bool isActive = !string.IsNullOrEmpty(slot.themeId) &&
                                string.Equals(slot.themeId, currentId, StringComparison.OrdinalIgnoreCase);
                if (slot.background != null) slot.background.color = isActive ? PositiveColor : CardColor;
                if (slot.label != null)
                {
                    var def = ResolveThemeDef(themeSvc, isV4, slot.themeId);
                    string display = def != null ? themeSvc.GetDisplayName(def) : slot.themeId;
                    slot.label.text = isActive ? $"[ACTIVE]\n{display}" : $"{display}\n({slot.themeId})";
                }
            }
        }

        private void RefreshSfxVisuals()
        {
            var fb = Services.Get<IFeedbackService>();
            bool bgm = fb != null && fb.IsBgmEnabled;
            bool sfx = fb != null && fb.IsSfxEnabled;
            bool haptic = fb != null && fb.IsHapticsEnabled;

            if (toggleBgmBg != null) toggleBgmBg.color = bgm ? PositiveColor : DangerColor;
            if (toggleBgmLabel != null) toggleBgmLabel.text = $"BGM: {(bgm ? "ON" : "OFF")}";
            if (toggleSfxBg != null) toggleSfxBg.color = sfx ? PositiveColor : DangerColor;
            if (toggleSfxLabel != null) toggleSfxLabel.text = $"SFX: {(sfx ? "ON" : "OFF")}";
            if (toggleHapticBg != null) toggleHapticBg.color = haptic ? PositiveColor : DangerColor;
            if (toggleHapticLabel != null) toggleHapticLabel.text = $"Haptic: {(haptic ? "ON" : "OFF")}";

            string activeId = fb != null ? fb.ActiveSoundPackId : "-";
            string activeName = fb?.ActiveSoundPack != null ? GetSoundPackDisplayName(fb.ActiveSoundPack) : activeId;
            if (soundPacksHeader != null) soundPacksHeader.text = $"SOUND PACKS ({activeName})";

            if (soundPackButtons == null) return;
            var catalog = fb?.SoundPackCatalog;
            for (int i = 0; i < soundPackButtons.Length; i++)
            {
                var slot = soundPackButtons[i];
                bool isActive = !string.IsNullOrEmpty(slot.packId) &&
                                string.Equals(slot.packId, activeId, StringComparison.OrdinalIgnoreCase);
                if (slot.background != null) slot.background.color = isActive ? PositiveColor : CardColor;
                if (slot.label != null)
                {
                    var pack = catalog != null ? catalog.Get(slot.packId) : null;
                    if (pack != null && string.Equals(pack.packId, slot.packId, StringComparison.OrdinalIgnoreCase))
                    {
                        string display = GetSoundPackDisplayName(pack);
                        string mood = string.IsNullOrEmpty(pack.moodTag) ? pack.packId : pack.moodTag;
                        slot.label.text = isActive ? $"[ACTIVE] {display}\n{mood}" : $"{display}\n{mood}";
                    }
                    else
                    {
                        slot.label.text = isActive ? $"[ACTIVE] {slot.packId}" : slot.packId;
                    }
                }
            }
        }

        private void RefreshBuffVisuals()
        {
            var eco = Services.Get<EconomyService>();
            var ads = Services.Get<AdService>();
            var shop = Services.Get<ShopService>();
            var save = Services.Get<SaveService>();

            if (gemsHeader != null) gemsHeader.text = $"GEMS (Now: {(eco != null ? eco.Gems : 0)})";

            int ds = eco != null ? eco.GetBooster(BoosterId.DragonStorm) : 0;
            int rf = eco != null ? eco.GetBooster(BoosterId.RainbowFish) : 0;
            int vx = eco != null ? eco.GetBooster(BoosterId.Vortex) : 0;
            if (boostersHeader != null) boostersHeader.text = $"BOOSTERS (Storm:{ds} | Rainbow:{rf} | Vortex:{vx})";

            bool hasInfHearts = eco != null && eco.HasInfiniteHearts;
            int curHearts = eco != null ? eco.Hearts : 0;
            int maxHearts = eco != null ? eco.MaxHearts : 5;
            int rareCount = Services.Get<FishCollectionService>()?.ActiveRareFishCapacityBonus ?? 0;
            if (heartsBuffHeader != null) heartsBuffHeader.text = $"HEARTS & POND BUFFS ({curHearts}/{maxHearts} | Inf:{(hasInfHearts ? "ON" : "OFF")} | PondBuff:+{rareCount})";

            bool noAds = ads != null && ads.NoAds;
            bool passActive = shop != null && shop.PassActive;
            bool starterBought = shop != null && shop.StarterPackPurchased;
            int freeSkips = save?.Data != null ? save.Data.freeAdSkipsLeft : 0;
            if (vipSpeedHeader != null) vipSpeedHeader.text = $"VIP, ADS & SPEED (FreeSkips:{freeSkips} | Speed:x{Time.timeScale:0.#})";

            if (toggleNoAdsBg != null) toggleNoAdsBg.color = noAds ? PositiveColor : CardColor;
            if (toggleNoAdsLabel != null) toggleNoAdsLabel.text = $"No Ads: {(noAds ? "ON" : "OFF")}";
            if (toggleDragonPassBg != null) toggleDragonPassBg.color = passActive ? PositiveColor : CardColor;
            if (toggleDragonPassLabel != null) toggleDragonPassLabel.text = $"Dragon Pass: {(passActive ? "ON" : "OFF")}";
            if (toggleStarterPackBg != null) toggleStarterPackBg.color = starterBought ? PositiveColor : CardColor;
            if (toggleStarterPackLabel != null) toggleStarterPackLabel.text = $"Starter Pack: {(starterBought ? "ON" : "OFF")}";

            if (speed1xBg != null) speed1xBg.color = Mathf.Approximately(Time.timeScale, 1f) ? ActiveAccentColor : CardColor;
            if (speed2xBg != null) speed2xBg.color = Mathf.Approximately(Time.timeScale, 2f) ? ActiveAccentColor : CardColor;
            if (speed3xBg != null) speed3xBg.color = Mathf.Approximately(Time.timeScale, 3f) ? ActiveAccentColor : CardColor;
        }

        private void RefreshMetaVisuals()
        {
            var progress = Services.Get<ProgressService>();
            var daily = Services.Get<DailyTaskService>();
            var fishSvc = Services.Get<FishCollectionService>();

            int lv = progress != null ? progress.CurrentLevel : 1;
            int streak = daily != null ? daily.WinStreak : 0;
            int claimedKoi = fishSvc != null ? fishSvc.ClaimedCount : 0;
            int totalKoi = fishSvc != null ? fishSvc.TotalCount : 0;
            int summonedKoi = fishSvc != null ? fishSvc.SummonedCount : 0;

            if (levelHeader != null) levelHeader.text = $"LEVEL (Now: Lv.{lv})";
            if (streakHeader != null) streakHeader.text = $"WIN STREAK (Now: {streak})";
            if (koiHeader != null) koiHeader.text = $"KOI SANCTUARY (Claimed:{claimedKoi}/{totalKoi} | Pond:{summonedKoi}/{FishCollectionService.MaxSummonedFish})";

            bool armed = _resetConfirmUntil > Time.unscaledTime;
            if (resetSaveBg != null) resetSaveBg.color = armed ? WarningColor : DangerColor;
            if (resetSaveLabel != null) resetSaveLabel.text = armed ? "TAP AGAIN TO CONFIRM RESET SAVE!" : "Reset All Save Data (Tap x2)";
        }

        // ------------------------------------------------------------------
        // Action Handlers
        // ------------------------------------------------------------------

        private static void SyncThemeOverrideAfterCheatSelect(string themeId)
        {
            var cosSvc = Services.Get<ChapterCosmeticService>();
            if (cosSvc != null)
            {
                MutateSave(d =>
                {
                    if (cosSvc.IsThemeUnlocked(themeId))
                    {
                        d.equippedThemeOverrideId = themeId;
                    }
                    else
                    {
                        var curCh = cosSvc.CurrentChapter;
                        if (curCh != null && string.Equals(curCh.themeId, themeId, StringComparison.OrdinalIgnoreCase))
                            d.equippedThemeOverrideId = "";
                    }
                });
            }
            EventBus<CosmeticCollectionChangedEvent>.Raise(new CosmeticCollectionChangedEvent());
        }

        private void OnSelectThemeClicked(string themeId)
        {
            var themeSvc = Services.Get<ThemeService>();
            if (themeSvc == null || string.IsNullOrEmpty(themeId)) return;
            if (themeSvc.SetTheme(themeId, save: true))
            {
                SyncThemeOverrideAfterCheatSelect(themeId);
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TOGGLE_SWITCH, FeedbackContext.WithToggle(true));
                NotifyHomeAndSelf($"Theme -> {themeId}");
            }
        }

        private void OnCycleThemeClicked()
        {
            var themeSvc = Services.Get<ThemeService>();
            if (themeSvc == null) return;
            bool isV4 = ThemeService.IsV4Scene(SceneManager.GetActiveScene()) &&
                        themeSvc.AvailableV4Themes != null && themeSvc.AvailableV4Themes.Count > 0;
            var list = isV4 ? themeSvc.AvailableV4Themes : themeSvc.AvailableThemes;
            string currentId = isV4 ? themeSvc.CurrentV4ThemeId : themeSvc.CurrentThemeId;
            if (list == null || list.Count == 0) return;

            int idx = -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && string.Equals(list[i].themeId, currentId, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            var next = list[(idx + 1) % list.Count];
            if (next != null && themeSvc.SetTheme(next.themeId, save: true))
            {
                SyncThemeOverrideAfterCheatSelect(next.themeId);
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TOGGLE_SWITCH, FeedbackContext.WithToggle(true));
                NotifyHomeAndSelf($"Theme -> {themeSvc.GetDisplayName(next)}");
            }
        }

        private void OnUnlockAllPacksClicked()
        {
            var fb = Services.Get<IFeedbackService>();
            var packs = fb?.SoundPackCatalog?.packs;
            if (packs == null) return;

            int unlocked = 0;
            for (int i = 0; i < packs.Count; i++)
            {
                if (packs[i] != null && fb.UnlockSoundPack(packs[i].packId))
                {
                    unlocked++;
                }
            }
            fb.Play(FeedbackId.SFX_META_REWARD_POPUP);
            NotifyHomeAndSelf($"Unlocked {unlocked} sound packs");
        }

        private void OnSelectSoundPackClicked(string packId)
        {
            var fb = Services.Get<IFeedbackService>();
            if (fb == null || string.IsNullOrEmpty(packId)) return;

            fb.UnlockSoundPack(packId);
            if (fb.SwitchSoundPack(packId, persistToSave: true, immediateBgmSwap: true))
            {
                fb.Play(FeedbackId.SFX_META_REWARD_POPUP);
                NotifyHomeAndSelf($"SFX Pack -> {packId}");
            }
        }

        private void AddGemsCheat(int amount)
        {
            Services.Get<EconomyService>()?.AddGems(amount, "cheat");
            FeedbackReward();
            NotifyHomeAndSelf($"+{amount} Gems");
        }

        private void AddBoosterCheat(BoosterId id, int amount, string title)
        {
            UnlockBoosterInSave(id);
            Services.Get<EconomyService>()?.AddBooster(id, amount, "cheat");
            FeedbackTap();
            NotifyHomeAndSelf($"+{amount} {title}");
        }

        private void OnToggleNoAdsClicked()
        {
            var ads = Services.Get<AdService>();
            bool current = ads != null && ads.NoAds;
            if (!current)
            {
                ads?.SetNoAds();
            }
            else
            {
                MutateSave(d => d.noAds = false);
                EventBus<NoAdsChangedEvent>.Raise(new NoAdsChangedEvent { noAds = false });
            }
            FeedbackTap();
            NotifyHomeAndSelf($"No Ads -> {(!current ? "ON" : "OFF")}");
        }

        private void OnToggleDragonPassClicked()
        {
            var shop = Services.Get<ShopService>();
            bool current = shop != null && shop.PassActive;
            int passDays = shop?.Catalog != null && shop.Catalog.dragonPassDays > 0 ? shop.Catalog.dragonPassDays : 7;
            int passFreeAds = shop?.Catalog != null ? shop.Catalog.dragonPassFreeAds : 10;

            MutateSave(d =>
            {
                if (!current)
                {
                    d.passActive = true;
                    d.passExpiresUtcTicks = DateTime.UtcNow.AddDays(passDays).Ticks;
                    d.passDaysClaimed = 0;
                    d.passFreeAdsLeft = passFreeAds;
                    d.passClaimDate = string.Empty;
                }
                else
                {
                    d.passActive = false;
                    d.passExpiresUtcTicks = 0;
                }
            });
            FeedbackTap();
            NotifyHomeAndSelf($"Dragon Pass -> {(!current ? "ON" : "OFF")}");
        }

        private void OnToggleStarterPackClicked()
        {
            var shop = Services.Get<ShopService>();
            bool current = shop != null && shop.StarterPackPurchased;
            MutateSave(d => d.starterPackPurchased = !current);
            FeedbackTap();
            NotifyHomeAndSelf($"Starter Pack -> {(!current ? "ON" : "OFF")}");
        }

        private void SetSpeedCheat(float scale)
        {
            Time.timeScale = scale;
            FeedbackTap();
            NotifyHomeAndSelf($"TimeScale = x{scale:0.#}");
        }

        private void AddStreakCheat(int delta)
        {
            MutateSave(d =>
            {
                d.winStreak += delta;
                if (d.winStreak > d.bestWinStreak) d.bestWinStreak = d.winStreak;
            });
            EventBus<DailyTasksChangedEvent>.Raise(default);
            FeedbackReward();
            NotifyHomeAndSelf($"+{delta} Win Streak");
        }

        private void OnResetSaveClicked()
        {
            if (_resetConfirmUntil < Time.unscaledTime)
            {
                _resetConfirmUntil = Time.unscaledTime + 3.0f;
                FeedbackTap();
                RefreshMetaVisuals();
                return;
            }

            _resetConfirmUntil = -1f;
            var save = Services.Get<SaveService>();
            int startGems = GameServices.Config?.economy != null ? GameServices.Config.economy.startGems : 100;
            FirestoreCloudService.MarkPendingCloudReset();
            DragonLeagueTabView.ClearCloudCache();
            save?.ResetAll(startGems);
            Services.Get<IFeedbackService>()?.ResetToDefaultSoundPack();
            Services.Get<ChapterCosmeticService>()?.ResetRuntimeState();
            Services.Get<DailyTaskService>()?.Refresh();
            _ = Services.Get<FirestoreCloudService>()?.ResetCloudPlayerDataAndRotateAccountAsync();
            EventBus<GemsChangedEvent>.Raise(new GemsChangedEvent { value = save?.Data?.gems ?? startGems, delta = 0, placement = "cheat_reset" });
            EventBus<HeartsChangedEvent>.Raise(default);
            EventBus<NoAdsChangedEvent>.Raise(new NoAdsChangedEvent { noAds = false });
            EventBus<DailyTasksChangedEvent>.Raise(default);
            EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(-1));
            FindFirstObjectByType<DragonLeagueTabView>(FindObjectsInactive.Include)?.OnCloudResetTriggered();
            FeedbackTap();
            NotifyHomeAndSelf("Save Reset Complete");
        }

        // ------------------------------------------------------------------
        // Save Mutation Helpers (ShadowStateLedger-safe)
        // ------------------------------------------------------------------

        private static void MutateSave(Action<PlayerData> mutate)
        {
            var save = Services.Get<SaveService>();
            if (save?.Data == null) return;
            save.VerifyIntegrity();
            mutate(save.Data);
            save.CommitAuthorizedMutation();
        }

        private static void UnlockBoosterInSave(BoosterId id)
        {
            MutateSave(d =>
            {
                int idx = (int)id;
                if (d.boosterUnlocked == null || d.boosterUnlocked.Length <= idx)
                    Array.Resize(ref d.boosterUnlocked, Enum.GetValues(typeof(BoosterId)).Length);
                d.boosterUnlocked[idx] = true;
            });
        }

        private static void UnlockAllBoostersInSave()
        {
            MutateSave(d =>
            {
                int n = Enum.GetValues(typeof(BoosterId)).Length;
                if (d.boosterUnlocked == null || d.boosterUnlocked.Length < n)
                    Array.Resize(ref d.boosterUnlocked, n);
                for (int i = 0; i < n; i++) d.boosterUnlocked[i] = true;
            });
        }

        private void SetLevelDelta(int delta)
        {
            var save = Services.Get<SaveService>();
            if (save?.Data == null) return;
            SetExactLevel(Mathf.Max(1, save.Data.level + delta));
        }

        private void SetExactLevel(int targetLevel)
        {
            int clamped = Mathf.Max(1, targetLevel);
            int prevLevel = Services.Get<SaveService>()?.Data?.level ?? 1;
            MutateSave(d => d.level = clamped);
            Services.Get<ChapterCosmeticService>()?.OnPlayerLevelChanged(prevLevel, clamped);
            FeedbackTap();
            NotifyHomeAndSelf($"Level -> {clamped}");
        }

        private void UnlockAndClaimAllKoi(FishCollectionService fishSvc)
        {
            if (fishSvc == null) return;
            int total = fishSvc.TotalCount;
            int steps = FishCollectionService.MaxBlessingSteps;
            MutateSave(d =>
            {
                int maxId = 28;
                for (int i = 0; i < total; i++)
                {
                    var def = fishSvc.GetFishByIndex(i);
                    if (def != null && def.id > maxId) maxId = def.id;
                }
                int req = maxId + 1;
                if (d.fishUnlockSeen == null || d.fishUnlockSeen.Length < req) Array.Resize(ref d.fishUnlockSeen, req);
                if (d.fishGrafted == null || d.fishGrafted.Length < req) Array.Resize(ref d.fishGrafted, req);
                if (d.fishClaimed == null || d.fishClaimed.Length < req) Array.Resize(ref d.fishClaimed, req);
                if (d.fishBlessingSteps == null || d.fishBlessingSteps.Length < req) Array.Resize(ref d.fishBlessingSteps, req);

                for (int i = 0; i < total; i++)
                {
                    var def = fishSvc.GetFishByIndex(i);
                    if (def == null || def.id < 0 || def.IsRainbow) continue;
                    d.fishUnlockSeen[def.id] = true;
                    d.fishGrafted[def.id] = true;
                    d.fishClaimed[def.id] = true;
                    d.fishBlessingSteps[def.id] = steps;
                }
            });
            EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(-1));
            FeedbackReward();
            NotifyHomeAndSelf("Unlocked & Claimed All Koi");
        }

        private void SummonMaxKoi(FishCollectionService fishSvc)
        {
            if (fishSvc == null) return;
            int maxSummon = FishCollectionService.MaxSummonedFish;
            int total = fishSvc.TotalCount;
            MutateSave(d =>
            {
                if (d.fishSummoned == null) d.fishSummoned = new bool[29];
                for (int i = 0; i < d.fishSummoned.Length; i++) d.fishSummoned[i] = false;

                int count = 0;
                for (int i = 0; i < total && count < maxSummon; i++)
                {
                    var def = fishSvc.GetFishByIndex(i);
                    if (def == null || def.id < 0 || def.IsRainbow) continue;
                    if (def.id >= d.fishSummoned.Length) Array.Resize(ref d.fishSummoned, def.id + 1);
                    if (d.fishUnlockSeen != null && def.id < d.fishUnlockSeen.Length) d.fishUnlockSeen[def.id] = true;
                    if (d.fishGrafted != null && def.id < d.fishGrafted.Length) d.fishGrafted[def.id] = true;
                    if (d.fishClaimed != null && def.id < d.fishClaimed.Length) d.fishClaimed[def.id] = true;
                    d.fishSummoned[def.id] = true;
                    count++;
                }
            });
            EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(-1));
            FeedbackReward();
            NotifyHomeAndSelf($"Summoned {maxSummon} Koi");
        }

        private void CompleteAllDailyTasks(DailyTaskService daily)
        {
            if (daily == null) return;
            daily.Refresh();
            MutateSave(d =>
            {
                int n = daily.Count;
                if (d.dailyProgress == null || d.dailyProgress.Length < n)
                    Array.Resize(ref d.dailyProgress, n);
                for (int i = 0; i < n; i++)
                {
                    var t = daily.Get(i);
                    if (t != null) d.dailyProgress[i] = Mathf.Max(d.dailyProgress[i], t.target);
                }
            });
            EventBus<DailyTasksChangedEvent>.Raise(default);
            FeedbackReward();
            NotifyHomeAndSelf("Completed Daily Tasks");
        }

        private void NotifyHomeAndSelf(string toastMsg)
        {
            ShowNotice(toastMsg);
            RefreshAllVisuals();
            var home = Services.Get<UIRouter>()?.Get<HomeScreen>() ?? FindFirstObjectByType<HomeScreen>(FindObjectsInactive.Include);
            home?.Refresh();
        }

        private static void ShowNotice(string message)
        {
            if (!string.IsNullOrEmpty(message))
            {
                Toast.Show($"[Cheat] {message}");
            }
        }

        private static void FeedbackTap() => Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
        private static void FeedbackReward() => Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);

        private static ThemeDefinition ResolveThemeDef(ThemeService svc, bool isV4, string id)
        {
            if (svc == null || string.IsNullOrEmpty(id)) return null;
            var list = isV4 ? svc.AvailableV4Themes : svc.AvailableThemes;
            if (list == null) return null;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && string.Equals(list[i].themeId, id, StringComparison.OrdinalIgnoreCase))
                    return list[i];
            }
            return null;
        }

        private static string GetSoundPackDisplayName(SoundPackDefinition pack)
        {
            if (pack == null) return "-";
            var loc = LocalizationManager.Instance;
            if (loc != null && !string.IsNullOrEmpty(pack.displayNameKey))
            {
                return loc.GetWithFallback(pack.displayNameKey, pack.fallbackDisplayName);
            }
            return string.IsNullOrEmpty(pack.fallbackDisplayName) ? pack.packId : pack.fallbackDisplayName;
        }
    }
}
