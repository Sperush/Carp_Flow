using System.Collections.Generic;
using System.Globalization;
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
    /// Collection — Themes Tab (Figma 09f / 28).
    /// Featured selected/next theme hero panel + responsive 2-col grid of all Chapter Themes.
    /// </summary>
    public class CollectionThemesTabView : MonoBehaviour
    {
        [Header("Hero Showcase Card")]
        [SerializeField] private Image heroCardBg;
        [SerializeField] private Image heroThumbImage;
        [SerializeField] private Image heroThumbBorder;
        [SerializeField] private Image heroChapterPillBg;
        [SerializeField] private TMP_Text heroChapterText;
        [SerializeField] private TMP_Text heroTitleText;
        [SerializeField] private Image[] heroModeChipBgs;
        [SerializeField] private TMP_Text[] heroModeChipLabels;
        [SerializeField] private TMP_Text heroDescText;
        [SerializeField] private Button heroPrimaryBtn;
        [SerializeField] private Image heroPrimaryBg;
        [SerializeField] private RectTransform heroBtnContentRow;
        [SerializeField] private Image heroBtnLockIcon;
        [SerializeField] private TMP_Text heroPrimaryLabel;
        [SerializeField] private Button heroSubIapBtn;
        [SerializeField] private TMP_Text heroSubIapText;
        [SerializeField] private Material buttonShadowMaterial;

        [Header("2-Column Theme Grid")]
        [SerializeField] private RectTransform gridViewport;
        [SerializeField] private VerticalLayoutGroup contentLayoutGroup;
        [SerializeField] private GridLayoutGroup themeGrid;
        [SerializeField] private GameObject cardTemplate;

        [Header("Button & Figma V4 Sprites")]
        [SerializeField] private Sprite btnGreenSprite;
        [SerializeField] private Sprite btnBlueSprite;
        [SerializeField] private Sprite btnGoldSprite;
        [SerializeField] private Sprite btnDisabledSprite;
        [SerializeField] private Sprite heroCardBgSprite;
        [SerializeField] private Sprite heroGoldBtnSprite;
        [SerializeField] private Sprite cardSelectedSprite;
        [SerializeField] private Sprite cardEquippedSprite;
        [SerializeField] private Sprite cardActiveChSprite;
        [SerializeField] private Sprite cardDefaultSprite;
        [SerializeField] private Sprite[] chPillSprites;
        [SerializeField] private Sprite chipModeSprite;
        [SerializeField] private Sprite statusEquippedSprite;
        [SerializeField] private Sprite statusInShopSprite;
        [SerializeField] private Sprite statusActiveChSprite;
        [SerializeField] private Sprite statusLockedSprite;
        [SerializeField] private Sprite lockIconSprite;
        [SerializeField] private Sprite checkIconSprite;

        private readonly List<GameObject> _pool = new();
        private string _selectedThemeId = "";

        private void Awake()
        {
            if (cardTemplate != null) cardTemplate.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus<CosmeticCollectionChangedEvent>.Subscribe(OnCosmeticChanged);
            EventBus<GemsChangedEvent>.Subscribe(OnGemsChanged);
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            var sr = GetComponentInChildren<ScrollRect>(true);
            if (sr != null) sr.verticalNormalizedPosition = 1f;
            UpdateGridDimensions();
            Refresh();
        }

        private void OnDisable()
        {
            EventBus<CosmeticCollectionChangedEvent>.Unsubscribe(OnCosmeticChanged);
            EventBus<GemsChangedEvent>.Unsubscribe(OnGemsChanged);
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnRectTransformDimensionsChange() => UpdateGridDimensions();
        private void OnCosmeticChanged(CosmeticCollectionChangedEvent _) => Refresh();
        private void OnGemsChanged(GemsChangedEvent _) => Refresh();
        private void OnThemeChanged(ThemeChangedEvent _) => Refresh();
        private void OnLanguageChanged(string _) => Refresh();

        private void UpdateGridDimensions()
        {
            if (themeGrid == null) return;
            var rootRt = transform as RectTransform;
            float availW = rootRt != null && rootRt.rect.width > 10f ? rootRt.rect.width : 856f;
            float targetInnerW = Mathf.Min(availW - 62f, 820f);
            int padH = Mathf.Max(31, Mathf.RoundToInt((availW - targetInnerW) * 0.5f));
            float innerW = Mathf.Max(300f, availW - padH * 2f);

            if (contentLayoutGroup != null)
            {
                contentLayoutGroup.padding.left = padH;
                contentLayoutGroup.padding.right = padH;
                contentLayoutGroup.spacing = Mathf.Round(innerW * (14f / 362f));
            }

            if (heroCardBg != null && heroCardBg.TryGetComponent<LayoutElement>(out var heroLe))
            {
                heroLe.preferredHeight = Mathf.Round(innerW * (202f / 362f));
                heroLe.minHeight = heroLe.preferredHeight;
            }

            float gap = Mathf.Round(innerW * (12f / 362f));
            float cellW = Mathf.Floor((innerW - gap) * 0.5f);
            float cellH = Mathf.Round(cellW * (210f / 175f));
            themeGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            themeGrid.constraintCount = 2;
            themeGrid.spacing = new Vector2(gap, gap);
            themeGrid.cellSize = new Vector2(cellW, cellH);

            ApplyCardInnerMetrics(cardTemplate != null ? cardTemplate.transform : null, cellW);
            for (int i = 0; i < _pool.Count; i++)
                ApplyCardInnerMetrics(_pool[i] != null ? _pool[i].transform : null, cellW);

            LayoutRebuilder.MarkLayoutForRebuild(themeGrid.transform as RectTransform);
        }

        private static void ApplyCardInnerMetrics(Transform cardTr, float cellW)
        {
            if (cardTr == null) return;
            float scale = cellW / 384f;
            float pad = Mathf.Round(22f * scale);
            float prevW = Mathf.Max(100f, cellW - pad * 2f);
            float prevH = Mathf.Round(prevW * (136f / 155f));
            if (cardTr.Find("PreviewMask") is RectTransform maskRt)
            {
                maskRt.offsetMin = new Vector2(pad, -(pad + prevH));
                maskRt.offsetMax = new Vector2(-pad, -pad);
            }
            if (cardTr.Find("Title") is RectTransform titleRt)
            {
                float titleTop = -(pad + prevH + Mathf.Round(12f * scale));
                float titleH = Mathf.Round(44f * scale);
                titleRt.offsetMin = new Vector2(14f, titleTop - titleH);
                titleRt.offsetMax = new Vector2(-14f, titleTop);
            }
            if (cardTr.Find("StatusBadge") is RectTransform badgeRt)
            {
                badgeRt.anchoredPosition = new Vector2(0f, Mathf.Round(20f * scale));
                badgeRt.sizeDelta = new Vector2(badgeRt.sizeDelta.x, Mathf.Round(50f * scale));
            }
        }

        public void ApplyV4Theme(ThemeDefinition theme)
        {
            V4ThemePaletteHelper.ApplyThemedSprite(heroCardBg, theme, "v4_col_theme_hero_bg", heroCardBgSprite != null ? heroCardBgSprite : cardSelectedSprite);
            if (heroThumbBorder != null)
            {
                V4ThemePaletteHelper.ApplySlicedFit(heroThumbBorder, heroThumbBorder.sprite);
                heroThumbBorder.color = new Color32(245, 158, 11, 255); // #f59e0b
            }
            if (heroChapterPillBg != null && heroChapterPillBg.sprite != null)
            {
                string cpName = heroChapterPillBg.sprite.name;
                if (cpName.StartsWith("v4_meta_ch_pill_", System.StringComparison.OrdinalIgnoreCase))
                    V4ThemePaletteHelper.ApplyThemedSprite(heroChapterPillBg, theme, cpName, heroChapterPillBg.sprite);
            }
            if (heroModeChipBgs != null)
            {
                for (int i = 0; i < heroModeChipBgs.Length; i++)
                    V4ThemePaletteHelper.ApplyThemedSprite(heroModeChipBgs[i], theme, "v4_meta_chip_mode", chipModeSprite);
            }
            if (heroDescText != null) heroDescText.color = V4ThemePaletteHelper.GetCollectionHeroDescColor(theme);
            if (heroSubIapText != null) heroSubIapText.color = V4ThemePaletteHelper.GetCollectionHeroSubIapColor(theme);

            if (heroPrimaryBg != null && heroPrimaryBg.sprite != null)
            {
                string sName = heroPrimaryBg.sprite.name;
                bool isLocked = sName.IndexOf("locked", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (isLocked)
                {
                    V4ThemePaletteHelper.ApplyThemedSprite(heroPrimaryBg, theme, "v4_meta_pillbtn_locked", btnDisabledSprite);
                    ApplyHeroBtnLayout(isLocked: true, theme);
                }
                else
                {
                    string key = sName.IndexOf("col_theme_btn_gold", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "v4_col_theme_btn_gold"
                        : sName.IndexOf("gold", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "v4_meta_pillbtn_gold"
                        : sName.IndexOf("blue", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "v4_meta_pillbtn_blue"
                        : "v4_meta_pillbtn_green";
                    Sprite fb = key == "v4_col_theme_btn_gold" ? (heroGoldBtnSprite != null ? heroGoldBtnSprite : btnGoldSprite)
                        : key == "v4_meta_pillbtn_gold" ? btnGoldSprite
                        : key == "v4_meta_pillbtn_blue" ? btnBlueSprite
                        : btnGreenSprite;
                    V4ThemePaletteHelper.ApplyThemedSprite(heroPrimaryBg, theme, key, fb);
                    ApplyHeroBtnLayout(isLocked: false, theme);
                }
            }

            ApplyCardThemeOnly(cardTemplate != null ? cardTemplate.transform : null, theme);
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i] != null) ApplyCardThemeOnly(_pool[i].transform, theme);
            }
        }

        private void ApplyHeroBtnLayout(bool isLocked, ThemeDefinition theme)
        {
            var rowRt = heroBtnContentRow != null ? heroBtnContentRow
                : (heroPrimaryBtn != null ? heroPrimaryBtn.transform.Find("ContentRow") as RectTransform : null);
            var lockImg = heroBtnLockIcon != null ? heroBtnLockIcon
                : (heroPrimaryBtn != null ? (heroPrimaryBtn.transform.Find("ContentRow/LockIcon") ?? heroPrimaryBtn.transform.Find("LockIcon"))?.GetComponent<Image>() : null);
            var lbl = heroPrimaryLabel != null ? heroPrimaryLabel
                : (heroPrimaryBtn != null ? (heroPrimaryBtn.transform.Find("ContentRow/Label") ?? heroPrimaryBtn.transform.Find("Label"))?.GetComponent<TMP_Text>() : null);

            if (rowRt != null)
            {
                rowRt.offsetMin = new Vector2(12f, isLocked ? 0f : 18f);
                rowRt.offsetMax = new Vector2(-12f, isLocked ? 0f : -4f);
            }
            if (lockImg != null)
            {
                if (lockIconSprite != null) lockImg.sprite = lockIconSprite;
                lockImg.color = V4ThemePaletteHelper.GetCollectionLockedBadgeTextColor(theme);
                lockImg.gameObject.SetActive(isLocked);
            }
            if (lbl != null)
            {
                lbl.alignment = TextAlignmentOptions.Center;
                lbl.verticalAlignment = VerticalAlignmentOptions.Middle;
                lbl.color = isLocked ? V4ThemePaletteHelper.GetCollectionLockedBadgeTextColor(theme) : Color.white;
                if (lbl.font != null)
                {
                    var mgr = LocalizationManager.Instance;
                    bool useShadowMat = (mgr == null || mgr.CurrentLanguageCode == LocalizationManager.LANG_EN) && !isLocked && buttonShadowMaterial != null;
                    if (useShadowMat)
                        lbl.fontSharedMaterial = buttonShadowMaterial;
                    else
                        mgr?.ApplyFontAndMaterial(lbl);
                }
            }
            if (rowRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(rowRt);
        }

        private void ApplyCardThemeOnly(Transform cardTr, ThemeDefinition theme)
        {
            if (cardTr == null) return;
            var cardImg = cardTr.GetComponent<Image>();
            if (cardImg != null && cardImg.sprite != null)
            {
                string sName = cardImg.sprite.name;
                string key = sName.IndexOf("selected", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "v4_col_theme_card_selected"
                    : sName.IndexOf("equipped", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "v4_col_theme_card_equipped"
                    : sName.IndexOf("active", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "v4_col_theme_card_active_ch"
                    : "v4_col_theme_card_default";
                Sprite fb = key == "v4_col_theme_card_selected" ? cardSelectedSprite
                    : key == "v4_col_theme_card_equipped" ? cardEquippedSprite
                    : key == "v4_col_theme_card_active_ch" ? cardActiveChSprite
                    : cardDefaultSprite;
                V4ThemePaletteHelper.ApplyThemedSprite(cardImg, theme, key, fb);
            }

            var badgeBg = cardTr.Find("StatusBadge")?.GetComponent<Image>();
            var badgeTxt = cardTr.Find("StatusBadge/Label")?.GetComponent<TMP_Text>();
            var lockImg = cardTr.Find("StatusBadge/LockIcon")?.GetComponent<Image>();
            Color lockedCol = V4ThemePaletteHelper.GetCollectionLockedBadgeTextColor(theme);
            if (badgeBg != null && badgeBg.sprite != null)
            {
                string bName = badgeBg.sprite.name;
                string key = bName.IndexOf("activech", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "v4_meta_status_activech"
                    : bName.IndexOf("inshop", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "v4_meta_status_inshop"
                    : bName.IndexOf("locked", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "v4_meta_status_locked"
                    : "v4_meta_status_equipped";
                Sprite fb = key == "v4_meta_status_activech" ? statusActiveChSprite
                    : key == "v4_meta_status_inshop" ? statusInShopSprite
                    : key == "v4_meta_status_locked" ? statusLockedSprite
                    : statusEquippedSprite;
                V4ThemePaletteHelper.ApplyThemedSprite(badgeBg, theme, key, fb);
                if (badgeTxt != null)
                {
                    badgeTxt.color = key == "v4_meta_status_activech" ? V4ThemePaletteHelper.GetCollectionActiveChapterTextColor(theme)
                        : key == "v4_meta_status_inshop" ? new Color32(254, 240, 138, 255)
                        : key == "v4_meta_status_locked" ? lockedCol
                        : Color.white;
                }
                if (lockImg != null) lockImg.color = lockedCol;
                LayoutRebuilder.ForceRebuildLayoutImmediate(badgeBg.rectTransform);
            }
        }

        public void Refresh()
        {
            UpdateGridDimensions();
            var cos = Services.Get<ChapterCosmeticService>();
            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            var cfg = cos?.Config ?? GameServices.Config?.chapterMonetization;
            if (cfg?.chapters == null || cfg.chapters.Count == 0) return;

            var selected = cfg.GetByThemeId(_selectedThemeId);
            if (selected == null)
            {
                // Default showcase: first unowned shop theme, else active theme
                for (int i = 0; i < cfg.chapters.Count; i++)
                {
                    var ch = cfg.chapters[i];
                    if (ch != null && cos != null && cos.GetThemeState(ch) == ThemeOwnershipState.InShop)
                    {
                        selected = ch;
                        break;
                    }
                }
                selected ??= cfg.GetByThemeId(cos?.ActiveEffectiveThemeId) ?? cfg.chapters[0];
                _selectedThemeId = selected.themeId;
            }

            Sprite greenSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_green", btnGreenSprite);
            Sprite blueSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_blue", btnBlueSprite);
            Sprite goldSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_gold", btnGoldSprite);
            Sprite disSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_locked", btnDisabledSprite);

            BindHero(selected, cos, theme, greenSpr, blueSpr, goldSpr, disSpr);

            if (themeGrid == null || cardTemplate == null) return;
            while (_pool.Count < cfg.chapters.Count)
            {
                var go = Instantiate(cardTemplate, themeGrid.transform);
                go.name = $"ColThemeCard_{_pool.Count}";
                _pool.Add(go);
            }

            for (int i = 0; i < _pool.Count; i++)
            {
                var go = _pool[i];
                if (i >= cfg.chapters.Count || cfg.chapters[i] == null)
                {
                    go.SetActive(false);
                    continue;
                }
                go.SetActive(true);
                BindCard(go.transform, cfg.chapters[i], cos, theme);
            }
        }

        private void BindHero(
            ChapterMonetizationConfig.ChapterOfferDefinition ch,
            ChapterCosmeticService cos,
            ThemeDefinition theme,
            Sprite greenSpr,
            Sprite blueSpr,
            Sprite goldSpr,
            Sprite disSpr)
        {
            if (heroCardBg != null && !heroCardBg.gameObject.activeSelf)
                heroCardBg.gameObject.SetActive(true);
            V4ThemePaletteHelper.ApplyThemedSprite(heroCardBg, theme, "v4_col_theme_hero_bg", heroCardBgSprite != null ? heroCardBgSprite : cardSelectedSprite);
            if (heroThumbImage != null)
            {
                Sprite heroSpr = ch.GetHeroPreviewSprite();
                if (heroSpr != null) heroThumbImage.sprite = heroSpr;
                heroThumbImage.preserveAspect = false;
            }
            int chIdx = Mathf.Clamp(ch.chapterNumber, 1, 4);
            Sprite chFallback = chPillSprites != null && chIdx - 1 < chPillSprites.Length ? chPillSprites[chIdx - 1] : null;
            V4ThemePaletteHelper.ApplyThemedSprite(heroChapterPillBg, theme, $"v4_meta_ch_pill_{chIdx}", chFallback);
            if (heroThumbBorder != null)
            {
                V4ThemePaletteHelper.ApplySlicedFit(heroThumbBorder, heroThumbBorder.sprite);
                heroThumbBorder.color = new Color32(245, 158, 11, 255); // #f59e0b
            }
            if (heroChapterText != null)
            {
                LocalizationManager.SetText(heroChapterText, "ui.map.chapter_fmt", $"CHAPTER {ch.chapterNumber}", ch.chapterNumber);
                heroChapterText.color = V4ThemePaletteHelper.GetChapterPillTextColor(chIdx);
            }
            if (heroTitleText != null)
            {
                heroTitleText.text = ch.GetLocalizedThemeName().ToUpperInvariant();
                LocalizationManager.Instance?.ApplyFontAndMaterial(heroTitleText);
            }
            if (heroModeChipBgs != null)
            {
                for (int i = 0; i < heroModeChipBgs.Length; i++)
                    V4ThemePaletteHelper.ApplyThemedSprite(heroModeChipBgs[i], theme, "v4_meta_chip_mode", chipModeSprite);
            }
            if (heroModeChipLabels != null)
            {
                Color chipTxtCol = new Color32(153, 246, 228, 255); // #99f6e4
                string[] chipKeys = { "ui.cosmetic.scope_home", "ui.cosmetic.scope_map", "ui.cosmetic.scope_gameplay" };
                string[] chipFbs = { "Home", "Map", "Gameplay" };
                for (int i = 0; i < heroModeChipLabels.Length; i++)
                {
                    if (heroModeChipLabels[i] == null) continue;
                    if (i < chipKeys.Length)
                        LocalizationManager.SetText(heroModeChipLabels[i], chipKeys[i], chipFbs[i]);
                    heroModeChipLabels[i].color = chipTxtCol;
                }
            }
            if (heroDescText != null)
            {
                heroDescText.text = ch.GetLocalizedThemeSubtitle();
                heroDescText.color = V4ThemePaletteHelper.GetCollectionHeroDescColor(theme);
                LocalizationManager.Instance?.ApplyFontAndMaterial(heroDescText);
            }

            if (heroPrimaryBtn != null) heroPrimaryBtn.onClick.RemoveAllListeners();
            if (heroSubIapBtn != null) heroSubIapBtn.onClick.RemoveAllListeners();

            var state = cos != null ? cos.GetThemeState(ch) : ThemeOwnershipState.LockedByLevel;
            if (state == ThemeOwnershipState.Equipped)
            {
                if (heroPrimaryBtn != null) heroPrimaryBtn.interactable = false;
                V4ThemePaletteHelper.ApplyThemedSprite(heroPrimaryBg, theme, "v4_meta_pillbtn_green", greenSpr);
                LocalizationManager.SetText(heroPrimaryLabel, "ui.cosmetic.equipped", "EQUIPPED");
                ApplyHeroBtnLayout(isLocked: false, theme);
                if (heroSubIapBtn != null) heroSubIapBtn.gameObject.SetActive(false);
            }
            else if (state == ThemeOwnershipState.Owned)
            {
                if (heroPrimaryBtn != null)
                {
                    heroPrimaryBtn.interactable = true;
                    heroPrimaryBtn.onClick.AddListener(() => { cos?.TryEquipTheme(ch.themeId); Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP); });
                }
                V4ThemePaletteHelper.ApplyThemedSprite(heroPrimaryBg, theme, "v4_meta_pillbtn_blue", blueSpr);
                LocalizationManager.SetText(heroPrimaryLabel, "ui.cosmetic.equip", "EQUIP");
                ApplyHeroBtnLayout(isLocked: false, theme);
                if (heroSubIapBtn != null) heroSubIapBtn.gameObject.SetActive(false);
            }
            else if (state == ThemeOwnershipState.InShop)
            {
                if (heroPrimaryBtn != null)
                {
                    heroPrimaryBtn.interactable = true;
                    heroPrimaryBtn.onClick.AddListener(() => OnBuyGems(ch));
                }
                Sprite heroGoldFallback = heroGoldBtnSprite != null ? heroGoldBtnSprite : goldSpr;
                V4ThemePaletteHelper.ApplyThemedSprite(heroPrimaryBg, theme, "v4_col_theme_btn_gold", heroGoldFallback);
                string costStr = ch.shopGemCost.ToString("N0", CultureInfo.InvariantCulture);
                LocalizationManager.SetText(heroPrimaryLabel, "ui.shop.gems_amount_fmt", $"{costStr} Gems", costStr);
                ApplyHeroBtnLayout(isLocked: false, theme);
                if (heroSubIapBtn != null && heroSubIapText != null && !string.IsNullOrEmpty(ch.shopIapProductId))
                {
                    heroSubIapBtn.gameObject.SetActive(true);
                    var iap = Services.Get<IAPService>();
                    string price = iap != null ? iap.GetPrice(ch.shopIapProductId, ch.shopPriceLabel) : ch.shopPriceLabel;
                    LocalizationManager.SetText(heroSubIapText, "ui.cosmetic.or_price_fmt", $"or {price}", price);
                    heroSubIapText.color = V4ThemePaletteHelper.GetCollectionHeroSubIapColor(theme);
                    heroSubIapBtn.onClick.AddListener(() => OnBuyIap(ch));
                }
            }
            else if (state == ThemeOwnershipState.ActiveChapterTrial)
            {
                bool isActiveNow = cos != null && string.Equals(cos.ActiveEffectiveThemeId, ch.themeId, System.StringComparison.OrdinalIgnoreCase);
                if (isActiveNow)
                {
                    if (heroPrimaryBtn != null) heroPrimaryBtn.interactable = false;
                    V4ThemePaletteHelper.ApplyThemedSprite(heroPrimaryBg, theme, "v4_meta_pillbtn_green", greenSpr);
                    LocalizationManager.SetText(heroPrimaryLabel, "ui.cosmetic.active_chapter_fmt", $"ACTIVE CHAPTER {ch.chapterNumber}", ch.chapterNumber);
                }
                else
                {
                    if (heroPrimaryBtn != null)
                    {
                        heroPrimaryBtn.interactable = true;
                        heroPrimaryBtn.onClick.AddListener(() => { cos?.TryEquipTheme(ch.themeId); Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP); });
                    }
                    V4ThemePaletteHelper.ApplyThemedSprite(heroPrimaryBg, theme, "v4_meta_pillbtn_blue", blueSpr);
                    LocalizationManager.SetText(heroPrimaryLabel, "ui.cosmetic.use_chapter_fmt", $"USE CHAPTER {ch.chapterNumber}", ch.chapterNumber);
                }
                ApplyHeroBtnLayout(isLocked: false, theme);
                if (heroSubIapBtn != null) heroSubIapBtn.gameObject.SetActive(false);
            }
            else
            {
                if (heroPrimaryBtn != null) heroPrimaryBtn.interactable = false;
                V4ThemePaletteHelper.ApplyThemedSprite(heroPrimaryBg, theme, "v4_meta_pillbtn_locked", disSpr);
                LocalizationManager.SetText(heroPrimaryLabel, "ui.cosmetic.unlocks_lv_fmt", $"UNLOCKS LV. {ch.startLevel}", ch.startLevel);
                ApplyHeroBtnLayout(isLocked: true, theme);
                if (heroSubIapBtn != null) heroSubIapBtn.gameObject.SetActive(false);
            }
        }

        private void BindCard(
            Transform t,
            ChapterMonetizationConfig.ChapterOfferDefinition ch,
            ChapterCosmeticService cos,
            ThemeDefinition theme)
        {
            bool isSelected = string.Equals(_selectedThemeId, ch.themeId, System.StringComparison.OrdinalIgnoreCase);
            var state = cos != null ? cos.GetThemeState(ch) : ThemeOwnershipState.LockedByLevel;

            string cardKey;
            Sprite cardFallback;
            if (isSelected)
            {
                cardKey = "v4_col_theme_card_selected";
                cardFallback = cardSelectedSprite;
            }
            else if (state == ThemeOwnershipState.Equipped)
            {
                cardKey = "v4_col_theme_card_equipped";
                cardFallback = cardEquippedSprite;
            }
            else if (state == ThemeOwnershipState.ActiveChapterTrial)
            {
                cardKey = "v4_col_theme_card_active_ch";
                cardFallback = cardActiveChSprite;
            }
            else
            {
                cardKey = "v4_col_theme_card_default";
                cardFallback = cardDefaultSprite;
            }
            V4ThemePaletteHelper.ApplyThemedSprite(t.GetComponent<Image>(), theme, cardKey, cardFallback);

            var previewImg = t.Find("PreviewMask/Preview")?.GetComponent<Image>();
            if (previewImg != null && ch.previewSprite != null) previewImg.sprite = ch.previewSprite;

            var titleTxt = t.Find("Title")?.GetComponent<TMP_Text>();
            if (titleTxt != null)
            {
                titleTxt.text = ch.GetLocalizedThemeName();
                LocalizationManager.Instance?.ApplyFontAndMaterial(titleTxt);
            }

            var badgeBg = t.Find("StatusBadge")?.GetComponent<Image>();
            var badgeTxt = t.Find("StatusBadge/Label")?.GetComponent<TMP_Text>();
            var lockImg = t.Find("StatusBadge/LockIcon")?.GetComponent<Image>();
            Color lockedCol = V4ThemePaletteHelper.GetCollectionLockedBadgeTextColor(theme);
            if (lockImg != null)
            {
                if (lockIconSprite != null) lockImg.sprite = lockIconSprite;
                lockImg.color = lockedCol;
                lockImg.gameObject.SetActive(state == ThemeOwnershipState.LockedByLevel);
            }

            if (badgeBg != null && badgeTxt != null)
            {
                switch (state)
                {
                    case ThemeOwnershipState.Equipped:
                        V4ThemePaletteHelper.ApplyThemedSprite(badgeBg, theme, "v4_meta_status_equipped", statusEquippedSprite);
                        LocalizationManager.SetText(badgeTxt, "ui.cosmetic.equipped", "EQUIPPED");
                        badgeTxt.color = Color.white;
                        break;
                    case ThemeOwnershipState.Owned:
                        V4ThemePaletteHelper.ApplyThemedSprite(badgeBg, theme, "v4_meta_status_equipped", statusEquippedSprite);
                        LocalizationManager.SetText(badgeTxt, "ui.cosmetic.owned", "OWNED");
                        badgeTxt.color = Color.white;
                        break;
                    case ThemeOwnershipState.ActiveChapterTrial:
                        V4ThemePaletteHelper.ApplyThemedSprite(badgeBg, theme, "v4_meta_status_activech", statusActiveChSprite);
                        LocalizationManager.SetText(badgeTxt, "ui.cosmetic.active_chapter_fmt", $"ACTIVE CHAPTER {ch.chapterNumber}", ch.chapterNumber);
                        badgeTxt.color = V4ThemePaletteHelper.GetCollectionActiveChapterTextColor(theme);
                        break;
                    case ThemeOwnershipState.InShop:
                        V4ThemePaletteHelper.ApplyThemedSprite(badgeBg, theme, "v4_meta_status_inshop", statusInShopSprite);
                        LocalizationManager.SetText(badgeTxt, "ui.cosmetic.in_shop", "IN SHOP");
                        badgeTxt.color = new Color32(254, 240, 138, 255); // #fef08a
                        break;
                    default:
                        V4ThemePaletteHelper.ApplyThemedSprite(badgeBg, theme, "v4_meta_status_locked", statusLockedSprite);
                        LocalizationManager.SetText(badgeTxt, "ui.fish_collection.level_lock", $"Lv. {ch.startLevel}", ch.startLevel);
                        badgeTxt.color = lockedCol;
                        break;
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate(badgeBg.rectTransform);
            }

            var btn = t.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                string captured = ch.themeId;
                btn.onClick.AddListener(() =>
                {
                    _selectedThemeId = captured;
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                    Refresh();
                });
            }
        }

        private void OnBuyGems(ChapterMonetizationConfig.ChapterOfferDefinition ch)
        {
            var cos = Services.Get<ChapterCosmeticService>();
            if (cos != null && cos.TryBuyShopThemeWithGems(ch.themeId))
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_SHOP_PURCHASE);
                Toast.Show("ui.cosmetic.unlocked_fmt", ch.GetLocalizedThemeName());
                Refresh();
            }
            else
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                Toast.Show("Not enough gems!");
            }
        }

        private void OnBuyIap(ChapterMonetizationConfig.ChapterOfferDefinition ch)
        {
            var iap = Services.Get<IAPService>();
            if (iap == null) { Toast.Show("Store unavailable"); return; }
            iap.Buy(ch.shopIapProductId, ok =>
            {
                if (!ok) return;
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_SHOP_PURCHASE);
                Toast.Show("ui.cosmetic.unlocked_fmt", ch.GetLocalizedThemeName());
                Refresh();
            });
        }
    }
}
