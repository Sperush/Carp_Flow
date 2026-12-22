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
    /// Collection — SFX Tab (Figma 09g / 29).
    /// Responsive 5-col grid for 15 Core Sound Packs + vertical FOMO cards for 3 Chapter-Exclusive 24h Festive Packs.
    /// </summary>
    public class CollectionSfxTabView : MonoBehaviour
    {
        [Header("Core Section")]
        [SerializeField] private TMP_Text coreHeaderText;
        [SerializeField] private Button shopShortcutButton;
        [SerializeField] private RectTransform coreViewport;
        [SerializeField] private GridLayoutGroup coreGrid;
        [SerializeField] private GameObject coreTileTemplate;

        [Header("Chapter Exclusive Section")]
        [SerializeField] private TMP_Text exclusiveHeaderText;
        [SerializeField] private Image exclusiveBadgeBg;
        [SerializeField] private Transform exclusiveListRoot;
        [SerializeField] private GameObject exclusiveCardTemplate;
        [SerializeField] private TMP_Text footerNoteText;

        [Header("Figma V4 Tile & Exclusive Card Sprites")]
        [SerializeField] private Sprite tileUsedSprite;
        [SerializeField] private Sprite tileOwnedSprite;
        [SerializeField] private Sprite tileLockedSprite;
        [SerializeField] private Sprite pillUsedSprite;
        [SerializeField] private Sprite pillEquipSprite;
        [SerializeField] private Sprite pillPriceSprite;
        [SerializeField] private Sprite badge24hSprite;
        [SerializeField] private Sprite exclCardCh2Sprite;
        [SerializeField] private Sprite exclCardCh3Sprite;
        [SerializeField] private Sprite exclCardCh4Sprite;
        [SerializeField] private Sprite exclIconBgCh2Sprite;
        [SerializeField] private Sprite exclIconBgCh3Sprite;
        [SerializeField] private Sprite exclIconBgCh4Sprite;
        [SerializeField] private Sprite pillMissedSprite;
        [SerializeField] private Sprite pillChapterSprite;
        [SerializeField] private Sprite playCircleSprite;
        [SerializeField] private Sprite checkIconSprite;
        [SerializeField] private Sprite lockIconSprite;

        private readonly List<SoundPackDefinition> _corePacks = new();
        private readonly List<SoundPackDefinition> _exclPacks = new();
        private readonly List<GameObject> _corePool = new();
        private readonly List<GameObject> _exclPool = new();

        private void Awake()
        {
            if (coreTileTemplate != null) coreTileTemplate.SetActive(false);
            if (exclusiveCardTemplate != null) exclusiveCardTemplate.SetActive(false);
            if (shopShortcutButton != null) shopShortcutButton.onClick.AddListener(OnShopShortcutClicked);
        }

        private void OnEnable()
        {
            EventBus<CosmeticCollectionChangedEvent>.Subscribe(OnCosmeticChanged);
            EventBus<SoundPackChangedEvent>.Subscribe(OnSoundChanged);
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            UpdateGridDimensions();
            Refresh();
        }

        private void OnDisable()
        {
            EventBus<CosmeticCollectionChangedEvent>.Unsubscribe(OnCosmeticChanged);
            EventBus<SoundPackChangedEvent>.Unsubscribe(OnSoundChanged);
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnRectTransformDimensionsChange() => UpdateGridDimensions();
        private void OnCosmeticChanged(CosmeticCollectionChangedEvent _) => Refresh();
        private void OnSoundChanged(SoundPackChangedEvent _) => Refresh();
        private void OnThemeChanged(ThemeChangedEvent _) => Refresh();
        private void OnLanguageChanged(string _) => Refresh();

        private void UpdateGridDimensions()
        {
            if (coreGrid == null) return;
            var targetRt = coreViewport != null ? coreViewport : coreGrid.transform as RectTransform;
            V4ThemePaletteHelper.ApplyGridCellWidth(coreGrid, targetRt, 5, 14f, 16f, 0, 170f);
        }

        public void Refresh()
        {
            UpdateGridDimensions();
            var cos = Services.Get<ChapterCosmeticService>();
            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            if (cos == null) return;

            Color goldCol = V4ThemePaletteHelper.GetGoldHeaderColor(theme);
            var counts = cos.GetSoundPackCounts();
            if (coreHeaderText != null)
            {
                LocalizationManager.SetText(coreHeaderText, "ui.col_sfx.core_header_fmt", $"CORE PACKS ({counts.unlockedCore} / {counts.totalCore})", counts.unlockedCore, counts.totalCore);
                coreHeaderText.color = V4ThemePaletteHelper.GetSectionHeaderColor(theme);
            }
            if (shopShortcutButton != null && shopShortcutButton.targetGraphic is TMP_Text shopTxt)
            {
                LocalizationManager.SetText(shopTxt, "ui.col_sfx.shop_link", "Shop →");
                shopTxt.color = goldCol;
            }
            if (exclusiveHeaderText != null)
            {
                LocalizationManager.SetText(exclusiveHeaderText, "ui.col_sfx.excl_header_fmt", $"CHAPTER EXCLUSIVE ({counts.unlockedExclusive} / {counts.totalExclusive})", counts.unlockedExclusive, counts.totalExclusive);
                exclusiveHeaderText.color = goldCol;
            }
            V4ThemePaletteHelper.ApplyThemedSprite(exclusiveBadgeBg, theme, "v4_meta_badge_24h", badge24hSprite);
            if (exclusiveBadgeBg != null)
            {
                var badge24hTxt = exclusiveBadgeBg.transform.Find("Label")?.GetComponent<TMP_Text>();
                LocalizationManager.SetText(badge24hTxt, "ui.col_sfx.badge_24h", "24H BUNDLE");
            }
            if (footerNoteText != null)
            {
                LocalizationManager.SetText(footerNoteText, "ui.col_sfx.footer_note", "EXCLUSIVE SFX - Never sold in Shop");
                footerNoteText.color = goldCol;
            }

            // 15 Core Packs Grid
            cos.GetCorePacks(_corePacks);
            if (coreGrid != null && coreTileTemplate != null)
            {
                while (_corePool.Count < _corePacks.Count)
                {
                    var go = Instantiate(coreTileTemplate, coreGrid.transform);
                    go.name = $"CoreTile_{_corePool.Count}";
                    _corePool.Add(go);
                }

                for (int i = 0; i < _corePool.Count; i++)
                {
                    var go = _corePool[i];
                    if (i >= _corePacks.Count || _corePacks[i] == null)
                    {
                        go.SetActive(false);
                        continue;
                    }
                    go.SetActive(true);
                    BindCoreTile(go.transform, _corePacks[i], cos, theme);
                }
            }

            // 3 Chapter Exclusive Cards — sorted ascending Ch.2 -> Ch.3 -> Ch.4
            cos.GetChapterExclusivePacks(_exclPacks);
            _exclPacks.Sort((a, b) =>
            {
                int ca = a != null ? a.exclusiveChapterNumber : 99;
                int cb = b != null ? b.exclusiveChapterNumber : 99;
                return ca.CompareTo(cb);
            });

            if (exclusiveListRoot != null && exclusiveCardTemplate != null)
            {
                while (_exclPool.Count < _exclPacks.Count)
                {
                    var go = Instantiate(exclusiveCardTemplate, exclusiveListRoot);
                    go.name = $"ExclusiveCard_{_exclPool.Count}";
                    _exclPool.Add(go);
                }

                for (int i = 0; i < _exclPool.Count; i++)
                {
                    var go = _exclPool[i];
                    if (i >= _exclPacks.Count || _exclPacks[i] == null)
                    {
                        go.SetActive(false);
                        continue;
                    }
                    go.SetActive(true);
                    BindExclusiveCard(go.transform, _exclPacks[i], cos, theme);
                }
            }
        }

        private void BindCoreTile(Transform t, SoundPackDefinition pack, ChapterCosmeticService cos, ThemeDefinition theme)
        {
            var state = cos.GetSoundPackState(pack);
            bool equipped = state == SoundPackOwnershipState.Equipped || state == SoundPackOwnershipState.TrialActive;
            bool owned = equipped || state == SoundPackOwnershipState.Owned;

            var bg = t.GetComponent<Image>();
            V4ThemePaletteHelper.ApplyThemedSprite(
                bg,
                theme,
                equipped ? "v4_meta_sfx_tile_used" : (owned ? "v4_meta_sfx_tile_owned" : "v4_meta_sfx_tile_locked"),
                equipped ? tileUsedSprite : (owned ? tileOwnedSprite : tileLockedSprite));

            var iconImg = t.Find("Icon")?.GetComponent<Image>();
            if (iconImg != null && pack.previewIcon != null)
            {
                iconImg.sprite = pack.previewIcon;
                iconImg.color = owned ? Color.white : new Color(1f, 1f, 1f, 0.72f);
            }

            var titleTxt = t.Find("Title")?.GetComponent<TMP_Text>();
            if (titleTxt != null)
            {
                titleTxt.text = pack.GetLocalizedCollectionName();
                LocalizationManager.Instance?.ApplyFontAndMaterial(titleTxt);
                titleTxt.color = owned ? Color.white : V4ThemePaletteHelper.GetMutedTextColor(theme);
            }

            var pillBg = t.Find("StatusPill")?.GetComponent<Image>();
            var pillTxt = (t.Find("StatusPill/Label") ?? t.Find("Status"))?.GetComponent<TMP_Text>();
            var chkImg = t.Find("StatusPill/CheckIcon")?.GetComponent<Image>();
            if (chkImg != null)
            {
                Sprite chk = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_icon_check_sm", checkIconSprite);
                if (chk != null) chkImg.sprite = chk;
                chkImg.gameObject.SetActive(equipped);
            }

            if (equipped)
            {
                V4ThemePaletteHelper.ApplyThemedSprite(pillBg, theme, "v4_meta_sfx_used_pill", pillUsedSprite);
                if (pillTxt != null)
                {
                    if (state == SoundPackOwnershipState.TrialActive)
                        LocalizationManager.SetText(pillTxt, "ui.cosmetic.trial", "TRIAL");
                    else
                        LocalizationManager.SetText(pillTxt, "ui.cosmetic.used", "USED");
                    pillTxt.color = Color.white;
                }
            }
            else if (owned)
            {
                V4ThemePaletteHelper.ApplyThemedSprite(pillBg, theme, "v4_meta_sfx_equip_pill", pillEquipSprite);
                if (pillTxt != null)
                {
                    LocalizationManager.SetText(pillTxt, "ui.cosmetic.equip", "EQUIP");
                    pillTxt.color = Color.white;
                }
            }
            else
            {
                V4ThemePaletteHelper.ApplyThemedSprite(pillBg, theme, "v4_meta_sfx_price_pill", pillPriceSprite);
                if (pillTxt != null)
                {
                    pillTxt.text = $"{pack.gemPrice}";
                    pillTxt.color = new Color32(255, 221, 86, 255);
                }
            }

            var btn = t.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveAllListeners();
                string capturedId = pack.packId;
                btn.onClick.AddListener(() =>
                {
                    cos.PreviewSoundPack(capturedId);
                    if (owned)
                    {
                        cos.TryEquipSoundPack(capturedId);
                    }
                    else
                    {
                        GetComponentInParent<HomeScreen>(true)?.OpenShopTab(ShopTabId.Sfx);
                    }
                });
            }
        }

        private void BindExclusiveCard(Transform t, SoundPackDefinition pack, ChapterCosmeticService cos, ThemeDefinition theme)
        {
            var ch = cos.Config?.GetBySoundPackId(pack.packId);
            int chNum = ch != null ? ch.chapterNumber : Mathf.Clamp(pack.exclusiveChapterNumber, 2, 4);

            string cardKey = chNum == 3 ? "v4_meta_sfx_excl_ch3" : (chNum == 4 ? "v4_meta_sfx_excl_ch4" : "v4_meta_sfx_excl_ch2");
            Sprite cardFb = chNum == 3 ? exclCardCh3Sprite : (chNum == 4 ? exclCardCh4Sprite : exclCardCh2Sprite);
            V4ThemePaletteHelper.ApplyThemedSprite(t.GetComponent<Image>(), theme, cardKey, cardFb);

            string iconKey = chNum == 3 ? "v4_meta_sfx_excl_icon_ch3" : (chNum == 4 ? "v4_meta_sfx_excl_icon_ch4" : "v4_meta_sfx_excl_icon_ch2");
            Sprite iconFb = chNum == 3 ? exclIconBgCh3Sprite : (chNum == 4 ? exclIconBgCh4Sprite : exclIconBgCh2Sprite);
            var iconBox = t.Find("IconBox")?.GetComponent<Image>();
            V4ThemePaletteHelper.ApplyThemedSprite(iconBox, theme, iconKey, iconFb, slicedFit: false);

            var iconImg = (t.Find("IconBox/Icon") ?? t.Find("Icon"))?.GetComponent<Image>();
            if (iconImg != null && pack.previewIcon != null) iconImg.sprite = pack.previewIcon;

            var titleTxt = t.Find("Title")?.GetComponent<TMP_Text>();
            if (titleTxt != null)
            {
                var trt = titleTxt.rectTransform;
                trt.anchorMin = new Vector2(0f, 0.5f);
                trt.anchorMax = new Vector2(1f, 0.5f);
                trt.pivot = new Vector2(0.5f, 0.5f);
                trt.anchoredPosition = new Vector2(32f, 57f);
                trt.sizeDelta = new Vector2(-296f, 38f);
                titleTxt.enableAutoSizing = true;
                titleTxt.fontSizeMin = 20f;
                titleTxt.fontSizeMax = 27f;
                titleTxt.textWrappingMode = TextWrappingModes.NoWrap;
                titleTxt.overflowMode = TextOverflowModes.Ellipsis;
                titleTxt.text = pack.GetLocalizedCardName();
                LocalizationManager.Instance?.ApplyFontAndMaterial(titleTxt);
            }

            var subTxt = t.Find("Subtitle")?.GetComponent<TMP_Text>();
            if (subTxt != null)
            {
                var srt = subTxt.rectTransform;
                srt.anchorMin = new Vector2(0f, 0.5f);
                srt.anchorMax = new Vector2(1f, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.anchoredPosition = new Vector2(32f, -57f);
                srt.sizeDelta = new Vector2(-296f, 36f);
                subTxt.enableAutoSizing = true;
                subTxt.fontSizeMin = 16f;
                subTxt.fontSizeMax = 24f;
                subTxt.textWrappingMode = TextWrappingModes.NoWrap;
                subTxt.overflowMode = TextOverflowModes.Ellipsis;
                subTxt.text = pack.GetLocalizedSubtitle();
                LocalizationManager.Instance?.ApplyFontAndMaterial(subTxt);
                subTxt.color = V4ThemePaletteHelper.GetMutedTextColor(theme);
            }

            var badgeBg = t.Find("StatusPill")?.GetComponent<Image>();
            var badgeTxt = t.Find("StatusPill/Label")?.GetComponent<TMP_Text>();
            var badgeLock = t.Find("StatusPill/LockIcon")?.GetComponent<Image>();
            var state = cos.GetSoundPackState(pack);

            if (badgeBg != null)
            {
                var prt = badgeBg.rectTransform;
                prt.anchorMin = new Vector2(0f, 0.5f);
                prt.anchorMax = new Vector2(0f, 0.5f);
                prt.pivot = new Vector2(0f, 0.5f);
                prt.anchoredPosition = new Vector2(180f, 0f);
                prt.sizeDelta = new Vector2(236f, 52f);
            }

            if (badgeLock != null)
            {
                if (lockIconSprite != null) badgeLock.sprite = lockIconSprite;
                badgeLock.gameObject.SetActive(state == SoundPackOwnershipState.ExclusiveMissed);
            }

            if (badgeBg != null && badgeTxt != null)
            {
                var lblRt = badgeTxt.rectTransform;
                lblRt.anchorMin = Vector2.zero;
                lblRt.anchorMax = Vector2.one;
                lblRt.pivot = new Vector2(0.5f, 0.5f);

                if (state == SoundPackOwnershipState.Equipped)
                {
                    V4ThemePaletteHelper.ApplyThemedSprite(badgeBg, theme, "v4_meta_pillbtn_green", pillUsedSprite);
                    lblRt.offsetMin = new Vector2(12f, 7f);
                    lblRt.offsetMax = new Vector2(-12f, -3f);
                    LocalizationManager.SetText(badgeTxt, "ui.cosmetic.equipped", "EQUIPPED");
                    badgeTxt.color = Color.white;
                }
                else if (state == SoundPackOwnershipState.TrialActive)
                {
                    bool isActive = string.Equals(Services.Get<IFeedbackService>()?.ActiveSoundPackId, pack.packId, System.StringComparison.OrdinalIgnoreCase);
                    if (isActive)
                    {
                        V4ThemePaletteHelper.ApplyThemedSprite(badgeBg, theme, "v4_meta_pillbtn_green", pillUsedSprite);
                        LocalizationManager.SetText(badgeTxt, "ui.cosmetic.trial", "TRIAL");
                    }
                    else
                    {
                        V4ThemePaletteHelper.ApplyThemedSprite(badgeBg, theme, "v4_meta_pillbtn_blue", pillEquipSprite);
                        LocalizationManager.SetText(badgeTxt, "ui.cosmetic.equip", "EQUIP");
                    }
                    lblRt.offsetMin = new Vector2(12f, 7f);
                    lblRt.offsetMax = new Vector2(-12f, -3f);
                    badgeTxt.color = Color.white;
                }
                else if (state == SoundPackOwnershipState.Owned)
                {
                    V4ThemePaletteHelper.ApplyThemedSprite(badgeBg, theme, "v4_meta_pillbtn_blue", pillEquipSprite);
                    lblRt.offsetMin = new Vector2(12f, 7f);
                    lblRt.offsetMax = new Vector2(-12f, -3f);
                    LocalizationManager.SetText(badgeTxt, "ui.cosmetic.equip", "EQUIP");
                    badgeTxt.color = Color.white;
                }
                else if (state == SoundPackOwnershipState.ExclusiveMissed)
                {
                    V4ThemePaletteHelper.ApplyThemedSprite(badgeBg, theme, "v4_meta_pill_missed", pillMissedSprite);
                    lblRt.offsetMin = new Vector2(40f, 2f);
                    lblRt.offsetMax = new Vector2(-10f, -2f);
                    LocalizationManager.SetText(badgeTxt, "ui.cosmetic.missed", "Missed");
                    badgeTxt.color = new Color32(255, 224, 232, 255);
                }
                else
                {
                    int lv = ch != null ? ch.clearLevel : 30;
                    V4ThemePaletteHelper.ApplyThemedSprite(badgeBg, theme, "v4_meta_pill_chapter", pillChapterSprite);
                    lblRt.offsetMin = new Vector2(12f, 2f);
                    lblRt.offsetMax = new Vector2(-12f, -2f);
                    LocalizationManager.SetText(badgeTxt, "ui.col_sfx.ch_lv_fmt", $"Chapter {chNum} - Lv.{lv}", chNum, lv);
                    badgeTxt.color = new Color32(214, 240, 255, 255);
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

            var cardBtn = t.GetComponent<Button>();
            if (cardBtn != null)
            {
                cardBtn.onClick.RemoveAllListeners();
                string capturedId = pack.packId;
                cardBtn.onClick.AddListener(() =>
                {
                    cos.PreviewSoundPack(capturedId);
                    if (state == SoundPackOwnershipState.Owned || state == SoundPackOwnershipState.TrialActive)
                    {
                        cos.TryEquipSoundPack(capturedId);
                    }
                    else if (cos.GetActiveOfferForSoundPack(capturedId) is { } activeSfxOffer)
                    {
                        var router = Services.Get<UIRouter>();
                        router?.Get<ChapterClearPopup>()?.Setup(activeSfxOffer.chapterNumber);
                        router?.Show<ChapterClearPopup>();
                    }
                });
            }
        }

        private void OnShopShortcutClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            GetComponentInParent<HomeScreen>(true)?.OpenShopTab(ShopTabId.Sfx);
        }
    }
}
