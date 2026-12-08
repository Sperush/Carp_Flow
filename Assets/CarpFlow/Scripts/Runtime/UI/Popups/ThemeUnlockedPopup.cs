using System;
using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.Localization;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Celebration popup (Figma 09i / 34) shown on Home after finishing a chapter and claiming post-level rewards.
    /// Keeps the previous theme visible while open, and commits/switches to the newly unlocked chapter theme on close.
    /// </summary>
    public class ThemeUnlockedPopup : UIPopup
    {
        [Header("Backdrop & Chrome")]
        [SerializeField] private Image dimOverlay;
        [SerializeField] private Image backGlowImage;
        [SerializeField] private Image modalBg;
        [SerializeField] private Image sunburstImage;
        [SerializeField] private Image ribbonBg;
        [SerializeField] private TMP_Text ribbonTitleText;
        [SerializeField] private Button closeButton;

        [Header("Showcase Artwork")]
        [SerializeField] private Image heroArtImage;
        [SerializeField] private Image permanentPillBg;
        [SerializeField] private TMP_Text permanentPillText;
        [SerializeField] private RectTransform sparkleTr;
        [SerializeField] private RectTransform sparkleBl;

        [Header("Title & Scope Chips")]
        [SerializeField] private TMP_Text themeTitleText;
        [SerializeField] private Image[] scopeChipBgs;
        [SerializeField] private TMP_Text[] scopeChipLabels;

        [Header("Actions")]
        [SerializeField] private Button claimButton;
        [SerializeField] private Image claimBtnBg;
        [SerializeField] private TMP_Text claimBtnLabel;
        [SerializeField] private Button goToCollectionButton;
        [SerializeField] private TMP_Text goToCollectionText;

        [Header("Fallback Base Sprites (Classic V4)")]
        [SerializeField] private Sprite modalSprite;
        [SerializeField] private Sprite sunburstSprite;
        [SerializeField] private Sprite chipSprite;
        [SerializeField] private Sprite permPillSprite;
        [SerializeField] private Sprite claimBtnSprite;

        private ChapterMonetizationConfig.ChapterOfferDefinition _chapter;
        private Action _onClosed;
        private bool _openCollectionOnClose;
        private bool _closeCommitted;
        private bool _hasExplicitChapter;

        protected override void Awake()
        {
            base.Awake();
            if (closeButton != null) closeButton.onClick.AddListener(OnCloseBtnClicked);
            if (claimButton != null) claimButton.onClick.AddListener(OnClaimClicked);
            if (goToCollectionButton != null) goToCollectionButton.onClick.AddListener(OnGoToCollectionClicked);
        }

        public void Setup(int chapterNumber, Action onClosed = null)
        {
            var cfg = Services.Get<ChapterCosmeticService>()?.Config ?? GameServices.Config?.chapterMonetization;
            _chapter = cfg?.GetByChapter(chapterNumber);
            _hasExplicitChapter = _chapter != null;
            _onClosed = onClosed;
            _openCollectionOnClose = false;
            _closeCommitted = false;
            Refresh();
        }

        protected override void OnShow()
        {
            base.OnShow();
            _openCollectionOnClose = false;
            _closeCommitted = false;
            ApplyResponsiveScale();
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            Refresh();
            StartIdleCelebrationFx();
        }

        private void OnLanguageChanged(string _) => Refresh();

        protected override void OnHide()
        {
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            KillIdleCelebrationFx();

            ChapterMonetizationConfig.ChapterOfferDefinition chapter = _chapter;
            bool openCol = _openCollectionOnClose;
            Action cb = _onClosed;
            _onClosed = null;
            _hasExplicitChapter = false;

            base.OnHide();

            if (!_closeCommitted)
            {
                _closeCommitted = true;
                if (chapter != null)
                {
                    Services.Get<ChapterCosmeticService>()?.CommitPendingChapterThemeUnlock(chapter.chapterNumber);
                    Toast.Show("ui.theme_unlock.applied_toast", chapter.GetLocalizedThemeName());
                }
                else
                {
                    Services.Get<ChapterCosmeticService>()?.CommitPendingChapterThemeUnlock(0);
                }

                if (openCol)
                {
                    Router?.Get<HomeScreen>()?.OpenCollectionTab(CollectionTabId.Themes);
                }

                cb?.Invoke();
            }
        }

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
            float sW = Mathf.Min(1f, (w - 40f) / 780f);
            float sH = Mathf.Min(1f, (h - 140f) / 1180f);
            float s = Mathf.Clamp(Mathf.Min(sW, sH), 0.68f, 1f);
            panel.localScale = new Vector3(s, s, 1f);
            if (backGlowImage != null) backGlowImage.rectTransform.localScale = new Vector3(s, s, 1f);
        }

        public void Refresh()
        {
            var cfg = Services.Get<ChapterCosmeticService>()?.Config ?? GameServices.Config?.chapterMonetization;
            if (!_hasExplicitChapter || _chapter == null)
            {
                _chapter = Services.Get<ChapterCosmeticService>()?.PendingUnlockedChapterDef
                        ?? cfg?.GetByChapter(2);
            }

            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            if (dimOverlay != null) dimOverlay.color = GetDimOverlayColor(theme);

            V4ThemePaletteHelper.ApplyThemedSprite(modalBg, theme, "v4_meta_theme_unlock_modal", modalSprite, slicedFit: false);
            V4ThemePaletteHelper.ApplyThemedSprite(sunburstImage, theme, "v4_meta_theme_unlock_sunburst", sunburstSprite, slicedFit: false);
            V4ThemePaletteHelper.ApplyThemedSprite(permanentPillBg, theme, "v4_meta_theme_unlock_perm_pill", permPillSprite);
            V4ThemePaletteHelper.ApplyThemedSprite(claimBtnBg, theme, "v4_meta_theme_unlock_btn_green", claimBtnSprite);

            if (scopeChipBgs != null)
            {
                for (int i = 0; i < scopeChipBgs.Length; i++)
                {
                    V4ThemePaletteHelper.ApplyThemedSprite(scopeChipBgs[i], theme, "v4_meta_theme_unlock_chip", chipSprite);
                    if (scopeChipBgs[i] != null)
                        LayoutRebuilder.ForceRebuildLayoutImmediate(scopeChipBgs[i].rectTransform);
                }
            }

            if (permanentPillBg != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(permanentPillBg.rectTransform);

            LocalizationManager.SetText(ribbonTitleText, "ui.theme_unlock.title", "THEME UNLOCKED!");
            LocalizationManager.SetText(permanentPillText, "ui.theme_unlock.permanent", "PERMANENT");
            LocalizationManager.SetText(claimBtnLabel, "ui.common.claim", "Claim");
            if (goToCollectionText != null)
            {
                LocalizationManager.SetText(goToCollectionText, "ui.theme_unlock.go_collection", "<u>Go to COLLECTION</u>");
                goToCollectionText.color = new Color32(199, 229, 255, 220);
            }
            if (scopeChipLabels != null)
            {
                if (scopeChipLabels.Length > 0) LocalizationManager.SetText(scopeChipLabels[0], "ui.cosmetic.scope_home", "Home");
                if (scopeChipLabels.Length > 1) LocalizationManager.SetText(scopeChipLabels[1], "ui.cosmetic.scope_map", "Map");
                if (scopeChipLabels.Length > 2) LocalizationManager.SetText(scopeChipLabels[2], "ui.cosmetic.scope_gameplay", "Gameplay");
            }

            if (_chapter == null) return;

            if (heroArtImage != null)
            {
                Sprite art = _chapter.GetUnlockShowcaseSprite();
                if (art != null) heroArtImage.sprite = art;
            }
            if (themeTitleText != null)
            {
                themeTitleText.text = _chapter.GetLocalizedThemeName();
                LocalizationManager.Instance?.ApplyFontAndMaterial(themeTitleText);
            }
        }

        private static Color GetDimOverlayColor(ThemeDefinition theme)
        {
            if (theme == null || theme.isDefaultTheme) return new Color32(5, 7, 20, 224);
            return theme.themeId switch
            {
                "tet" => new Color32(32, 9, 12, 224),
                "christmas" => new Color32(12, 29, 34, 224),
                "halloween" => new Color32(21, 11, 35, 224),
                _ => new Color32(5, 7, 20, 224)
            };
        }

        private void StartIdleCelebrationFx()
        {
            KillIdleCelebrationFx();
            if (backGlowImage != null)
            {
                var rt = backGlowImage.rectTransform;
                rt.DOScale(rt.localScale.x * 1.06f, 1.3f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }
            if (sparkleTr != null)
            {
                sparkleTr.localScale = Vector3.one * 0.88f;
                sparkleTr.DOScale(1.12f, 0.9f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }
            if (sparkleBl != null)
            {
                sparkleBl.localScale = Vector3.one * 1.08f;
                sparkleBl.DOScale(0.84f, 1.05f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }
        }

        private void KillIdleCelebrationFx()
        {
            if (backGlowImage != null) backGlowImage.rectTransform.DOKill();
            if (sparkleTr != null) sparkleTr.DOKill();
            if (sparkleBl != null) sparkleBl.DOKill();
        }

        private void OnClaimClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
            _openCollectionOnClose = false;
            Close();
        }

        private void OnCloseBtnClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            _openCollectionOnClose = false;
            Close();
        }

        private void OnGoToCollectionClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            _openCollectionOnClose = true;
            Close();
        }
    }
}
