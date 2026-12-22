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
    /// 24h Chapter Clear Flash Sale popup (Figma 09c / 25).
    /// Offers BASIC (Theme Forever via Gems or IAP) vs BUNDLE (Best Value: Theme + Exclusive Audio Pack + Boosters).
    /// </summary>
    public class ChapterClearPopup : UIPopup
    {
        [System.Serializable]
        public struct ChapterChromePalette
        {
            public Sprite frame;
            public Sprite basicCard;
            public Sprite bundleCard;
            public Sprite timerPill;
            public Sprite sfxStrip;
            public Sprite sfxPlayBtn;
            public Sprite tierBasic;
            public Sprite itemSfx;
            public Sprite itemBooster;
            public Sprite basicBtn;
            public Sprite bundleBtn;
            public Color dimColor;
            public Color subtitleColor;
            public Color scrimColor;
            public Color thumbBorderColor;
            public Color tierBasicTextColor;
            public Color perkTextColor;
            public Color oldPriceColor;
            public Color gemsLinkColor;
            public Color footerColor;
        }

        [Header("Chrome & Header")]
        [SerializeField] private Image dimOverlay;
        [SerializeField] private Image panelBackground;
        [SerializeField] private TMP_Text headerTitleText;
        [SerializeField] private TMP_Text headerSubtitleText;
        [SerializeField] private Button closeButton;

        [Header("Wide Theme Banner & Sound Preview")]
        [SerializeField] private Image bannerImage;
        [SerializeField] private Image bannerScrimImage;
        [SerializeField] private TMP_Text offerTagText;
        [SerializeField] private TMP_Text countdownText;
        [SerializeField] private Image soundIconImage;
        [SerializeField] private TMP_Text soundTitleText;
        [SerializeField] private Button soundPreviewButton;

        [Header("Basic Option Card")]
        [SerializeField] private Image basicCardBg;
        [SerializeField] private Image basicThemeThumb;
        [SerializeField] private Image basicThumbBorder;
        [SerializeField] private TMP_Text tierBasicText;
        [SerializeField] private TMP_Text basicThemeNameText;
        [SerializeField] private TMP_Text[] perkTexts;
        [SerializeField] private Image[] perkCheckIcons;
        [SerializeField] private TMP_Text basicOldPriceText;
        [SerializeField] private TMP_Text basicPriceText;
        [SerializeField] private Button basicIapButton;
        [SerializeField] private Button basicGemsButton;
        [SerializeField] private TMP_Text basicGemsText;

        [Header("Best Value Bundle Card")]
        [SerializeField] private Image bundleCardBg;
        [SerializeField] private Image bundleThemeThumb;
        [SerializeField] private Image bundleThumbBorder;
        [SerializeField] private Image bundleSoundThumb;
        [SerializeField] private TMP_Text bundleThemeNameText;
        [SerializeField] private TMP_Text bundleSoundNameText;
        [SerializeField] private TMP_Text bundleBoosterText;
        [SerializeField] private Button bundleIapButton;
        [SerializeField] private TMP_Text bundlePriceText;

        [Header("Figma V4 Popup Chrome")]
        [SerializeField] private Image timerPillBg;
        [SerializeField] private Image sfxStripBg;
        [SerializeField] private Image sfxPlayBtnBg;
        [SerializeField] private Image bestTagBg;
        [SerializeField] private Image tierBasicBg;
        [SerializeField] private Image tierBundleBg;
        [SerializeField] private Image itemSfxBg;
        [SerializeField] private Image itemBoosterBg;
        [SerializeField] private Image basicIapBtnBg;
        [SerializeField] private Button basicGemsLinkButton;
        [SerializeField] private Image bundleIapBtnBg;
        [SerializeField] private TMP_Text bundleOldPriceText;
        [SerializeField] private TMP_Text bundleSaveText;
        [SerializeField] private TMP_Text footerNoteText;
        [SerializeField] private ChapterChromePalette classicPalette;
        [SerializeField] private ChapterChromePalette ch2Palette;
        [SerializeField] private ChapterChromePalette ch3Palette;
        [SerializeField] private ChapterChromePalette ch4Palette;
        [SerializeField] private Sprite frameCh2Sprite;
        [SerializeField] private Sprite frameCh3Sprite;
        [SerializeField] private Sprite frameCh4Sprite;
        [SerializeField] private Sprite basicCardSprite;
        [SerializeField] private Sprite bundleCardSprite;
        [SerializeField] private Sprite bestTagSprite;
        [SerializeField] private Sprite tierBasicSprite;
        [SerializeField] private Sprite tierBundleSprite;
        [SerializeField] private Sprite sfxStripSprite;
        [SerializeField] private Sprite sfxPlayBtnSprite;
        [SerializeField] private Sprite timerPillSprite;
        [SerializeField] private Sprite itemSfxBgSprite;
        [SerializeField] private Sprite itemBoosterBgSprite;
        [SerializeField] private Sprite btnBlueSprite;
        [SerializeField] private Sprite btnGreenSprite;

        private ChapterMonetizationConfig.ChapterOfferDefinition _offer;
        private bool _hasExplicitOffer;
        private float _timerTick;
        private System.Action _onClosed;

        protected override void Awake()
        {
            base.Awake();
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (soundPreviewButton != null) soundPreviewButton.onClick.AddListener(OnPreviewSoundClicked);
            if (basicIapButton != null) basicIapButton.onClick.AddListener(OnBuyBasicIapClicked);
            if (basicGemsButton != null) basicGemsButton.onClick.AddListener(OnBuyBasicGemsClicked);
            if (basicGemsLinkButton != null) basicGemsLinkButton.onClick.AddListener(OnBuyBasicGemsClicked);
            if (bundleIapButton != null) bundleIapButton.onClick.AddListener(OnBuyBundleIapClicked);
        }

        public void Setup(int chapterNumber, System.Action onClosed = null)
        {
            var cos = Services.Get<ChapterCosmeticService>();
            _offer = cos?.Config?.GetByChapter(chapterNumber);
            _hasExplicitOffer = _offer != null;
            _onClosed = onClosed;
            Refresh();
        }

        protected override void OnShow()
        {
            base.OnShow();
            ApplyResponsiveScale();
            EventBus<ChapterOfferChangedEvent>.Subscribe(OnOfferChanged);
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            Refresh();
        }

        private void OnLanguageChanged(string _) => Refresh();

        private void OnRectTransformDimensionsChange()
        {
            if (IsVisible) ApplyResponsiveScale();
        }

        private void ApplyResponsiveScale()
        {
            if (panel == null) return;
            var rootRt = transform as RectTransform;
            float w = rootRt != null && rootRt.rect.width > 10f ? rootRt.rect.width : 856f;
            float h = rootRt != null && rootRt.rect.height > 10f ? rootRt.rect.height : 1852f;
            float sW = Mathf.Min(1f, (w - 36f) / 806f);
            float sH = Mathf.Min(1f, (h - 140f) / 1495f);
            float s = Mathf.Clamp(Mathf.Min(sW, sH), 0.62f, 1f);
            panel.localScale = new Vector3(s, s, 1f);
        }

        protected override void OnHide()
        {
            EventBus<ChapterOfferChangedEvent>.Unsubscribe(OnOfferChanged);
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            _hasExplicitOffer = false;
            var cb = _onClosed;
            _onClosed = null;
            base.OnHide();
            cb?.Invoke();
        }

        private void OnOfferChanged(ChapterOfferChangedEvent _) => Refresh();
        private void OnThemeChanged(ThemeChangedEvent _) => Refresh();

        private void Update()
        {
            if (!IsVisible) return;
            _timerTick += Time.unscaledDeltaTime;
            if (_timerTick < 1f) return;
            _timerTick = 0f;
            UpdateCountdown();
        }

        public void Refresh()
        {
            var cos = Services.Get<ChapterCosmeticService>();
            if (!_hasExplicitOffer || _offer == null)
            {
                _offer = cos?.ActiveOffer ?? cos?.Config?.GetByChapter(2);
            }
            if (_offer == null) return;

            int chNum = _offer.chapterNumber;
            var activeTheme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            ChapterChromePalette pal;
            if (activeTheme != null)
            {
                string tid = activeTheme.themeId?.ToLowerInvariant() ?? "default";
                pal = tid switch
                {
                    "tet" => ch4Palette,
                    "christmas" => ch3Palette,
                    "halloween" => ch2Palette,
                    _ => classicPalette.frame != null ? classicPalette : ch2Palette
                };
            }
            else
            {
                pal = chNum == 3 ? ch3Palette : (chNum == 4 ? ch4Palette : ch2Palette);
            }
            if (pal.frame != null)
            {
                ApplyChapterPalette(pal);
            }
            else
            {
                var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
                string frameKey = chNum == 3 ? "v4_meta_popup_frame_ch3" : (chNum == 4 ? "v4_meta_popup_frame_ch4" : "v4_meta_popup_frame_ch2");
                Sprite frameFb = chNum == 3 ? frameCh3Sprite : (chNum == 4 ? frameCh4Sprite : frameCh2Sprite);
                V4ThemePaletteHelper.ApplyThemedSprite(panelBackground, theme, frameKey, frameFb);
                V4ThemePaletteHelper.ApplyThemedSprite(basicCardBg, theme, "v4_meta_popup_basic_card", basicCardSprite);
                V4ThemePaletteHelper.ApplyThemedSprite(bundleCardBg, theme, "v4_meta_popup_bundle_card", bundleCardSprite);
                V4ThemePaletteHelper.ApplyThemedSprite(timerPillBg, theme, "v4_meta_popup_timer_pill", timerPillSprite);
                V4ThemePaletteHelper.ApplyThemedSprite(sfxStripBg, theme, "v4_meta_popup_sfx_strip", sfxStripSprite);
                V4ThemePaletteHelper.ApplyThemedSprite(sfxPlayBtnBg, theme, "v4_meta_popup_sfx_play_btn", sfxPlayBtnSprite);
                V4ThemePaletteHelper.ApplyThemedSprite(bestTagBg, theme, "v4_meta_popup_best_tag", bestTagSprite);
                V4ThemePaletteHelper.ApplyThemedSprite(tierBasicBg, theme, "v4_meta_popup_tier_basic", tierBasicSprite);
                V4ThemePaletteHelper.ApplyThemedSprite(tierBundleBg, theme, "v4_meta_popup_tier_bundle", tierBundleSprite);
                V4ThemePaletteHelper.ApplyThemedSprite(itemSfxBg, theme, "v4_meta_popup_item_sfx", itemSfxBgSprite);
                V4ThemePaletteHelper.ApplyThemedSprite(itemBoosterBg, theme, "v4_meta_popup_item_booster", itemBoosterBgSprite);
                V4ThemePaletteHelper.ApplyThemedSprite(basicIapBtnBg, theme, "v4_meta_pillbtn_blue", btnBlueSprite);
                V4ThemePaletteHelper.ApplyThemedSprite(bundleIapBtnBg, theme, "v4_meta_pillbtn_green", btnGreenSprite);
            }

            var mgr = LocalizationManager.Instance;
            LocalizationManager.SetText(headerTitleText, "ui.chapter_clear.title_fmt", $"CHAPTER {_offer.chapterNumber} CLEAR!", _offer.chapterNumber);
            if (headerSubtitleText != null)
            {
                if (chNum == 3)
                    LocalizationManager.SetText(headerSubtitleText, "ui.chapter_clear.subtitle_ch3", "Cloud Summit (Lv.45) - Keep Forever!");
                else if (chNum == 4)
                    LocalizationManager.SetText(headerSubtitleText, "ui.chapter_clear.subtitle_ch4", "Golden Gate (Lv.60) - Keep Forever!");
                else
                    LocalizationManager.SetText(headerSubtitleText, "ui.chapter_clear.keep_forever", "Keep Forever!");
            }
            LocalizationManager.SetText(offerTagText, "ui.chapter_clear.offer_24h", "24H OFFER");

            if (bannerImage != null && _offer.wideBannerSprite != null)
                bannerImage.sprite = _offer.wideBannerSprite;
            if (basicThemeThumb != null && _offer.previewSprite != null)
                basicThemeThumb.sprite = _offer.previewSprite;
            if (bundleThemeThumb != null && _offer.previewSprite != null)
                bundleThemeThumb.sprite = _offer.previewSprite;

            var sfxPack = cos?.SoundCatalog?.Get(_offer.exclusiveSoundPackId);
            if (soundIconImage != null && sfxPack?.previewIcon != null)
                soundIconImage.sprite = sfxPack.previewIcon;
            if (bundleSoundThumb != null && sfxPack?.previewIcon != null)
                bundleSoundThumb.sprite = sfxPack.previewIcon;

            string locFullSfx = sfxPack != null ? sfxPack.GetLocalizedFullName() : _offer.GetLocalizedSoundTitle();
            if (string.IsNullOrEmpty(locFullSfx)) locFullSfx = "Exclusive Sound Pack";
            if (soundTitleText != null)
            {
                soundTitleText.text = locFullSfx;
                mgr?.ApplyFontAndMaterial(soundTitleText);
            }
            if (bundleSoundNameText != null)
            {
                string shortSfx = sfxPack != null ? sfxPack.GetLocalizedCardName() : FormatShortSoundPackTitle(locFullSfx);
                bundleSoundNameText.text = shortSfx;
                mgr?.ApplyFontAndMaterial(bundleSoundNameText);
            }

            string locThemeName = _offer.GetLocalizedThemeName();
            if (basicThemeNameText != null)
            {
                basicThemeNameText.text = locThemeName;
                mgr?.ApplyFontAndMaterial(basicThemeNameText);
            }
            if (bundleThemeNameText != null)
            {
                bundleThemeNameText.text = locThemeName;
                mgr?.ApplyFontAndMaterial(bundleThemeNameText);
            }
            LocalizationManager.SetText(bundleBoosterText, "ui.chapter_clear.boosters_fmt", $"×{_offer.bundleBoosterEach} Boosters", _offer.bundleBoosterEach);

            LocalizationManager.SetText(tierBasicText, "ui.chapter_clear.tier_basic", "BASIC");
            var bundleTierLbl = tierBundleBg != null ? tierBundleBg.transform.Find("Label")?.GetComponent<TMP_Text>() : null;
            LocalizationManager.SetText(bundleTierLbl, "ui.chapter_clear.tier_bundle", "BUNDLE");
            var bestTagLbl = bestTagBg != null ? bestTagBg.transform.Find("Label")?.GetComponent<TMP_Text>() : null;
            LocalizationManager.SetText(bestTagLbl, "ui.shop.best_value", "BEST VALUE");

            if (perkTexts != null)
            {
                if (perkTexts.Length > 0) LocalizationManager.SetText(perkTexts[0], "ui.chapter_clear.perk_theme_fx", "Theme Effect");
                if (perkTexts.Length > 1) LocalizationManager.SetText(perkTexts[1], "ui.chapter_clear.perk_permanent", "Permanent Unlock");
                if (perkTexts.Length > 2) LocalizationManager.SetText(perkTexts[2], "ui.chapter_clear.perk_all_modes", "All Game Modes");
            }

            var iap = Services.Get<IAPService>();
            string shopPr = iap != null ? iap.GetPrice(_offer.shopIapProductId, _offer.shopPriceLabel) : _offer.shopPriceLabel;
            if (basicOldPriceText != null) basicOldPriceText.text = _offer.basicOldPriceLabel;
            if (basicPriceText != null) basicPriceText.text = iap != null ? iap.GetPrice(_offer.basicIapProductId, _offer.basicPriceLabel) : _offer.basicPriceLabel;
            string basicGemStr = _offer.basicGemCost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            LocalizationManager.SetText(basicGemsText, "ui.chapter_clear.or_gems_fmt", $"or {basicGemStr} Gems", basicGemStr);
            if (bundlePriceText != null) bundlePriceText.text = iap != null ? iap.GetPrice(_offer.bundleIapProductId, _offer.bundlePriceLabel) : _offer.bundlePriceLabel;
            if (bundleOldPriceText != null) bundleOldPriceText.text = "$6.99";
            LocalizationManager.SetText(bundleSaveText, "ui.chapter_clear.save_pct_fmt", "SAVE 43%", 43);
            string shopGemStr = _offer.shopGemCost.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            LocalizationManager.SetText(
                footerNoteText,
                "ui.chapter_clear.footer_fmt",
                $"Later in Shop: Theme {shopPr} ({shopGemStr} Gems)\nSound Pack 24h Only",
                shopPr,
                shopGemStr);

            UpdateCountdown();
        }

        private void ApplyChapterPalette(ChapterChromePalette pal)
        {
            if (basicCardBg != null && basicCardBg.rectTransform.parent is RectTransform cardsParent)
                LayoutRebuilder.ForceRebuildLayoutImmediate(cardsParent);

            ApplySlicedSprite(panelBackground, pal.frame);
            ApplySlicedSprite(basicCardBg, pal.basicCard);
            ApplySlicedSprite(bundleCardBg, pal.bundleCard);
            ApplySlicedSprite(timerPillBg, pal.timerPill);
            ApplySlicedSprite(sfxStripBg, pal.sfxStrip);
            ApplySlicedSprite(sfxPlayBtnBg, pal.sfxPlayBtn);
            ApplySlicedSprite(tierBasicBg, pal.tierBasic);
            ApplySlicedSprite(itemSfxBg, pal.itemSfx);
            ApplySlicedSprite(itemBoosterBg, pal.itemBooster);
            ApplySlicedSprite(basicIapBtnBg, pal.basicBtn);
            ApplySlicedSprite(bundleIapBtnBg, pal.bundleBtn);

            if (dimOverlay != null && pal.dimColor.a > 0.01f) dimOverlay.color = pal.dimColor;
            if (headerSubtitleText != null && pal.subtitleColor.a > 0.01f) headerSubtitleText.color = pal.subtitleColor;
            if (bannerScrimImage != null && pal.scrimColor.a > 0.01f) bannerScrimImage.color = pal.scrimColor;
            if (basicThumbBorder != null && pal.thumbBorderColor.a > 0.01f) basicThumbBorder.color = pal.thumbBorderColor;
            if (bundleThumbBorder != null && pal.thumbBorderColor.a > 0.01f) bundleThumbBorder.color = pal.thumbBorderColor;
            if (tierBasicText != null && pal.tierBasicTextColor.a > 0.01f) tierBasicText.color = pal.tierBasicTextColor;
            if (basicOldPriceText != null && pal.oldPriceColor.a > 0.01f) basicOldPriceText.color = pal.oldPriceColor;
            if (bundleOldPriceText != null && pal.oldPriceColor.a > 0.01f) bundleOldPriceText.color = pal.oldPriceColor;
            if (basicGemsText != null && pal.gemsLinkColor.a > 0.01f) basicGemsText.color = pal.gemsLinkColor;
            if (footerNoteText != null && pal.footerColor.a > 0.01f) footerNoteText.color = pal.footerColor;

            if (perkTexts != null && pal.perkTextColor.a > 0.01f)
            {
                for (int i = 0; i < perkTexts.Length; i++)
                {
                    if (perkTexts[i] != null) perkTexts[i].color = pal.perkTextColor;
                }
            }
            if (perkCheckIcons != null && pal.perkTextColor.a > 0.01f)
            {
                for (int i = 0; i < perkCheckIcons.Length; i++)
                {
                    if (perkCheckIcons[i] != null) perkCheckIcons[i].color = pal.perkTextColor;
                }
            }
        }

        private static void ApplySlicedSprite(Image img, Sprite spr)
        {
            if (img == null || spr == null) return;
            if (spr.border == Vector4.zero)
            {
                img.sprite = spr;
                img.type = Image.Type.Simple;
                img.pixelsPerUnitMultiplier = 1f;
                return;
            }
            V4ThemePaletteHelper.ApplySlicedFit(img, spr);
        }

        private static string FormatShortSoundPackTitle(string fullTitle)
        {
            if (string.IsNullOrEmpty(fullTitle)) return "Exclusive Pack";
            if (fullTitle.Contains("Spooky")) return "Spooky Pack";
            if (fullTitle.Contains("Jingle")) return "Jingle Pack";
            if (fullTitle.Contains("Fireworks")) return "Fireworks Pack";
            return fullTitle.Replace(" Sound ", " ");
        }

        private void UpdateCountdown()
        {
            if (countdownText == null) return;
            var cos = Services.Get<ChapterCosmeticService>();
            int chNum = _offer != null ? _offer.chapterNumber : 0;
            countdownText.text = cos != null && chNum > 0 && cos.HasActiveFlashOfferForChapter(chNum)
                ? cos.FormatOfferCountdown(chNum, shortHomeFormat: false)
                : (cos != null && cos.HasActiveFlashOffer ? cos.FormatOfferCountdown(shortHomeFormat: false) : "23:59:59");
        }

        private void OnPreviewSoundClicked()
        {
            if (_offer == null || string.IsNullOrEmpty(_offer.exclusiveSoundPackId)) return;
            Services.Get<ChapterCosmeticService>()?.PreviewSoundPack(_offer.exclusiveSoundPackId);
        }

        private void OnBuyBasicGemsClicked()
        {
            if (_offer == null) return;
            var cos = Services.Get<ChapterCosmeticService>();
            if (cos != null && cos.TryBuyBasicWithGems(_offer.chapterNumber))
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_SHOP_PURCHASE);
                Toast.Show("ui.cosmetic.unlocked_fmt", _offer.GetLocalizedThemeName());
                Close();
            }
            else
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                Toast.Show("Not enough gems!");
            }
        }

        private void OnBuyBasicIapClicked()
        {
            if (_offer == null) return;
            var iap = Services.Get<IAPService>();
            if (iap == null) { Toast.Show("Store unavailable"); return; }
            iap.Buy(_offer.basicIapProductId, ok =>
            {
                if (!ok) return;
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_SHOP_PURCHASE);
                Toast.Show("ui.cosmetic.unlocked_fmt", _offer.GetLocalizedThemeName());
                Close();
            });
        }

        private void OnBuyBundleIapClicked()
        {
            if (_offer == null) return;
            var iap = Services.Get<IAPService>();
            if (iap == null) { Toast.Show("Store unavailable"); return; }
            iap.Buy(_offer.bundleIapProductId, ok =>
            {
                if (!ok) return;
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
                Toast.Show("ui.cosmetic.unlocked_bundle_fmt", _offer.GetLocalizedThemeName());
                Close();
            });
        }
    }
}
