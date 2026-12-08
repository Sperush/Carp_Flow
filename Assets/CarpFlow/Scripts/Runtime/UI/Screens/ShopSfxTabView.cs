using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Dragon Market — SFX &amp; BGM Tab (Figma 09d / 26).
    /// Renders Daily 1-Level Free Trial + scrollable 3-column grid of all 15 Core Sound Packs from <see cref="SoundPackCatalog"/>.
    /// </summary>
    public class ShopSfxTabView : MonoBehaviour
    {
        [Header("Daily Trial Card")]
        [SerializeField] private TMP_Text dailyTrialHeaderText;
        [SerializeField] private Image dailyTrialCardBg;
        [SerializeField] private Image dailyTrialIconBox;
        [SerializeField] private Image dailyTrialIcon;
        [SerializeField] private TMP_Text dailyTrialTitleText;
        [SerializeField] private TMP_Text dailyTrialSubText;
        [SerializeField] private Button dailyTrialPreviewButton;
        [SerializeField] private Button dailyTrialWatchAdButton;
        [SerializeField] private Image dailyTrialWatchAdBg;
        [SerializeField] private TMP_Text dailyTrialWatchAdLabel;

        [Header("Core Packs Grid")]
        [SerializeField] private TMP_Text packsHeaderText;
        [SerializeField] private Image counterPillBg;
        [SerializeField] private TMP_Text counterText;
        [SerializeField] private RectTransform gridViewport;
        [SerializeField] private GridLayoutGroup sfxGrid;
        [SerializeField] private GameObject cardTemplate;
        [SerializeField] private TMP_Text footerHintText;

        [Header("Button & Figma V4 Sprites")]
        [SerializeField] private Sprite btnGreenSprite;
        [SerializeField] private Sprite btnBlueSprite;
        [SerializeField] private Sprite btnGoldSprite;
        [SerializeField] private Sprite trialCardSprite;
        [SerializeField] private Sprite iconBoxSprite;
        [SerializeField] private Sprite playCircleSprite;
        [SerializeField] private Sprite counterPillSprite;
        [SerializeField] private Sprite cardEquippedSprite;
        [SerializeField] private Sprite cardDefaultSprite;
        [SerializeField] private Sprite tagRedSprite;
        [SerializeField] private Sprite tagGreenSprite;
        [SerializeField] private Sprite tagPurpleSprite;
        [SerializeField] private Sprite checkIconSprite;

        private readonly List<SoundPackDefinition> _corePacks = new();
        private readonly List<GameObject> _pool = new();

        private void Awake()
        {
            if (cardTemplate != null) cardTemplate.SetActive(false);
            if (dailyTrialPreviewButton != null) dailyTrialPreviewButton.onClick.AddListener(OnDailyTrialPreviewClicked);
            if (dailyTrialWatchAdButton != null) dailyTrialWatchAdButton.onClick.AddListener(OnDailyTrialWatchAdClicked);
        }

        private void OnEnable()
        {
            EventBus<CosmeticCollectionChangedEvent>.Subscribe(OnCosmeticChanged);
            EventBus<SoundPackChangedEvent>.Subscribe(OnSoundPackChanged);
            EventBus<GemsChangedEvent>.Subscribe(OnGemsChanged);
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            UpdateGridDimensions();
            Refresh();
        }

        private void OnDisable()
        {
            EventBus<CosmeticCollectionChangedEvent>.Unsubscribe(OnCosmeticChanged);
            EventBus<SoundPackChangedEvent>.Unsubscribe(OnSoundPackChanged);
            EventBus<GemsChangedEvent>.Unsubscribe(OnGemsChanged);
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnRectTransformDimensionsChange() => UpdateGridDimensions();
        private void OnCosmeticChanged(CosmeticCollectionChangedEvent _) => Refresh();
        private void OnSoundPackChanged(SoundPackChangedEvent _) => Refresh();
        private void OnGemsChanged(GemsChangedEvent _) => Refresh();
        private void OnThemeChanged(ThemeChangedEvent _) => Refresh();
        private void OnLanguageChanged(string _) => Refresh();

        private void UpdateGridDimensions()
        {
            if (sfxGrid == null) return;
            var targetRt = gridViewport != null ? gridViewport : sfxGrid.transform as RectTransform;
            V4ThemePaletteHelper.ApplyGridCellWidth(sfxGrid, targetRt, 3, 18f, 18f, 0, 355f);
        }

        public void Refresh()
        {
            UpdateGridDimensions();
            var cos = Services.Get<ChapterCosmeticService>();
            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            if (cos == null) return;

            if (dailyTrialHeaderText != null)
            {
                LocalizationManager.SetText(dailyTrialHeaderText, "ui.shop_sfx.daily_trial_header", "DAILY TRIAL");
                dailyTrialHeaderText.color = V4ThemePaletteHelper.GetSectionHeaderColor(theme);
            }
            V4ThemePaletteHelper.ApplyThemedSprite(dailyTrialCardBg, theme, "v4_meta_sfx_trial_card", trialCardSprite);
            V4ThemePaletteHelper.ApplyThemedSprite(dailyTrialIconBox, theme, "v4_meta_sfx_icon_box", iconBoxSprite);
            if (dailyTrialPreviewButton != null)
            {
                V4ThemePaletteHelper.ApplyThemedSprite(dailyTrialPreviewButton.image, theme, "v4_meta_btn_play_circle", playCircleSprite, slicedFit: false);
            }
            if (packsHeaderText != null)
            {
                LocalizationManager.SetText(packsHeaderText, "ui.shop_sfx.packs_header", "BGM + SFX PACKS");
                packsHeaderText.color = V4ThemePaletteHelper.GetSectionHeaderColor(theme);
            }
            V4ThemePaletteHelper.ApplyThemedSprite(counterPillBg, theme, "v4_meta_counter_pill", counterPillSprite);

            var counts = cos.GetSoundPackCounts();
            if (counterText != null) counterText.text = $"{counts.unlockedCore} / {counts.totalCore}";
            if (footerHintText != null)
            {
                LocalizationManager.SetText(footerHintText, "ui.shop_sfx.footer_hint", "3 Festive Packs in Chapter Bundles");
                footerHintText.color = V4ThemePaletteHelper.GetFooterMutedColor(theme);
            }

            Sprite greenSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_green", btnGreenSprite);
            Sprite blueSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_blue", btnBlueSprite);
            Sprite goldSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_gold", btnGoldSprite);

            // Daily Trial Card
            var trialPack = cos.GetDailyTrialTargetPack();
            int adsLeft = cos.SoundTrialAdsLeft;
            int adsMax = cos.Config != null ? cos.Config.dailySoundTrialAdsPerDay : 3;
            if (dailyTrialIcon != null && trialPack?.previewIcon != null) dailyTrialIcon.sprite = trialPack.previewIcon;
            if (dailyTrialPreviewButton != null) dailyTrialPreviewButton.interactable = trialPack != null;

            if (trialPack == null)
            {
                if (dailyTrialTitleText != null)
                    LocalizationManager.SetText(dailyTrialTitleText, "ui.shop_sfx.all_owned", "All Packs Owned");
                if (dailyTrialSubText != null)
                {
                    LocalizationManager.SetText(dailyTrialSubText, "ui.shop_sfx.all_owned_sub", "Every shop sound pack unlocked");
                    dailyTrialSubText.color = V4ThemePaletteHelper.GetSecondaryTextColor(theme);
                }
                if (dailyTrialWatchAdButton != null) dailyTrialWatchAdButton.interactable = false;
                V4ThemePaletteHelper.ApplyThemedSprite(dailyTrialWatchAdBg, theme, "v4_meta_pillbtn_green", greenSpr);
                LocalizationManager.SetText(dailyTrialWatchAdLabel, "ui.cosmetic.owned", "OWNED");
            }
            else
            {
                if (dailyTrialTitleText != null)
                {
                    dailyTrialTitleText.text = trialPack.GetLocalizedCardName();
                    LocalizationManager.Instance?.ApplyFontAndMaterial(dailyTrialTitleText);
                }
                if (dailyTrialSubText != null)
                {
                    LocalizationManager.SetText(dailyTrialSubText, "ui.shop_sfx.trial_sub_fmt", $"Free for 1 Level - {adsLeft}/{adsMax} Ads", adsLeft, adsMax);
                    dailyTrialSubText.color = V4ThemePaletteHelper.GetSecondaryTextColor(theme);
                }
                if (dailyTrialWatchAdButton != null) dailyTrialWatchAdButton.interactable = adsLeft > 0;
                V4ThemePaletteHelper.ApplyThemedSprite(dailyTrialWatchAdBg, theme, "v4_meta_pillbtn_green", greenSpr);
                LocalizationManager.SetText(dailyTrialWatchAdLabel, "ui.shop.watch_ad", "WATCH AD");
            }

            // Core 15 Packs Grid
            cos.GetCorePacks(_corePacks);
            if (sfxGrid == null || cardTemplate == null) return;

            while (_pool.Count < _corePacks.Count)
            {
                var go = Instantiate(cardTemplate, sfxGrid.transform);
                go.name = $"SfxShopCard_{_pool.Count}";
                _pool.Add(go);
            }

            for (int i = 0; i < _pool.Count; i++)
            {
                var go = _pool[i];
                if (i >= _corePacks.Count || _corePacks[i] == null)
                {
                    go.SetActive(false);
                    continue;
                }
                go.SetActive(true);
                BindCard(go.transform, _corePacks[i], cos, theme, greenSpr, blueSpr, goldSpr);
            }
        }

        private void BindCard(
            Transform t,
            SoundPackDefinition pack,
            ChapterCosmeticService cos,
            ThemeDefinition theme,
            Sprite greenSpr,
            Sprite blueSpr,
            Sprite goldSpr)
        {
            var state = cos.GetSoundPackState(pack);
            bool isEquipped = state == SoundPackOwnershipState.Equipped || state == SoundPackOwnershipState.TrialActive;

            var bg = t.GetComponent<Image>();
            V4ThemePaletteHelper.ApplyThemedSprite(
                bg,
                theme,
                isEquipped ? "v4_meta_card_equipped" : "v4_meta_card_default",
                isEquipped ? cardEquippedSprite : cardDefaultSprite);

            var tagObj = t.Find("TagPill")?.gameObject;
            var tagBg = tagObj != null ? tagObj.GetComponent<Image>() : null;
            var tagTxt = t.Find("TagPill/Label")?.GetComponent<TMP_Text>();
            bool hasTag = !string.IsNullOrEmpty(pack.shopBadgeTag);
            if (tagObj != null) tagObj.SetActive(hasTag);
            if (hasTag)
            {
                string tagU = pack.shopBadgeTag.Trim().ToUpperInvariant();
                string tagKey = "v4_meta_sfx_tag_purple";
                Sprite tagFallback = tagPurpleSprite;
                if (tagU == "HOT" || tagU == "EPIC")
                {
                    tagKey = "v4_meta_sfx_tag_red";
                    tagFallback = tagRedSprite;
                }
                else if (tagU == "NEW" || tagU == "ZEN" || tagU == "FUN")
                {
                    tagKey = "v4_meta_sfx_tag_green";
                    tagFallback = tagGreenSprite;
                }
                V4ThemePaletteHelper.ApplyThemedSprite(tagBg, theme, tagKey, tagFallback);
                if (tagTxt != null)
                {
                    tagTxt.text = pack.GetLocalizedBadgeTag();
                    LocalizationManager.Instance?.ApplyFontAndMaterial(tagTxt);
                }
            }

            var previewBtn = t.Find("PreviewBtn")?.GetComponent<Button>();
            if (previewBtn != null)
            {
                V4ThemePaletteHelper.ApplyThemedSprite(previewBtn.image, theme, "v4_meta_btn_play_circle", playCircleSprite, slicedFit: false);
                previewBtn.onClick.RemoveAllListeners();
                string capturedId = pack.packId;
                previewBtn.onClick.AddListener(() => cos.PreviewSoundPack(capturedId));
            }

            var iconImg = t.Find("Icon")?.GetComponent<Image>();
            if (iconImg != null && pack.previewIcon != null) iconImg.sprite = pack.previewIcon;

            var titleTxt = t.Find("Title")?.GetComponent<TMP_Text>();
            if (titleTxt != null)
            {
                titleTxt.text = pack.GetLocalizedCardName();
                LocalizationManager.Instance?.ApplyFontAndMaterial(titleTxt);
            }

            var subTxt = t.Find("Subtitle")?.GetComponent<TMP_Text>();
            if (subTxt != null)
            {
                subTxt.text = pack.GetLocalizedSubtitle();
                subTxt.color = V4ThemePaletteHelper.GetMutedTextColor(theme);
                LocalizationManager.Instance?.ApplyFontAndMaterial(subTxt);
            }

            var ctaBtn = t.Find("ActionBtn")?.GetComponent<Button>();
            var ctaBg = t.Find("ActionBtn")?.GetComponent<Image>();
            var contentRowRt = t.Find("ActionBtn/ContentRow") as RectTransform;
            var ctaTxt = (t.Find("ActionBtn/ContentRow/Label") ?? t.Find("ActionBtn/Label"))?.GetComponent<TMP_Text>();
            var checkIcon = (t.Find("ActionBtn/ContentRow/CheckIcon") ?? t.Find("ActionBtn/CheckIcon"))?.GetComponent<Image>();
            if (checkIcon != null)
            {
                Sprite chk = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_icon_check_sm", checkIconSprite);
                if (chk != null) checkIcon.sprite = chk;
                checkIcon.gameObject.SetActive(isEquipped);
            }

            if (ctaBtn != null) ctaBtn.onClick.RemoveAllListeners();

            if (isEquipped)
            {
                if (ctaBtn != null) ctaBtn.interactable = false;
                V4ThemePaletteHelper.ApplyThemedSprite(ctaBg, theme, "v4_meta_pillbtn_green", greenSpr);
                if (ctaTxt != null)
                {
                    if (state == SoundPackOwnershipState.TrialActive)
                        LocalizationManager.SetText(ctaTxt, "ui.cosmetic.trial", "TRIAL");
                    else
                        LocalizationManager.SetText(ctaTxt, "ui.cosmetic.equipped", "EQUIPPED");
                    ctaTxt.color = Color.white;
                }
            }
            else if (state == SoundPackOwnershipState.Owned)
            {
                if (ctaBtn != null)
                {
                    ctaBtn.interactable = true;
                    string capturedId = pack.packId;
                    ctaBtn.onClick.AddListener(() => { cos.TryEquipSoundPack(capturedId); Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP); });
                }
                V4ThemePaletteHelper.ApplyThemedSprite(ctaBg, theme, "v4_meta_pillbtn_blue", blueSpr);
                if (ctaTxt != null)
                {
                    LocalizationManager.SetText(ctaTxt, "ui.cosmetic.equip", "EQUIP");
                    ctaTxt.color = Color.white;
                }
            }
            else
            {
                if (ctaBtn != null)
                {
                    ctaBtn.interactable = true;
                    string capturedId = pack.packId;
                    ctaBtn.onClick.AddListener(() => OnBuyPack(capturedId));
                }
                V4ThemePaletteHelper.ApplyThemedSprite(ctaBg, theme, "v4_meta_pillbtn_gold", goldSpr);
                if (ctaTxt != null)
                {
                    LocalizationManager.SetText(ctaTxt, "ui.shop.gems_amount_fmt", $"{pack.gemPrice} Gems", pack.gemPrice);
                    ctaTxt.color = Color.white;
                }
            }

            if (ctaTxt != null)
            {
                ctaTxt.alignment = TextAlignmentOptions.Center;
                ctaTxt.verticalAlignment = VerticalAlignmentOptions.Middle;
                ctaTxt.margin = Vector4.zero;
            }
            if (contentRowRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRowRt);
            }
        }

        private void OnBuyPack(string packId)
        {
            var cos = Services.Get<ChapterCosmeticService>();
            if (cos != null && cos.TryBuySoundPackWithGems(packId))
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_SHOP_PURCHASE);
                var p = cos.SoundCatalog?.Get(packId);
                Toast.Show("ui.cosmetic.equipped_fmt", p != null ? p.GetLocalizedFullName() : packId);
                Refresh();
            }
            else
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                Toast.Show("Not enough gems!");
            }
        }

        private void OnDailyTrialPreviewClicked()
        {
            var cos = Services.Get<ChapterCosmeticService>();
            var trialPack = cos?.GetDailyTrialTargetPack();
            if (trialPack != null) cos.PreviewSoundPack(trialPack.packId);
        }

        private void OnDailyTrialWatchAdClicked()
        {
            var cos = Services.Get<ChapterCosmeticService>();
            var trialPack = cos?.GetDailyTrialTargetPack();
            if (cos == null || trialPack == null || cos.SoundTrialAdsLeft <= 0)
            {
                Toast.Show("ui.shop_sfx.no_trials");
                return;
            }

            var ads = Services.Get<AdService>();
            if (ads == null)
            {
                if (cos.TryStartOneLevelSoundTrial(trialPack.packId))
                {
                    Toast.Show("ui.shop_sfx.trial_active_fmt", trialPack.GetLocalizedFullName());
                    Refresh();
                }
                return;
            }

            ads.ShowRewarded(Placements.SoundDailyTrial, () =>
            {
                if (cos.TryStartOneLevelSoundTrial(trialPack.packId))
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
                    Toast.Show("ui.shop_sfx.trial_active_fmt", trialPack.GetLocalizedFullName());
                    Refresh();
                }
            });
        }
    }
}
