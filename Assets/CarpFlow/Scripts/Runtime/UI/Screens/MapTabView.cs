using System.Globalization;
using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Level Progression Map tab showing current chapter, winding 5-level path, difficulty tag, and Play button.
    /// </summary>
    public class MapTabView : MonoBehaviour
    {
        private static readonly string[] FallbackChapterNames =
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

        private static int LevelsPerChapter =>
            Mathf.Max(1,
                GameServices.Config?.chapterMonetization != null && GameServices.Config.chapterMonetization.levelsPerChapter > 0
                    ? GameServices.Config.chapterMonetization.levelsPerChapter
                    : (GameServices.Config?.metaProgression != null ? GameServices.Config.metaProgression.levelsPerChapter : 15));

        private static string[] ChapterNames
        {
            get
            {
                var arr = GameServices.Config?.metaProgression?.chapterNames;
                return arr != null && arr.Length > 0 ? arr : FallbackChapterNames;
            }
        }

        [Header("Backdrop")]
        [SerializeField] private RectTransform mapBgRect;
        [SerializeField] private Image mapBgImage;

        [Header("Chapter Header & Progress")]
        [SerializeField] private Button chapterBannerButton;
        [SerializeField] private TMP_Text chapterNumberText;
        [SerializeField] private TMP_Text chapterTitleText;
        [SerializeField] private SlicedFilledImage chapterProgressFill;
        [SerializeField] private TMP_Text chapterProgressText;
        [SerializeField] private Button chapterChestButton;

        [Header("Level Nodes (5 Slots Bottom -> Top)")]
        [SerializeField] private Button[] nodeButtons;
        [SerializeField] private Image[] nodeBgImages;
        [SerializeField] private TMP_Text[] nodeNumberTexts;
        [SerializeField] private GameObject[] nodeStarGroups;
        [SerializeField] private RectTransform nodeDifficultyBadge;
        [SerializeField] private TMP_Text nodeDifficultyText;
        [SerializeField] private Image nodeDifficultyBadgeBg;
        [SerializeField] private Sprite doneNodeSprite;
        [SerializeField] private Sprite currentNodeSprite;
        [SerializeField] private Sprite upcomingNodeSprite;
        [SerializeField] private Sprite currentNormalNodeSprite;
        [SerializeField] private Sprite currentHardNodeSprite;
        [SerializeField] private Sprite currentSuperHardNodeSprite;
        [SerializeField] private Sprite upcomingHardNodeSprite;
        [SerializeField] private Sprite upcomingSuperHardNodeSprite;
        [SerializeField] private Sprite hardDiffTagSprite;
        [SerializeField] private Sprite superHardDiffTagSprite;
        [SerializeField] private Sprite starFilledSprite;
        [SerializeField] private Sprite starEmptySprite;

        [Header("Play CTA")]
        [SerializeField] private Button playButton;
        [SerializeField] private HomeScreen homeScreen;

        [Header("Mode Switcher")]
        [SerializeField] private Button adventureTabBtn;
        [SerializeField] private Button challengeTabBtn;
        [SerializeField] private Image adventureTabBg;
        [SerializeField] private Image challengeTabBg;
        [SerializeField] private TMP_Text adventureTabLabel;
        [SerializeField] private TMP_Text challengeTabLabel;
        [SerializeField] private Sprite activeModeTabSprite;

        [Header("Challenge Mode UI")]
        [SerializeField] private GameObject chapterBannerRoot;
        [SerializeField] private GameObject adventureBottomDockRoot;
        [SerializeField] private GameObject challengeTwilightTint;
        [SerializeField] private GameObject challengeSeasonBannerRoot;
        [SerializeField] private TMP_Text challengeSeasonText;
        [SerializeField] private GameObject challengeBottomDockRoot;
        [SerializeField] private Button myLeagueChipButton;
        [SerializeField] private TMP_Text myLeagueTierRankText;
        [SerializeField] private TMP_Text myLeagueScoreText;
        [SerializeField] private SlicedFilledImage challengeProgressFill;
        [SerializeField] private TMP_Text challengeProgressText;
        [SerializeField] private Button challengeChestButton;
        [SerializeField] private Button playChallengeButton;

        [Header("Challenge Node Sprites")]
        [SerializeField] private Sprite challengeDoneNodeSprite;
        [SerializeField] private Sprite challengeCurrentNodeSprite;
        [SerializeField] private Sprite challengeUpcomingNodeSprite;
        [SerializeField] private Sprite challengeBossNodeSprite;

        private static readonly Vector2[] AlignedRiverAnchors =
        {
            new Vector2(0.464f, 0.312f), // Node_0: foreground wide merge bowl
            new Vector2(0.614f, 0.398f), // Node_1: lower-right bend
            new Vector2(0.402f, 0.492f), // Node_2: middle-left bend
            new Vector2(0.518f, 0.564f), // Node_3: upper-right bend
            new Vector2(0.500f, 0.635f), // Node_4: farthest river mouth below Dragon Gate
        };

        // Perspective depth scaling receding smoothly from foreground Node_0 -> Dragon Gate Node_4
        private static readonly float[] RiverNodeDepthScales =
        {
            1.28f, // Node_0: foreground wide bowl
            1.16f, // Node_1: lower-right bend
            1.04f, // Node_2: middle-left bend
            0.92f, // Node_3: upper-right bend
            0.80f, // Node_4: farthest river mouth below Dragon Gate
        };

        private static readonly Vector2[] ClassicRiverAnchors = AlignedRiverAnchors;
        private static readonly Vector2[] TetRiverAnchors = AlignedRiverAnchors;
        private static readonly Vector2[] ChristmasRiverAnchors = AlignedRiverAnchors;
        private static readonly Vector2[] HalloweenRiverAnchors = AlignedRiverAnchors;

        private int _currentLevel = 1;
        private int _startLevel = 1;
        private int _previewChapterNumber;
        private bool _isChallengeMode;
        private int _currentNodeSlot = -1;
        private float _currentNodeScale = 1f;
        private ThemeDefinition _lastAppliedTheme;
        private float _offlineCheckAccum;

        public bool IsChallengeMode => _isChallengeMode;

        private void Update()
        {
            if (!Application.isPlaying || !_isChallengeMode) return;
            _offlineCheckAccum += Time.unscaledDeltaTime;
            if (_offlineCheckAccum >= 1.5f)
            {
                _offlineCheckAccum = 0f;
                if (!FirestoreCloudService.IsNetworkAvailable())
                {
                    Toast.Show("ui.common.internet_required_challenge");
                    _isChallengeMode = false;
                    Refresh();
                }
            }
        }

        private void Awake()
        {
            UIView.EnsureSubCanvas(gameObject, interactive: true);
            if (homeScreen == null) homeScreen = GetComponentInParent<HomeScreen>(true);
            if (mapBgRect == null) mapBgRect = transform.Find("Bg") as RectTransform;
            if (mapBgImage == null && mapBgRect != null) mapBgImage = mapBgRect.GetComponent<Image>();
            if (chapterBannerButton == null && chapterBannerRoot != null)
                chapterBannerButton = chapterBannerRoot.GetComponent<Button>();
            if (chapterBannerButton != null) chapterBannerButton.onClick.AddListener(OnChapterBannerClicked);
            if (playButton != null) playButton.onClick.AddListener(OnPlayClicked);
            if (chapterChestButton != null) chapterChestButton.onClick.AddListener(OnChestClicked);
            if (adventureTabBtn != null) adventureTabBtn.onClick.AddListener(() => SetMode(false));
            if (challengeTabBtn != null) challengeTabBtn.onClick.AddListener(() => SetMode(true));
            if (myLeagueChipButton != null)
            {
                myLeagueChipButton.onClick.AddListener(() =>
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                    homeScreen?.SwitchTab("League");
                });
            }
            if (challengeChestButton != null) challengeChestButton.onClick.AddListener(OnChallengeChestClicked);
            if (playChallengeButton != null) playChallengeButton.onClick.AddListener(OnPlayChallengeClicked);

            var curPlus = transform.Find("Currency/PlusBtn")?.GetComponent<Button>();
            if (curPlus != null)
            {
                curPlus.onClick.RemoveAllListeners();
                curPlus.onClick.AddListener(() =>
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                    homeScreen?.SwitchTab("Shop");
                });
            }

            if (nodeButtons != null)
            {
                for (int i = 0; i < nodeButtons.Length; i++)
                {
                    int idx = i;
                    if (nodeButtons[i] != null) nodeButtons[i].onClick.AddListener(() => OnNodeClicked(idx));
                }
            }
        }

        private void OnEnable()
        {
            _previewChapterNumber = 0;
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            EventBus<CosmeticCollectionChangedEvent>.Subscribe(OnCosmeticChanged);
            EventBus<LevelWonEvent>.Subscribe(OnLevelWon);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            Refresh();
        }

        private void OnDisable()
        {
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            EventBus<CosmeticCollectionChangedEvent>.Unsubscribe(OnCosmeticChanged);
            EventBus<LevelWonEvent>.Unsubscribe(OnLevelWon);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled) UpdateResponsiveRiverLayout();
        }

        private void OnLanguageChanged(string _) => Refresh();

        private void OnThemeChanged(ThemeChangedEvent _) => Refresh();
        private void OnCosmeticChanged(CosmeticCollectionChangedEvent _) => Refresh();
        private void OnLevelWon(LevelWonEvent _) => Refresh();

        private ThemeDefinition GetActiveV4Theme()
        {
            if (!ThemeService.IsV4Scene(gameObject.scene)) return null;
            return Services.Get<ThemeService>()?.CurrentV4Theme ?? _lastAppliedTheme;
        }

        public void ApplyV4ThemeColors(ThemeDefinition theme)
        {
            _lastAppliedTheme = theme;
            UpdateModeSwitcherVisuals(theme);
            UpdateResponsiveRiverLayout(theme);
        }

        private static LevelDifficulty GetLevelDifficulty(int levelNumber)
        {
            var curveSvc = Services.Get<LevelCurveService>();
            var def = curveSvc != null ? curveSvc.Get(levelNumber) : GameServices.Config?.levels?.Get(levelNumber);
            return def != null ? def.difficulty : LevelDifficulty.Normal;
        }

        private bool IsChallengeUnlocked()
        {
            var prog = Services.Get<ProgressService>();
            if (prog != null) return prog.IsFeatureUnlocked(FeatureId.League);
            var meta = GameServices.Config != null ? GameServices.Config.metaProgression : null;
            int unlockLv = meta != null ? meta.GetUnlockLevel(FeatureId.League) : 16;
            return _currentLevel >= unlockLv;
        }

        private int GetChallengeUnlockLevel()
        {
            var prog = Services.Get<ProgressService>();
            if (prog != null) return prog.GetFeatureUnlockLevel(FeatureId.League);
            var meta = GameServices.Config != null ? GameServices.Config.metaProgression : null;
            return meta != null ? meta.GetUnlockLevel(FeatureId.League) : 16;
        }

        public void SetMode(bool isChallenge)
        {
            if (isChallenge && !IsChallengeUnlocked())
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                if (challengeTabBtn != null && Application.isPlaying)
                {
                    var rt = challengeTabBtn.transform as RectTransform;
                    if (rt != null)
                    {
                        rt.DOKill();
                        rt.localScale = Vector3.one;
                        rt.DOPunchScale(Vector3.one * 0.08f, 0.24f, 6, 0.7f).SetUpdate(true);
                    }
                }
                homeScreen?.ShowFeatureLockedToast(FeatureId.League, autoHide: true, customNameKey: "ui.ftue.name.challenge");
                return;
            }
            if (isChallenge && !FirestoreCloudService.IsNetworkAvailable())
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                if (challengeTabBtn != null && Application.isPlaying)
                {
                    var rt = challengeTabBtn.transform as RectTransform;
                    if (rt != null)
                    {
                        rt.DOKill();
                        rt.localScale = Vector3.one;
                        rt.DOPunchScale(Vector3.one * 0.08f, 0.24f, 6, 0.7f).SetUpdate(true);
                    }
                }
                Toast.Show("ui.common.internet_required_challenge");
                return;
            }
            if (isChallenge && Application.isPlaying)
            {
                _ = Services.Get<FirestoreCloudService>()?.RetryConnectIfNeededSafeAsync();
                _ = CarpFlow.RemoteConfig.Remote.RefreshAsync();
            }
            if (_isChallengeMode == isChallenge)
            {
                Refresh();
                return;
            }
            _isChallengeMode = isChallenge;
            if (Application.isPlaying)
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_SWITCH);
            Refresh();
        }

        public void Refresh()
        {
            var progressSvc = Services.Get<ProgressService>();
            _currentLevel = progressSvc != null ? Mathf.Max(1, progressSvc.CurrentLevel) : 1;
            bool challengeUnlocked = IsChallengeUnlocked();
            if (_isChallengeMode && (!challengeUnlocked || !FirestoreCloudService.IsNetworkAvailable()))
                _isChallengeMode = false;

            UpdateModeSwitcherVisuals();
            var loc = LocalizationManager.Instance;
            if (adventureTabLabel != null && loc != null)
            {
                adventureTabLabel.text = loc.GetWithFallback("ui.map.adventure", "Adventure");
                loc.ApplyFontAndMaterial(adventureTabLabel);
            }
            if (challengeTabLabel != null && loc != null)
            {
                challengeTabLabel.text = loc.GetWithFallback("ui.map.challenge", "Challenge");
                loc.ApplyFontAndMaterial(challengeTabLabel);
            }
            var rankTagLbl = challengeTabBtn != null ? challengeTabBtn.transform.Find("BxhTag/Label")?.GetComponent<TMP_Text>() : null;
            if (rankTagLbl != null)
            {
                if (!challengeUnlocked)
                {
                    int reqLv = GetChallengeUnlockLevel();
                    rankTagLbl.text = loc != null
                        ? loc.GetWithFallback("ui.fish_collection.level_lock", $"Lv. {reqLv}", reqLv)
                        : $"Lv. {reqLv}";
                }
                else
                {
                    rankTagLbl.text = loc != null ? loc.GetWithFallback("ui.map.rank_tag", "RANK") : "RANK";
                }
                loc?.ApplyFontAndMaterial(rankTagLbl);
            }

            if (chapterBannerRoot != null) chapterBannerRoot.SetActive(!_isChallengeMode);
            if (adventureBottomDockRoot != null) adventureBottomDockRoot.SetActive(!_isChallengeMode);
            if (challengeTwilightTint != null) challengeTwilightTint.SetActive(_isChallengeMode);
            if (challengeSeasonBannerRoot != null) challengeSeasonBannerRoot.SetActive(_isChallengeMode);
            if (challengeBottomDockRoot != null) challengeBottomDockRoot.SetActive(_isChallengeMode);

            if (_isChallengeMode)
            {
                RefreshChallengeMode();
                return;
            }

            var progress = Services.Get<ProgressService>();
            _currentLevel = progress != null ? Mathf.Max(1, progress.CurrentLevel) : 1;

            int currentChapterNumber = ((_currentLevel - 1) / LevelsPerChapter) + 1;
            int displayChapterNumber = _previewChapterNumber > 0 ? _previewChapterNumber : currentChapterNumber;
            if (displayChapterNumber == currentChapterNumber) _previewChapterNumber = 0;

            int chapterIndex = displayChapterNumber - 1;
            bool isViewingPast = _previewChapterNumber > 0 && displayChapterNumber < currentChapterNumber;
            int chapterDone = isViewingPast ? LevelsPerChapter : ((_currentLevel - 1) % LevelsPerChapter);
            int chapSlot = chapterIndex % ChapterNames.Length;
            string rawChapterTitle = ChapterNames[chapSlot];
            string chapterTitle = loc != null
                ? loc.GetWithFallback($"ui.map.chapter_name.{chapSlot}", rawChapterTitle)
                : rawChapterTitle;
            var chDef = Services.Get<ChapterCosmeticService>()?.Config?.GetByChapter(chapterIndex + 1)
                ?? GameServices.Config?.chapterMonetization?.GetByChapter(chapterIndex + 1);
            if (chDef != null && !string.IsNullOrEmpty(chDef.themeName))
            {
                chapterTitle = chDef.themeName;
            }

            if (chapterNumberText != null)
            {
                chapterNumberText.text = loc != null
                    ? loc.GetWithFallback("ui.map.chapter_fmt", $"CHAPTER {chapterIndex + 1}", chapterIndex + 1)
                    : $"CHAPTER {chapterIndex + 1}";
                loc?.ApplyFontAndMaterial(chapterNumberText);
            }
            if (chapterTitleText != null)
            {
                chapterTitleText.text = chapterTitle;
                loc?.ApplyFontAndMaterial(chapterTitleText);
            }
            if (chapterProgressFill != null) chapterProgressFill.fillAmount = (float)chapterDone / LevelsPerChapter;
            if (chapterProgressText != null) chapterProgressText.text = $"{chapterDone} / {LevelsPerChapter}";

            if (_previewChapterNumber > 0)
            {
                int chClear = displayChapterNumber * LevelsPerChapter;
                int slotLen = Mathf.Max(1, nodeNumberTexts != null ? nodeNumberTexts.Length : 5);
                _startLevel = Mathf.Max(1, chClear - slotLen + 1);
            }
            else
            {
                _startLevel = Mathf.Max(1, _currentLevel - 2);
            }
            int count = nodeNumberTexts != null ? nodeNumberTexts.Length : 0;
            _currentNodeSlot = -1;

            for (int i = 0; i < count; i++)
            {
                int nodeLv = _startLevel + i;
                bool isDone = nodeLv < _currentLevel;
                bool isCurrent = nodeLv == _currentLevel;
                var nodeDiff = GetLevelDifficulty(nodeLv);

                if (nodeNumberTexts[i] != null)
                {
                    nodeNumberTexts[i].text = nodeLv.ToString();
                    nodeNumberTexts[i].rectTransform.anchoredPosition = isDone ? new Vector2(0f, 14f) : new Vector2(0f, 2f);
                }

                if (nodeBgImages != null && i < nodeBgImages.Length && nodeBgImages[i] != null)
                {
                    Sprite nodeSpr;
                    if (isDone)
                    {
                        nodeSpr = doneNodeSprite;
                    }
                    else if (isCurrent)
                    {
                        nodeSpr = nodeDiff == LevelDifficulty.SuperHard
                            ? (currentSuperHardNodeSprite != null ? currentSuperHardNodeSprite : currentNodeSprite)
                            : (nodeDiff == LevelDifficulty.Hard
                                ? (currentHardNodeSprite != null ? currentHardNodeSprite : currentNodeSprite)
                                : (currentNormalNodeSprite != null ? currentNormalNodeSprite : upcomingNodeSprite));
                    }
                    else
                    {
                        nodeSpr = nodeDiff == LevelDifficulty.SuperHard && upcomingSuperHardNodeSprite != null
                            ? upcomingSuperHardNodeSprite
                            : (nodeDiff == LevelDifficulty.Hard && upcomingHardNodeSprite != null
                                ? upcomingHardNodeSprite
                                : upcomingNodeSprite);
                    }

                    if (nodeSpr != null) nodeBgImages[i].sprite = nodeSpr;
                    if (isCurrent) _currentNodeSlot = i;
                }

                if (nodeStarGroups != null && i < nodeStarGroups.Length && nodeStarGroups[i] != null)
                {
                    nodeStarGroups[i].SetActive(isDone);
                    if (isDone)
                    {
                        int bestStars = progress != null ? progress.GetBestStars(nodeLv) : 3;
                        Transform stParent = nodeStarGroups[i].transform;
                        for (int s = 0; s < stParent.childCount && s < 3; s++)
                        {
                            var sImg = stParent.GetChild(s).GetComponent<Image>();
                            if (sImg == null) continue;
                            bool earned = s < bestStars;
                            if (starFilledSprite != null && starEmptySprite != null)
                            {
                                sImg.sprite = earned ? starFilledSprite : starEmptySprite;
                                sImg.color = Color.white;
                            }
                            else
                            {
                                sImg.color = earned ? Color.white : new Color(0.18f, 0.24f, 0.36f, 0.55f);
                            }
                        }
                    }
                }
            }

            if (nodeDifficultyBadge != null)
            {
                var diff = GetLevelDifficulty(_currentLevel);
                bool showDiff = (diff == LevelDifficulty.Hard || diff == LevelDifficulty.SuperHard) && _currentNodeSlot >= 0;
                nodeDifficultyBadge.gameObject.SetActive(showDiff);
                if (showDiff)
                {
                    if (nodeDifficultyText != null)
                    {
                        string key = diff == LevelDifficulty.SuperHard ? "ui.difficulty.super_hard_short" : "ui.difficulty.hard_short";
                        string fb = diff == LevelDifficulty.SuperHard ? "Super Hard" : "Hard";
                        nodeDifficultyText.text = loc != null ? loc.GetWithFallback(key, fb) : fb;
                        loc?.ApplyFontAndMaterial(nodeDifficultyText);
                    }
                    var bgImg = nodeDifficultyBadgeBg != null ? nodeDifficultyBadgeBg : nodeDifficultyBadge.GetComponent<Image>();
                    if (bgImg != null)
                    {
                        var tagSpr = diff == LevelDifficulty.SuperHard ? superHardDiffTagSprite : hardDiffTagSprite;
                        if (tagSpr != null) bgImg.sprite = tagSpr;
                    }
                }
            }

            UpdateResponsiveRiverLayout();
        }

        private void UpdateModeSwitcherVisuals() => UpdateModeSwitcherVisuals(GetActiveV4Theme());

        private void UpdateModeSwitcherVisuals(ThemeDefinition theme)
        {
            if (activeModeTabSprite != null)
            {
                if (adventureTabBg != null)
                {
                    adventureTabBg.sprite = activeModeTabSprite;
                    adventureTabBg.color = !_isChallengeMode ? Color.white : new Color(1f, 1f, 1f, 0f);
                }
                if (challengeTabBg != null)
                {
                    challengeTabBg.sprite = activeModeTabSprite;
                    challengeTabBg.color = _isChallengeMode ? Color.white : new Color(1f, 1f, 1f, 0f);
                }
            }
            Color inactiveAdvCol = (theme != null && theme.isV4Theme && !theme.isDefaultTheme)
                ? theme.v4MutedTextColor
                : new Color(0.682f, 0.843f, 0.969f, 1f);
            if (adventureTabLabel != null)
                adventureTabLabel.color = !_isChallengeMode ? Color.white : inactiveAdvCol;
            if (challengeTabLabel != null)
                challengeTabLabel.color = _isChallengeMode ? Color.white : new Color(1f, 0.894f, 0.620f, 1f);
        }

        private void RefreshChallengeMode()
        {
            if (nodeDifficultyBadge != null)
                nodeDifficultyBadge.gameObject.SetActive(false);

            var loc = LocalizationManager.Instance;
            DragonLeagueTabView.GetPlayerLeagueSummary(
                out string tierLabel, out int rank, out int score, out string timer, out int seasonNum);

            var challengeHdr = challengeSeasonBannerRoot != null ? challengeSeasonBannerRoot.transform.Find("Header")?.GetComponent<TMP_Text>() : null;
            if (challengeHdr != null && loc != null)
            {
                challengeHdr.text = loc.GetWithFallback("ui.map.weekly_challenge", "WEEKLY CHALLENGE");
                loc.ApplyFontAndMaterial(challengeHdr);
            }

            if (challengeSeasonText != null)
            {
                challengeSeasonText.text = loc != null
                    ? loc.GetWithFallback("ui.map.season_fmt", $"Season {seasonNum}  ({timer})", seasonNum, timer)
                    : $"Season {seasonNum}  ({timer})";
                loc?.ApplyFontAndMaterial(challengeSeasonText);
            }
            if (myLeagueTierRankText != null)
            {
                myLeagueTierRankText.text = loc != null
                    ? loc.GetWithFallback("ui.league.tier_rank_short_fmt", $"{tierLabel} - #{rank}", tierLabel, rank)
                    : $"{tierLabel} - #{rank}";
                loc?.ApplyFontAndMaterial(myLeagueTierRankText);
            }
            if (myLeagueScoreText != null)
                myLeagueScoreText.text = score.ToString("N0", CultureInfo.InvariantCulture);

            var progress = Services.Get<ProgressService>();
            int stageCount = progress != null ? progress.ChallengeStageCount : 5;
            int curStage = progress != null ? progress.CurrentChallengeStage : 3;
            int cleared = progress != null ? progress.ChallengeClearedCount : 2;

            if (challengeProgressFill != null)
                challengeProgressFill.fillAmount = stageCount > 0 ? (float)cleared / stageCount : 0f;
            if (challengeProgressText != null)
                challengeProgressText.text = $"{cleared} / {stageCount}";

            int count = nodeNumberTexts != null ? nodeNumberTexts.Length : 0;
            _currentNodeSlot = -1;
            for (int i = 0; i < count; i++)
            {
                int stage = i + 1;
                bool isDone = stage < curStage;
                bool isCurrent = stage == curStage;

                if (nodeNumberTexts[i] != null)
                {
                    nodeNumberTexts[i].text = stage.ToString();
                    nodeNumberTexts[i].rectTransform.anchoredPosition = isDone ? new Vector2(0f, 14f) : new Vector2(0f, 2f);
                }

                if (nodeBgImages != null && i < nodeBgImages.Length && nodeBgImages[i] != null)
                {
                    Sprite nodeSpr;
                    if (isDone)
                        nodeSpr = challengeDoneNodeSprite != null ? challengeDoneNodeSprite : doneNodeSprite;
                    else if (isCurrent)
                        nodeSpr = challengeCurrentNodeSprite != null ? challengeCurrentNodeSprite : currentHardNodeSprite;
                    else if (stage == stageCount && challengeBossNodeSprite != null)
                        nodeSpr = challengeBossNodeSprite;
                    else
                        nodeSpr = challengeUpcomingNodeSprite != null ? challengeUpcomingNodeSprite : upcomingNodeSprite;

                    if (nodeSpr != null) nodeBgImages[i].sprite = nodeSpr;
                    if (isCurrent) _currentNodeSlot = i;
                }

                if (nodeStarGroups != null && i < nodeStarGroups.Length && nodeStarGroups[i] != null)
                {
                    nodeStarGroups[i].SetActive(isDone);
                    if (isDone)
                    {
                        int bestStars = progress != null ? progress.GetChallengeBestStars(stage) : 3;
                        Transform stParent = nodeStarGroups[i].transform;
                        for (int s = 0; s < stParent.childCount && s < 3; s++)
                        {
                            var sImg = stParent.GetChild(s).GetComponent<Image>();
                            if (sImg == null) continue;
                            bool earned = s < bestStars;
                            if (starFilledSprite != null && starEmptySprite != null)
                            {
                                sImg.sprite = earned ? starFilledSprite : starEmptySprite;
                                sImg.color = Color.white;
                            }
                            else
                            {
                                sImg.color = earned ? Color.white : new Color(0.18f, 0.24f, 0.36f, 0.55f);
                            }
                        }
                    }
                }
            }

            UpdateResponsiveRiverLayout();
        }

        public void UpdateResponsiveRiverLayout(ThemeDefinition themeOverride = null)
        {
            if (mapBgRect == null) mapBgRect = transform.Find("Bg") as RectTransform;
            if (mapBgImage == null && mapBgRect != null) mapBgImage = mapBgRect.GetComponent<Image>();

            var mapRt = transform as RectTransform;
            if (mapRt == null) return;
            float viewW = mapRt.rect.width;
            float viewH = mapRt.rect.height;
            if (viewW <= 1f || viewH <= 1f) return;

            var theme = themeOverride ?? GetActiveV4Theme();
            Vector2[] anchors = GetRiverAnchors(theme);

            float sprAspect = (mapBgImage != null && mapBgImage.sprite != null && mapBgImage.sprite.rect.height > 0f)
                ? (mapBgImage.sprite.rect.width / mapBgImage.sprite.rect.height)
                : (780f / 1688f);

            float bgH = viewH;
            float bgW = Mathf.Max(viewW, viewH * sprAspect);

            if (mapBgRect != null)
            {
                mapBgRect.anchorMin = mapBgRect.anchorMax = mapBgRect.pivot = new Vector2(0.5f, 0.5f);
                mapBgRect.anchoredPosition = Vector2.zero;
                mapBgRect.sizeDelta = new Vector2(bgW, bgH);
            }

            _currentNodeScale = Mathf.Clamp(viewH / 1852f, 0.84f, 1.06f);
            float dockScale = Mathf.Lerp(0.82f, 1.0f, Mathf.InverseLerp(0.76f, 0.95f, _currentNodeScale));
            if (adventureBottomDockRoot != null)
                adventureBottomDockRoot.transform.localScale = Vector3.one * dockScale;
            if (challengeBottomDockRoot != null)
                challengeBottomDockRoot.transform.localScale = Vector3.one * dockScale;

            RectTransform currentNodeRt = null;
            float currentDepthScale = 1f;
            float currentFinalScale = _currentNodeScale;
            int nodeCount = nodeBgImages != null ? nodeBgImages.Length : 0;
            for (int i = 0; i < nodeCount && i < anchors.Length; i++)
            {
                if (nodeBgImages[i] == null) continue;
                var nRt = nodeBgImages[i].rectTransform;
                Vector2 uv = anchors[i];
                nRt.anchorMin = nRt.anchorMax = new Vector2(0.5f, 0.5f);
                nRt.anchoredPosition = new Vector2((uv.x - 0.5f) * bgW, (uv.y - 0.5f) * bgH);
                float depthScale = i < RiverNodeDepthScales.Length ? RiverNodeDepthScales[i] : 1f;
                bool isCurrent = i == _currentNodeSlot;
                float finalScale = _currentNodeScale * depthScale * (isCurrent ? 1.13f : 1f);
                nRt.localScale = Vector3.one * finalScale;
                if (isCurrent)
                {
                    currentNodeRt = nRt;
                    currentDepthScale = depthScale;
                    currentFinalScale = finalScale;
                }
            }

            if (nodeDifficultyBadge != null && currentNodeRt != null)
            {
                float badgeScale = _currentNodeScale * Mathf.Lerp(0.86f, 1.12f, Mathf.InverseLerp(0.80f, 1.28f, currentDepthScale));
                nodeDifficultyBadge.anchorMin = nodeDifficultyBadge.anchorMax = new Vector2(0.5f, 0.5f);
                nodeDifficultyBadge.anchoredPosition = currentNodeRt.anchoredPosition + new Vector2(0f, -62f * currentFinalScale);
                nodeDifficultyBadge.localScale = Vector3.one * badgeScale;
            }
        }

        private static Vector2[] GetRiverAnchors(ThemeDefinition theme)
        {
            string tid = theme != null && !string.IsNullOrEmpty(theme.themeId) ? theme.themeId.ToLowerInvariant() : string.Empty;
            return tid switch
            {
                "tet" => TetRiverAnchors,
                "christmas" => ChristmasRiverAnchors,
                "halloween" => HalloweenRiverAnchors,
                _ => ClassicRiverAnchors,
            };
        }

        private void OnNodeClicked(int slotIndex)
        {
            if (_isChallengeMode)
            {
                var progress = Services.Get<ProgressService>();
                progress?.EnsureChallengeSeasonCurrent();
                int curStage = progress != null ? progress.CurrentChallengeStage : 1;
                int stageCount = progress != null ? progress.ChallengeStageCount : 5;
                int tappedStage = slotIndex + 1;
                if (progress == null || progress.CanPlayChallengeStage(tappedStage))
                {
                    homeScreen?.StartChallengeStage(tappedStage);
                }
                else if (progress.IsChallengeStageCleared(tappedStage))
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                    Toast.Show("ui.map.stage_cleared_fmt", tappedStage, progress.GetChallengeBestStars(tappedStage));
                }
                else
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                    Toast.Show("ui.map.complete_stage_first", Mathf.Clamp(curStage, 1, stageCount));
                }
                return;
            }

            int tappedLevel = _startLevel + slotIndex;
            if (tappedLevel == _currentLevel)
            {
                OnPlayClicked();
            }
            else if (tappedLevel < _currentLevel)
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                Toast.Show("ui.map.level_cleared");
            }
            else
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                Toast.Show("ui.map.complete_level_first", _currentLevel);
            }
        }

        private void OnChestClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            int remaining = LevelsPerChapter - ((_currentLevel - 1) % LevelsPerChapter);
            Toast.Show("ui.map.win_more_chapter_chest", remaining);
        }

        private void OnChallengeChestClicked()
        {
            if (!FirestoreCloudService.IsNetworkAvailable())
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                Toast.Show("ui.common.internet_required_challenge");
                return;
            }
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            var progress = Services.Get<ProgressService>();
            if (progress != null && progress.TryClaimChallengeChest(out int rewardGems))
            {
                Toast.Show("ui.map.claimed_challenge_chest", rewardGems);
                Refresh();
                return;
            }
            int remaining = progress != null ? Mathf.Max(0, progress.ChallengeStageCount - progress.ChallengeClearedCount) : 3;
            if (remaining > 0)
                Toast.Show("ui.map.win_more_challenge_chest", remaining);
            else
                Toast.Show("ui.map.challenge_chest_claimed");
        }

        private void OnPlayChallengeClicked()
        {
            var progress = Services.Get<ProgressService>();
            progress?.EnsureChallengeSeasonCurrent();
            if (progress != null && progress.IsChallengeSeasonAllCleared)
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                string rem = ProgressService.FormatSeasonTimeRemaining(
                    ProgressService.GetCurrentSeasonTimeRemaining(), LocalizationManager.Instance);
                Toast.Show("ui.map.season_all_cleared_fmt", rem);
                return;
            }
            int stage = progress != null
                ? Mathf.Clamp(progress.CurrentChallengeStage, 1, progress.ChallengeStageCount)
                : 1;
            homeScreen?.StartChallengeStage(stage);
        }

        private void OnChapterBannerClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            Services.Get<UIRouter>()?.Show<ChapterRoadmapPopup>();
        }

        public void FocusChapter(int chapterNumber)
        {
            _isChallengeMode = false;
            var progress = Services.Get<ProgressService>();
            int curLv = progress != null ? Mathf.Max(1, progress.CurrentLevel) : 1;
            int currentChapter = ((curLv - 1) / LevelsPerChapter) + 1;
            _previewChapterNumber = (chapterNumber > 0 && chapterNumber != currentChapter) ? chapterNumber : 0;
            Refresh();
        }

        private void OnPlayClicked()
        {
            _previewChapterNumber = 0;
            if (homeScreen != null) homeScreen.StartCurrentLevel();
        }
    }
}
