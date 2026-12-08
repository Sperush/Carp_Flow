using System;
using System.Globalization;
using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Limited-time one-time Starter Dragon Pack promotion popup (No Ads + Gems + All Boosters).
    /// </summary>
    public class StarterPackPopup : UIPopup
    {
        [Header("Controls")]
        [SerializeField] private Button buyButton;
        [SerializeField] private Button closeButton;

        [Header("Labels")]
        [SerializeField] private TMP_Text buyButtonLabel;
        [SerializeField] private TMP_Text oldPriceText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text gemsAmountText;
        [SerializeField] private TMP_Text boostersAmountText;
        [SerializeField] private TMP_Text freeAdsTitleText;
        [SerializeField] private TMP_Text freeAdsSubText;
        [SerializeField] private TMP_Text discountBadgeText;
        [SerializeField] private TMP_Text saveChipText;

        private int _lastTimerSecond = -1;

        protected override void Awake()
        {
            base.Awake();
            if (buyButton != null) buyButton.onClick.AddListener(OnBuyClicked);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnLanguageChanged(string _)
        {
            _lastTimerSecond = -1;
            RefreshUI();
            UpdateTimer();
        }

        protected override void OnShow()
        {
            base.OnShow();
            _lastTimerSecond = -1;
            RefreshUI();
            UpdateTimer();
        }

        protected override void OnHide()
        {
            base.OnHide();
            Router?.Get<HomeScreen>()?.Refresh();
        }

        private void Update()
        {
            if (!IsVisible || timerText == null) return;
            UpdateTimer();
        }

        private void RefreshUI()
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

            SetLoc(transform.Find("Panel/Header/Title")?.GetComponent<TMP_Text>(), "ui.starter.header", "STARTER PACK");
            SetLoc(transform.Find("Panel/Title")?.GetComponent<TMP_Text>(), "ui.starter.title", "STARTER DRAGON PACK");
            SetLoc(transform.Find("Panel/SectionLabel")?.GetComponent<TMP_Text>(), "ui.starter.pack_includes", "PACK INCLUDES");
            SetLoc(transform.Find("Panel/RewardRow/Reward_Gems/Sub")?.GetComponent<TMP_Text>(), "ui.shop.gems", "Gems");
            SetLoc(transform.Find("Panel/RewardRow/Reward_Boosters/Sub")?.GetComponent<TMP_Text>(), "ui.shop.boosters", "Boosters");
            SetLoc(transform.Find("Panel/FooterNote")?.GetComponent<TMP_Text>(), "ui.starter.footer_note", "One-time offer - Instant unlock");

            bool purchased = shop.StarterPackPurchased;
            string price = iap != null
                ? iap.GetPrice(cat.starterPackProductId, cat.starterPackPriceLabel)
                : cat.starterPackPriceLabel;

            if (buyButton != null) buyButton.interactable = !purchased;
            if (buyButtonLabel != null)
            {
                buyButtonLabel.text = purchased
                    ? (mgr != null ? mgr.GetWithFallback("ui.starter.purchased", "PURCHASED") : "PURCHASED")
                    : $"{price}";
                mgr?.ApplyFontAndMaterial(buyButtonLabel);
            }
            if (oldPriceText != null)
            {
                oldPriceText.text = cat.starterPackOldPriceLabel;
                oldPriceText.fontStyle |= FontStyles.Strikethrough;
            }
            if (gemsAmountText != null) gemsAmountText.text = cat.starterPackGems.ToString("N0", CultureInfo.InvariantCulture);
            SetLoc(boostersAmountText, "ui.starter.boosters_all", $"×{cat.starterPackBoosterEach} All", cat.starterPackBoosterEach);
            if (cat.starterPackFreeAds > 0)
            {
                SetLoc(freeAdsTitleText, "ui.starter.free_skips_title", $"Free {cat.starterPackFreeAds}", cat.starterPackFreeAds);
                SetLoc(freeAdsSubText, "ui.starter.ad_skips_sub", "Ad Skips");
            }
            else
            {
                SetLoc(freeAdsTitleText, "ui.home.noads", "No Ads");
                SetLoc(freeAdsSubText, "ui.starter.permanent_sub", "Permanent");
            }
            if (discountBadgeText != null && cat.starterPackDiscountPercent > 0)
                SetLoc(discountBadgeText, "ui.starter.off_badge", $"{cat.starterPackDiscountPercent}% OFF", cat.starterPackDiscountPercent);
            if (saveChipText != null && cat.starterPackDiscountPercent > 0)
                SetLoc(saveChipText, "ui.starter.save_chip", $"SAVE {cat.starterPackDiscountPercent}%", cat.starterPackDiscountPercent);
        }

        private void UpdateTimer()
        {
            if (timerText == null) return;
            var now = DateTime.Now;
            var rem = now.Date.AddDays(1) - now;
            int totalSec = Mathf.Max(0, (int)rem.TotalSeconds);
            if (totalSec == _lastTimerSecond) return;
            _lastTimerSecond = totalSec;

            string timeStr = $"{rem.Hours:D2}:{rem.Minutes:D2}:{rem.Seconds:D2}";
            var mgr = LocalizationManager.Instance;
            timerText.text = mgr != null
                ? mgr.GetWithFallback("ui.starter.timer_fmt", $"Limited Offer - {timeStr}", timeStr)
                : $"Limited Offer - {timeStr}";
            mgr?.ApplyFontAndMaterial(timerText);
        }

        private void OnBuyClicked()
        {
            var shop = Services.Get<ShopService>();
            var iap = Services.Get<IAPService>();
            if (shop == null || shop.StarterPackPurchased) return;

            string pid = shop.Catalog.starterPackProductId;
            if (iap != null)
            {
                iap.Buy(pid, success =>
                {
                    if (success)
                    {
                        Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_SHOP_PURCHASE);
                        Toast.Show("ui.starter.unlocked_toast");
                        Router?.Get<HomeScreen>()?.Refresh();
                        Close();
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
    }
}
