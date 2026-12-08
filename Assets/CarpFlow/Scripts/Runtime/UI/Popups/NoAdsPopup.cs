using CarpFlow.Core;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// No Ads promotion popup allowing the player to remove forced interstitial & banner ads.
    /// </summary>
    public class NoAdsPopup : UIPopup
    {
        [Header("Price / Button")]
        [SerializeField] private Button buyButton;
        [SerializeField] private TMP_Text priceText;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button restoreButton;

        protected override void Awake()
        {
            base.Awake();
            if (buyButton != null) buyButton.onClick.AddListener(OnBuyClicked);
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (restoreButton != null) restoreButton.onClick.AddListener(OnRestoreClicked);
        }

        protected override void OnShow()
        {
            base.OnShow();
            var shop = Services.Get<ShopService>();
            var iap = Services.Get<IAPService>();
            if (shop != null && priceText != null)
            {
                string pid = shop.Catalog.noAdsProductId;
                priceText.text = iap != null ? iap.GetPrice(pid, shop.Catalog.noAdsPriceLabel) : shop.Catalog.noAdsPriceLabel;
            }
        }

        private void OnBuyClicked()
        {
            var shop = Services.Get<ShopService>();
            var iap = Services.Get<IAPService>();
            if (shop == null) return;

            string pid = shop.Catalog.noAdsProductId;
            if (iap != null)
            {
                iap.Buy(pid, success =>
                {
                    // IAPService already fulfilled the purchase (ProcessPurchase -> ShopService.Fulfill).
                    if (success)
                    {
                        Toast.Show("Ads Removed! Thank you!");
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

        private void OnRestoreClicked()
        {
            var iap = Services.Get<IAPService>();
            if (iap != null)
            {
                iap.RestorePurchases();
                Toast.Show("Restoring purchases...");
            }
        }
    }
}
