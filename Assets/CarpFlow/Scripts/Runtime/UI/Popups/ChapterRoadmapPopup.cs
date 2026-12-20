using System;
using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.Localization;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Chapter Roadmap Popup ("CHAPTER JOURNEY") opened from Map's ChapterBanner.
    /// Shows chapter progression spine, earned stars, current chapter progress, and future chapter teaser.
    /// </summary>
    public class ChapterRoadmapPopup : UIPopup
    {
        [Serializable]
        public class ChapterRowRefs
        {
            public RectTransform cardRoot;
            public Image cardBg;
            public RectTransform cardBgRect;
            public GameObject thumbWrapRoot;
            public Image thumbImage;
            public GameObject thumbBorderRoot;
            public Image thumbBorder;
            public GameObject thumbLockOverlay;
            public Image thumbLockIcon;

            public TMP_Text chapterLabelText;
            public GameObject nowPillRoot;
            public Image nowPillBg;
            public TMP_Text nowPillLabel;
            public Image levelRangePillBg;
            public TMP_Text levelRangeText;
            public TMP_Text titleText;

            public GameObject starRowRoot;
            public Image starIcon;
            public TMP_Text starCountText;

            public GameObject progRowRoot;
            public Image progTrackBg;
            public SlicedFilledImage progFillImage;
            public TMP_Text progText;

            public GameObject rewardRowRoot;
            public Image sparkleIcon;
            public TMP_Text rewardText;

            public Button ctaButton;
            public RectTransform ctaRect;
            public Image ctaBg;
            public RectTransform ctaBgRect;
            public TMP_Text ctaLabel;

            public RectTransform nodeRoot;
            public Image nodeBg;
            public RectTransform nodeBgRect;
            public Image nodeIcon;
            public TMP_Text nodeNumberText;
        }

        [Serializable]
        public class LevelTileRefs
        {
            public RectTransform root;
            public Button button;
            public Image bg;
            public TMP_Text numberText;
            public Image[] stars;
        }

        private const float Scale = 2.195f;
        private const float CardShadowPad = 10f * Scale;
        private const float NodeGlowPad = 10f * Scale;
        private const float BtnShadowPad = 10f * Scale;
        private const float CtaWidthPx = 64f * Scale;
        private const float CtaHeightActivePx = 38f * Scale;
        private const float CtaHeightLockedPx = 34f * Scale;

        [Header("View Roots")]
        [SerializeField] private GameObject summaryBarRoot;
        [SerializeField] private GameObject roadmapScrollRoot;
        [SerializeField] private GameObject levelGridViewRoot;

        [Header("Modal Chrome & Header")]
        [SerializeField] private Image modalBg;
        [SerializeField] private Image ribbonBg;
        [SerializeField] private TMP_Text headerTitleText;
        [SerializeField] private Button closeButton;

        [Header("Level Grid Sub-View")]
        [SerializeField] private Image gridHeaderBg;
        [SerializeField] private Button gridBackButton;
        [SerializeField] private Image gridBackBtnBg;
        [SerializeField] private GameObject gridThumbRoot;
        [SerializeField] private GameObject gridThumbBorderRoot;
        [SerializeField] private Image gridThumbImage;
        [SerializeField] private RectTransform gridTitleRect;
        [SerializeField] private TMP_Text gridTitleText;
        [SerializeField] private Image gridStarPillBg;
        [SerializeField] private TMP_Text gridStarCountText;
        [SerializeField] private Image legendNormalSwatch;
        [SerializeField] private TMP_Text legendNormalText;
        [SerializeField] private LevelTileRefs[] levelTiles = Array.Empty<LevelTileRefs>();

        [Header("Summary Bar")]
        [SerializeField] private Image summaryBarBg;
        [SerializeField] private Image mapPinIcon;
        [SerializeField] private TMP_Text chaptersProgressText;
        [SerializeField] private Image summaryStarIcon;
        [SerializeField] private TMP_Text totalStarsText;

        [Header("Scroll & Journey Spine")]
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private RectTransform scrollContent;
        [SerializeField] private Image spineMutedImage;
        [SerializeField] private Image spineActiveImage;
        [SerializeField] private Image scrollBottomFade;

        [Header("Chapter Rows (1..8)")]
        [SerializeField] private ChapterRowRefs[] rows = Array.Empty<ChapterRowRefs>();

        [Header("Chapter Teaser")]
        [SerializeField] private ChapterMonetizationConfig fallbackChapterConfig;
        [SerializeField] private RectTransform teaserCardRect;
        [SerializeField] private Image teaserCardBg;
        [SerializeField] private TMP_Text teaserChapterText;
        [SerializeField] private TMP_Text teaserTitleText;
        [SerializeField] private Image teaserSoonPillBg;
        [SerializeField] private TMP_Text teaserSoonText;

        [Header("Fallback Base Sprites (Meta)")]
        [SerializeField] private Sprite modalSprite;
        [SerializeField] private Sprite summaryBarSprite;
        [SerializeField] private Sprite cardClearedSprite;
        [SerializeField] private Sprite cardCurrentSprite;
        [SerializeField] private Sprite cardLockedSprite;
        [SerializeField] private Sprite cardTeaserSprite;
        [SerializeField] private Sprite pillLvSprite;
        [SerializeField] private Sprite btnViewSprite;
        [SerializeField] private Sprite btnPlaySprite;
        [SerializeField] private Sprite btnLockedSprite;
        [SerializeField] private Sprite nodeClearedSprite;
        [SerializeField] private Sprite nodeCurrentSprite;
        [SerializeField] private Sprite nodeLockedSprite;
        [SerializeField] private Sprite thumbBorderNormalSprite;
        [SerializeField] private Sprite thumbBorderCurrentSprite;
        [SerializeField] private Sprite iconCheckSprite;
        [SerializeField] private Sprite iconLockDotSprite;
        [SerializeField] private Sprite scrollFadeSprite;
        [SerializeField] private Sprite[] chapterThumbSprites = Array.Empty<Sprite>();

        [Header("Level Grid Sprites (Meta)")]
        [SerializeField] private Sprite gridHeaderSprite;
        [SerializeField] private Sprite gridBackBtnSprite;
        [SerializeField] private Sprite gridStarPillSprite;
        [SerializeField] private Sprite tileNormalSprite;
        [SerializeField] private Sprite tileNormalGlowSprite;
        [SerializeField] private Sprite tileHardSprite;
        [SerializeField] private Sprite tileHardGlowSprite;
        [SerializeField] private Sprite tileSuperSprite;
        [SerializeField] private Sprite tileSuperGlowSprite;
        [SerializeField] private Sprite swatchNormalSprite;

        private struct RoadmapChapterEntry
        {
            public int chapterNumber;
            public int startLevel;
            public int clearLevel;
            public bool hasTheme;
            public ChapterMonetizationConfig.ChapterOfferDefinition offerDef;
        }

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

        private readonly List<RoadmapChapterEntry> _chapters = new();
        private int _viewingChapterNumber;
        private int _lastCurrentRowIndex;

        protected override void Awake()
        {
            base.Awake();
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (gridBackButton != null) gridBackButton.onClick.AddListener(OnGridBackClicked);
        }

        protected override void OnShow()
        {
            base.OnShow();
            _viewingChapterNumber = 0;
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            EventBus<CosmeticCollectionChangedEvent>.Subscribe(OnCosmeticChanged);
            EventBus<LevelWonEvent>.Subscribe(OnLevelWon);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            Refresh();
            ScrollToCurrentChapter();
        }

        private void ScrollToCurrentChapter()
        {
            if (scrollRect == null) return;
            Canvas.ForceUpdateCanvases();
            if (_lastCurrentRowIndex <= 1 || rows == null || _lastCurrentRowIndex >= rows.Length)
            {
                scrollRect.verticalNormalizedPosition = 1f;
                return;
            }

            var cardRt = rows[_lastCurrentRowIndex]?.cardRoot;
            float contentH = scrollContent != null ? scrollContent.rect.height : 0f;
            float viewH = scrollRect.viewport != null ? scrollRect.viewport.rect.height : 0f;
            if (cardRt == null || contentH <= viewH + 1f)
            {
                scrollRect.verticalNormalizedPosition = 1f;
                return;
            }

            float cardTopY = -cardRt.anchoredPosition.y;
            float cardMidY = cardTopY + cardRt.rect.height * 0.5f;
            float targetOffsetFromTop = Mathf.Clamp(cardMidY - viewH * 0.45f, 0f, contentH - viewH);
            scrollRect.verticalNormalizedPosition = 1f - (targetOffsetFromTop / (contentH - viewH));
        }

        public void OpenChapterLevelGrid(int chapterNumber)
        {
            _viewingChapterNumber = Mathf.Max(1, chapterNumber);
            Refresh();
        }

        protected override void OnHide()
        {
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            EventBus<CosmeticCollectionChangedEvent>.Unsubscribe(OnCosmeticChanged);
            EventBus<LevelWonEvent>.Unsubscribe(OnLevelWon);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            base.OnHide();
        }

        private void OnThemeChanged(ThemeChangedEvent _) => Refresh();
        private void OnCosmeticChanged(CosmeticCollectionChangedEvent _) => Refresh();
        private void OnLevelWon(LevelWonEvent _) => Refresh();
        private void OnLanguageChanged(string _) => Refresh();

        public void Refresh()
        {
            var cos = Services.Get<ChapterCosmeticService>();
            var prog = Services.Get<ProgressService>();
            var cfg = cos?.Config ?? GameServices.Config?.chapterMonetization ?? fallbackChapterConfig;
            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            string themeId = theme != null && !string.IsNullOrEmpty(theme.themeId) ? theme.themeId.ToLowerInvariant() : "default";

            GetThemePalette(
                themeId,
                out Color spineActiveCol,
                out Color spineMutedCol,
                out Color chapterLabelCol,
                out Color lvRangeCol,
                out Color rewardCol,
                out Color teaserChCol,
                out Color teaserSoonCol);

            V4ThemePaletteHelper.ApplyThemedSprite(modalBg, theme, "v4_meta_roadmap_modal", modalSprite, slicedFit: false);

            BuildChapterEntries(cfg, _chapters);
            if (_chapters.Count == 0)
            {
                if (summaryBarRoot != null) summaryBarRoot.SetActive(true);
                if (roadmapScrollRoot != null) roadmapScrollRoot.SetActive(true);
                if (levelGridViewRoot != null) levelGridViewRoot.SetActive(false);
                return;
            }

            int currentLevel = prog != null ? Mathf.Max(1, prog.CurrentLevel) : 1;
            int viewIndex = FindEntryIndexByChapter(_chapters, _viewingChapterNumber);
            if (viewIndex < 0) _viewingChapterNumber = 0;
            bool isGridMode = _viewingChapterNumber > 0;

            if (summaryBarRoot != null) summaryBarRoot.SetActive(!isGridMode);
            if (roadmapScrollRoot != null) roadmapScrollRoot.SetActive(!isGridMode);
            if (levelGridViewRoot != null) levelGridViewRoot.SetActive(isGridMode);

            if (isGridMode)
            {
                RefreshLevelGridView(_chapters[viewIndex], currentLevel, prog, theme, chapterLabelCol);
                return;
            }

            V4ThemePaletteHelper.ApplyThemedSprite(summaryBarBg, theme, "v4_meta_roadmap_summary_bar", summaryBarSprite, slicedFit: false);
            V4ThemePaletteHelper.ApplyThemedSprite(scrollBottomFade, theme, "v4_meta_roadmap_scroll_fade", scrollFadeSprite, slicedFit: false);
            V4ThemePaletteHelper.ApplyThemedSprite(teaserCardBg, theme, "v4_meta_roadmap_card_teaser", cardTeaserSprite, slicedFit: false);
            V4ThemePaletteHelper.ApplyThemedSprite(teaserSoonPillBg, theme, "v4_meta_roadmap_pill_lv", pillLvSprite, slicedFit: true);

            int totalChapters = _chapters.Count;
            if (teaserChapterText != null)
            {
                LocalizationManager.SetText(teaserChapterText, "ui.map.chapter_fmt", $"CHAPTER {totalChapters + 1}", totalChapters + 1);
                teaserChapterText.color = teaserChCol;
            }
            if (teaserTitleText != null)
            {
                LocalizationManager.SetText(teaserTitleText, "ui.roadmap.teaser_title", "New Chapter Coming Soon");
            }
            if (teaserSoonText != null)
            {
                LocalizationManager.SetText(teaserSoonText, "ui.roadmap.soon", "SOON");
                teaserSoonText.color = teaserSoonCol;
            }

            if (headerTitleText != null)
            {
                var loc = LocalizationManager.Instance;
                headerTitleText.text = loc != null
                    ? loc.GetWithFallback("ui.roadmap.title", "CHAPTER JOURNEY")
                    : "CHAPTER JOURNEY";
                loc?.ApplyFontAndMaterial(headerTitleText);
            }

            int curChapterNum = _chapters[totalChapters - 1].chapterNumber;
            int earnedTotalStars = 0;
            int maxTotalStars = 0;
            for (int i = 0; i < totalChapters; i++)
            {
                var c = _chapters[i];
                if (currentLevel >= c.startLevel && currentLevel <= c.clearLevel)
                    curChapterNum = c.chapterNumber;
                int lvCount = Mathf.Max(1, c.clearLevel - c.startLevel + 1);
                maxTotalStars += lvCount * 3;
                for (int lv = c.startLevel; lv <= c.clearLevel; lv++)
                {
                    earnedTotalStars += prog != null ? prog.GetBestStars(lv) : (lv < currentLevel ? 3 : 0);
                }
            }

            LocalizationManager.SetText(chaptersProgressText, "ui.roadmap.chapters_fmt", $"{curChapterNum} / {totalChapters} Chapters", curChapterNum, totalChapters);
            if (totalStarsText != null)
            {
                totalStarsText.text = $"{earnedTotalStars} / {maxTotalStars}";
                LocalizationManager.Instance?.ApplyFontAndMaterial(totalStarsText);
            }

            int currentRowIndex = 0;
            int lastVisibleRowIndex = -1;
            int rowCount = rows != null ? rows.Length : 0;
            for (int i = 0; i < rowCount; i++)
            {
                var r = rows[i];
                if (r == null) continue;

                if (i >= _chapters.Count)
                {
                    if (r.cardRoot != null) r.cardRoot.gameObject.SetActive(false);
                    if (r.nodeRoot != null) r.nodeRoot.gameObject.SetActive(false);
                    continue;
                }

                var entry = _chapters[i];
                if (r.cardRoot != null) r.cardRoot.gameObject.SetActive(true);
                if (r.nodeRoot != null) r.nodeRoot.gameObject.SetActive(true);
                lastVisibleRowIndex = i;

                bool isCleared = currentLevel > entry.clearLevel;
                bool isCurrent = !isCleared && currentLevel >= entry.startLevel && currentLevel <= entry.clearLevel;
                if (isCurrent) currentRowIndex = i;

                BindChapterRow(
                    r,
                    entry,
                    i,
                    isCleared,
                    isCurrent,
                    currentLevel,
                    prog,
                    theme,
                    chapterLabelCol,
                    lvRangeCol,
                    rewardCol);
            }

            if (currentLevel > _chapters[_chapters.Count - 1].clearLevel && lastVisibleRowIndex >= 0)
            {
                currentRowIndex = lastVisibleRowIndex;
            }
            _lastCurrentRowIndex = currentRowIndex;

            UpdateSpineGeometry(currentRowIndex, lastVisibleRowIndex, spineActiveCol, spineMutedCol);
        }

        private static void BuildChapterEntries(ChapterMonetizationConfig cfg, List<RoadmapChapterEntry> dest)
        {
            dest.Clear();
            int perCh = Mathf.Max(1,
                cfg != null && cfg.levelsPerChapter > 0
                    ? cfg.levelsPerChapter
                    : (GameServices.Config?.metaProgression != null ? GameServices.Config.metaProgression.levelsPerChapter : 15));

            int dbLevels = Services.Get<LevelCurveService>()?.Current?.Count
                ?? GameServices.Config?.levels?.Count
                ?? 0;
            int totalLevels = Mathf.Max(120, dbLevels);
            if (cfg?.chapters != null)
            {
                for (int i = 0; i < cfg.chapters.Count; i++)
                {
                    if (cfg.chapters[i] != null && cfg.chapters[i].clearLevel > totalLevels)
                        totalLevels = cfg.chapters[i].clearLevel;
                }
            }

            int totalChapters = Mathf.Max(1, Mathf.CeilToInt(totalLevels / (float)perCh));
            for (int c = 1; c <= totalChapters; c++)
            {
                var offer = cfg?.GetByChapter(c);
                int startLv = offer != null ? offer.startLevel : (c - 1) * perCh + 1;
                int clearLv = offer != null ? offer.clearLevel : Mathf.Min(c * perCh, totalLevels);
                bool hasTheme = offer != null && !string.IsNullOrEmpty(offer.themeId);
                dest.Add(new RoadmapChapterEntry
                {
                    chapterNumber = c,
                    startLevel = startLv,
                    clearLevel = clearLv,
                    hasTheme = hasTheme,
                    offerDef = offer
                });
            }
        }

        private static int FindEntryIndexByChapter(List<RoadmapChapterEntry> list, int chapterNumber)
        {
            if (chapterNumber <= 0 || list == null) return -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].chapterNumber == chapterNumber) return i;
            }
            return -1;
        }

        private void BindChapterRow(
            ChapterRowRefs r,
            RoadmapChapterEntry entry,
            int index,
            bool isCleared,
            bool isCurrent,
            int currentLevel,
            ProgressService prog,
            ThemeDefinition theme,
            Color chapterLabelCol,
            Color lvRangeCol,
            Color rewardCol)
        {
            bool isLocked = !isCleared && !isCurrent;

            // Card background + sliced border preservation across heights + optional glow padding for Current
            if (r.cardBg != null)
            {
                string cardKey = isCurrent ? "v4_meta_roadmap_card_current" : (isCleared ? "v4_meta_roadmap_card_cleared" : "v4_meta_roadmap_card_locked");
                Sprite cardFb = isCurrent ? cardCurrentSprite : (isCleared ? cardClearedSprite : cardLockedSprite);
                V4ThemePaletteHelper.ApplyThemedSprite(r.cardBg, theme, cardKey, cardFb, slicedFit: false);
                if (r.cardBg.sprite != null && r.cardBg.sprite.border != Vector4.zero)
                {
                    r.cardBg.type = Image.Type.Sliced;
                    r.cardBg.pixelsPerUnitMultiplier = 3f / Scale;
                }
            }
            if (r.cardBgRect != null)
            {
                float pad = isCurrent ? CardShadowPad : 0f;
                r.cardBgRect.offsetMin = new Vector2(-pad, -pad);
                r.cardBgRect.offsetMax = new Vector2(pad, pad);
            }

            // Thumbnail + border + lock overlay (only shown for chapters with Theme unlocks)
            if (r.thumbWrapRoot != null) r.thumbWrapRoot.SetActive(entry.hasTheme);
            if (r.thumbBorderRoot != null) r.thumbBorderRoot.SetActive(entry.hasTheme);
            if (entry.hasTheme)
            {
                if (r.thumbImage != null)
                {
                    Sprite thumbSpr = (chapterThumbSprites != null && index < chapterThumbSprites.Length && chapterThumbSprites[index] != null)
                        ? chapterThumbSprites[index]
                        : entry.offerDef?.previewSprite;
                    if (thumbSpr != null) r.thumbImage.sprite = thumbSpr;
                }
                if (r.thumbBorder != null)
                {
                    Sprite bSpr = isCurrent ? thumbBorderCurrentSprite : thumbBorderNormalSprite;
                    if (bSpr != null) r.thumbBorder.sprite = bSpr;
                    r.thumbBorder.color = Color.white;
                }
                if (r.thumbLockOverlay != null) r.thumbLockOverlay.SetActive(isLocked);
                if (r.thumbLockIcon != null) r.thumbLockIcon.gameObject.SetActive(isLocked);
            }

            // Meta row: CHAPTER N + NOW badge + Lv. X-Y
            if (r.chapterLabelText != null)
            {
                LocalizationManager.SetText(r.chapterLabelText, "ui.map.chapter_fmt", $"CHAPTER {entry.chapterNumber}", entry.chapterNumber);
                r.chapterLabelText.color = chapterLabelCol;
            }
            if (r.nowPillRoot != null) r.nowPillRoot.SetActive(isCurrent);
            LocalizationManager.SetText(r.nowPillLabel, "ui.roadmap.now", "NOW");
            if (r.levelRangePillBg != null)
            {
                V4ThemePaletteHelper.ApplyThemedSprite(r.levelRangePillBg, theme, "v4_meta_roadmap_pill_lv", pillLvSprite, slicedFit: true);
            }
            if (r.levelRangeText != null)
            {
                LocalizationManager.SetText(r.levelRangeText, "ui.roadmap.lv_range_fmt", $"Lv. {entry.startLevel}\u2013{entry.clearLevel}", entry.startLevel, entry.clearLevel);
                Color c = lvRangeCol;
                if (isLocked) c.a = 0.80f;
                r.levelRangeText.color = c;
            }

            // Chapter Title
            string chapterTitle = GetRoadmapCardTitle(entry);
            if (r.titleText != null)
            {
                r.titleText.text = chapterTitle;
                LocalizationManager.Instance?.ApplyFontAndMaterial(r.titleText);
                r.titleText.color = isLocked ? new Color(1f, 1f, 1f, 0.88f) : Color.white;
            }

            // Bottom state row (StarRow vs ProgRow vs RewardRow)
            if (r.starRowRoot != null) r.starRowRoot.SetActive(isCleared);
            if (r.progRowRoot != null) r.progRowRoot.SetActive(isCurrent);
            if (r.rewardRowRoot != null) r.rewardRowRoot.SetActive(isLocked);

            int chLevels = Mathf.Max(1, entry.clearLevel - entry.startLevel + 1);
            if (isCleared && r.starCountText != null)
            {
                int chMaxStars = chLevels * 3;
                int chStars = 0;
                for (int lv = entry.startLevel; lv <= entry.clearLevel; lv++)
                {
                    chStars += prog != null ? prog.GetBestStars(lv) : 3;
                }
                r.starCountText.text = $"{chStars} / {chMaxStars}";
                r.starCountText.color = chStars >= chMaxStars
                    ? new Color32(110, 231, 183, 255) // #6EE7B7
                    : new Color32(255, 224, 102, 255); // #FFE066
            }

            if (isCurrent)
            {
                int doneInCh = Mathf.Clamp(currentLevel - entry.startLevel, 0, chLevels);
                if (r.progFillImage != null)
                {
                    float frac = Mathf.Clamp01((float)doneInCh / chLevels);
                    r.progFillImage.fillAmount = frac;
                    r.progFillImage.enabled = frac > 0.001f;
                }
                if (r.progText != null)
                {
                    r.progText.text = $"{doneInCh}/{chLevels}";
                    r.progText.color = new Color32(255, 240, 168, 255); // #FFF0A8
                }
            }

            if (r.sparkleIcon != null)
            {
                r.sparkleIcon.gameObject.SetActive(true);
                if (!entry.hasTheme)
                {
                    Sprite sSpr = r.starIcon != null && r.starIcon.sprite != null ? r.starIcon.sprite : (summaryStarIcon != null ? summaryStarIcon.sprite : null);
                    if (sSpr != null) r.sparkleIcon.sprite = sSpr;
                    r.sparkleIcon.color = new Color(1f, 1f, 1f, 0.85f);
                }
                else
                {
                    r.sparkleIcon.color = Color.white;
                }
            }
            if (isLocked && r.rewardText != null)
            {
                r.rewardText.text = entry.hasTheme
                    ? GetRoadmapRewardLabel(entry.offerDef)
                    : GetMinimalChapterMetaLabel(chLevels);
                LocalizationManager.Instance?.ApplyFontAndMaterial(r.rewardText);
                r.rewardText.color = rewardCol;
                var rwRt = r.rewardText.rectTransform;
                rwRt.anchoredPosition = new Vector2(18f * Scale + rwRt.sizeDelta.x * 0.5f, 0f);
            }

            // CTA button
            if (r.ctaButton != null)
            {
                r.ctaButton.onClick.RemoveAllListeners();
                r.ctaButton.interactable = true;
                int capturedChapter = entry.chapterNumber;
                int capturedStartLv = entry.startLevel;
                string capturedName = chapterTitle;
                if (isCleared)
                {
                    r.ctaButton.onClick.AddListener(() => OnViewChapterClicked(capturedChapter));
                }
                else if (isCurrent)
                {
                    r.ctaButton.onClick.AddListener(OnPlayCurrentClicked);
                }
                else
                {
                    r.ctaButton.onClick.AddListener(() => OnLockedChapterClicked(capturedStartLv, capturedName));
                }
            }

            if (r.ctaRect != null)
            {
                r.ctaRect.sizeDelta = new Vector2(CtaWidthPx, isLocked ? CtaHeightLockedPx : CtaHeightActivePx);
            }
            if (r.ctaBg != null)
            {
                if (isCurrent)
                {
                    r.ctaBg.sprite = btnPlaySprite;
                    r.ctaBg.type = Image.Type.Simple;
                    r.ctaBg.color = Color.white;
                }
                else if (isCleared)
                {
                    r.ctaBg.sprite = btnViewSprite;
                    r.ctaBg.type = Image.Type.Simple;
                    r.ctaBg.color = Color.white;
                }
                else
                {
                    V4ThemePaletteHelper.ApplyThemedSprite(r.ctaBg, theme, "v4_meta_roadmap_btn_locked", btnLockedSprite, slicedFit: false);
                }
            }
            if (r.ctaBgRect != null)
            {
                float pad = isLocked ? 0f : BtnShadowPad;
                r.ctaBgRect.offsetMin = new Vector2(-pad, -pad);
                r.ctaBgRect.offsetMax = new Vector2(pad, pad);
            }
            if (r.ctaLabel != null)
            {
                if (isCurrent)
                {
                    LocalizationManager.SetText(r.ctaLabel, "ui.roadmap.play", "Play");
                    r.ctaLabel.enableAutoSizing = true;
                    r.ctaLabel.fontSizeMin = 20f;
                    r.ctaLabel.fontSizeMax = 14.0f * Scale;
                    r.ctaLabel.fontSize = 14.0f * Scale;
                    r.ctaLabel.color = Color.white;
                }
                else if (isCleared)
                {
                    LocalizationManager.SetText(r.ctaLabel, "ui.roadmap.view", "View");
                    r.ctaLabel.enableAutoSizing = true;
                    r.ctaLabel.fontSizeMin = 20f;
                    r.ctaLabel.fontSizeMax = 14.0f * Scale;
                    r.ctaLabel.fontSize = 14.0f * Scale;
                    r.ctaLabel.color = Color.white;
                }
                else
                {
                    LocalizationManager.SetText(r.ctaLabel, "ui.fish_collection.level_lock", $"Lv. {entry.startLevel}", entry.startLevel);
                    r.ctaLabel.enableAutoSizing = true;
                    r.ctaLabel.fontSizeMin = 19f;
                    r.ctaLabel.fontSizeMax = 12.8f * Scale;
                    r.ctaLabel.fontSize = 12.8f * Scale;
                    r.ctaLabel.color = new Color32(199, 217, 240, 255); // #C7D9F0
                }
            }

            // Timeline Node
            if (r.nodeBg != null)
            {
                if (isCurrent)
                {
                    r.nodeBg.sprite = nodeCurrentSprite;
                    r.nodeBg.type = Image.Type.Simple;
                    r.nodeBg.color = Color.white;
                }
                else if (isCleared)
                {
                    r.nodeBg.sprite = nodeClearedSprite;
                    r.nodeBg.type = Image.Type.Simple;
                    r.nodeBg.color = Color.white;
                }
                else
                {
                    V4ThemePaletteHelper.ApplyThemedSprite(r.nodeBg, theme, "v4_meta_roadmap_node_locked", nodeLockedSprite, slicedFit: false);
                }
            }
            if (r.nodeBgRect != null)
            {
                float pad = isCurrent ? NodeGlowPad : 0f;
                r.nodeBgRect.offsetMin = new Vector2(-pad, -pad);
                r.nodeBgRect.offsetMax = new Vector2(pad, pad);
            }
            if (r.nodeIcon != null)
            {
                r.nodeIcon.gameObject.SetActive(!isCurrent);
                if (!isCurrent)
                {
                    Sprite iconSpr = isCleared ? iconCheckSprite : iconLockDotSprite;
                    if (iconSpr != null) r.nodeIcon.sprite = iconSpr;
                    float iconSz = (isCleared ? 13f : 12f) * Scale;
                    r.nodeIcon.rectTransform.sizeDelta = new Vector2(iconSz, iconSz);
                }
            }
            if (r.nodeNumberText != null)
            {
                r.nodeNumberText.gameObject.SetActive(isCurrent);
                if (isCurrent) r.nodeNumberText.text = entry.chapterNumber.ToString();
            }
        }

        private void UpdateSpineGeometry(int currentRowIndex, int lastVisibleRowIndex, Color activeCol, Color mutedCol)
        {
            if (rows == null || rows.Length == 0 || rows[0]?.nodeRoot == null) return;

            int maxIdx = lastVisibleRowIndex >= 0 ? Mathf.Min(lastVisibleRowIndex, rows.Length - 1) : rows.Length - 1;
            int clampedCur = Mathf.Clamp(currentRowIndex, 0, maxIdx);
            var firstNode = rows[0].nodeRoot;
            var curNode = rows[clampedCur]?.nodeRoot ?? firstNode;
            var lastNode = rows[maxIdx]?.nodeRoot ?? curNode;

            float topY = firstNode.anchoredPosition.y;
            float curY = curNode.anchoredPosition.y;
            float bottomLimit = teaserCardRect != null
                ? teaserCardRect.anchoredPosition.y - teaserCardRect.sizeDelta.y * 0.5f
                : (lastNode.anchoredPosition.y - 40f * Scale);

            if (spineActiveImage != null)
            {
                spineActiveImage.color = activeCol;
                float activeLen = Mathf.Max(0f, topY - curY);
                spineActiveImage.gameObject.SetActive(activeLen > 1f);
                var rt = spineActiveImage.rectTransform;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, topY);
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, activeLen);
            }

            if (spineMutedImage != null)
            {
                spineMutedImage.color = mutedCol;
                float mutedLen = Mathf.Max(0f, curY - bottomLimit);
                spineMutedImage.gameObject.SetActive(mutedLen > 1f);
                var rt = spineMutedImage.rectTransform;
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, curY);
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, mutedLen);
            }
        }

        private void RefreshLevelGridView(
            RoadmapChapterEntry entry,
            int currentLevel,
            ProgressService prog,
            ThemeDefinition theme,
            Color chapterLabelCol)
        {
            var loc = LocalizationManager.Instance;
            if (headerTitleText != null)
            {
                headerTitleText.text = loc != null
                    ? loc.GetWithFallback("ui.map.chapter_fmt", $"CHAPTER {entry.chapterNumber}", entry.chapterNumber)
                    : $"CHAPTER {entry.chapterNumber}";
                loc?.ApplyFontAndMaterial(headerTitleText);
            }

            V4ThemePaletteHelper.ApplyThemedSprite(gridHeaderBg, theme, "v4_meta_roadmap_grid_header", gridHeaderSprite, slicedFit: false);
            V4ThemePaletteHelper.ApplyThemedSprite(gridBackBtnBg, theme, "v4_meta_roadmap_btn_back", gridBackBtnSprite, slicedFit: false);
            V4ThemePaletteHelper.ApplyThemedSprite(gridStarPillBg, theme, "v4_meta_roadmap_star_pill", gridStarPillSprite, slicedFit: true);
            V4ThemePaletteHelper.ApplyThemedSprite(legendNormalSwatch, theme, "v4_meta_roadmap_swatch_normal", swatchNormalSprite, slicedFit: false);

            if (legendNormalText != null)
            {
                legendNormalText.color = chapterLabelCol;
                LocalizationManager.SetText(legendNormalText, "ui.difficulty.normal_short", "Normal");
            }
            if (levelGridViewRoot != null)
            {
                var legendHard = levelGridViewRoot.transform.Find("DifficultyLegend/LegendHard/Label")?.GetComponent<TMP_Text>();
                if (legendHard != null) LocalizationManager.SetText(legendHard, "ui.difficulty.hard_short", "Hard");
                var legendSuper = levelGridViewRoot.transform.Find("DifficultyLegend/LegendSuperHard/Label")?.GetComponent<TMP_Text>();
                if (legendSuper != null) LocalizationManager.SetText(legendSuper, "ui.difficulty.super_hard_short", "Super Hard");
            }

            if (gridThumbRoot != null) gridThumbRoot.SetActive(entry.hasTheme);
            if (gridThumbBorderRoot != null) gridThumbBorderRoot.SetActive(entry.hasTheme);

            int chIdx = Mathf.Max(0, entry.chapterNumber - 1);
            if (entry.hasTheme && gridThumbImage != null)
            {
                Sprite thumbSpr = (chapterThumbSprites != null && chIdx < chapterThumbSprites.Length && chapterThumbSprites[chIdx] != null)
                    ? chapterThumbSprites[chIdx]
                    : entry.offerDef?.previewSprite;
                if (thumbSpr != null) gridThumbImage.sprite = thumbSpr;
            }
            if (gridTitleRect != null)
            {
                float titleW = entry.hasTheme ? 120f * Scale : 166f * Scale;
                float titleLeft = entry.hasTheme ? 98f * Scale : 52f * Scale;
                gridTitleRect.anchoredPosition = new Vector2(titleLeft + titleW * 0.5f, 0f);
                gridTitleRect.sizeDelta = new Vector2(titleW, 28f * Scale);
            }
            if (gridTitleText != null)
            {
                gridTitleText.text = GetRoadmapCardTitle(entry);
                loc?.ApplyFontAndMaterial(gridTitleText);
            }

            int chLevels = Mathf.Max(1, entry.clearLevel - entry.startLevel + 1);
            int chMaxStars = chLevels * 3;
            int chStars = 0;
            for (int lv = entry.startLevel; lv <= entry.clearLevel; lv++)
            {
                chStars += prog != null ? prog.GetBestStars(lv) : (lv < currentLevel ? 3 : 0);
            }
            if (gridStarCountText != null)
                gridStarCountText.text = $"{chStars} / {chMaxStars}";

            if (levelTiles == null) return;
            for (int i = 0; i < levelTiles.Length; i++)
            {
                var tile = levelTiles[i];
                if (tile == null || tile.root == null) continue;

                int lv = entry.startLevel + i;
                if (lv > entry.clearLevel)
                {
                    tile.root.gameObject.SetActive(false);
                    continue;
                }
                tile.root.gameObject.SetActive(true);

                LevelDifficulty diff = GetLevelDifficulty(lv);
                bool isClearedLv = lv < currentLevel;
                bool isPlayable = lv <= currentLevel;
                int bestStars = isClearedLv ? (prog != null ? prog.GetBestStars(lv) : 3) : 0;
                bool highlightMissing = isClearedLv && bestStars < 3;

                if (tile.bg != null)
                {
                    if (diff == LevelDifficulty.SuperHard)
                    {
                        tile.bg.sprite = highlightMissing ? tileSuperGlowSprite : tileSuperSprite;
                        tile.bg.type = Image.Type.Simple;
                        tile.bg.color = Color.white;
                    }
                    else if (diff == LevelDifficulty.Hard)
                    {
                        tile.bg.sprite = highlightMissing ? tileHardGlowSprite : tileHardSprite;
                        tile.bg.type = Image.Type.Simple;
                        tile.bg.color = Color.white;
                    }
                    else
                    {
                        V4ThemePaletteHelper.ApplyThemedSprite(
                            tile.bg,
                            theme,
                            highlightMissing ? "v4_meta_roadmap_tile_normal_glow" : "v4_meta_roadmap_tile_normal",
                            highlightMissing ? tileNormalGlowSprite : tileNormalSprite,
                            slicedFit: false);
                    }

                    if (!isPlayable)
                        tile.bg.color = new Color(0.55f, 0.58f, 0.68f, 0.72f);
                }

                if (tile.numberText != null)
                    tile.numberText.text = lv.ToString();

                if (tile.stars != null)
                {
                    for (int s = 0; s < tile.stars.Length; s++)
                    {
                        if (tile.stars[s] == null) continue;
                        tile.stars[s].color = (isClearedLv && s < bestStars)
                            ? Color.white
                            : new Color(1f, 1f, 1f, 0.22f);
                    }
                }

                if (tile.button != null)
                {
                    tile.button.onClick.RemoveAllListeners();
                    int capturedLv = lv;
                    if (isPlayable)
                    {
                        tile.button.onClick.AddListener(() => OnLevelTileClicked(capturedLv));
                    }
                    else
                    {
                        tile.button.onClick.AddListener(() =>
                        {
                            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                            Toast.Show("ui.map.complete_level_first", currentLevel);
                        });
                    }
                }
            }
        }

        private static LevelDifficulty GetLevelDifficulty(int levelNumber)
        {
            var curveSvc = Services.Get<LevelCurveService>();
            var def = curveSvc != null ? curveSvc.Get(levelNumber) : GameServices.Config?.levels?.Get(levelNumber);
            return def != null ? def.difficulty : LevelDifficulty.Normal;
        }

        private void OnViewChapterClicked(int chapterNumber)
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            OpenChapterLevelGrid(chapterNumber);
        }

        private void OnGridBackClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            _viewingChapterNumber = 0;
            Refresh();
        }

        private void OnLevelTileClicked(int levelNumber)
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            var home = Router?.Get<HomeScreen>() ?? FindFirstObjectByType<HomeScreen>(FindObjectsInactive.Include);
            Close();
            home?.StartLevel(levelNumber);
        }

        private void OnPlayCurrentClicked()
        {
            var home = Router?.Get<HomeScreen>() ?? FindFirstObjectByType<HomeScreen>(FindObjectsInactive.Include);
            var map = home != null ? home.GetComponentInChildren<MapTabView>(true) : FindFirstObjectByType<MapTabView>(FindObjectsInactive.Include);
            map?.FocusChapter(0);
            Close();
            home?.StartCurrentLevel();
        }

        private static void OnLockedChapterClicked(int startLevel, string title)
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
            Toast.Show("ui.roadmap.locked_toast_fmt", startLevel, title);
        }

        private static string GetRoadmapCardTitle(RoadmapChapterEntry entry)
        {
            if (entry.hasTheme && entry.offerDef != null && !string.IsNullOrEmpty(entry.offerDef.themeId))
                return entry.offerDef.GetLocalizedShortThemeName();

            int idx = Mathf.Max(0, entry.chapterNumber - 1);
            var cfgNames = GameServices.Config?.metaProgression?.chapterNames;
            string[] arr = cfgNames != null && cfgNames.Length >= FallbackChapterNames.Length ? cfgNames : FallbackChapterNames;
            string rawName = idx < arr.Length ? arr[idx] : $"Chapter {entry.chapterNumber}";
            var loc = LocalizationManager.Instance;
            return loc != null ? loc.GetWithFallback($"ui.map.chapter_name.{idx}", rawName) : rawName;
        }

        private static string GetMinimalChapterMetaLabel(int levelCount)
        {
            var loc = LocalizationManager.Instance;
            int stars = levelCount * 3;
            return loc != null
                ? loc.GetWithFallback("ui.roadmap.chapter_stars_fmt", $"{stars} Stars", stars)
                : $"{stars} Stars";
        }

        private static string GetRoadmapRewardLabel(ChapterMonetizationConfig.ChapterOfferDefinition ch)
        {
            if (ch == null) return "";
            string shortTheme = ch.GetLocalizedShortThemeName();
            var loc = LocalizationManager.Instance;
            return loc != null ? loc.GetWithFallback("ui.roadmap.reward_theme_fmt", $"{shortTheme} Theme", shortTheme) : $"{shortTheme} Theme";
        }

        private static void GetThemePalette(
            string themeId,
            out Color spineActive,
            out Color spineMuted,
            out Color chapterLabel,
            out Color lvRangeText,
            out Color rewardText,
            out Color teaserChText,
            out Color teaserSoonText)
        {
            switch (themeId)
            {
                case "tet":
                    spineActive = new Color32(250, 199, 66, 255);
                    spineMuted = new Color32(191, 102, 107, 115);
                    chapterLabel = new Color32(255, 219, 148, 255);
                    lvRangeText = new Color32(255, 235, 194, 242);
                    rewardText = new Color32(255, 219, 148, 235);
                    teaserChText = new Color32(255, 219, 148, 217);
                    teaserSoonText = new Color32(255, 235, 194, 217);
                    break;
                case "christmas":
                    spineActive = new Color32(91, 224, 255, 255);
                    spineMuted = new Color32(92, 158, 178, 115);
                    chapterLabel = new Color32(189, 242, 255, 255);
                    lvRangeText = new Color32(224, 250, 255, 242);
                    rewardText = new Color32(189, 242, 255, 235);
                    teaserChText = new Color32(189, 242, 255, 217);
                    teaserSoonText = new Color32(224, 250, 255, 217);
                    break;
                case "halloween":
                    spineActive = new Color32(179, 116, 255, 255);
                    spineMuted = new Color32(122, 87, 184, 115);
                    chapterLabel = new Color32(222, 196, 255, 255);
                    lvRangeText = new Color32(237, 224, 255, 242);
                    rewardText = new Color32(222, 196, 255, 235);
                    teaserChText = new Color32(222, 196, 255, 217);
                    teaserSoonText = new Color32(237, 224, 255, 217);
                    break;
                default:
                    spineActive = new Color32(56, 189, 248, 255);
                    spineMuted = new Color32(77, 128, 191, 115);
                    chapterLabel = new Color32(173, 224, 255, 255);
                    lvRangeText = new Color32(214, 240, 255, 242);
                    rewardText = new Color32(173, 224, 255, 235);
                    teaserChText = new Color32(173, 224, 255, 217);
                    teaserSoonText = new Color32(214, 240, 255, 217);
                    break;
            }
        }
    }
}
