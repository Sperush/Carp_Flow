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
    /// Dragon Market — Chapter Themes Tab (Figma 09e / 27).
    /// Renders all chapter themes from <see cref="ChapterMonetizationConfig"/> in a responsive 2-col grid.
    /// </summary>
    public class ShopThemeTabView : MonoBehaviour
    {
        [Header("Header")]
        [SerializeField] private TMP_Text sectionHeaderText;
        [SerializeField] private Image counterPillBg;
        [SerializeField] private TMP_Text counterText;
        [SerializeField] private TMP_Text footerHintText;

        [Header("Grid")]
        [SerializeField] private RectTransform gridViewport;
        [SerializeField] private GridLayoutGroup themeGrid;
        [SerializeField] private GameObject cardTemplate;

        [Header("Button Sprites (Base Fallbacks)")]
        [SerializeField] private Sprite btnGreenSprite;
        [SerializeField] private Sprite btnBlueSprite;
        [SerializeField] private Sprite btnGoldSprite;
        [SerializeField] private Sprite btnDisabledSprite;

        [Header("Figma V4 Card & Badge Sprites")]
        [SerializeField] private Sprite counterPillSprite;
        [SerializeField] private Sprite cardEquippedSprite;
        [SerializeField] private Sprite cardDefaultSprite;
        [SerializeField] private Sprite previewBorderSprite;
        [SerializeField] private Sprite[] chPillSprites;
        [SerializeField] private Sprite lockIconSprite;
        [SerializeField] private Sprite checkIconSprite;
        [SerializeField] private Material buttonShadowMaterial;

        private readonly List<GameObject> _pool = new();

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
            var targetRt = gridViewport != null ? gridViewport : themeGrid.transform as RectTransform;
            float availW = targetRt != null && targetRt.rect.width > 10f ? targetRt.rect.width : 856f;
            if (targetRt != null && targetRt.TryGetComponent<HorizontalOrVerticalLayoutGroup>(out var hv))
                availW -= (hv.padding.left + hv.padding.right);
            float usable = Mathf.Max(200f, availW);
            float cellW = Mathf.Floor((usable - 24f) * 0.5f);
            float cellH = Mathf.Round(cellW * (282f / 175f));
            V4ThemePaletteHelper.ApplyGridCellWidth(themeGrid, targetRt, 2, 24f, 22f, 0, cellH);

            ApplyCardInnerMetrics(cardTemplate != null ? cardTemplate.transform : null, cellW);
            for (int i = 0; i < _pool.Count; i++)
                ApplyCardInnerMetrics(_pool[i] != null ? _pool[i].transform : null, cellW);
        }

        private static void ApplyCardInnerMetrics(Transform cardTr, float cellW)
        {
            if (cardTr == null) return;
            float scale = cellW / 385f;
            float pad = Mathf.Round(20f * scale);
            float prevW = Mathf.Max(100f, cellW - pad * 2f);
            float prevH = Mathf.Round(prevW * (166f / 155f));
            if (cardTr.Find("PreviewMask") is RectTransform maskRt)
            {
                maskRt.offsetMin = new Vector2(pad, -(pad + prevH));
                maskRt.offsetMax = new Vector2(-pad, -pad);
            }
            if (cardTr.Find("PreviewBorder") is RectTransform borderRt)
            {
                borderRt.offsetMin = new Vector2(pad, -(pad + prevH));
                borderRt.offsetMax = new Vector2(-pad, -pad);
            }
            if (cardTr.Find("Title") is RectTransform titleRt)
            {
                float titleTop = -(pad + prevH + Mathf.Round(15f * scale));
                float titleH = Mathf.Round(44f * scale);
                titleRt.offsetMin = new Vector2(14f, titleTop - titleH);
                titleRt.offsetMax = new Vector2(-14f, titleTop);
            }
            if (cardTr.Find("PrimaryBtn") is RectTransform btnRt)
            {
                bool hasTitle = cardTr.Find("Title")?.gameObject.activeSelf ?? true;
                float btnW = Mathf.Round(Mathf.Min(332f * scale, cellW - 44f));
                float btnH = Mathf.Round(92f * scale);
                float btnY = -Mathf.Round((hasTitle ? 460f : 492f) * scale);
                btnRt.anchoredPosition = new Vector2(0f, btnY);
                btnRt.sizeDelta = new Vector2(btnW, btnH);
            }
            if (cardTr.Find("SubIapBtn") is RectTransform subRt)
            {
                subRt.anchoredPosition = new Vector2(0f, -Mathf.Round(564f * scale));
            }
        }

        public void ApplyV4Theme(ThemeDefinition theme)
        {
            if (sectionHeaderText != null) sectionHeaderText.color = V4ThemePaletteHelper.GetShopThemeSectionHeaderColor(theme);
            V4ThemePaletteHelper.ApplyThemedSprite(counterPillBg, theme, "v4_meta_counter_pill", counterPillSprite);
            if (footerHintText != null) footerHintText.color = V4ThemePaletteHelper.GetFooterMutedColor(theme);

            ApplyCardThemeOnly(cardTemplate != null ? cardTemplate.transform : null, theme);
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i] != null) ApplyCardThemeOnly(_pool[i].transform, theme);
            }
        }

        private void ApplyCardThemeOnly(Transform cardTr, ThemeDefinition theme)
        {
            if (cardTr == null) return;
            var bg = cardTr.GetComponent<Image>();
            if (bg != null)
            {
                bool isEquipped = bg.sprite != null && bg.sprite.name.IndexOf("equipped", System.StringComparison.OrdinalIgnoreCase) >= 0;
                V4ThemePaletteHelper.ApplyThemedSprite(
                    bg,
                    theme,
                    isEquipped ? "v4_meta_card_equipped" : "v4_meta_card_default",
                    isEquipped ? cardEquippedSprite : cardDefaultSprite);
            }

            if (cardTr.Find("PreviewBorder")?.GetComponent<Image>() is Image borderImg)
            {
                V4ThemePaletteHelper.ApplyThemedSprite(borderImg, theme, "v4_meta_shop_preview_border", previewBorderSprite);
                borderImg.color = V4ThemePaletteHelper.GetShopThemePreviewBorderColor(theme);
            }

            var ctaBg = cardTr.Find("PrimaryBtn")?.GetComponent<Image>();
            var ctaBtn = cardTr.Find("PrimaryBtn")?.GetComponent<Button>();
            var contentRowRt = cardTr.Find("PrimaryBtn/ContentRow") as RectTransform;
            var ctaTxt = (cardTr.Find("PrimaryBtn/ContentRow/Label") ?? cardTr.Find("PrimaryBtn/Label"))?.GetComponent<TMP_Text>();
            var lockIcon = (cardTr.Find("PrimaryBtn/ContentRow/LockIcon") ?? cardTr.Find("PrimaryBtn/LockIcon"))?.GetComponent<Image>();

            if (ctaBg != null && ctaBg.sprite != null)
            {
                string sName = ctaBg.sprite.name;
                bool isLocked = sName.IndexOf("locked", System.StringComparison.OrdinalIgnoreCase) >= 0 || (lockIcon != null && lockIcon.gameObject.activeSelf);
                if (isLocked)
                {
                    V4ThemePaletteHelper.ApplyThemedSprite(ctaBg, theme, "v4_meta_pillbtn_locked", btnDisabledSprite);
                    ApplyCtaContentLayout(contentRowRt, ctaTxt, lockIcon, isLocked: true, theme);
                }
                else
                {
                    string key = sName.IndexOf("gold", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "v4_meta_pillbtn_gold"
                        : sName.IndexOf("blue", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "v4_meta_pillbtn_blue"
                        : "v4_meta_pillbtn_green";
                    Sprite fb = key == "v4_meta_pillbtn_gold" ? btnGoldSprite : key == "v4_meta_pillbtn_blue" ? btnBlueSprite : btnGreenSprite;
                    V4ThemePaletteHelper.ApplyThemedSprite(ctaBg, theme, key, fb);
                    ApplyCtaContentLayout(contentRowRt, ctaTxt, lockIcon, isLocked: false, theme);
                }
            }

            if (cardTr.Find("SubIapBtn")?.GetComponent<TMP_Text>() is TMP_Text subTxt)
            {
                subTxt.color = V4ThemePaletteHelper.GetShopThemeSubIapColor(theme);
            }
        }

        private void ApplyCtaContentLayout(RectTransform contentRowRt, TMP_Text ctaTxt, Image lockIcon, bool isLocked, ThemeDefinition theme)
        {
            if (contentRowRt != null)
            {
                contentRowRt.offsetMin = new Vector2(12f, isLocked ? 0f : 16f);
                contentRowRt.offsetMax = new Vector2(-12f, isLocked ? 0f : -4f);
            }
            if (lockIcon != null)
            {
                if (lockIconSprite != null) lockIcon.sprite = lockIconSprite;
                lockIcon.color = V4ThemePaletteHelper.GetShopThemeLockedIconColor(theme);
                lockIcon.gameObject.SetActive(isLocked);
            }
            if (ctaTxt != null)
            {
                ctaTxt.verticalAlignment = VerticalAlignmentOptions.Middle;
                ctaTxt.alignment = TextAlignmentOptions.Center;
                ctaTxt.color = isLocked ? V4ThemePaletteHelper.GetMutedTextColor(theme) : Color.white;
                if (ctaTxt.font != null)
                {
                    var mgr = LocalizationManager.Instance;
                    bool useShadowMat = (mgr == null || mgr.CurrentLanguageCode == LocalizationManager.LANG_EN) && !isLocked && buttonShadowMaterial != null;
                    if (useShadowMat)
                        ctaTxt.fontSharedMaterial = buttonShadowMaterial;
                    else
                        mgr?.ApplyFontAndMaterial(ctaTxt);
                }
            }
            if (contentRowRt != null) LayoutRebuilder.ForceRebuildLayoutImmediate(contentRowRt);
        }

        public void Refresh()
        {
            UpdateGridDimensions();
            var cos = Services.Get<ChapterCosmeticService>();
            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            var cfg = cos?.Config ?? GameServices.Config?.chapterMonetization;

            if (sectionHeaderText != null)
            {
                LocalizationManager.SetText(sectionHeaderText, "ui.shop_theme.header", "CHAPTER THEMES");
                sectionHeaderText.color = V4ThemePaletteHelper.GetShopThemeSectionHeaderColor(theme);
            }
            V4ThemePaletteHelper.ApplyThemedSprite(counterPillBg, theme, "v4_meta_counter_pill", counterPillSprite);
            if (counterText != null && cos != null) counterText.text = $"{cos.OwnedThemeCount} / {cos.TotalThemeCount}";
            if (footerHintText != null)
            {
                LocalizationManager.SetText(footerHintText, "ui.shop_theme.footer_hint", "Clear Chapter 2 to 4 for -43% Bundle + Exclusive Sound");
                footerHintText.color = V4ThemePaletteHelper.GetFooterMutedColor(theme);
            }

            if (cfg?.chapters == null || themeGrid == null || cardTemplate == null) return;

            while (_pool.Count < cfg.chapters.Count)
            {
                var go = Instantiate(cardTemplate, themeGrid.transform);
                go.name = $"ThemeCard_{_pool.Count}";
                _pool.Add(go);
            }

            Sprite greenSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_green", btnGreenSprite);
            Sprite blueSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_blue", btnBlueSprite);
            Sprite goldSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_gold", btnGoldSprite);
            Sprite disSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_locked", btnDisabledSprite);

            for (int i = 0; i < _pool.Count; i++)
            {
                var go = _pool[i];
                if (i >= cfg.chapters.Count || cfg.chapters[i] == null)
                {
                    go.SetActive(false);
                    continue;
                }
                go.SetActive(true);
                BindCard(go.transform, cfg.chapters[i], cos, theme, greenSpr, blueSpr, goldSpr, disSpr);
            }
            UpdateGridDimensions();
        }

        private void BindCard(
            Transform t,
            ChapterMonetizationConfig.ChapterOfferDefinition ch,
            ChapterCosmeticService cos,
            ThemeDefinition theme,
            Sprite greenSpr,
            Sprite blueSpr,
            Sprite goldSpr,
            Sprite disSpr)
        {
            var state = cos != null ? cos.GetThemeState(ch) : ThemeOwnershipState.LockedByLevel;
            bool isEquipped = state == ThemeOwnershipState.Equipped;
            bool isActiveTrial = state == ThemeOwnershipState.ActiveChapterTrial;
            bool isBuyable = state == ThemeOwnershipState.InShop || (isActiveTrial && ch.isDefaultFree);
            bool isUnlockedOrBuyable = state == ThemeOwnershipState.Equipped || state == ThemeOwnershipState.Owned || isBuyable;
            bool isRevealed = isUnlockedOrBuyable || isActiveTrial;

            var bg = t.GetComponent<Image>();
            V4ThemePaletteHelper.ApplyThemedSprite(
                bg,
                theme,
                isEquipped ? "v4_meta_card_equipped" : "v4_meta_card_default",
                isEquipped ? cardEquippedSprite : cardDefaultSprite);

            var previewImg = t.Find("PreviewMask/Preview")?.GetComponent<Image>();
            if (previewImg != null && ch.previewSprite != null) previewImg.sprite = ch.previewSprite;
            if (t.Find("PreviewBorder")?.GetComponent<Image>() is Image borderImg)
            {
                V4ThemePaletteHelper.ApplyThemedSprite(borderImg, theme, "v4_meta_shop_preview_border", previewBorderSprite);
                borderImg.color = V4ThemePaletteHelper.GetShopThemePreviewBorderColor(theme);
            }

            var chPillBg = t.Find("PreviewMask/ChapterPill")?.GetComponent<Image>();
            int chIdx = Mathf.Clamp(ch.chapterNumber, 1, 4);
            Sprite chFallback = chPillSprites != null && chIdx - 1 < chPillSprites.Length ? chPillSprites[chIdx - 1] : null;
            V4ThemePaletteHelper.ApplyThemedSprite(chPillBg, theme, $"v4_meta_ch_pill_{chIdx}", chFallback);
            var chTxt = t.Find("PreviewMask/ChapterPill/Label")?.GetComponent<TMP_Text>();
            if (chTxt != null)
            {
                LocalizationManager.SetText(chTxt, "ui.map.chapter_fmt", $"CHAPTER {ch.chapterNumber}", ch.chapterNumber);
                chTxt.color = V4ThemePaletteHelper.GetChapterPillTextColor(chIdx);
            }

            var titleTxt = t.Find("Title")?.GetComponent<TMP_Text>();
            if (titleTxt != null)
            {
                // Figma 09e/27: locked chapter themes hide title until unlocked/in-shop/active trial
                titleTxt.gameObject.SetActive(isRevealed);
                titleTxt.text = ch.GetLocalizedThemeName();
                LocalizationManager.Instance?.ApplyFontAndMaterial(titleTxt);
            }

            var ctaBtn = t.Find("PrimaryBtn")?.GetComponent<Button>();
            var ctaBg = t.Find("PrimaryBtn")?.GetComponent<Image>();
            var ctaRt = ctaBtn != null ? ctaBtn.GetComponent<RectTransform>() : null;
            var contentRowRt = t.Find("PrimaryBtn/ContentRow") as RectTransform;
            var ctaTxt = (t.Find("PrimaryBtn/ContentRow/Label") ?? t.Find("PrimaryBtn/Label"))?.GetComponent<TMP_Text>();
            var lockIcon = (t.Find("PrimaryBtn/ContentRow/LockIcon") ?? t.Find("PrimaryBtn/LockIcon"))?.GetComponent<Image>();
            var checkIcon = t.Find("PrimaryBtn/CheckIcon")?.GetComponent<Image>();
            var subBtn = t.Find("SubIapBtn")?.GetComponent<Button>();
            var subTxt = t.Find("SubIapBtn")?.GetComponent<TMP_Text>();

            if (ctaBtn != null) ctaBtn.onClick.RemoveAllListeners();
            if (subBtn != null) subBtn.onClick.RemoveAllListeners();
            if (checkIcon != null)
            {
                Sprite chk = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_icon_check_sm", checkIconSprite);
                if (chk != null) checkIcon.sprite = chk;
                checkIcon.gameObject.SetActive(false);
            }
            if (ctaRt != null)
            {
                float scale = ctaRt.sizeDelta.x > 10f ? ctaRt.sizeDelta.x / 332f : 1f;
                ctaRt.anchoredPosition = new Vector2(0f, -Mathf.Round((isRevealed ? 460f : 492f) * scale));
            }

            if (state == ThemeOwnershipState.Equipped)
            {
                if (ctaBtn != null) ctaBtn.interactable = false;
                V4ThemePaletteHelper.ApplyThemedSprite(ctaBg, theme, "v4_meta_pillbtn_green", greenSpr);
                LocalizationManager.SetText(ctaTxt, "ui.cosmetic.equipped", "EQUIPPED");
                ApplyCtaContentLayout(contentRowRt, ctaTxt, lockIcon, isLocked: false, theme);
                if (subBtn != null) subBtn.gameObject.SetActive(false);
            }
            else if (state == ThemeOwnershipState.Owned)
            {
                if (ctaBtn != null)
                {
                    ctaBtn.interactable = true;
                    ctaBtn.onClick.AddListener(() => { cos?.TryEquipTheme(ch.themeId); Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP); });
                }
                V4ThemePaletteHelper.ApplyThemedSprite(ctaBg, theme, "v4_meta_pillbtn_blue", blueSpr);
                LocalizationManager.SetText(ctaTxt, "ui.cosmetic.equip", "EQUIP");
                ApplyCtaContentLayout(contentRowRt, ctaTxt, lockIcon, isLocked: false, theme);
                if (subBtn != null) subBtn.gameObject.SetActive(false);
            }
            else if (isBuyable)
            {
                if (ctaBtn != null)
                {
                    ctaBtn.interactable = true;
                    ctaBtn.onClick.AddListener(() => OnBuyThemeWithGems(ch));
                }
                V4ThemePaletteHelper.ApplyThemedSprite(ctaBg, theme, "v4_meta_pillbtn_gold", goldSpr);
                string costStr = ch.shopGemCost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
                LocalizationManager.SetText(ctaTxt, "ui.shop.gems_amount_fmt", $"{costStr} Gems", costStr);
                ApplyCtaContentLayout(contentRowRt, ctaTxt, lockIcon, isLocked: false, theme);

                if (subBtn != null && subTxt != null && !string.IsNullOrEmpty(ch.shopIapProductId))
                {
                    subBtn.gameObject.SetActive(true);
                    var iap = Services.Get<IAPService>();
                    string p = iap != null ? iap.GetPrice(ch.shopIapProductId, ch.shopPriceLabel) : ch.shopPriceLabel;
                    LocalizationManager.SetText(subTxt, "ui.shop_theme.iap_theme_only_fmt", $"{p} - Theme Only", p);
                    subTxt.color = V4ThemePaletteHelper.GetShopThemeSubIapColor(theme);
                    subBtn.onClick.AddListener(() => OnBuyThemeIap(ch));
                }
            }
            else if (isActiveTrial)
            {
                bool isActiveNow = cos != null && string.Equals(cos.ActiveEffectiveThemeId, ch.themeId, System.StringComparison.OrdinalIgnoreCase);
                if (isActiveNow)
                {
                    if (ctaBtn != null) ctaBtn.interactable = false;
                    V4ThemePaletteHelper.ApplyThemedSprite(ctaBg, theme, "v4_meta_pillbtn_green", greenSpr);
                    LocalizationManager.SetText(ctaTxt, "ui.cosmetic.active_ch_short_fmt", $"ACTIVE CH. {ch.chapterNumber}", ch.chapterNumber);
                }
                else
                {
                    if (ctaBtn != null)
                    {
                        ctaBtn.interactable = true;
                        ctaBtn.onClick.AddListener(() => { cos?.TryEquipTheme(ch.themeId); Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP); });
                    }
                    V4ThemePaletteHelper.ApplyThemedSprite(ctaBg, theme, "v4_meta_pillbtn_blue", blueSpr);
                    LocalizationManager.SetText(ctaTxt, "ui.cosmetic.use_ch_short_fmt", $"USE CH. {ch.chapterNumber}", ch.chapterNumber);
                }
                ApplyCtaContentLayout(contentRowRt, ctaTxt, lockIcon, isLocked: false, theme);
                if (subBtn != null) subBtn.gameObject.SetActive(false);
            }
            else
            {
                if (ctaBtn != null) ctaBtn.interactable = false;
                V4ThemePaletteHelper.ApplyThemedSprite(ctaBg, theme, "v4_meta_pillbtn_locked", disSpr);
                LocalizationManager.SetText(ctaTxt, "ui.shop_theme.clear_lv_fmt", $"Clear Lv. {ch.clearLevel}", ch.clearLevel);
                ApplyCtaContentLayout(contentRowRt, ctaTxt, lockIcon, isLocked: true, theme);
                if (subBtn != null) subBtn.gameObject.SetActive(false);
            }
        }

        private void OnBuyThemeWithGems(ChapterMonetizationConfig.ChapterOfferDefinition ch)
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

        private void OnBuyThemeIap(ChapterMonetizationConfig.ChapterOfferDefinition ch)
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
