using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    public enum ShopTabId
    {
        Market = 0,
        Food = 1,
        Theme = 2,
        Sfx = 3,
    }

    /// <summary>
    /// Top segmented tab controller inside ShopContent (`Market | Food | Theme | SFX`).
    /// Keeps each Shop sub-tab isolated in its own component.
    /// </summary>
    public class ShopTabController : MonoBehaviour
    {
        [SerializeField] private Image trackBackground;
        [SerializeField] private Button[] tabButtons;
        [SerializeField] private Image[] tabPillBgs;
        [SerializeField] private TMP_Text[] tabLabels;
        [SerializeField] private GameObject[] tabPanels;

        [SerializeField] private ShopFoodTabView foodTabView;
        [SerializeField] private ShopThemeTabView themeTabView;
        [SerializeField] private ShopSfxTabView sfxTabView;

        [Header("Figma V4 Chrome Sprites")]
        [SerializeField] private Sprite trackSprite;
        [SerializeField] private Sprite activeTabSprite;
        [SerializeField] private Sprite notifyDotSprite;
        [SerializeField] private Image[] notifyDots;

        private static readonly (string key, string fb)[] TabLabelLocs =
        {
            ("ui.shop.tab_market", "Market"),
            ("ui.shop.tab_food", "Food"),
            ("ui.shop.tab_theme", "Theme"),
            ("ui.shop.tab_sfx", "SFX"),
        };

        private const string SeenShopThemeMaskKey = "cf_seen_shop_theme_mask";

        private ShopTabId _activeTab = ShopTabId.Market;
        private bool _isRefreshingTabFit;

        public ShopTabId ActiveTab => _activeTab;

        private void Awake()
        {
            if (tabButtons == null) return;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                int idx = i;
                if (tabButtons[i] != null)
                {
                    tabButtons[i].onClick.AddListener(() => SelectTab((ShopTabId)idx, playSfx: true));
                }
            }
        }

        private void OnEnable()
        {
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            EventBus<KoiFoodChangedEvent>.Subscribe(OnFoodChanged);
            EventBus<CosmeticCollectionChangedEvent>.Subscribe(OnCosmeticChanged);
            EventBus<SoundPackChangedEvent>.Subscribe(OnSoundPackChanged);
            EventBus<ChestOpenedEvent>.Subscribe(OnChestOpened);
            EventBus<DailyGiftClaimedEvent>.Subscribe(OnDailyGiftClaimed);
            EventBus<DragonPassClaimedEvent>.Subscribe(OnDragonPassClaimed);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            ApplyState();
        }

        private void OnDisable()
        {
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            EventBus<KoiFoodChangedEvent>.Unsubscribe(OnFoodChanged);
            EventBus<CosmeticCollectionChangedEvent>.Unsubscribe(OnCosmeticChanged);
            EventBus<SoundPackChangedEvent>.Unsubscribe(OnSoundPackChanged);
            EventBus<ChestOpenedEvent>.Unsubscribe(OnChestOpened);
            EventBus<DailyGiftClaimedEvent>.Unsubscribe(OnDailyGiftClaimed);
            EventBus<DragonPassClaimedEvent>.Unsubscribe(OnDragonPassClaimed);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnThemeChanged(ThemeChangedEvent _) => ApplyState();
        private void OnFoodChanged(KoiFoodChangedEvent _) => UpdateNotifyDots();
        private void OnCosmeticChanged(CosmeticCollectionChangedEvent _) => UpdateNotifyDots();
        private void OnSoundPackChanged(SoundPackChangedEvent _) => UpdateNotifyDots();
        private void OnChestOpened(ChestOpenedEvent _) => UpdateNotifyDots();
        private void OnDailyGiftClaimed(DailyGiftClaimedEvent _) => UpdateNotifyDots();
        private void OnDragonPassClaimed(DragonPassClaimedEvent _) => UpdateNotifyDots();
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

        public void SelectTab(ShopTabId tab, bool playSfx = false)
        {
            if (playSfx && _activeTab != tab)
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_SWITCH);

            _activeTab = tab;
            ApplyState();
        }

        private void ApplyState()
        {
            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            RefreshTabBarSlicing(theme);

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

            if (_activeTab == ShopTabId.Food) foodTabView?.Refresh();
            else if (_activeTab == ShopTabId.Theme) themeTabView?.Refresh();
            else if (_activeTab == ShopTabId.Sfx) sfxTabView?.Refresh();
        }

        public void UpdateNotifyDots() => UpdateNotifyDots(V4ThemePaletteHelper.GetActiveTheme(gameObject.scene));

        private void UpdateNotifyDots(ThemeDefinition theme)
        {
            var cos = Services.Get<ChapterCosmeticService>();
            var feedSvc = Services.Get<KoiFeedService>();
            var shopSvc = Services.Get<ShopService>();

            int inShopThemeMask = ComputeInShopThemeMask(cos);
            bool hasUnseenTheme = EvaluateUnseenBitmask(SeenShopThemeMaskKey, inShopThemeMask, markSeen: _activeTab == ShopTabId.Theme);

            if (notifyDots == null) return;

            bool hasFreeMarket = shopSvc != null &&
                (shopSvc.CanClaimGift ||
                 shopSvc.CanClaimPass ||
                 (shopSvc.Catalog?.chests != null && shopSvc.Catalog.chests.Length > 0 && shopSvc.ChestAdClaimsLeft(shopSvc.Catalog.chests[0]) > 0));
            bool hasFreeFood = feedSvc != null && feedSvc.DailyFreeAdsLeft > 0;
            bool hasFreeSfxTrial = cos != null && cos.SoundTrialAdsLeft > 0 && cos.GetDailyTrialTargetPack() != null;

            Sprite resolvedDot = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_dot_green", notifyDotSprite);
            int activeIdx = (int)_activeTab;

            for (int i = 0; i < notifyDots.Length; i++)
            {
                if (notifyDots[i] == null) continue;
                if (resolvedDot != null) notifyDots[i].sprite = resolvedDot;

                bool hasDot = i switch
                {
                    (int)ShopTabId.Market => hasFreeMarket,
                    (int)ShopTabId.Food => hasFreeFood,
                    (int)ShopTabId.Theme => hasUnseenTheme,
                    (int)ShopTabId.Sfx => hasFreeSfxTrial,
                    _ => false,
                };
                notifyDots[i].gameObject.SetActive(hasDot && i != activeIdx);
            }
        }

        private static int ComputeInShopThemeMask(ChapterCosmeticService cos)
        {
            var chapters = cos?.Config?.chapters;
            if (chapters == null) return 0;

            int mask = 0;
            int count = Mathf.Min(chapters.Count, 30);
            for (int i = 0; i < count; i++)
            {
                var ch = chapters[i];
                if (ch != null && cos.GetThemeState(ch) == ThemeOwnershipState.InShop)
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
    }
}
