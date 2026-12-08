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
    /// Dragon Market — Koi Food Tab (Figma 13b / 31).
    /// Data-driven from <see cref="KoiFoodConfig"/> with responsive 2-column grid and themeable cards.
    /// </summary>
    public class ShopFoodTabView : MonoBehaviour
    {
        [Header("Bag Summary Strip")]
        [SerializeField] private Image bagStripBg;
        [SerializeField] private TMP_Text bagCountText;
        [SerializeField] private TMP_Text bagSubtitleText;
        [SerializeField] private Button feedModeShortcutButton;
        [SerializeField] private Image feedModeShortcutBg;

        [Header("Daily Free Card")]
        [SerializeField] private TMP_Text dailyHeaderText;
        [SerializeField] private Image dailyCounterPillBg;
        [SerializeField] private TMP_Text dailyCounterText;
        [SerializeField] private Image dailyCardBg;
        [SerializeField] private Image dailyFoodIcon;
        [SerializeField] private TMP_Text dailyTitleText;
        [SerializeField] private TMP_Text dailySubtitleText;
        [SerializeField] private Button dailyWatchAdButton;
        [SerializeField] private Image dailyWatchAdBg;
        [SerializeField] private RectTransform dailyWatchAdContentRow;
        [SerializeField] private Image dailyWatchAdIcon;
        [SerializeField] private TMP_Text dailyWatchAdLabel;

        [Header("Food Shop Grid")]
        [SerializeField] private TMP_Text foodShopHeaderText;
        [SerializeField] private RectTransform gridViewport;
        [SerializeField] private GridLayoutGroup foodGrid;
        [SerializeField] private GameObject cardTemplate;

        [Header("Button Sprites (Base Fallbacks)")]
        [SerializeField] private Sprite btnGreenSprite;
        [SerializeField] private Sprite btnGoldSprite;
        [SerializeField] private Sprite btnDisabledSprite;

        [Header("Figma V4 Card & Tag Sprites")]
        [SerializeField] private Sprite bagStripSprite;
        [SerializeField] private Sprite dailyCardSprite;
        [SerializeField] private Sprite counterPillSprite;
        [SerializeField] private Sprite foodCardCommonSprite;
        [SerializeField] private Sprite foodCardRareSprite;
        [SerializeField] private Sprite foodCardPopularSprite;
        [SerializeField] private Sprite foodCardBestSprite;
        [SerializeField] private Sprite tagCommonSprite;
        [SerializeField] private Sprite tagRareSprite;
        [SerializeField] private Sprite tagPopularSprite;
        [SerializeField] private Sprite tagBestSprite;

        private readonly List<GameObject> _pool = new();

        private void Awake()
        {
            if (cardTemplate != null) cardTemplate.SetActive(false);
            if (feedModeShortcutButton != null) feedModeShortcutButton.onClick.AddListener(OnFeedShortcutClicked);
            if (dailyWatchAdButton != null) dailyWatchAdButton.onClick.AddListener(OnWatchAdClicked);
        }

        private void OnEnable()
        {
            EventBus<KoiFoodChangedEvent>.Subscribe(OnFoodChanged);
            EventBus<GemsChangedEvent>.Subscribe(OnGemsChanged);
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            UpdateGridDimensions();
            Refresh();
        }

        private void OnDisable()
        {
            EventBus<KoiFoodChangedEvent>.Unsubscribe(OnFoodChanged);
            EventBus<GemsChangedEvent>.Unsubscribe(OnGemsChanged);
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnRectTransformDimensionsChange() => UpdateGridDimensions();
        private void OnFoodChanged(KoiFoodChangedEvent _) => Refresh();
        private void OnGemsChanged(GemsChangedEvent _) => Refresh();
        private void OnThemeChanged(ThemeChangedEvent _) => Refresh();
        private void OnLanguageChanged(string _) => Refresh();

        private void UpdateGridDimensions()
        {
            if (foodGrid == null) return;
            var targetRt = gridViewport != null ? gridViewport : foodGrid.transform as RectTransform;
            V4ThemePaletteHelper.ApplyGridCellWidth(foodGrid, targetRt, 2, 24f, 24f, 0, 455f);
        }

        public void Refresh()
        {
            UpdateGridDimensions();
            var feedSvc = Services.Get<KoiFeedService>();
            var eco = Services.Get<EconomyService>();
            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);
            var cfg = feedSvc?.Config ?? GameServices.Config?.koiFood;

            Color goldHdr = V4ThemePaletteHelper.GetGoldHeaderColor(theme);
            Color secTxt = V4ThemePaletteHelper.GetSecondaryTextColor(theme);

            V4ThemePaletteHelper.ApplyThemedSprite(bagStripBg, theme, "v4_meta_food_bag_strip", bagStripSprite);
            V4ThemePaletteHelper.ApplyThemedSprite(dailyCardBg, theme, "v4_meta_food_daily_card", dailyCardSprite);
            V4ThemePaletteHelper.ApplyThemedSprite(dailyCounterPillBg, theme, "v4_meta_counter_pill", counterPillSprite);
            if (dailyHeaderText != null)
            {
                LocalizationManager.SetText(dailyHeaderText, "ui.food.daily_free_header", "DAILY FREE");
                dailyHeaderText.color = goldHdr;
            }
            if (foodShopHeaderText != null)
            {
                LocalizationManager.SetText(foodShopHeaderText, "ui.food.shop_header", "FOOD SHOP");
                foodShopHeaderText.color = goldHdr;
            }
            if (feedModeShortcutButton != null)
            {
                var feedLbl = feedModeShortcutButton.transform.Find("Label")?.GetComponent<TMP_Text>()
                    ?? feedModeShortcutButton.GetComponentInChildren<TMP_Text>(true);
                LocalizationManager.SetText(feedLbl, "ui.food.feed_btn", "Feed");
            }

            int totalBag = feedSvc != null ? feedSvc.TotalFoodCount : 0;
            LocalizationManager.SetText(bagCountText, "ui.food.your_bag_fmt", $"YOUR BAG: {totalBag}", totalBag);
            if (bagSubtitleText != null)
            {
                LocalizationManager.SetText(bagSubtitleText, "ui.food.bag_sub", "Feed Blessed (3/3) Koi for EXP");
                bagSubtitleText.color = secTxt;
            }

            Sprite greenSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_green", btnGreenSprite);
            Sprite goldSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_gold", btnGoldSprite);
            Sprite disSpr = V4ThemePaletteHelper.ResolveSprite(theme, "v4_meta_pillbtn_locked", btnDisabledSprite);

            if (feedModeShortcutBg != null && greenSpr != null)
                V4ThemePaletteHelper.ApplyThemedSprite(feedModeShortcutBg, theme, "v4_meta_pillbtn_green", greenSpr);

            // Daily Free Food
            int adsLeft = feedSvc != null ? feedSvc.DailyFreeAdsLeft : 3;
            int adsMax = cfg != null ? cfg.dailyFreeAdsPerDay : 3;
            var freeDef = cfg?.GetFood(cfg.dailyFreeFoodId);
            int freeQty = cfg != null ? cfg.dailyFreeQuantity : 5;

            if (dailyCounterText != null) dailyCounterText.text = $"{adsLeft} / {adsMax}";
            if (dailyFoodIcon != null && freeDef?.icon != null) dailyFoodIcon.sprite = freeDef.icon;
            if (dailyTitleText != null)
            {
                string freeName = freeDef != null
                    ? freeDef.GetLocalizedName()
                    : (LocalizationManager.Instance?.GetWithFallback("ui.food.pellets", "Koi Pellets") ?? "Koi Pellets");
                dailyTitleText.text = $"{freeName} ×{freeQty}";
                LocalizationManager.Instance?.ApplyFontAndMaterial(dailyTitleText);
            }
            if (dailySubtitleText != null)
            {
                LocalizationManager.SetText(dailySubtitleText, "ui.food.watch_to_claim", "Watch to claim");
                dailySubtitleText.color = secTxt;
            }
            if (dailyWatchAdButton != null) dailyWatchAdButton.interactable = adsLeft > 0;
            if (dailyWatchAdBg != null)
            {
                V4ThemePaletteHelper.ApplyThemedSprite(dailyWatchAdBg, theme, adsLeft > 0 ? "v4_meta_pillbtn_green" : "v4_meta_pillbtn_locked", adsLeft > 0 ? greenSpr : disSpr);
            }
            var watchContentRow = dailyWatchAdContentRow != null
                ? dailyWatchAdContentRow
                : dailyWatchAdButton != null ? dailyWatchAdButton.transform.Find("ContentRow") as RectTransform : null;
            var watchAdIcon = dailyWatchAdIcon != null
                ? dailyWatchAdIcon
                : dailyWatchAdButton != null
                    ? (dailyWatchAdButton.transform.Find("ContentRow/AdIcon") ?? dailyWatchAdButton.transform.Find("Image"))?.GetComponent<Image>()
                    : null;
            var watchAdLbl = dailyWatchAdLabel != null
                ? dailyWatchAdLabel
                : dailyWatchAdButton != null
                    ? (dailyWatchAdButton.transform.Find("ContentRow/Label") ?? dailyWatchAdButton.transform.Find("Label"))?.GetComponent<TMP_Text>()
                    : null;
            if (watchAdIcon != null)
            {
                watchAdIcon.gameObject.SetActive(adsLeft > 0);
            }
            if (watchAdLbl != null)
            {
                watchAdLbl.alignment = TextAlignmentOptions.Center;
                watchAdLbl.verticalAlignment = VerticalAlignmentOptions.Middle;
                watchAdLbl.margin = Vector4.zero;
                if (adsLeft > 0) LocalizationManager.SetText(watchAdLbl, "ui.shop.watch_ad", "WATCH AD");
                else LocalizationManager.SetText(watchAdLbl, "ui.common.claimed", "CLAIMED");
            }
            if (watchContentRow != null)
            {
                watchContentRow.offsetMin = new Vector2(12f, adsLeft > 0 ? 12f : 2f);
                watchContentRow.offsetMax = new Vector2(-12f, -2f);
                LayoutRebuilder.ForceRebuildLayoutImmediate(watchContentRow);
            }

            // Dynamic Food Cards
            var foods = cfg?.foods;
            int count = foods != null ? foods.Count : 0;
            if (foodGrid == null || cardTemplate == null) return;

            while (_pool.Count < count)
            {
                var go = Instantiate(cardTemplate, foodGrid.transform);
                go.name = $"FoodCard_{_pool.Count}";
                _pool.Add(go);
            }

            for (int i = 0; i < _pool.Count; i++)
            {
                var go = _pool[i];
                if (i >= count || foods[i] == null)
                {
                    go.SetActive(false);
                    continue;
                }
                go.SetActive(true);
                BindFoodCard(go.transform, foods[i], feedSvc, eco, theme, goldSpr);
            }
        }

        private void BindFoodCard(
            Transform t,
            KoiFoodConfig.KoiFoodDefinition def,
            KoiFeedService feedSvc,
            EconomyService eco,
            ThemeDefinition theme,
            Sprite goldSpr)
        {
            string tagUpper = (def.rarityTag ?? "COMMON").Trim().ToUpperInvariant();
            string cardKey = "v4_meta_food_card_common";
            string tagKey = "v4_meta_tag_common";
            Sprite fallbackCard = foodCardCommonSprite;
            Sprite fallbackTag = tagCommonSprite;
            if (tagUpper.Contains("RARE"))
            {
                cardKey = "v4_meta_food_card_rare";
                tagKey = "v4_meta_tag_rare";
                fallbackCard = foodCardRareSprite;
                fallbackTag = tagRareSprite;
            }
            else if (tagUpper.Contains("POPULAR"))
            {
                cardKey = "v4_meta_food_card_popular";
                tagKey = "v4_meta_tag_popular";
                fallbackCard = foodCardPopularSprite;
                fallbackTag = tagPopularSprite;
            }
            else if (tagUpper.Contains("BEST"))
            {
                cardKey = "v4_meta_food_card_best";
                tagKey = "v4_meta_tag_best";
                fallbackCard = foodCardBestSprite;
                fallbackTag = tagBestSprite;
            }

            var bg = t.GetComponent<Image>();
            V4ThemePaletteHelper.ApplyThemedSprite(bg, theme, cardKey, fallbackCard);

            var tagBg = t.Find("TagPill")?.GetComponent<Image>();
            var tagTxt = t.Find("TagPill/Label")?.GetComponent<TMP_Text>();
            V4ThemePaletteHelper.ApplyThemedSprite(tagBg, theme, tagKey, fallbackTag);
            if (tagTxt != null)
            {
                tagTxt.text = def.GetLocalizedRarityTag();
                LocalizationManager.Instance?.ApplyFontAndMaterial(tagTxt);
            }

            var ownedTxt = t.Find("OwnedText")?.GetComponent<TMP_Text>();
            if (ownedTxt != null) ownedTxt.gameObject.SetActive(false);

            var iconImg = t.Find("Icon")?.GetComponent<Image>();
            if (iconImg != null && def.icon != null) iconImg.sprite = def.icon;

            var titleTxt = t.Find("Title")?.GetComponent<TMP_Text>();
            if (titleTxt != null)
            {
                titleTxt.text = $"{def.GetLocalizedName()} ×{def.packQuantity}";
                LocalizationManager.Instance?.ApplyFontAndMaterial(titleTxt);
            }

            var expTxt = t.Find("ExpText")?.GetComponent<TMP_Text>();
            if (expTxt != null)
            {
                LocalizationManager.SetText(expTxt, "ui.food.exp_per_feed_fmt", $"+{def.expPerFeed} EXP / feed", def.expPerFeed);
                expTxt.color = def.accentColor;
            }

            var buyBtn = t.Find("BuyBtn")?.GetComponent<Button>();
            var buyBg = t.Find("BuyBtn")?.GetComponent<Image>();
            var buyTxt = t.Find("BuyBtn/Label")?.GetComponent<TMP_Text>();
            V4ThemePaletteHelper.ApplyThemedSprite(buyBg, theme, "v4_meta_pillbtn_gold", goldSpr);
            if (buyTxt != null)
            {
                LocalizationManager.SetText(buyTxt, "ui.shop.gems_amount_fmt", $"{def.gemCost} Gems", def.gemCost);
                buyTxt.color = Color.white;
            }
            if (buyBtn != null)
            {
                buyBtn.interactable = true;
                buyBtn.onClick.RemoveAllListeners();
                string capturedId = def.foodId;
                buyBtn.onClick.AddListener(() => OnBuyFoodClicked(capturedId));
            }
        }

        private void OnBuyFoodClicked(string foodId)
        {
            var feedSvc = Services.Get<KoiFeedService>();
            if (feedSvc != null && feedSvc.TryBuyFoodPack(foodId))
            {
                var def = feedSvc.Config?.GetFood(foodId);
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_SHOP_PURCHASE);
                string foodName = def != null
                    ? def.GetLocalizedName()
                    : (LocalizationManager.Instance?.GetWithFallback("ui.food.pellets", "Food") ?? "Food");
                Toast.Show("ui.food.bought_fmt", foodName);
                Refresh();
            }
            else
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                Toast.Show("Not enough gems!");
            }
        }

        private void OnWatchAdClicked()
        {
            var feedSvc = Services.Get<KoiFeedService>();
            if (feedSvc == null || feedSvc.DailyFreeAdsLeft <= 0)
            {
                Toast.Show("ui.food.no_free_ads");
                return;
            }

            string freeFoodName = feedSvc.Config?.GetFood(feedSvc.Config.dailyFreeFoodId)?.GetLocalizedName()
                ?? (LocalizationManager.Instance?.GetWithFallback("ui.food.pellets", "Koi Pellets") ?? "Koi Pellets");

            var ads = Services.Get<AdService>();
            if (ads == null)
            {
                if (feedSvc.TryClaimDailyFreeFood(out _, out int qty))
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
                    Toast.Show("ui.food.claimed_fmt", qty, freeFoodName);
                    Refresh();
                }
                return;
            }

            ads.ShowRewarded(Placements.DailyFreeFood, () =>
            {
                if (feedSvc.TryClaimDailyFreeFood(out _, out int qty))
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
                    Toast.Show("ui.food.claimed_fmt", qty, freeFoodName);
                    Refresh();
                }
            });
        }

        private void OnFeedShortcutClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            var home = GetComponentInParent<HomeScreen>(true);
            home?.OpenHomeFeedMode();
        }
    }
}
