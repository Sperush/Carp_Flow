using System.Globalization;
using CarpFlow;
using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Monthly VIP Dragon's Pass popup (Instant Gems bonus + Daily Gems + Free Ad Skips + VIP benefits).
    /// </summary>
    public class DragonPassPopup : UIPopup
    {
        [Header("Controls")]
        [SerializeField] private Button actionButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Image actionButtonImage;
        [SerializeField] private Sprite subscribeButtonSprite;
        [SerializeField] private Sprite claimButtonSprite;
        [SerializeField] private Sprite passBadgePurpleSprite;

        [Header("Labels")]
        [SerializeField] private TMP_Text actionButtonLabel;
        [SerializeField] private TMP_Text durationBadgeText;
        [SerializeField] private TMP_Text instantBonusTitleText;
        [SerializeField] private TMP_Text instantBonusSubText;
        [SerializeField] private TMP_Text instantBonusPillText;
        [SerializeField] private TMP_Text dailyGemsTitleText;
        [SerializeField] private TMP_Text dailyGemsSubText;
        [SerializeField] private TMP_Text freeAdsTitleText;
        [SerializeField] private TMP_Text freeAdsSubText;
        [SerializeField] private TMP_Text totalValueText;

        private bool _usingClaimSprite;

        protected override void Awake()
        {
            base.Awake();
            if (actionButton != null) actionButton.onClick.AddListener(OnActionClicked);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
        }

        private void OnEnable()
        {
            EventBus<ThemeChangedEvent>.Subscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            EventBus<ThemeChangedEvent>.Unsubscribe(OnThemeChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnThemeChanged(ThemeChangedEvent _)
        {
            ApplyV4Theme(V4ThemePaletteHelper.GetActiveTheme(gameObject.scene));
        }

        private void OnLanguageChanged(string _) => RefreshUI();

        protected override void OnShow()
        {
            base.OnShow();
            RefreshUI();
        }

        protected override void OnHide()
        {
            base.OnHide();
            Router?.Get<HomeScreen>()?.Refresh();
        }

        public void RefreshUI()
        {
            var shop = Services.Get<ShopService>();
            var iap = Services.Get<IAPService>();
            var cat = shop?.Catalog;
            if (cat == null) return;

            var mgr = LocalizationManager.Instance;
            void SetLoc(TMP_Text t, string key, string fallback, params object[] args)
            {
                if (t == null) return;
                t.text = mgr != null ? mgr.GetWithFallback(key, fallback, args) : (args != null && args.Length > 0 ? string.Format(fallback, args) : fallback);
                mgr?.ApplyFontAndMaterial(t);
            }

            int instantGems = cat.dragonPassInstantGems;
            int dailyGems = cat.dragonPassDaily.amount;
            int days = Mathf.Max(1, cat.dragonPassDays);
            int totalDaily = dailyGems * days;
            int totalValue = instantGems + totalDaily;
            int freeAds = cat.dragonPassFreeAds;
            string instantStr = instantGems.ToString("N0", CultureInfo.InvariantCulture);
            string totalDailyStr = totalDaily.ToString("N0", CultureInfo.InvariantCulture);
            string totalValueStr = totalValue.ToString("N0", CultureInfo.InvariantCulture);

            var cfg = GameServices.Config;
            int baseMaxHearts = cfg?.economy != null ? Mathf.Max(1, cfg.economy.maxHearts) : 5;
            int heartBonus = Mathf.Max(0, cat.dragonPassMaxHeartsBonus);
            int newMaxHearts = baseMaxHearts + heartBonus;

            string price = iap != null
                ? iap.GetPrice(cat.dragonPassProductId, cat.dragonPassPriceLabel)
                : cat.dragonPassPriceLabel;

            bool active = shop.PassActive;
            bool canClaim = shop.CanClaimPass;

            SetLoc(transform.Find("Panel/Header/Title")?.GetComponent<TMP_Text>(), "ui.shop.dragon_pass", "DRAGON'S PASS");
            SetLoc(transform.Find("Panel/SectionLabel")?.GetComponent<TMP_Text>(), "ui.pass.included_days", $"INCLUDED FOR {days} DAYS", days);
            SetLoc(transform.Find("Panel/Benefit_DailyGems/ValueBadge/Label")?.GetComponent<TMP_Text>(), "ui.pass.badge_days", $"×{days} DAYS", days);
            SetLoc(transform.Find("Panel/Benefit_FreeAds/ValueBadge/Label")?.GetComponent<TMP_Text>(), "ui.pass.badge_noads", "NO ADS");
            SetLoc(transform.Find("Panel/Perk_MaxHearts/Title")?.GetComponent<TMP_Text>(), "ui.pass.max_hearts_title", $"Max Hearts {baseMaxHearts} → {newMaxHearts}", baseMaxHearts, newMaxHearts);
            SetLoc(transform.Find("Panel/Perk_MaxHearts/Sub")?.GetComponent<TMP_Text>(), "ui.pass.max_hearts_sub", "2× faster heart regeneration");
            SetLoc(transform.Find("Panel/Perk_MaxHearts/ValueBadge/Label")?.GetComponent<TMP_Text>(), "ui.pass.badge_max_hearts", $"+{heartBonus} MAX", heartBonus);
            SetLoc(transform.Find("Panel/Perk_PassAvatar/Title")?.GetComponent<TMP_Text>(), "ui.pass.avatar_title", "Pass Avatar & Frame");
            SetLoc(transform.Find("Panel/Perk_PassAvatar/Sub")?.GetComponent<TMP_Text>(), "ui.pass.avatar_sub", "Sakura Fairy + Dragon Sovereign");
            SetLoc(transform.Find("Panel/Perk_PassAvatar/ValueBadge/Label")?.GetComponent<TMP_Text>(), "ui.pass.badge_pass", "PASS");
            SetLoc(transform.Find("Panel/ValueRow/BestValueChip/Label")?.GetComponent<TMP_Text>(), "ui.shop.best_value", "BEST VALUE");

            var theme = V4ThemePaletteHelper.GetActiveTheme(gameObject.scene);

            if (!active)
            {
                SetLoc(durationBadgeText, "ui.pass.days_badge", $"{days} DAYS", days);
                SetLoc(instantBonusTitleText, "ui.pass.instant_title", $"+{instantStr} Gems Bonus", instantStr);
                SetLoc(instantBonusSubText, "ui.pass.instant_sub", "Claimed immediately on join");
                SetLoc(instantBonusPillText, "ui.pass.instant_pill", "INSTANT");
                SetLoc(dailyGemsTitleText, "ui.pass.daily_gems_title", $"{dailyGems} Gems / Day", dailyGems);
                SetLoc(dailyGemsSubText, "ui.pass.daily_gems_sub", $"{totalDailyStr} Gems total in {days} days", totalDailyStr, days);
                SetLoc(freeAdsTitleText, "ui.pass.free_ads_title", $"No Forced Ads + {freeAds} Skips", freeAds);
                SetLoc(freeAdsSubText, "ui.pass.free_ads_sub", "Skip ads for chests & spins");
                SetLoc(totalValueText, "ui.pass.total_value", $"{totalValueStr} Gems Total Value", totalValueStr);

                _usingClaimSprite = false;
                if (actionButton != null) actionButton.interactable = true;
                if (actionButtonLabel != null)
                {
                    actionButtonLabel.text = price;
                    mgr?.ApplyFontAndMaterial(actionButtonLabel);
                }
            }
            else
            {
                SetLoc(durationBadgeText, "ui.pass.days_left_badge", $"{shop.PassDaysLeft}D LEFT", shop.PassDaysLeft);
                SetLoc(instantBonusTitleText, "ui.pass.instant_title", $"+{instantStr} Gems Bonus", instantStr);
                SetLoc(instantBonusSubText, "ui.pass.instant_sub_active", "Bonus unlocked! VIP Pass active");
                SetLoc(instantBonusPillText, "ui.pass.done_pill", "DONE");
                SetLoc(dailyGemsTitleText, "ui.pass.daily_gems_title", $"{dailyGems} Gems / Day", dailyGems);
                SetLoc(dailyGemsSubText, "ui.pass.daily_gems_sub_active", $"Claimed {shop.PassDaysClaimed}/{days} days - {dailyGems} Gems/day", shop.PassDaysClaimed, days, dailyGems);
                SetLoc(freeAdsTitleText, "ui.pass.free_ads_title_active", $"No Forced Ads - {shop.PassFreeAdsLeft}/{freeAds} Skips", shop.PassFreeAdsLeft, freeAds);
                SetLoc(freeAdsSubText, "ui.pass.free_ads_sub", "Skip ads for chests & spins");
                SetLoc(totalValueText, "ui.pass.total_value", $"{totalValueStr} Gems Total Value", totalValueStr);

                if (canClaim)
                {
                    _usingClaimSprite = true;
                    if (actionButton != null) actionButton.interactable = true;
                    SetLoc(actionButtonLabel, "ui.pass.claim_daily_btn", $"CLAIM +{dailyGems} GEMS", dailyGems);
                }
                else
                {
                    _usingClaimSprite = false;
                    if (actionButton != null) actionButton.interactable = false;
                    SetLoc(actionButtonLabel, "ui.pass.claimed_today_btn", "CLAIMED TODAY");
                }
            }

            ApplyV4Theme(theme);
        }

        public void ApplyV4Theme(ThemeDefinition theme)
        {
            if (actionButtonImage != null)
            {
                Sprite btnSpr = V4ThemePaletteHelper.ResolveSprite(
                    theme,
                    _usingClaimSprite ? "v4_btn_green" : "v4_btn_gold",
                    _usingClaimSprite ? claimButtonSprite : subscribeButtonSprite);
                if (btnSpr != null) V4ThemePaletteHelper.ApplySlicedFit(actionButtonImage, btnSpr);
            }

            var passBadgeImg = transform.Find("Panel/Perk_PassAvatar/ValueBadge")?.GetComponent<Image>();
            if (passBadgeImg != null)
            {
                Sprite pillSpr = V4ThemePaletteHelper.ResolveSprite(
                    theme,
                    "v4_pass_pill_purple",
                    passBadgePurpleSprite != null ? passBadgePurpleSprite : passBadgeImg.sprite);
                if (pillSpr != null)
                {
                    V4ThemePaletteHelper.ApplySlicedFit(passBadgeImg, pillSpr);
                    passBadgeImg.pixelsPerUnitMultiplier = 1.375f;
                }
            }

            Color secCol = theme != null ? theme.v4SecondaryTextColor : new Color32(169, 210, 255, 255);
            foreach (string relPath in new[]
            {
                "Panel/SectionLabel",
                "Panel/InstantBonusCard/Sub",
                "Panel/Benefit_DailyGems/Sub",
                "Panel/Benefit_FreeAds/Sub",
                "Panel/Perk_MaxHearts/Sub",
                "Panel/Perk_PassAvatar/Sub",
                "Panel/ValueRow/TotalValue"
            })
            {
                var lbl = transform.Find(relPath)?.GetComponent<TMP_Text>();
                if (lbl != null) lbl.color = secCol;
            }
        }

        private void OnActionClicked()
        {
            var shop = Services.Get<ShopService>();
            var iap = Services.Get<IAPService>();
            var cat = shop?.Catalog;
            if (cat == null) return;

            if (!shop.PassActive)
            {
                string pid = cat.dragonPassProductId;
                if (iap != null)
                {
                    iap.Buy(pid, success =>
                    {
                        if (success)
                        {
                            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_SHOP_PURCHASE);
                            Toast.Show("Dragon's Pass Activated!");
                            RefreshUI();
                            Router?.Get<HomeScreen>()?.Refresh();
                        }
                        else
                        {
                            Toast.Show("Purchase cancelled.");
                        }
                    });
                }
                else
                {
                    Toast.Show("Store unavailable");
                }
            }
            else if (shop.CanClaimPass)
            {
                if (shop.ClaimPass())
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
                    RefreshUI();
                    Router?.Get<HomeScreen>()?.Refresh();

                    var rewPopup = Router != null ? Router.Get<RewardInfoPopup>() : null;
                    if (rewPopup != null)
                    {
                        var mgr = LocalizationManager.Instance;
                        string passTitle = mgr != null ? mgr.GetWithFallback("ui.shop.dragon_pass", "DRAGON'S PASS!") : "DRAGON'S PASS!";
                        rewPopup.Setup(cat.dragonPassDaily, passTitle, RefreshUI);
                        Router.Show<RewardInfoPopup>();
                    }
                    else
                    {
                        Toast.Show("Claimed +{0} Gems!", cat.dragonPassDaily.amount);
                    }
                }
            }
        }
    }
}
