using System;
using CarpFlow;
using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Shop interface managing Gem Packs, Booster Purchases, Chests, Free Daily Gift, and Dragon's Pass.
    /// </summary>
    public class ShopView : MonoBehaviour
    {
        [Header("Daily Gift")]
        [SerializeField] private Button dailyGiftButton;
        [SerializeField] private TMP_Text dailyGiftStatus;
        [SerializeField] private Image dailyGiftIcon;
        [SerializeField] private Sprite dailyGiftClosedSprite;
        [SerializeField] private Sprite dailyGiftOpenSprite;

        [Header("Dragon's Pass")]
        [SerializeField] private Button dragonPassBuyButton;
        [SerializeField] private Button dragonPassClaimButton;
        [SerializeField] private TMP_Text dragonPassPrice;
        [SerializeField] private TMP_Text dragonPassStatus;
        [SerializeField] private TMP_Text dragonPassDesc;

        [Header("Booster Offers")]
        [SerializeField] private Button buyStormButton;
        [SerializeField] private Button buyRainbowButton;
        [SerializeField] private Button buyVortexButton;
        [SerializeField] private TMP_Text stormCostText;
        [SerializeField] private TMP_Text rainbowCostText;
        [SerializeField] private TMP_Text vortexCostText;
        [SerializeField] private TMP_Text stormCountText;
        [SerializeField] private TMP_Text rainbowCountText;
        [SerializeField] private TMP_Text vortexCountText;

        [Header("Gem Packs")]
        [SerializeField] private Button[] gemPackButtons;
        [SerializeField] private TMP_Text[] gemPackAmounts;
        [SerializeField] private TMP_Text[] gemPackPrices;

        [Header("Chests")]
        [SerializeField] private Button bronzeChestButton;
        [SerializeField] private TMP_Text bronzeChestAdCount;
        [Tooltip("Second catalog chest, paid with gems.")]
        [SerializeField] private Button silverChestButton;
        [SerializeField] private TMP_Text silverChestCost;
        [Tooltip("Clicking the chest card/icon opens the rewards & odds popup.")]
        [SerializeField] private Button bronzeChestCard;
        [SerializeField] private Button silverChestCard;
        [SerializeField] private TMP_Text bronzeChestSubtitleText;

        [Header("V4 Cards")]
        [SerializeField] private Button removeAdsButton;
        [SerializeField] private TMP_Text removeAdsPriceText;
        [SerializeField] private Button starterPackButton;
        [SerializeField] private TMP_Text starterPackPriceText;
        [SerializeField] private bool formatV4ShopLabels;

        private ShopService _shop;
        private EconomyService _eco;
        private IAPService _iap;
        private Tween _dailyGiftPulseTween;
        private Tween _dailyGiftRockTween;

        private void Awake()
        {
            UIView.EnsureSubCanvas(gameObject, interactive: true);
            if (dailyGiftButton != null) dailyGiftButton.onClick.AddListener(OnDailyGiftClicked);
            if (dragonPassBuyButton != null) dragonPassBuyButton.onClick.AddListener(OnDragonPassBuyClicked);
            if (dragonPassClaimButton != null) dragonPassClaimButton.onClick.AddListener(OnDragonPassClaimClicked);

            if (buyStormButton != null) buyStormButton.onClick.AddListener(() => OnBuyBooster(BoosterId.DragonStorm));
            if (buyRainbowButton != null) buyRainbowButton.onClick.AddListener(() => OnBuyBooster(BoosterId.RainbowFish));
            if (buyVortexButton != null) buyVortexButton.onClick.AddListener(() => OnBuyBooster(BoosterId.Vortex));

            if (bronzeChestButton != null) bronzeChestButton.onClick.AddListener(OnBronzeChestButtonClicked);
            if (silverChestButton != null) silverChestButton.onClick.AddListener(OnSilverChestButtonClicked);
            if (bronzeChestCard != null) bronzeChestCard.onClick.AddListener(OnBronzeChestCardClicked);
            if (silverChestCard != null) silverChestCard.onClick.AddListener(OnSilverChestCardClicked);
            if (removeAdsButton != null) removeAdsButton.onClick.AddListener(OnRemoveAdsClicked);
            if (starterPackButton != null) starterPackButton.onClick.AddListener(OnDragonPassBuyClicked);

            for (int i = 0; i < gemPackButtons.Length; i++)
            {
                int idx = i;
                gemPackButtons[i].onClick.AddListener(() => OnBuyGemPack(idx));
            }

            var sellLabel = transform.Find("Gems/Pack_0/Label")?.GetComponentInChildren<TMP_Text>()
                         ?? transform.Find("Gems/Label")?.GetComponentInChildren<TMP_Text>();
            if (sellLabel != null && sellLabel.GetComponent<CarpFlow.Localization.LocalizedText>() == null)
            {
                var loc = sellLabel.gameObject.AddComponent<CarpFlow.Localization.LocalizedText>();
                loc.Key = "ui.shop.sell";
            }
        }

        private void OnEnable()
        {
            _shop = Services.Get<ShopService>();
            _eco = Services.Get<EconomyService>();
            _iap = Services.Get<IAPService>();
            OpenChestPopup.EnsureChestRenderCamerasReady();
            OpenChestPopup.SetShopChestCamerasActive(true);
            EventBus<BoosterCountChangedEvent>.Subscribe(OnBoosterCountChanged);
            EventBus<GemsChangedEvent>.Subscribe(OnGemsChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            Refresh();
            RebuildLayout();
        }

        private void OnDisable()
        {
            KillDailyGiftTweens(resetTransform: true);
            OpenChestPopup.SetShopChestCamerasActive(false);
            EventBus<BoosterCountChangedEvent>.Unsubscribe(OnBoosterCountChanged);
            EventBus<GemsChangedEvent>.Unsubscribe(OnGemsChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnDestroy()
        {
            KillDailyGiftTweens(resetTransform: false);
        }

        private void OnLanguageChanged(string code)
        {
            Refresh();
            RebuildLayout();
        }

        public void RebuildLayout()
        {
            if (gameObject.activeInHierarchy)
            {
                StartCoroutine(CoRebuildLayout());
            }
        }

        private System.Collections.IEnumerator CoRebuildLayout()
        {
            yield return null;
            UIView.ForceRebuildLayoutImmediate(transform as RectTransform);
        }

        private void OnBoosterCountChanged(BoosterCountChangedEvent e) => Refresh();
        private void OnGemsChanged(GemsChangedEvent e) => Refresh();

        public void Refresh()
        {
            if (_shop == null) _shop = Services.Get<ShopService>();
            if (_shop == null) return;
            if (_eco == null) _eco = Services.Get<EconomyService>();
            if (_iap == null) _iap = Services.Get<IAPService>();
            var cat = _shop.Catalog;
            var manager = LocalizationManager.Instance;

            void ApplyStyle(TMP_Text t)
            {
                if (t != null && manager != null) manager.ApplyFontAndMaterial(t);
            }

            // Daily Gift
            bool canGift = _shop.CanClaimGift;
            if (dailyGiftButton != null) dailyGiftButton.interactable = canGift;
            if (dailyGiftIcon != null && (dailyGiftClosedSprite != null || dailyGiftOpenSprite != null))
            {
                dailyGiftIcon.sprite = canGift
                    ? (dailyGiftClosedSprite != null ? dailyGiftClosedSprite : dailyGiftOpenSprite)
                    : (dailyGiftOpenSprite != null ? dailyGiftOpenSprite : dailyGiftClosedSprite);
            }
            UpdateDailyGiftAnimation(canGift);
            if (dailyGiftStatus != null)
            {
                dailyGiftStatus.text = canGift 
                    ? (manager != null ? manager.Get("ui.common.claim", "CLAIM") : "CLAIM") 
                    : (manager != null ? manager.Get("ui.common.claimed", "CLAIMED") : "CLAIMED");
                ApplyStyle(dailyGiftStatus);
            }

            // Dragon's Pass
            bool passActive = _shop.PassActive;
            bool canPassClaim = _shop.CanClaimPass;
            if (dragonPassBuyButton != null) dragonPassBuyButton.gameObject.SetActive(!passActive);
            if (dragonPassClaimButton != null)
            {
                dragonPassClaimButton.gameObject.SetActive(passActive);
                dragonPassClaimButton.interactable = canPassClaim;
            }
            if (dragonPassPrice != null) dragonPassPrice.text = _iap?.GetPrice(cat.dragonPassProductId, cat.dragonPassPriceLabel) ?? cat.dragonPassPriceLabel;
            if (dragonPassDesc == null)
            {
                var passRoot = dragonPassBuyButton != null
                    ? dragonPassBuyButton.transform.parent
                    : (dragonPassClaimButton != null ? dragonPassClaimButton.transform.parent : null);
                if (passRoot != null) dragonPassDesc = passRoot.Find("Desc")?.GetComponent<TMP_Text>();
            }
            if (dragonPassDesc != null)
            {
                int passDailyGems = cat.dragonPassDaily.amount;
                int passFreeAds = passActive ? _shop.PassFreeAdsLeft : cat.dragonPassFreeAds;
                var loc = dragonPassDesc.GetComponent<CarpFlow.Localization.LocalizedText>();
                if (loc != null)
                {
                    loc.SetKeyAndArgs("ui.shop.dragon_pass_desc", passDailyGems, passFreeAds);
                }
                else
                {
                    dragonPassDesc.text = manager != null
                        ? manager.Get("ui.shop.dragon_pass_desc", passDailyGems, passFreeAds)
                        : $"Monthly Package\nBenefits: {passDailyGems} Gems per day,  Free {passFreeAds} ADS";
                    ApplyStyle(dragonPassDesc);
                }
            }
            if (dragonPassStatus != null)
            {
                dragonPassStatus.text = canPassClaim 
                    ? (manager != null ? manager.Get("ui.common.claim", "CLAIM") : "CLAIM") 
                    : (manager != null ? manager.Get("ui.common.claimed", "CLAIMED") : "CLAIMED");
                ApplyStyle(dragonPassStatus);
            }

            // Booster costs & owned counts
            int stormCount = _eco != null ? _eco.GetBooster(BoosterId.DragonStorm) : 0;
            int rainbowCount = _eco != null ? _eco.GetBooster(BoosterId.RainbowFish) : 0;
            int vortexCount = _eco != null ? _eco.GetBooster(BoosterId.Vortex) : 0;

            void SetOwned(TMP_Text text, int count)
            {
                if (text == null) return;
                var loc = text.GetComponent<CarpFlow.Localization.LocalizedText>();
                if (loc != null)
                {
                    loc.SetKeyAndArgs("ui.shop.owned", count);
                }
                else
                {
                    text.text = manager != null ? manager.Get("ui.shop.owned", count) : $"Owned: {count}";
                }
                ApplyStyle(text);
            }

            void SetBoosterTitle(Button btn, string key, string fallbackName, ShopCatalog.BoosterOffer offer)
            {
                if (!formatV4ShopLabels || btn == null || offer == null || btn.transform.parent == null) return;
                var titleTxt = btn.transform.parent.Find("Title")?.GetComponent<TMP_Text>();
                if (titleTxt != null)
                {
                    string locName = manager != null ? manager.GetWithFallback(key, fallbackName) : fallbackName;
                    titleTxt.text = offer.amount > 1
                        ? (manager != null ? manager.GetWithFallback("ui.shop.booster_title_fmt", $"{locName} ×{offer.amount}", locName, offer.amount) : $"{locName} ×{offer.amount}")
                        : locName;
                    ApplyStyle(titleTxt);
                }
            }

            string fmtCost(int c) => formatV4ShopLabels
                ? (manager != null ? manager.GetWithFallback("ui.shop.gems_amount_fmt", $"{c} Gems", c) : $"{c} Gems")
                : $"{c}";
            var stormOffer = FindOffer(BoosterId.DragonStorm);
            if (stormCostText != null && stormOffer != null)
            {
                stormCostText.text = fmtCost(stormOffer.gemCost);
                ApplyStyle(stormCostText);
            }
            SetBoosterTitle(buyStormButton, "ui.booster.short.ascend", "Ascend", stormOffer);
            SetOwned(stormCountText, stormCount);

            var rainbowOffer = FindOffer(BoosterId.RainbowFish);
            if (rainbowCostText != null && rainbowOffer != null)
            {
                rainbowCostText.text = fmtCost(rainbowOffer.gemCost);
                ApplyStyle(rainbowCostText);
            }
            SetBoosterTitle(buyRainbowButton, "ui.booster.short.rainbow", "Rainbow", rainbowOffer);
            SetOwned(rainbowCountText, rainbowCount);

            var vortexOffer = FindOffer(BoosterId.Vortex);
            if (vortexCostText != null && vortexOffer != null)
            {
                vortexCostText.text = fmtCost(vortexOffer.gemCost);
                ApplyStyle(vortexCostText);
            }
            SetBoosterTitle(buyVortexButton, "ui.booster.short.shuffle", "Shuffle", vortexOffer);
            SetOwned(vortexCountText, vortexCount);

            // Gem Packs
            for (int i = 0; i < gemPackButtons.Length && i < cat.gemPacks.Length; i++)
            {
                var pack = cat.gemPacks[i];
                if (gemPackAmounts != null && i < gemPackAmounts.Length)
                {
                    string numStr = pack.gems.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
                    gemPackAmounts[i].text = formatV4ShopLabels
                        ? (manager != null ? manager.GetWithFallback("ui.shop.gems_amount_fmt", $"{numStr} Gems", numStr) : $"{numStr} Gems")
                        : $"+{pack.gems}";
                    ApplyStyle(gemPackAmounts[i]);
                }
                if (gemPackPrices != null && i < gemPackPrices.Length)
                {
                    gemPackPrices[i].text = _iap != null ? _iap.GetPrice(pack.productId, pack.priceLabel) : pack.priceLabel;
                }
            }

            // Gem Pack "SELL" ribbon label
            var sellLabel = transform.Find("Gems/Pack_0/Label")?.GetComponentInChildren<TMP_Text>()
                         ?? transform.Find("Gems/Label")?.GetComponentInChildren<TMP_Text>();
            if (sellLabel != null && manager != null)
            {
                sellLabel.enableAutoSizing = true;
                sellLabel.fontSizeMin = 14;
                sellLabel.fontSizeMax = 27;
                sellLabel.text = manager.Get("ui.shop.sell", "SELL");
                ApplyStyle(sellLabel);
            }

            // Chests
            if (cat.chests.Length > 0)
            {
                int left = _shop.ChestAdClaimsLeft(cat.chests[0]);
                if (bronzeChestAdCount != null)
                {
                    if (formatV4ShopLabels)
                    {
                        bronzeChestAdCount.text = $"{left}/{cat.chests[0].adClaimsPerDay}";
                    }
                    else
                    {
                        var loc = bronzeChestAdCount.GetComponent<CarpFlow.Localization.LocalizedText>();
                        if (loc != null)
                        {
                            loc.SetKeyAndArgs("ui.shop.count", left);
                        }
                        else
                        {
                            bronzeChestAdCount.text = manager != null ? manager.Get("ui.shop.count", left) : $"Count: {left}";
                        }
                    }
                    ApplyStyle(bronzeChestAdCount);
                }
                if (bronzeChestSubtitleText != null)
                {
                    bronzeChestSubtitleText.text = manager != null
                        ? manager.GetWithFallback("ui.shop.free_n_per_day", $"Free {cat.chests[0].adClaimsPerDay} per day", cat.chests[0].adClaimsPerDay)
                        : $"Free {cat.chests[0].adClaimsPerDay} per day";
                    ApplyStyle(bronzeChestSubtitleText);
                }
                if (bronzeChestButton != null) bronzeChestButton.interactable = left > 0;
            }
            bool hasSilver = cat.chests.Length > 1;
            if (silverChestButton != null) silverChestButton.interactable = hasSilver;
            if (silverChestCost != null && hasSilver)
            {
                silverChestCost.text = fmtCost(cat.chests[1].gemCost);
                ApplyStyle(silverChestCost);
            }

            var ads = Services.Get<AdService>();
            bool noAdsOwned = ads != null && ads.NoAds;
            if (removeAdsButton != null) removeAdsButton.interactable = !noAdsOwned;
            if (removeAdsPriceText != null)
            {
                removeAdsPriceText.text = noAdsOwned
                    ? (manager != null ? manager.GetWithFallback("ui.shop.owned_upper", "OWNED") : "OWNED")
                    : (_iap != null ? _iap.GetPrice(cat.noAdsProductId, cat.noAdsPriceLabel) : cat.noAdsPriceLabel);
                ApplyStyle(removeAdsPriceText);
            }
            if (starterPackButton != null) starterPackButton.interactable = !passActive;
            if (starterPackPriceText != null)
            {
                starterPackPriceText.text = passActive
                    ? (manager != null ? manager.GetWithFallback("ui.common.active", "ACTIVE") : "ACTIVE")
                    : (_iap != null ? _iap.GetPrice(cat.dragonPassProductId, cat.dragonPassPriceLabel) : cat.dragonPassPriceLabel);
                ApplyStyle(starterPackPriceText);
            }
        }

        private void OnRemoveAdsClicked()
        {
            Services.Get<UIRouter>()?.Show<NoAdsPopup>();
        }

        private ShopCatalog.BoosterOffer FindOffer(BoosterId id)
        {
            if (_shop?.Catalog?.boosterOffers == null) return null;
            return _shop.FindBoosterOffer(id);
        }

        private void UpdateDailyGiftAnimation(bool canClaim)
        {
            if (!canClaim || !gameObject.activeInHierarchy || dailyGiftIcon == null)
            {
                KillDailyGiftTweens(resetTransform: true);
                return;
            }

            bool alreadyRunning = (_dailyGiftPulseTween != null && _dailyGiftPulseTween.IsActive())
                               || (_dailyGiftRockTween != null && _dailyGiftRockTween.IsActive());
            if (alreadyRunning) return;

            KillDailyGiftTweens(resetTransform: true);

            var rt = dailyGiftIcon.rectTransform;
            _dailyGiftPulseTween = rt
                .DOScale(1.12f, 0.44f)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);
            rt.localEulerAngles = new Vector3(0f, 0f, -6f);
            _dailyGiftRockTween = rt
                .DOLocalRotate(new Vector3(0f, 0f, 6f), 0.34f)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo)
                .SetUpdate(true);
        }

        private void KillDailyGiftTweens(bool resetTransform)
        {
            _dailyGiftPulseTween?.Kill();
            _dailyGiftPulseTween = null;
            _dailyGiftRockTween?.Kill();
            _dailyGiftRockTween = null;

            if (resetTransform && dailyGiftIcon != null)
            {
                var rt = dailyGiftIcon.rectTransform;
                rt.DOKill();
                rt.localScale = Vector3.one;
                rt.localEulerAngles = Vector3.zero;
            }
        }

        private void OnDailyGiftClicked()
        {
            if (_shop != null && _shop.ClaimGift(out var reward))
            {
                Refresh();
                if (dailyGiftIcon != null)
                {
                    dailyGiftIcon.rectTransform.DOPunchScale(Vector3.one * 0.2f, 0.32f, 6, 0.7f).SetUpdate(true);
                }
                ShowRewardPopup(reward, "DAILY GIFT!");
            }
        }

        private void OnDragonPassBuyClicked()
        {
            if (_shop == null) return;
            string pid = _shop.Catalog.dragonPassProductId;
            if (_iap != null)
            {
                _iap.Buy(pid, success =>
                {
                    // IAPService already fulfilled the purchase (ProcessPurchase -> ShopService.Fulfill).
                    if (success)
                    {
                        Toast.Show("Dragon's Pass Activated!");
                        Refresh();
                    }
                });
            }
            else
            {
                Toast.Show("Store unavailable");
            }
        }

        private void OnDragonPassClaimClicked()
        {
            if (_shop != null && _shop.ClaimPass())
            {
                Refresh();
                ShowRewardPopup(_shop.Catalog.dragonPassDaily, "ui.shop.dragon_pass");
            }
        }

        private void OnBuyBooster(BoosterId id)
        {
            var offer = FindOffer(id);
            if (offer == null) return;
            if (_shop.BuyBooster(offer))
            {
                var mgr = LocalizationManager.Instance;
                var def = GameServices.Config != null ? GameServices.Config.boosters.Get(id) : null;
                string bName = def != null ? (mgr != null ? mgr.Get(def.displayName) : def.displayName) : id.ToString();
                Toast.Show("Purchased {0}x {1}!", offer.amount, bName);
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_SHOP_PURCHASE);
                Refresh();
            }
            else
            {
                Toast.Show("Not enough gems!");
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
            }
        }

        private void OnBuyGemPack(int index)
        {
            if (_shop == null || index >= _shop.Catalog.gemPacks.Length) return;
            var pack = _shop.Catalog.gemPacks[index];
            if (_iap != null)
            {
                _iap.Buy(pack.productId, success =>
                {
                    // IAPService already fulfilled the purchase (ProcessPurchase -> ShopService.Fulfill).
                    if (success)
                    {
                        Toast.Show("Added {0} Gems!", pack.gems);
                        Refresh();
                    }
                });
            }
            else
            {
                Toast.Show("Store unavailable");
            }
        }

        private void OnBronzeChestCardClicked()
        {
            if (_shop == null || _shop.Catalog.chests.Length == 0) return;
            var chest = _shop.Catalog.chests[0];
            var mgr = LocalizationManager.Instance;
            string watchText = mgr != null ? mgr.Get("ui.shop.watch", "WATCH") : "WATCH";
            ShowChestInfo(chest, watchText, () => ConfirmBronzeChest(chest));
        }

        private void OnBronzeChestButtonClicked()
        {
            if (_shop == null || _shop.Catalog.chests.Length == 0) return;
            var chest = _shop.Catalog.chests[0];
            if (_shop.ChestAdClaimsLeft(chest) <= 0)
            {
                Toast.Show("No more free chests today!");
                return;
            }
            ConfirmBronzeChest(chest);
        }

        private void ConfirmBronzeChest(ShopCatalog.Chest chest)
        {
            if (_shop.ChestAdClaimsLeft(chest) <= 0)
            {
                Toast.Show("No more free chests today!");
                return;
            }
            var ads = Services.Get<AdService>();
            if (ads != null)
            {
                ads.ShowRewarded(Placements.FreeChestAd, () =>
                {
                    var rewards = _shop.OpenAdChest(chest);
                    if (rewards != null) ShowOpenChest(ChestKind.Bronze, rewards);
                    Refresh();
                }, () => Toast.Show("Ad not ready"));
            }
            else
            {
                Toast.Show("Ad not ready");
            }
        }

        private void OnSilverChestCardClicked()
        {
            if (_shop == null || _shop.Catalog.chests.Length < 2) return;
            var chest = _shop.Catalog.chests[1];
            ShowChestInfo(chest, $"{chest.gemCost}", () => ConfirmSilverChest(chest));
        }

        private void OnSilverChestButtonClicked()
        {
            if (_shop == null || _shop.Catalog.chests.Length < 2) return;
            var chest = _shop.Catalog.chests[1];
            ConfirmSilverChest(chest);
        }

        private void ConfirmSilverChest(ShopCatalog.Chest chest)
        {
            var rewards = _shop.BuyChest(chest);
            if (rewards == null)
            {
                Toast.Show("Not enough gems!");
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                return;
            }
            ShowOpenChest(ChestKind.Silver, rewards);
            Refresh();
        }

        private void ShowChestInfo(ShopCatalog.Chest chest, string confirmText, Action onConfirm, Sprite customIcon = null)
        {
            var router = Services.Get<UIRouter>();
            var popup = router != null ? router.Get<ChestInfoPopup>() : null;
            if (popup == null)
            {
                Debug.LogWarning("[Shop] ChestInfoPopup missing - run CarpFlow/Build Feature Popups. Opening directly.");
                onConfirm?.Invoke();
                return;
            }
            popup.Setup(chest, confirmText, onConfirm, customIcon);
            router.Show<ChestInfoPopup>();
        }

        private void ShowOpenChest(ChestKind kind, Reward[] rewards)
        {
            var router = Services.Get<UIRouter>();
            var popup = router != null ? router.Get<OpenChestPopup>() : null;
            if (popup == null)
            {
                // Fallback when the popup is missing from the scene.
                Toast.Show($"Chest Opened! {Describe(rewards)}");
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
                return;
            }
            popup.Setup(kind, rewards);
            router.Show<OpenChestPopup>();
        }

        private static string Describe(Reward[] rewards)
        {
            if (rewards == null || rewards.Length == 0) return string.Empty;
            var parts = new string[rewards.Length];
            for (int i = 0; i < rewards.Length; i++) parts[i] = $"+{rewards[i].amount} {rewards[i].type}";
            return string.Join(", ", parts);
        }

        private void ShowRewardPopup(Reward reward, string title = null)
        {
            var router = Services.Get<UIRouter>();
            var popup = router != null ? router.Get<RewardInfoPopup>() : null;
            if (popup != null)
            {
                var mgr = LocalizationManager.Instance;
                string resolvedTitle = !string.IsNullOrEmpty(title)
                    ? (mgr != null ? mgr.Get(title) : title)
                    : (mgr != null ? mgr.Get("ui.common.congratulations", "CONGRATULATIONS!") : "CONGRATULATIONS!");
                popup.Setup(reward, resolvedTitle, Refresh);
                router.Show<RewardInfoPopup>();
            }
            else
            {
                Toast.Show("Claimed {0} {1}!", reward.amount, reward.type);
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
            }
        }
    }
}
