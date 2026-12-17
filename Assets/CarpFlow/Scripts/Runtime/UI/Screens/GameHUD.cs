using System;
using CarpFlow.Core;
using CarpFlow.Gameplay;
using CarpFlow.Localization;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    [Serializable]
    public class BoosterButtonView
    {
        public BoosterId id;
        public Button button;
        public GameObject countBadge;
        public TMP_Text countLabel;
        public GameObject adBadge;
        public GameObject lockOverlay;
        public TMP_Text UnlockLabel;
    }

    /// <summary>
    /// In-game HUD: level header, speed button, settings button, capacity bar, booster controls, and active booster overlay.
    /// </summary>
    public class GameHUD : UIView
    {
        [Header("Top Bar")]
        [SerializeField] private Image levelPanel;
        [SerializeField] private Sprite[] spLevel;
        [SerializeField] private TMP_Text levelLabel;
        [SerializeField] private Button speedButton;
        [SerializeField] private TMP_Text speedText;
        [SerializeField] private Button settingsButton;

        [Header("Capacity Bar")]
        [SerializeField] private SlicedFilledImage capacitySlider;
        [SerializeField] private TMP_Text capacityText;
        [SerializeField] private Sprite normalCapacitySprite;
        [SerializeField] private Sprite warningCapacitySprite;
        [SerializeField] private Color normalCapacityColor = new Color32(0, 190, 240, 255);
        [SerializeField] private Color warningCapacityColor = new Color32(245, 70, 70, 255);

        [Header("Boosters")]
        [SerializeField] private BoosterButtonView[] boosterButtons;

        [Header("Use Booster Overlay")]
        [SerializeField] private GameObject boosterOverlay;
        public GameObject BoosterOverlay => boosterOverlay;

        [Header("Combo Chain FX")]
        [SerializeField] private DragonComboChainFx comboChainFx;

        [Header("V4 Top HUD Extras (Optional)")]
        [SerializeField] private TMP_Text fishCounterText;
        [SerializeField] private GameObject levelDifficultyTagObj;
        [SerializeField] private TMP_Text levelDifficultyTagText;
        [SerializeField] private Image levelDifficultyTagBg;
        [SerializeField] private Sprite diffTagHardSprite;
        [SerializeField] private Sprite diffTagSuperHardSprite;
        [SerializeField] private Image timeStarBarBg;
        [SerializeField] private Sprite[] spTimeStarBar;
        [SerializeField] private Image timerIconImage;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private Image[] hudStars;
        [SerializeField] private Sprite starFilledSprite;
        [SerializeField] private Sprite starEmptySprite;

        [Header("V4 Locked Booster Toast (Optional)")]
        [SerializeField] private RectTransform lockedToastRoot;
        [SerializeField] private CanvasGroup lockedToastCg;
        [SerializeField] private TMP_Text lockedToastText;
        [SerializeField] private RectTransform lockedToastPointer;

        [Header("Responsive Layout (Căn chỉnh màn dọc / iPad & Safe Area)")]
        [SerializeField] private RectTransform topScrimRect;
        [SerializeField] private RectTransform topLayoutRect;
        [SerializeField] private RectTransform bottomLayoutRect;
        [SerializeField] private RectTransform bottomBarBgRect;
        [SerializeField] private float topBarHeight = 175f;
        [SerializeField] private float topBarOffsetY = -10f;
        [SerializeField, Range(0f, 1.5f)] private float topSafeAreaWeight = 1.0f;
        [SerializeField] private float bottomBarHeight = 190f;
        [SerializeField] private float bottomBarOffsetY = 0f;
        [SerializeField] private float bottomBarBgHeight = 150f;
        [SerializeField, Range(0f, 1.5f)] private float bottomSafeAreaWeight = 0.65f;
        [SerializeField, Range(0.7f, 1.0f)] private float wideScreenUiScale = 0.86f;

        private TMP_Text _feverBadgeText;
        private ChallengeEventHudPill _challengeEventHud;
        private bool _isFeverActive;
        private GameController _cachedCtrl;
        private int _lastLayoutScreenW;
        private int _lastLayoutScreenH;
        private Rect _lastLayoutSafeArea;
        private float _lastBannerHeightPx;
        private float _nextLayoutPollRealtime;
        private float _levelElapsedSeconds;
        private int _lastTrackedAttempt = -1;
        private int _lastDifficultyBannerAttempt = -1;
        private int _lastDisplayedSecond = -1;
        private int _lastDisplayedStars = -1;
        private int _lastDisplayedFishRemaining = -1;
        private Tween _lockedToastTween;
        private float _lockedToastBaseY = 152f;
        private float _lockedToastPointerBaseY = -40f;
        private bool _lockedToastBaseCaptured;
        private Color _normalTimerIconTint = new Color32(140, 230, 255, 255);

        private GameController GetCtrl() => _cachedCtrl != null ? _cachedCtrl : (_cachedCtrl = Services.Get<GameController>());

        protected override void Awake()
        {
            base.Awake();
            EnsureSubCanvas(gameObject, interactive: true);
            if (speedButton != null) speedButton.onClick.AddListener(OnSpeedClicked);
            if (settingsButton != null) settingsButton.onClick.AddListener(OnSettingsClicked);

            foreach (var b in boosterButtons)
            {
                var id = b.id;
                b.button.onClick.AddListener(() => OnBoosterClicked(id));
                Tutorial.TutorialAnchor.Ensure(b.button.gameObject, $"booster_{id}");
            }
            var bar = GetCapacityBarRoot();
            if (bar != null)
            {
                Tutorial.TutorialAnchor.Ensure(bar.gameObject, "capacity");
                if (capacitySlider != null && bar != capacitySlider.transform)
                    capacitySlider.transform.localScale = Vector3.one;
            }

            EnsureComboChainFx();
            EnsureChallengeEventHud();
            ApplyResponsiveLayout();
            CaptureLockedToastBase();
            HideLockedBoosterToastImmediate();
        }

        private void EnsureComboChainFx()
        {
            if (comboChainFx == null)
            {
                comboChainFx = GetComponentInChildren<DragonComboChainFx>(true);
            }
            if (comboChainFx == null)
            {
                var go = new GameObject("DragonComboChainFx", typeof(RectTransform), typeof(DragonComboChainFx));
                var rt = go.GetComponent<RectTransform>();
                rt.SetParent(transform, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                comboChainFx = go.GetComponent<DragonComboChainFx>();
            }
            EnsureSubCanvas(comboChainFx.gameObject, interactive: false);
            comboChainFx.EnsureInitialized();
        }

        private void EnsureChallengeEventHud()
        {
            if (_challengeEventHud == null)
            {
                _challengeEventHud = GetComponentInChildren<ChallengeEventHudPill>(true);
            }
            if (_challengeEventHud == null)
            {
                var go = new GameObject("ChallengeEventHud", typeof(RectTransform), typeof(ChallengeEventHudPill));
                var rt = (RectTransform)go.transform;
                rt.SetParent(transform, false);
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                _challengeEventHud = go.GetComponent<ChallengeEventHudPill>();
            }
            EnsureSubCanvas(_challengeEventHud.gameObject, interactive: false);
            var capBarRt = GetCapacityBarRoot() as RectTransform;
            _challengeEventHud.EnsureInitialized(capBarRt);
        }

        private void OnEnable()
        {
            EventBus<PondChangedEvent>.Subscribe(OnPondChanged);
            EventBus<FishAscendedEvent>.Subscribe(OnFishAscended);
            EventBus<LevelStartedEvent>.Subscribe(OnLevelStarted);
            EventBus<PondFullWarningEvent>.Subscribe(OnPondWarning);
            EventBus<PondDangerStateChangedEvent>.Subscribe(OnPondDangerStateChanged);
            EventBus<BoosterCountChangedEvent>.Subscribe(OnBoosterCountChanged);
            EventBus<BoosterActivatedEvent>.Subscribe(OnBoosterActivated);
            EventBus<BoosterFinishedEvent>.Subscribe(OnBoosterFinished);
            EventBus<LevelWonEvent>.Subscribe(OnLevelWon);
            EventBus<LevelFailedEvent>.Subscribe(OnLevelFailed);
            EventBus<GameSpeedChangedEvent>.Subscribe(OnGameSpeedChanged);
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            EventBus<NoAdsChangedEvent>.Subscribe(OnNoAdsChanged);
            GameEventBus.Subscribe<FeverModeChangedEvent>(OnFeverModeChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            ApplyResponsiveLayout();
            ApplyCurrentTheme();
        }

        [Header("Use Booster Panels (use_booster_1, 2, 3)")]
        [SerializeField] private Sprite[] useBoosterPanels;

        [SerializeField] private GameObject _boosterNotiObj;
        [SerializeField] private Image _boosterNotiImage;
        [SerializeField] private CanvasGroup _boosterNotiCg;
        private Tween _boosterNotiTween;
        private Image _dangerVignette;
        private int _currentDangerLevel;
        private Transform _capacityBarRoot;
        private Vector3 _capacityBarBaseScale = Vector3.one;
        private bool _hasCapacityBarBaseScale;

        private void OnDisable()
        {
            _boosterNotiTween?.Kill();
            if (_boosterNotiObj != null) _boosterNotiObj.SetActive(false);
            HideLockedBoosterToastImmediate();
            ResetDangerVisuals();

            EventBus<PondChangedEvent>.Unsubscribe(OnPondChanged);
            EventBus<FishAscendedEvent>.Unsubscribe(OnFishAscended);
            EventBus<LevelStartedEvent>.Unsubscribe(OnLevelStarted);
            EventBus<PondFullWarningEvent>.Unsubscribe(OnPondWarning);
            EventBus<PondDangerStateChangedEvent>.Unsubscribe(OnPondDangerStateChanged);
            EventBus<BoosterCountChangedEvent>.Unsubscribe(OnBoosterCountChanged);
            EventBus<BoosterActivatedEvent>.Unsubscribe(OnBoosterActivated);
            EventBus<BoosterFinishedEvent>.Unsubscribe(OnBoosterFinished);
            EventBus<LevelWonEvent>.Unsubscribe(OnLevelWon);
            EventBus<LevelFailedEvent>.Unsubscribe(OnLevelFailed);
            EventBus<GameSpeedChangedEvent>.Unsubscribe(OnGameSpeedChanged);
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            EventBus<NoAdsChangedEvent>.Unsubscribe(OnNoAdsChanged);
            GameEventBus.Unsubscribe<FeverModeChangedEvent>(OnFeverModeChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnLanguageChanged(string _) => Refresh();

        private void OnThemeChanged(ThemeChangedEvent e)
        {
            ApplyCurrentTheme();
            Refresh();
        }

        private void OnNoAdsChanged(NoAdsChangedEvent e)
        {
            if (e.noAds) Services.Get<AdService>()?.HideBanner();
            ApplyResponsiveLayout();
        }

        private void ApplyCurrentTheme()
        {
            var svc = Services.Get<ThemeService>();
            if (svc == null) return;
            var theme = ThemeService.IsV4Scene(gameObject.scene) ? (svc.CurrentV4Theme ?? svc.CurrentTheme) : svc.CurrentTheme;
            if (theme != null) ApplyTheme(theme);
        }

        public void ApplyTheme(ThemeDefinition theme)
        {
            if (theme == null) return;
            if (!theme.isV4Theme && GetComponentInParent<ThemeOverrideOptOut>(true) != null) return;
            ResolveLayoutRefs();
            if (bottomBarBgRect != null && bottomBarBgRect.TryGetComponent<Image>(out var bgImg))
            {
                bgImg.color = theme.isV4Theme ? Color.white : theme.hudBottomBarTint;
            }
            normalCapacityColor = theme.normalCapacityColor;
            warningCapacityColor = theme.warningCapacityColor;
            _normalTimerIconTint = (theme.isV4Theme && !theme.isDefaultTheme)
                ? theme.v4SecondaryTextColor
                : new Color32(140, 230, 255, 255);
            RefreshDifficultyBannerSprite();
            if (!_isFeverActive) RefreshCapacity();
        }

        public void RefreshDifficultyBannerSprite()
        {
            if (levelPanel == null)
            {
                levelPanel = transform.Find("TopLayout/DifficultBanner")?.GetComponent<Image>();
            }
            if (levelPanel == null || spLevel == null || spLevel.Length == 0) return;

            var ctrl = Services.Get<GameController>();
            int idx = 0;
            if (ctrl != null && ctrl.Level != null)
            {
                idx = ctrl.Level.difficulty is LevelDifficulty.Hard ? 1
                    : ctrl.Level.difficulty is LevelDifficulty.SuperHard ? 2 : 0;
            }
            idx = Mathf.Clamp(idx, 0, spLevel.Length - 1);
            if (spLevel[idx] != null)
            {
                levelPanel.sprite = spLevel[idx];
            }

            if (levelLabel != null)
            {
                levelLabel.color = idx == 2 ? new Color32(255, 243, 191, 255) : Color.white;
            }

            if (levelDifficultyTagObj != null)
            {
                bool showTag = idx > 0;
                levelDifficultyTagObj.SetActive(showTag);
                if (showTag)
                {
                    if (levelDifficultyTagText != null)
                    {
                        var mgr = LocalizationManager.Instance;
                        string key = idx == 2 ? "ui.difficulty.super_hard" : "HARD";
                        string fb = idx == 2 ? "SUPER HARD" : "HARD";
                        levelDifficultyTagText.text = mgr != null ? mgr.GetWithFallback(key, fb) : fb;
                        mgr?.ApplyFontAndMaterial(levelDifficultyTagText);
                    }
                    var tagBg = levelDifficultyTagBg != null ? levelDifficultyTagBg : levelDifficultyTagObj.GetComponent<Image>();
                    if (tagBg != null)
                    {
                        var tagSpr = idx == 2 ? diffTagSuperHardSprite : diffTagHardSprite;
                        if (tagSpr != null) tagBg.sprite = tagSpr;
                    }
                    if (levelDifficultyTagObj.transform is RectTransform tagRt)
                    {
                        tagRt.sizeDelta = new Vector2(idx == 2 ? 174f : 110f, 32f);
                    }
                }
            }

            if (timeStarBarBg != null && spTimeStarBar != null && idx < spTimeStarBar.Length && spTimeStarBar[idx] != null)
            {
                timeStarBarBg.sprite = spTimeStarBar[idx];
            }

            Color timeTint = idx == 0 ? _normalTimerIconTint : new Color32(255, 245, 196, 255);
            if (timerIconImage != null) timerIconImage.color = timeTint;
            if (timerText != null) timerText.color = idx == 0 ? Color.white : new Color32(255, 245, 196, 255);

            RefreshStars(force: true);
        }

        protected override void OnShow()
        {
            base.OnShow();
            _nextLayoutPollRealtime = 0f;
            if (boosterOverlay != null) boosterOverlay.SetActive(false);
            if (_boosterNotiObj != null) _boosterNotiObj.SetActive(false);
            Services.Get<AdService>()?.ShowBanner();
            ApplyResponsiveLayout();
            Refresh();
            TryShowDifficultyBannerForCurrentAttempt();
        }

        protected override void OnHide()
        {
            base.OnHide();
            Services.Get<AdService>()?.HideBanner();
            Router?.Get<DifficultyBanner>()?.DismissImmediate();
        }

        private void TryShowDifficultyBannerForCurrentAttempt()
        {
            var ctrl = GetCtrl();
            if (ctrl == null || ctrl.Level == null) return;
            var banner = Router?.Get<DifficultyBanner>();
            if (banner == null) return;

            if (_lastDifficultyBannerAttempt == ctrl.Attempt)
            {
                if (banner.IsVisible) banner.transform.SetAsLastSibling();
                return;
            }

            _lastDifficultyBannerAttempt = ctrl.Attempt;
            var diff = ctrl.Level.difficulty;
            if (diff is LevelDifficulty.Hard or LevelDifficulty.SuperHard)
            {
                banner.ShowDifficulty(diff);
            }
            else if (banner.IsVisible)
            {
                banner.DismissImmediate();
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (Application.isPlaying && gameObject.activeInHierarchy)
            {
                ApplyResponsiveLayout();
            }
        }

        public void ResolveLayoutRefs()
        {
            if (topLayoutRect == null) topLayoutRect = transform.Find("TopLayout") as RectTransform;
            if (topScrimRect == null)
            {
                topScrimRect = transform.Find("TopScrim") as RectTransform;
                if (topScrimRect == null && topLayoutRect != null)
                    topScrimRect = topLayoutRect.Find("TopScrim") as RectTransform;
            }
            if (bottomLayoutRect == null) bottomLayoutRect = transform.Find("BottomLayout") as RectTransform;
            if (bottomBarBgRect == null) bottomBarBgRect = transform.Find("Image") as RectTransform;
        }

        /// <summary>Computes canvas-space responsive HUD insets, scale, and normalized viewport heights for any resolution.</summary>
        public void EvaluateResponsiveMetrics(
            int screenWidth,
            int screenHeight,
            Rect safeArea,
            float wideThreshold,
            out float topInsetCanvas,
            out float bottomInsetCanvas,
            out float canvasHeight,
            out float uiScale,
            out float topHudNormalized,
            out float bottomHudNormalized,
            float? bannerPxOverride = null)
        {
            int w = Mathf.Max(1, screenWidth);
            int h = Mathf.Max(1, screenHeight);

            float fallbackCanvasH = 1852f;
            var rootCanvas = GetComponentInParent<Canvas>(true)?.rootCanvas;
            var scaler = rootCanvas != null ? rootCanvas.GetComponent<CanvasScaler>() : null;
            if (rootCanvas != null && rootCanvas.transform is RectTransform canvasRt &&
                canvasRt.rect.height > 10f && w == Screen.width && h == Screen.height)
            {
                fallbackCanvasH = canvasRt.rect.height;
            }
            else if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                Vector2 refRes = scaler.referenceResolution;
                float refW = Mathf.Max(1f, refRes.x);
                float refH = Mathf.Max(1f, refRes.y);
                float scaleFactor = scaler.screenMatchMode switch
                {
                    CanvasScaler.ScreenMatchMode.Expand => Mathf.Min(w / refW, h / refH),
                    CanvasScaler.ScreenMatchMode.Shrink => Mathf.Max(w / refW, h / refH),
                    _ => Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(w / refW, 2f), Mathf.Log(h / refH, 2f), scaler.matchWidthOrHeight))
                };
                fallbackCanvasH = h / Mathf.Max(0.01f, scaleFactor);
            }
            else
            {
                float scaleFactor = Mathf.Min(w / 856f, h / 1852f);
                fallbackCanvasH = h / Mathf.Max(0.01f, scaleFactor);
            }

            canvasHeight = Mathf.Max(1f, fallbackCanvasH);
            float pxToCanvas = canvasHeight / h;

            bool validSafe = safeArea.width > 0f && safeArea.height > 0f;
            float topInsetPx = validSafe ? Mathf.Max(0f, h - safeArea.yMax) : 0f;
            float bottomInsetPx = validSafe ? Mathf.Max(0f, safeArea.yMin) : 0f;

            topInsetCanvas = topInsetPx * pxToCanvas;
            bottomInsetCanvas = bottomInsetPx * pxToCanvas;

            float aspect = (float)w / h;
            float wideT = Mathf.Clamp01((aspect - wideThreshold) / 0.25f);
            uiScale = Mathf.Lerp(1f, wideScreenUiScale, wideT);
            float canvasWidth = canvasHeight * aspect;
            if (canvasWidth < 836f)
                uiScale = Mathf.Min(uiScale, Mathf.Max(0.75f, (canvasWidth - 24f) / 812f));

            float bannerPx = bannerPxOverride ?? (Application.isPlaying ? (Services.Get<AdService>()?.BannerHeightPx ?? 0f) : 0f);
            float bannerCanvas = bannerPx * pxToCanvas;

            float usedTop = topInsetCanvas * topSafeAreaWeight + Mathf.Max(0f, -topBarOffsetY) + topBarHeight * uiScale;
            float usedBottom = bottomInsetCanvas * bottomSafeAreaWeight + Mathf.Max(0f, bottomBarOffsetY) + bottomBarHeight * uiScale + bannerCanvas;
            topHudNormalized = Mathf.Clamp(usedTop / canvasHeight, 0f, 0.4f);
            bottomHudNormalized = Mathf.Clamp(usedBottom / canvasHeight, 0f, 0.4f);
        }

        public void GetViewportHudFractions(float wideThreshold, out float topNormalized, out float bottomNormalized)
        {
            EvaluateResponsiveMetrics(
                Screen.width, Screen.height, Screen.safeArea, wideThreshold,
                out _, out _, out _, out _, out topNormalized, out bottomNormalized);
        }

        [ContextMenu("Apply Responsive Layout Now")]
        public void ApplyResponsiveLayout()
        {
            ResolveLayoutRefs();

            float wideThreshold = 0.50f;
            var ctrl = Services.Get<GameController>();
            if (ctrl != null && ctrl.Layout != null)
            {
                wideThreshold = ctrl.Layout.wideAspectThreshold;
            }

            int w = Screen.width > 0 ? Screen.width : 856;
            int h = Screen.height > 0 ? Screen.height : 1852;
            Rect sa = Screen.safeArea.width > 0f ? Screen.safeArea : new Rect(0f, 0f, w, h);
            float bannerPx = Application.isPlaying ? (Services.Get<AdService>()?.BannerHeightPx ?? 0f) : 0f;
            _lastLayoutScreenW = Screen.width;
            _lastLayoutScreenH = Screen.height;
            _lastLayoutSafeArea = Screen.safeArea;
            _lastBannerHeightPx = bannerPx;

            EvaluateResponsiveMetrics(
                w, h, sa, wideThreshold,
                out float topInsetCanvas, out float bottomInsetCanvas,
                out float canvasHeight, out float uiScale, out _, out _,
                bannerPx);

            float bannerCanvas = bannerPx * (canvasHeight / h);

            if (bottomBarBgRect != null)
            {
                bottomBarBgRect.anchorMin = new Vector2(0f, 0f);
                bottomBarBgRect.anchorMax = new Vector2(1f, 0f);
                bottomBarBgRect.pivot = new Vector2(0.5f, 0f);
                bottomBarBgRect.anchoredPosition = Vector2.zero;
                bottomBarBgRect.sizeDelta = new Vector2(0f, Mathf.Max(0f, bottomBarBgHeight * uiScale + bottomInsetCanvas * bottomSafeAreaWeight + bannerCanvas));
                bottomBarBgRect.localScale = Vector3.one;
            }

            if (topScrimRect != null)
            {
                if (topScrimRect.parent != transform)
                {
                    topScrimRect.SetParent(transform, false);
                    topScrimRect.SetAsFirstSibling();
                }
                topScrimRect.anchorMin = new Vector2(0f, 1f);
                topScrimRect.anchorMax = new Vector2(1f, 1f);
                topScrimRect.pivot = new Vector2(0.5f, 1f);
                topScrimRect.anchoredPosition = Vector2.zero;
                float scrimH = Mathf.Max(220f, topInsetCanvas * topSafeAreaWeight + Mathf.Max(0f, -topBarOffsetY) + topBarHeight * uiScale + 100f);
                topScrimRect.sizeDelta = new Vector2(0f, scrimH);
                topScrimRect.localScale = Vector3.one;
            }

            if (topLayoutRect != null)
            {
                topLayoutRect.anchorMin = new Vector2(0f, 1f);
                topLayoutRect.anchorMax = new Vector2(1f, 1f);
                topLayoutRect.pivot = new Vector2(0.5f, 1f);
                topLayoutRect.anchoredPosition = new Vector2(0f, -(topInsetCanvas * topSafeAreaWeight) + topBarOffsetY);
                topLayoutRect.sizeDelta = new Vector2(0f, topBarHeight);
                topLayoutRect.localScale = Vector3.one * uiScale;
            }

            if (bottomLayoutRect != null)
            {
                bottomLayoutRect.anchorMin = new Vector2(0f, 0f);
                bottomLayoutRect.anchorMax = new Vector2(1f, 0f);
                bottomLayoutRect.pivot = new Vector2(0.5f, 0f);
                bottomLayoutRect.anchoredPosition = new Vector2(0f, (bottomInsetCanvas * bottomSafeAreaWeight) + bottomBarOffsetY + bannerCanvas);
                bottomLayoutRect.sizeDelta = new Vector2(0f, bottomBarHeight);
                bottomLayoutRect.localScale = Vector3.one * uiScale;
            }

            if (ctrl != null)
            {
                ctrl.FitCamera();
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null || Application.isPlaying) return;
                ApplyResponsiveLayout();
            };
        }
#endif

        public void Refresh()
        {
            var ctrl = GetCtrl();
            if (ctrl != null && ctrl.Level != null && levelLabel != null)
            {
                RefreshDifficultyBannerSprite();
                bool isChallenge = ctrl.ActiveChallengeStage > 0;
                int displayNum = isChallenge ? ctrl.ActiveChallengeStage : ctrl.Level.levelNumber;
                string key = isChallenge ? "ui.hud.challenge_stage_fmt" : "ui.hud.level";
                if (levelLabel.TryGetComponent<LocalizedText>(out var locText))
                {
                    locText.SetKeyAndArgs(key, displayNum);
                }
                else if (LocalizationManager.Instance != null)
                {
                    LocalizationManager.Instance.ApplyTo(levelLabel, key, false, displayNum);
                }
                else
                {
                    levelLabel.text = isChallenge ? $"CHALLENGE {displayNum}" : $"LEVEL {displayNum}";
                }
                levelLabel.fontStyle |= FontStyles.UpperCase;
                if (!string.IsNullOrEmpty(levelLabel.text))
                    levelLabel.text = levelLabel.text.ToUpperInvariant();
            }

            UpdateSpeedUI();
            RefreshCapacity();
            RefreshBoosters();
            RefreshFishCounter(force: true);
            RefreshTimerLabel(force: true);
            RefreshStars(force: true);
        }

        private void OnLevelStarted(LevelStartedEvent _)
        {
            HideLockedBoosterToastImmediate();
            _levelElapsedSeconds = 0f;
            _lastDisplayedSecond = -1;
            _lastDisplayedStars = -1;
            _lastDisplayedFishRemaining = -1;
            var ctrl = GetCtrl();
            if (ctrl != null) _lastTrackedAttempt = ctrl.Attempt;
            Refresh();
            TryShowDifficultyBannerForCurrentAttempt();
        }

        private void OnFishAscended(FishAscendedEvent _) => RefreshFishCounter();

        private void RefreshFishCounter(bool force = false)
        {
            if (fishCounterText == null) return;
            var ctrl = GetCtrl();
            if (ctrl == null || ctrl.Level == null)
            {
                if (force || _lastDisplayedFishRemaining != 0)
                {
                    _lastDisplayedFishRemaining = 0;
                    fishCounterText.SetText("{0}", 0);
                }
                return;
            }
            int total = ctrl.Level.TotalFish;
            int remaining = ctrl.Pond != null ? ctrl.Pond.Count : 0;
            if (ctrl.Lanes != null)
            {
                for (int i = 0; i < ctrl.Lanes.Count; i++)
                {
                    if (ctrl.Lanes[i] != null) remaining += ctrl.Lanes[i].TotalCount;
                }
            }
            remaining = Mathf.Clamp(remaining, 0, total);
            if (!force && remaining == _lastDisplayedFishRemaining) return;
            _lastDisplayedFishRemaining = remaining;
            fishCounterText.SetText("{0}", remaining);
        }

        private void RefreshTimerLabel(bool force = false)
        {
            if (timerText == null) return;
            var ctrl = GetCtrl();
            float elapsed = ctrl != null && ctrl.LevelElapsedSeconds > 0f ? ctrl.LevelElapsedSeconds : _levelElapsedSeconds;
            int totalSec = Mathf.Max(0, Mathf.FloorToInt(elapsed));
            if (!force && totalSec == _lastDisplayedSecond) return;
            _lastDisplayedSecond = totalSec;
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            timerText.text = $"{mins:D2}:{secs:D2}";
        }

        private void RefreshStars(bool force = false)
        {
            if (hudStars == null || starFilledSprite == null) return;
            var ctrl = GetCtrl();
            int stars = 3;
            if (ctrl != null && ctrl.State != GameState.Idle)
            {
                stars = ctrl.LevelElapsedSeconds > 0f
                    ? ctrl.CurrentStars
                    : (_levelElapsedSeconds > 0f ? ctrl.EvaluateStars(_levelElapsedSeconds) : ctrl.CurrentStars);
            }
            if (!force && stars == _lastDisplayedStars) return;
            _lastDisplayedStars = stars;
            for (int i = 0; i < hudStars.Length; i++)
            {
                if (hudStars[i] == null) continue;
                hudStars[i].sprite = i < stars || starEmptySprite == null ? starFilledSprite : starEmptySprite;
            }
        }

        private void RefreshCapacity()
        {
            var ctrl = GetCtrl();
            if (ctrl == null || ctrl.Pond == null) return;

            int count = ctrl.Pond.Count;
            int cap = ctrl.Pond.Capacity;
            if (cap <= 0) return;

            if (capacitySlider != null)
            {
                capacitySlider.fillAmount = (float)count / cap;
                bool isWarning = capacitySlider.fillAmount >= 0.9f;
                if (isWarning && warningCapacitySprite != null)
                {
                    capacitySlider.sprite = warningCapacitySprite;
                    capacitySlider.color = Color.white;
                }
                else if (!isWarning && normalCapacitySprite != null)
                {
                    capacitySlider.sprite = normalCapacitySprite;
                    capacitySlider.color = Color.white;
                }
                else
                {
                    capacitySlider.color = isWarning ? warningCapacityColor : normalCapacityColor;
                }
            }

            if (capacityText != null)
            {
                capacityText.text = $"{count}/{cap}";
            }
        }

        private string _boosterAdDate;

        private void Update()
        {
            bool sizeChanged = Screen.width != _lastLayoutScreenW || Screen.height != _lastLayoutScreenH;
            if (sizeChanged)
            {
                ApplyResponsiveLayout();
                _nextLayoutPollRealtime = Time.unscaledTime + 0.5f;
            }
            else if (Time.unscaledTime >= _nextLayoutPollRealtime)
            {
                _nextLayoutPollRealtime = Time.unscaledTime + 0.5f;
                var ads = Services.Get<AdService>();
                if (IsVisible) ads?.TickBanner();
                float bannerPx = ads?.BannerHeightPx ?? 0f;
                if (Screen.safeArea != _lastLayoutSafeArea || !Mathf.Approximately(bannerPx, _lastBannerHeightPx))
                {
                    ApplyResponsiveLayout();
                }
            }
            var ctrl = GetCtrl();
            if (IsVisible && ctrl != null)
            {
                if (ctrl.Attempt != _lastTrackedAttempt)
                {
                    _lastTrackedAttempt = ctrl.Attempt;
                    _levelElapsedSeconds = 0f;
                    _lastDisplayedSecond = -1;
                    _lastDisplayedFishRemaining = -1;
                    RefreshFishCounter(force: true);
                }
                if (ctrl.State == GameState.Playing)
                {
                    _levelElapsedSeconds = ctrl.LevelElapsedSeconds;
                    RefreshTimerLabel();
                    RefreshStars();
                }
            }
            if (IsVisible && _boosterAdDate != SaveService.Today) RefreshBoosters();
        }

        private void RefreshBoosters()
        {
            var eco = Services.Get<EconomyService>();
            var prog = Services.Get<ProgressService>();
            if (eco == null || prog == null) return;
            _boosterAdDate = SaveService.Today;

            var shop = Services.Get<ShopService>();
            foreach (var b in boosterButtons)
            {
                var def = GameServices.Config.boosters.Get(b.id);
                bool unlocked = prog.IsBoosterUnlocked(b.id);
                bool fullCardLock = b.lockOverlay != null && b.lockOverlay.transform.Find("LockShell") != null;
                if (b.lockOverlay != null) b.lockOverlay.SetActive(!unlocked);
                if (fullCardLock && b.button != null)
                {
                    var cardTr = b.button.transform;
                    var shellImg = cardTr.Find("Shell")?.GetComponent<Image>();
                    if (shellImg != null) shellImg.enabled = unlocked;
                    var faceTr = cardTr.Find("Face");
                    if (faceTr != null) faceTr.gameObject.SetActive(unlocked);
                    var artTr = cardTr.Find("Art");
                    if (artTr != null) artTr.gameObject.SetActive(unlocked);
                }
                if (b.UnlockLabel != null && !unlocked)
                {
                    var mgr = LocalizationManager.Instance;
                    b.UnlockLabel.text = def != null
                        ? (mgr != null ? mgr.GetWithFallback("ui.fish_collection.level_lock", $"Lv. {def.unlockLevel}", def.unlockLevel) : $"Lv. {def.unlockLevel}")
                        : (mgr != null ? mgr.GetWithFallback("ui.common.locked", "LOCKED") : "LOCKED");
                    mgr?.ApplyFontAndMaterial(b.UnlockLabel);
                }
                int count = eco.GetBooster(b.id);
                bool canAd = unlocked && count <= 0 && shop != null && shop.CanClaimHudBooster(b.id);
                bool showGemCost = unlocked && count <= 0 && !canAd;
                if (b.countBadge != null) b.countBadge.SetActive(unlocked && (count > 0 || showGemCost));
                if (b.countLabel != null)
                {
                    b.countLabel.text = count > 0
                        ? count.ToString()
                        : (def != null ? def.gemPrice.ToString() : "100");
                    b.countLabel.color = showGemCost ? new Color32(255, 224, 96, 255) : Color.white;
                }
                if (b.adBadge != null) b.adBadge.SetActive(canAd);
            }
        }

        private void OnGameSpeedChanged(GameSpeedChangedEvent e) => UpdateSpeedUI();

        private void UpdateSpeedUI()
        {
            var ctrl = GetCtrl();
            bool fast = ctrl != null && ctrl.IsFast;
            if (speedText != null) speedText.text = fast ? "2x" : "1x";
        }

        private void OnSpeedClicked()
        {
            var ctrl = GetCtrl();
            if (ctrl != null)
            {
                ctrl.ToggleSpeed();
                UpdateSpeedUI();
            }
        }

        private void OnSettingsClicked()
        {
            Router.Show<SettingsPopup>();
        }

        private void OnBoosterClicked(BoosterId id)
        {
            var ctrl = Services.Get<GameController>();
            if (ctrl != null && ctrl.State == GameState.Targeting)
            {
                return;
            }

            var prog = Services.Get<ProgressService>();
            if (prog != null && !prog.IsBoosterUnlocked(id))
            {
                var def = GameServices.Config != null && GameServices.Config.boosters != null
                    ? GameServices.Config.boosters.Get(id)
                    : null;
                int unlockLv = def != null ? def.unlockLevel : 5;
                if (lockedToastRoot != null && lockedToastText != null)
                {
                    ShowLockedBoosterToast(id, unlockLv);
                }
                else
                {
                    Toast.Show("ui.hud.booster_unlock_lv_fmt", unlockLv);
                }
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                return;
            }

            var eco = Services.Get<EconomyService>();
            var shop = Services.Get<ShopService>();
            if (ctrl == null || ctrl.State != GameState.Playing || eco == null || shop == null) return;
            if (eco.GetBooster(id) > 0)
            {
                ActivateBooster(id);
                return;
            }

            int attempt = ctrl.Attempt;
            var ads = Services.Get<AdService>();
            if (shop.CanClaimHudBooster(id))
            {
                if (ads != null && ads.IsRewardedReady)
                {
                    ads.ShowRewarded(Placements.HudBoosterAd, () =>
                    {
                        if (shop.TryClaimHudBooster(id) && ctrl.Attempt == attempt) ActivateBooster(id);
                        RefreshBoosters();
                    }, RefreshBoosters);
                    return;
                }

                RefreshBoosters();
                Toast.Show("Ad not ready");
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                return;
            }

            var bDef = GameServices.Config != null && GameServices.Config.boosters != null
                ? GameServices.Config.boosters.Get(id)
                : null;
            if (bDef != null && bDef.gemPrice > 0)
            {
                var confirm = Router?.Get<ConfirmPurchasePopup>();
                if (confirm != null)
                {
                    var mgr = LocalizationManager.Instance;
                    string locBName = mgr != null ? mgr.Get(bDef.displayName) : bDef.displayName;
                    string locQ = mgr != null
                        ? mgr.GetWithFallback("ui.hud.buy_and_use_booster", $"Buy & use 1× {locBName}\nfor {bDef.gemPrice} Gems?", locBName, bDef.gemPrice)
                        : $"Buy & use 1× {locBName}\nfor {bDef.gemPrice} Gems?";
                    string locTitle = mgr != null ? mgr.GetWithFallback("ui.confirm.buy_booster_title", "BUY BOOSTER") : "BUY BOOSTER";
                    confirm.Setup(
                        bDef.icon,
                        bDef.displayName,
                        bDef.gemPrice,
                        () =>
                        {
                            eco.AddBooster(id, 1, Placements.ShopBooster);
                            if (ctrl.Attempt == attempt) ActivateBooster(id);
                            RefreshBoosters();
                        },
                        locQ,
                        locTitle,
                        Placements.ShopBooster);
                    Router.Show<ConfirmPurchasePopup>();
                    return;
                }

                if (shop.BuySingleBoosterWithGems(id))
                {
                    if (ctrl.Attempt == attempt) ActivateBooster(id);
                    RefreshBoosters();
                    return;
                }
            }

            RefreshBoosters();
            Toast.Show("Not enough gems!");
            if (!shop.StarterPackPurchased && Router?.Get<StarterPackPopup>() != null)
                Router.Show<StarterPackPopup>();
            else
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
        }

        private void ActivateBooster(BoosterId id)
        {
            var ctrl = Services.Get<GameController>();
            if (ctrl == null) return;
            string err = ctrl.BeginBooster(id);
            if (!string.IsNullOrEmpty(err))
            {
                Toast.Show(err);
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
            }
        }

        private void OnBoosterActivated(BoosterActivatedEvent e)
        {
            HideLockedBoosterToastImmediate();
            ShowUseBoosterPanel(e.id);
        }

        private void CaptureLockedToastBase()
        {
            if (_lockedToastBaseCaptured) return;
            if (lockedToastRoot != null) _lockedToastBaseY = lockedToastRoot.anchoredPosition.y;
            if (lockedToastPointer != null) _lockedToastPointerBaseY = lockedToastPointer.anchoredPosition.y;
            _lockedToastBaseCaptured = true;
        }

        public void HideLockedBoosterToastImmediate()
        {
            _lockedToastTween?.Kill();
            _lockedToastTween = null;
            if (lockedToastRoot != null)
            {
                lockedToastRoot.DOKill();
                lockedToastRoot.localScale = Vector3.one;
                lockedToastRoot.gameObject.SetActive(false);
            }
            if (lockedToastCg != null)
            {
                lockedToastCg.DOKill();
                lockedToastCg.alpha = 0f;
            }
        }

        public void ShowLockedBoosterToast(BoosterId id, int unlockLv, bool autoHide = true)
        {
            if (lockedToastRoot == null || lockedToastText == null) return;
            CaptureLockedToastBase();

            var loc = LocalizationManager.Instance;
            string shortKey = id switch
            {
                BoosterId.DragonStorm => "ui.booster.short.ascend",
                BoosterId.RainbowFish => "ui.booster.short.rainbow",
                BoosterId.Vortex => "ui.booster.short.shuffle",
                _ => "ui.common.booster"
            };
            string shortFallback = id switch
            {
                BoosterId.DragonStorm => "Ascend",
                BoosterId.RainbowFish => "Rainbow",
                BoosterId.Vortex => "Shuffle",
                _ => "Booster"
            };
            string locName = loc != null ? loc.GetWithFallback(shortKey, shortFallback) : shortFallback;
            string msg = loc != null
                ? loc.GetWithFallback("ui.hud.booster_unlocks_at", $"{locName} unlocks at Level {unlockLv}!", locName, unlockLv)
                : $"{locName} unlocks at Level {unlockLv}!";

            lockedToastText.text = msg;
            lockedToastText.alignment = TextAlignmentOptions.Center;
            lockedToastText.margin = Vector4.zero;
            loc?.ApplyFontAndMaterial(lockedToastText, false);

            if (bottomLayoutRect == null) ResolveLayoutRefs();
            if (bottomLayoutRect != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(bottomLayoutRect);

            float targetX = 0f;
            RectTransform tappedCardRt = null;
            if (boosterButtons != null)
            {
                foreach (var b in boosterButtons)
                {
                    if (b.id == id && b.button != null)
                    {
                        tappedCardRt = b.button.transform as RectTransform;
                        if (tappedCardRt != null)
                        {
                            float visualOffsetX = (b.lockOverlay != null && b.lockOverlay.transform.parent == tappedCardRt)
                                ? b.lockOverlay.transform.localPosition.x
                                : 0f;
                            targetX = tappedCardRt.localPosition.x + visualOffsetX;
                        }
                        break;
                    }
                }
            }

            float pillX = Mathf.Clamp(targetX * 0.35f, -90f, 90f);
            float pointerX = Mathf.Clamp(targetX - pillX, -210f, 210f);
            lockedToastRoot.anchoredPosition = new Vector2(pillX, _lockedToastBaseY);
            if (lockedToastPointer != null)
            {
                lockedToastPointer.anchoredPosition = new Vector2(pointerX, _lockedToastPointerBaseY);
                lockedToastPointer.SetAsLastSibling();
            }

            lockedToastRoot.gameObject.SetActive(true);
            var contentRt = lockedToastRoot.Find("Content") as RectTransform;
            if (lockedToastText.TryGetComponent<ContentSizeFitter>(out var toastCsf))
                toastCsf.enabled = false;
            var txtLe = lockedToastText.GetComponent<LayoutElement>();
            if (txtLe == null) txtLe = lockedToastText.gameObject.AddComponent<LayoutElement>();
            float contentW = contentRt != null && contentRt.rect.width > 10f ? contentRt.rect.width : 536f;
            var hlg = contentRt != null ? contentRt.GetComponent<HorizontalLayoutGroup>() : null;
            float padH = hlg != null ? (hlg.padding.left + hlg.padding.right) : 48f;
            float spacing = hlg != null ? hlg.spacing : 14f;
            float maxTextW = Mathf.Max(120f, contentW - padH - (34f + spacing));
            lockedToastText.ForceMeshUpdate(true);
            float prefW = lockedToastText.GetPreferredValues(msg).x;
            txtLe.minWidth = 0f;
            txtLe.preferredWidth = Mathf.Clamp(Mathf.Ceil(prefW) + 8f, 40f, maxTextW);
            txtLe.flexibleWidth = 0f;

            if (contentRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);
            LayoutRebuilder.ForceRebuildLayoutImmediate(lockedToastRoot);

            _lockedToastTween?.Kill();
            lockedToastRoot.DOKill();
            lockedToastCg?.DOKill();

            if (tappedCardRt != null && Application.isPlaying)
            {
                tappedCardRt.DOKill();
                tappedCardRt.localScale = Vector3.one;
                tappedCardRt.DOPunchScale(Vector3.one * 0.08f, 0.24f, 6, 0.7f).SetUpdate(true);
            }

            if (autoHide && Application.isPlaying)
            {
                lockedToastRoot.localScale = Vector3.one * 0.88f;
                if (lockedToastCg != null) lockedToastCg.alpha = 0f;

                var seq = DOTween.Sequence().SetUpdate(true);
                seq.Append(lockedToastRoot.DOScale(1f, 0.18f).SetEase(Ease.OutBack));
                if (lockedToastCg != null) seq.Join(lockedToastCg.DOFade(1f, 0.14f));
                seq.AppendInterval(2.0f);
                if (lockedToastCg != null) seq.Append(lockedToastCg.DOFade(0f, 0.25f));
                else seq.AppendInterval(0.25f);
                seq.OnComplete(() =>
                {
                    if (lockedToastRoot != null) lockedToastRoot.gameObject.SetActive(false);
                });
                _lockedToastTween = seq;
            }
            else
            {
                lockedToastRoot.localScale = Vector3.one;
                if (lockedToastCg != null) lockedToastCg.alpha = 1f;
            }
        }

        private void OnBoosterFinished(BoosterFinishedEvent e)
        {
            _boosterNotiTween?.Kill();
            if (_boosterNotiObj != null) _boosterNotiObj.SetActive(false);
            if (boosterOverlay != null) boosterOverlay.SetActive(false);
            RefreshBoosters();
        }

        private void OnFeverModeChanged(FeverModeChangedEvent e)
        {
            _isFeverActive = e.active;
            if (capacitySlider != null)
            {
                if (e.active)
                {
                    if (normalCapacitySprite != null)
                        capacitySlider.sprite = normalCapacitySprite;
                    capacitySlider.color = new Color32(227, 227, 151, 255); // #E3E397 Golden Aura
                }
                else
                {
                    RefreshCapacity();
                }
            }
        }

        private void ShowUseBoosterPanel(BoosterId id)
        {
            Sprite sprite = null;
            int idx = (int)id;
            if (useBoosterPanels != null && idx >= 0 && idx < useBoosterPanels.Length && useBoosterPanels[idx] != null)
            {
                sprite = useBoosterPanels[idx];
            }
            if (sprite == null)
            {
                var def = GameServices.Config?.boosters.Get(id);
                if (def != null && def.banner != null) sprite = def.banner;
            }

            if (sprite != null)
            {
                _boosterNotiImage.sprite = sprite;
            }
            if (boosterOverlay != null) boosterOverlay.SetActive(true);
            _boosterNotiTween?.Kill();
            _boosterNotiObj.transform.DOKill();
            _boosterNotiCg.DOKill();

            _boosterNotiObj.SetActive(true);
            _boosterNotiCg.alpha = 0f;
            _boosterNotiCg.blocksRaycasts = false;
            _boosterNotiCg.interactable = false;
            if (_boosterNotiImage != null) _boosterNotiImage.raycastTarget = false;
            _boosterNotiObj.transform.localScale = Vector3.one * 0.7f;

            // Bung vào nhẹ nhàng, hiển thị tầm 0.65s (không chặn click bàn chơi) rồi tự động mờ dần và tắt
            _boosterNotiObj.transform.DOScale(1f, 0.18f).SetEase(Ease.OutBack);
            _boosterNotiCg.DOFade(1f, 0.12f);

            _boosterNotiTween = DOVirtual.DelayedCall(0.65f, () =>
            {
                _boosterNotiCg.DOFade(0f, 0.15f);
                _boosterNotiObj.transform.DOScale(0.75f, 0.15f).OnComplete(() =>
                {
                    _boosterNotiObj.SetActive(false);
                });
            });
        }

        private void EnsureDangerVignette()
        {
            if (_dangerVignette != null) return;
            var go = new GameObject("DangerVignette", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            go.transform.SetAsFirstSibling();
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            _dangerVignette = go.GetComponent<Image>();
            _dangerVignette.raycastTarget = false;
            _dangerVignette.color = new Color(0.65f, 0.05f, 0.08f, 0f);
            go.SetActive(false);
        }

        private Transform GetCapacityBarRoot()
        {
            if (capacitySlider == null) return null;
            if (_capacityBarRoot == null)
            {
                var parent = capacitySlider.transform.parent;
                _capacityBarRoot = parent != null && parent.GetComponent<Image>() != null
                    ? parent
                    : capacitySlider.transform;
            }
            if (!_hasCapacityBarBaseScale && _capacityBarRoot != null)
            {
                _capacityBarBaseScale = _capacityBarRoot.localScale;
                _hasCapacityBarBaseScale = true;
            }
            return _capacityBarRoot;
        }

        private void ApplyCapacityBarDangerPulse()
        {
            var bar = GetCapacityBarRoot();
            if (bar == null) return;
            bar.DOKill();
            bar.localScale = _capacityBarBaseScale;
            if (capacitySlider != null && bar != capacitySlider.transform)
                capacitySlider.transform.localScale = Vector3.one;
            if (_currentDangerLevel >= 1)
            {
                float beat = _currentDangerLevel == 2 ? 0.22f : 0.30f;
                bar.DOScale(_capacityBarBaseScale * 1.08f, beat).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
            }
        }

        private void ResetDangerVisuals()
        {
            _currentDangerLevel = 0;
            var bar = GetCapacityBarRoot();
            if (bar != null)
            {
                bar.DOKill();
                bar.localScale = _capacityBarBaseScale;
            }
            if (capacitySlider != null && bar != capacitySlider.transform)
            {
                capacitySlider.transform.DOKill();
                capacitySlider.transform.localScale = Vector3.one;
            }
            if (_dangerVignette != null)
            {
                _dangerVignette.DOKill();
                _dangerVignette.gameObject.SetActive(false);
            }
            if (boosterButtons != null)
            {
                foreach (var b in boosterButtons)
                {
                    if (b?.button != null)
                    {
                        b.button.transform.DOKill();
                        b.button.transform.localScale = Vector3.one;
                    }
                }
            }
        }

        private void OnPondDangerStateChanged(PondDangerStateChangedEvent e)
        {
            if (_currentDangerLevel == e.dangerLevel) return;
            _currentDangerLevel = e.dangerLevel;

            ApplyCapacityBarDangerPulse();

            EnsureDangerVignette();
            if (_dangerVignette != null)
            {
                _dangerVignette.DOKill();
                if (e.dangerLevel == 2)
                {
                    _dangerVignette.gameObject.SetActive(true);
                    _dangerVignette.color = new Color(0.65f, 0.05f, 0.08f, 0.04f);
                    _dangerVignette.DOFade(0.16f, 0.28f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
                }
                else
                {
                    _dangerVignette.DOFade(0f, 0.18f).OnComplete(() => _dangerVignette.gameObject.SetActive(false));
                }
            }

            if (boosterButtons != null)
            {
                var prog = Services.Get<ProgressService>();
                foreach (var b in boosterButtons)
                {
                    if (b?.button == null) continue;
                    b.button.transform.DOKill();
                    b.button.transform.localScale = Vector3.one;
                    bool isRescue = b.id is BoosterId.DragonStorm or BoosterId.RainbowFish;
                    if (e.dangerLevel == 2 && isRescue && (prog == null || prog.IsBoosterUnlocked(b.id)))
                    {
                        b.button.transform.DOScale(1.12f, 0.25f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
                    }
                }
            }
        }

        private void OnPondChanged(PondChangedEvent e)
        {
            RefreshCapacity();
            RefreshFishCounter();
        }

        private void OnPondWarning(PondFullWarningEvent e)
        {
            var bar = GetCapacityBarRoot();
            if (bar != null)
            {
                bar.DOKill();
                bar.localScale = _capacityBarBaseScale;
                if (capacitySlider != null && bar != capacitySlider.transform)
                    capacitySlider.transform.localScale = Vector3.one;
                bar.DOPunchScale(_capacityBarBaseScale * 0.15f, 0.35f, 8)
                    .OnComplete(() =>
                    {
                        if (_currentDangerLevel >= 1) ApplyCapacityBarDangerPulse();
                        else bar.localScale = _capacityBarBaseScale;
                    });
            }
        }

        private void OnBoosterCountChanged(BoosterCountChangedEvent e) => RefreshBoosters();

        private void OnLevelWon(LevelWonEvent e)
        {
            Router?.Get<DifficultyBanner>()?.DismissImmediate();
            Hide();
            Router.Get<VictoryPopup>()?.Setup(e.level, e.stars, e.gems);
            Router.Show<VictoryPopup>();
        }

        private void OnLevelFailed(LevelFailedEvent e)
        {
            Router?.Get<DifficultyBanner>()?.DismissImmediate();
            Hide();
            Router.Show<FailedPopup>();
        }
    }
}
