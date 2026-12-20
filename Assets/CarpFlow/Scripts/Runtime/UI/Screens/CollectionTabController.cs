using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    public enum CollectionTabId
    {
        Koi = 0,
        Themes = 1,
        Sfx = 2,
    }

    /// <summary>
    /// Controls the Collection (`Koi | Themes | SFX`) top segmented tabs inside KoiSanctuaryContent.
    /// Keeps Themes and SFX Collection panels cleanly decoupled from KoiSanctuaryTabView.
    /// </summary>
    public class CollectionTabController : MonoBehaviour
    {
        [SerializeField] private TMP_Text headerTitleText;
        [SerializeField] private Image counterPillBg;
        [SerializeField] private TMP_Text counterPillText;
        [SerializeField] private Image trackBackground;
        [SerializeField] private Button[] tabButtons;
        [SerializeField] private Image[] tabPillBgs;
        [SerializeField] private TMP_Text[] tabLabels;
        [SerializeField] private GameObject[] tabPanels;

        [SerializeField] private KoiSanctuaryTabView koiTabView;
        [SerializeField] private CollectionThemesTabView themesTabView;
        [SerializeField] private CollectionSfxTabView sfxTabView;

        [Header("Figma V4 Chrome Sprites")]
        [SerializeField] private Sprite trackSprite;
        [SerializeField] private Sprite activeTabSprite;
        [SerializeField] private Sprite counterPillSprite;
        [SerializeField] private Sprite collectionCounterPillSprite;
        [SerializeField] private Sprite notifyDotSprite;
        [SerializeField] private Image[] notifyDots;

        private static readonly (string key, string fb)[] TabLabelLocs =
        {
            ("ui.collection.tab_koi", "Koi"),
            ("ui.collection.tab_themes", "Themes"),
            ("ui.collection.tab_sfx", "SFX"),
        };

        private const string SeenColThemeMaskKey = "cf_seen_col_theme_mask";
        private const string SeenColSfxCountKey = "cf_seen_col_sfx_count";

        private CollectionTabId _activeTab = CollectionTabId.Koi;
        private bool _pillBaselineCaptured;
        private Vector2 _pillKoiAnchorMin;
        private Vector2 _pillKoiAnchorMax;
        private Vector2 _pillKoiPivot;
        private Vector2 _pillKoiAnchoredPos;
        private Vector2 _pillKoiSizeDelta;
        private Color _pillKoiTextColor = new Color32(132, 255, 214, 255);
        private float _pillKoiFontSize = 26f;
        private bool _isRefreshingTabFit;

        public CollectionTabId ActiveTab => _activeTab;

        private void Awake()
        {
            CaptureCounterPillBaseline();
            if (tabButtons == null) return;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                int idx = i;
                if (tabButtons[i] != null)
                {
                    tabButtons[i].onClick.AddListener(() => SelectTab((CollectionTabId)idx, playSfx: true));
                }
            }
        }

        private void OnEnable()
        {
            EventBus<CosmeticCollectionChangedEvent>.Subscribe(OnCosmeticChanged);
            EventBus<FishCollectionChangedEvent>.Subscribe(OnFishChanged);
            EventBus<SoundPackChangedEvent>.Subscribe(OnSoundChanged);
            EventBus<KoiFoodChangedEvent>.Subscribe(OnFoodChanged);
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            ApplyState();
        }

        private void OnDisable()
        {
            EventBus<CosmeticCollectionChangedEvent>.Unsubscribe(OnCosmeticChanged);
            EventBus<FishCollectionChangedEvent>.Unsubscribe(OnFishChanged);
            EventBus<SoundPackChangedEvent>.Unsubscribe(OnSoundChanged);
            EventBus<KoiFoodChangedEvent>.Unsubscribe(OnFoodChanged);
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnCosmeticChanged(CosmeticCollectionChangedEvent _) { UpdateHeaderCounter(); UpdateNotifyDots(); }
        private void OnFishChanged(FishCollectionChangedEvent _) { UpdateHeaderCounter(); UpdateNotifyDots(); }
        private void OnSoundChanged(SoundPackChangedEvent _) { UpdateHeaderCounter(); UpdateNotifyDots(); }
        private void OnFoodChanged(KoiFoodChangedEvent _) => UpdateNotifyDots();
        private void OnThemeChanged(ThemeChangedEvent _) => ApplyState();
        private void OnLanguageChanged(string _) => ApplyState();

        private void OnRectTransformDimensionsChange()
        {
            if (!isActiveAndEnabled || _isRefreshingTabFit) return;
            RefreshTabBarSlicing(V4ThemePaletteHelper.GetActiveTheme(gameObject.scene));
        }

        private void RefreshTabBarSlicing(ThemeDefinition theme)
        {
            if (_isRefreshingTabFit) return;
            _isRefreshingTabFit = true;
            try
            {
                if (trackBackground != null)
                {
                    if (trackSprite != null || V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_tab_track", null) != null)
                        V4ThemePaletteHelper.ApplyThemedSprite(trackBackground, theme, "v4_meta_tab_track", trackSprite);
                    else
                        trackBackground.color = V4ThemePaletteHelper.GetTrackFillColor(theme);

                    LayoutRebuilder.ForceRebuildLayoutImmediate(trackBackground.rectTransform);
                }

                Sprite resolvedActiveTab = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_tab_active", activeTabSprite);
                if (tabPillBgs != null && resolvedActiveTab != null)
                {
                    for (int i = 0; i < tabPillBgs.Length; i++)
                    {
                        var bg = tabPillBgs[i];
                        if (bg != null)
                            V4ThemePaletteHelper.ApplySlicedFit(bg, resolvedActiveTab);
                    }
                }
            }
            finally
            {
                _isRefreshingTabFit = false;
            }
        }

        public void SelectTab(CollectionTabId tab, bool playSfx = false)
        {
            if (playSfx && _activeTab != tab)
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_SWITCH);

            _activeTab = tab;
            ApplyState();
        }

        private void CaptureCounterPillBaseline()
        {
            if (_pillBaselineCaptured || counterPillBg == null) return;
            _pillBaselineCaptured = true;
            var rt = counterPillBg.rectTransform;
            _pillKoiAnchorMin = rt.anchorMin;
            _pillKoiAnchorMax = rt.anchorMax;
            _pillKoiPivot = rt.pivot;
            _pillKoiAnchoredPos = rt.anchoredPosition;
            _pillKoiSizeDelta = rt.sizeDelta;
            if (counterPillText != null)
            {
                _pillKoiTextColor = counterPillText.color;
                _pillKoiFontSize = counterPillText.fontSize;
            }
        }

        private void ApplyState()
        {
            CaptureCounterPillBaseline();
            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            RefreshTabBarSlicing(theme);
            if (counterPillBg != null)
            {
                bool isCollectionListTab = _activeTab == CollectionTabId.Themes || _activeTab == CollectionTabId.Sfx;
                Sprite pillSpr = isCollectionListTab
                    ? (V4ThemePaletteHelper.ResolveSprite(theme, "v4_col_theme_counter_pill", null)
                       ?? (collectionCounterPillSprite != null ? collectionCounterPillSprite : counterPillSprite))
                    : V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_counter_pill", counterPillSprite);
                if (pillSpr != null)
                    V4ThemePaletteHelper.ApplySlicedFit(counterPillBg, pillSpr);
                else
                    counterPillBg.color = V4ThemePaletteHelper.GetTrackFillColor(theme);

                var pillRt = counterPillBg.rectTransform;
                if (isCollectionListTab)
                {
                    pillRt.anchorMin = new Vector2(0f, 0.5f);
                    pillRt.anchorMax = new Vector2(0f, 0.5f);
                    pillRt.pivot = new Vector2(0.5f, 0.5f);
                    pillRt.anchoredPosition = new Vector2(360f, 0f);
                    pillRt.sizeDelta = new Vector2(142f, 54f);
                    if (pillSpr != null) V4ThemePaletteHelper.ApplySlicedFit(counterPillBg, pillSpr);
                    if (counterPillText != null)
                    {
                        counterPillText.color = Color.white;
                        counterPillText.enableAutoSizing = true;
                        counterPillText.fontSizeMin = 19f;
                        counterPillText.fontSizeMax = 27f;
                        counterPillText.fontSize = 27f;
                    }
                }
                else if (_pillBaselineCaptured)
                {
                    pillRt.anchorMin = _pillKoiAnchorMin;
                    pillRt.anchorMax = _pillKoiAnchorMax;
                    pillRt.pivot = _pillKoiPivot;
                    pillRt.anchoredPosition = _pillKoiAnchoredPos;
                    pillRt.sizeDelta = _pillKoiSizeDelta;
                    if (pillSpr != null) V4ThemePaletteHelper.ApplySlicedFit(counterPillBg, pillSpr);
                    if (counterPillText != null)
                    {
                        counterPillText.color = _pillKoiTextColor;
                        counterPillText.fontSize = _pillKoiFontSize;
                    }
                }
            }

            Color activePill = V4ThemePaletteHelper.GetActiveTabColor(theme);
            Color inactivePill = new Color(1f, 1f, 1f, 0f);
            Color mutedTxt = V4ThemePaletteHelper.GetMutedTextColor(theme);
            Sprite resolvedActiveTab = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_tab_active", activeTabSprite);

            int activeIdx = (int)_activeTab;
            if (tabPanels != null)
            {
                for (int i = 0; i < tabPanels.Length; i++)
                {
                    if (tabPanels[i] != null) tabPanels[i].SetActive(i == activeIdx);
                }
            }
            if (tabPillBgs != null)
            {
                for (int i = 0; i < tabPillBgs.Length; i++)
                {
                    var bg = tabPillBgs[i];
                    if (bg == null) continue;
                    if (resolvedActiveTab != null)
                        bg.color = i == activeIdx ? Color.white : inactivePill;
                    else
                        bg.color = i == activeIdx ? activePill : inactivePill;
                }
            }
            if (tabLabels != null)
            {
                for (int i = 0; i < tabLabels.Length; i++)
                {
                    if (tabLabels[i] == null) continue;
                    if (i < TabLabelLocs.Length)
                        LocalizationManager.SetText(tabLabels[i], TabLabelLocs[i].key, TabLabelLocs[i].fb);
                    tabLabels[i].color = i == activeIdx ? Color.white : mutedTxt;
                }
            }
            UpdateNotifyDots(theme);

            UpdateHeaderCounter();

            if (_activeTab == CollectionTabId.Koi) koiTabView?.Refresh();
            else if (_activeTab == CollectionTabId.Themes) themesTabView?.Refresh();
            else if (_activeTab == CollectionTabId.Sfx) sfxTabView?.Refresh();
        }

        public void UpdateNotifyDots() => UpdateNotifyDots(V4ThemePaletteHelper.GetActiveTheme(gameObject.scene));

        private void UpdateNotifyDots(ThemeDefinition theme)
        {
            var fishSvc = Services.Get<FishCollectionService>();
            var feedSvc = Services.Get<KoiFeedService>();
            var cos = Services.Get<ChapterCosmeticService>();

            int ownedThemeMask = ComputeOwnedThemeMask(cos);
            bool hasUnseenThemes = EvaluateUnseenBitmask(SeenColThemeMaskKey, ownedThemeMask, markSeen: _activeTab == CollectionTabId.Themes);

            int unlockedSfx = 0;
            if (cos != null)
            {
                var counts = cos.GetSoundPackCounts();
                unlockedSfx = counts.unlockedCore + counts.unlockedExclusive;
            }
            bool hasUnseenSfx = cos != null && EvaluateUnseenCount(SeenColSfxCountKey, unlockedSfx, markSeen: _activeTab == CollectionTabId.Sfx);

            if (notifyDots == null) return;

            bool hasKoiAction = (fishSvc != null && fishSvc.HasAnyClaimable()) ||
                                (feedSvc != null && feedSvc.GetReadyToUpgradeCount() > 0);

            Sprite resolvedDot = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_dot_green", notifyDotSprite);
            int activeIdx = (int)_activeTab;

            for (int i = 0; i < notifyDots.Length; i++)
            {
                if (notifyDots[i] == null) continue;
                if (resolvedDot != null) notifyDots[i].sprite = resolvedDot;

                bool hasDot = i switch
                {
                    (int)CollectionTabId.Koi => hasKoiAction,
                    (int)CollectionTabId.Themes => hasUnseenThemes,
                    (int)CollectionTabId.Sfx => hasUnseenSfx,
                    _ => false,
                };
                notifyDots[i].gameObject.SetActive(hasDot && i != activeIdx);
            }
        }

        private static int ComputeOwnedThemeMask(ChapterCosmeticService cos)
        {
            var chapters = cos?.Config?.chapters;
            if (chapters == null) return 0;

            int mask = 0;
            int count = Mathf.Min(chapters.Count, 30);
            for (int i = 0; i < count; i++)
            {
                var ch = chapters[i];
                if (ch != null && cos.IsThemeUnlocked(ch.themeId))
                    mask |= 1 << i;
            }
            return mask;
        }

        private static bool EvaluateUnseenBitmask(string prefsKey, int currentMask, bool markSeen)
        {
            int seen = PlayerPrefs.GetInt(prefsKey, -1);
            bool dirty = false;

            if (seen < 0)
            {
                seen = currentMask;
                dirty = true;
            }
            else if ((seen & ~currentMask) != 0)
            {
                seen &= currentMask;
                dirty = true;
            }

            if (markSeen && (seen & currentMask) != currentMask)
            {
                seen |= currentMask;
                dirty = true;
            }

            if (dirty)
            {
                PlayerPrefs.SetInt(prefsKey, seen);
                PlayerPrefs.Save();
            }

            return (currentMask & ~seen) != 0;
        }

        private static bool EvaluateUnseenCount(string prefsKey, int currentCount, bool markSeen)
        {
            int seen = PlayerPrefs.GetInt(prefsKey, -1);
            bool dirty = false;

            if (seen < 0 || seen > currentCount)
            {
                seen = currentCount;
                dirty = true;
            }

            if (markSeen && seen != currentCount)
            {
                seen = currentCount;
                dirty = true;
            }

            if (dirty)
            {
                PlayerPrefs.SetInt(prefsKey, seen);
                PlayerPrefs.Save();
            }

            return currentCount > seen;
        }

        private void UpdateHeaderCounter()
        {
            if (headerTitleText != null)
            {
                if (_activeTab == CollectionTabId.Koi)
                    LocalizationManager.SetText(headerTitleText, "ui.sanctuary.title", "KOI SANCTUARY");
                else
                    LocalizationManager.SetText(headerTitleText, "ui.collection.header_collection", "COLLECTION");
            }

            if (counterPillText == null) return;
            if (_activeTab == CollectionTabId.Koi)
            {
                var fishSvc = Services.Get<FishCollectionService>();
                if (fishSvc != null) counterPillText.text = $"{fishSvc.UnlockedCount} / {fishSvc.TotalCount}";
            }
            else if (_activeTab == CollectionTabId.Themes)
            {
                var cos = Services.Get<ChapterCosmeticService>();
                if (cos != null) counterPillText.text = $"{cos.OwnedThemeCount} / {cos.TotalThemeCount}";
            }
            else
            {
                var cos = Services.Get<ChapterCosmeticService>();
                if (cos != null)
                {
                    var counts = cos.GetSoundPackCounts();
                    counterPillText.text = $"{counts.unlockedCore + counts.unlockedExclusive} / {counts.totalCore + counts.totalExclusive}";
                }
            }
        }
    }
}
