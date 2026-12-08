using System;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Extension;

namespace CarpFlow.Core
{
    /// <summary>
    /// Unity IAP wrapper. Product ids come from <see cref="ShopCatalog"/>. Fulfilment is delegated to a callback
    /// (ShopService) so restored / deferred purchases are granted the same way as fresh ones.
    /// In the Editor purchases succeed instantly when the store is not initialized.
    /// </summary>
    public class IAPService : IDetailedStoreListener
    {
        private IStoreController _controller;
        private IExtensionProvider _extensions;
        private Action<string, DateTime?> _fulfill;
        private string _passProductId;
        private int _passDays;
        private Action<bool> _pending;
        private string _pendingProductId;

        public bool IsReady => _controller != null;

        public void Init(ShopCatalog catalog, Action<string, DateTime?> fulfill)
        {
            _fulfill = fulfill;
            _passProductId = catalog.dragonPassProductId;
            _passDays = catalog.dragonPassDays;
            try
            {
                var builder = ConfigurationBuilder.Instance(StandardPurchasingModule.Instance());
                foreach (var p in catalog.gemPacks) builder.AddProduct(p.productId, ProductType.Consumable);
                if (!string.IsNullOrEmpty(catalog.noAdsProductId)) builder.AddProduct(catalog.noAdsProductId, ProductType.NonConsumable);
                if (!string.IsNullOrEmpty(catalog.starterPackProductId)) builder.AddProduct(catalog.starterPackProductId, ProductType.NonConsumable);
                if (!string.IsNullOrEmpty(catalog.dragonPassProductId)) builder.AddProduct(catalog.dragonPassProductId, ProductType.Subscription);
                var chCfg = GameServices.Config?.chapterMonetization;
                if (chCfg?.chapters != null)
                {
                    foreach (var ch in chCfg.chapters)
                    {
                        if (ch == null || ch.isDefaultFree) continue;
                        if (!string.IsNullOrEmpty(ch.basicIapProductId)) builder.AddProduct(ch.basicIapProductId, ProductType.NonConsumable);
                        if (!string.IsNullOrEmpty(ch.bundleIapProductId)) builder.AddProduct(ch.bundleIapProductId, ProductType.NonConsumable);
                        if (!string.IsNullOrEmpty(ch.shopIapProductId)) builder.AddProduct(ch.shopIapProductId, ProductType.NonConsumable);
                    }
                }
                UnityPurchasing.Initialize(this, builder);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[IAP] init skipped: {e.Message}");
            }
        }

        public string GetPrice(string productId, string fallback)
        {
#if UNITY_EDITOR
            return fallback;
#else
            var p = _controller?.products.WithID(productId);
            return p != null
                   && p.availableToPurchase
                   && p.metadata.localizedPrice > 0.01m
                   && !string.IsNullOrEmpty(p.metadata.localizedPriceString)
                ? p.metadata.localizedPriceString
                : fallback;
#endif
        }

        public void Buy(string productId, Action<bool> onResult)
        {
            if (_controller == null)
            {
#if UNITY_EDITOR
                Debug.Log($"[IAP] (editor) simulated purchase {productId}");
                _fulfill?.Invoke(productId, productId == _passProductId ? DateTime.UtcNow.AddDays(_passDays) : null);
                EventBus<IapPurchaseEvent>.Raise(new IapPurchaseEvent { productId = productId, success = true, message = "editor" });
                onResult?.Invoke(true);
#else
                onResult?.Invoke(false);
#endif
                return;
            }

            if (_pendingProductId != null)
            {
                onResult?.Invoke(false);
                return;
            }

            _pending = onResult;
            _pendingProductId = productId;
            _controller.InitiatePurchase(productId);
        }

        public void RestorePurchases(Action<bool> onComplete = null)
        {
#if UNITY_IOS || UNITY_STANDALONE_OSX
            _extensions?.GetExtension<IAppleExtensions>()?.RestoreTransactions(result => onComplete?.Invoke(result));
#else
            onComplete?.Invoke(true);
#endif
        }

        public void OnInitialized(IStoreController controller, IExtensionProvider extensions)
        {
            _controller = controller;
            _extensions = extensions;
            var pass = controller.products.WithID(_passProductId);
            if (pass != null && pass.hasReceipt)
            {
                var expiry = PassExpiry(pass);
                if (expiry.HasValue) _fulfill?.Invoke(_passProductId, expiry);
            }
        }

        public void OnInitializeFailed(InitializationFailureReason error) =>
            Debug.LogWarning($"[IAP] init failed: {error}");

        public void OnInitializeFailed(InitializationFailureReason error, string message) =>
            Debug.LogWarning($"[IAP] init failed: {error} {message}");

        public PurchaseProcessingResult ProcessPurchase(PurchaseEventArgs args)
        {
            var product = args.purchasedProduct;
            string id = product.definition.id;
            DateTime? expiry = id == _passProductId ? PassExpiry(product) : null;
#if UNITY_EDITOR
            if (id == _passProductId && !expiry.HasValue) expiry = DateTime.UtcNow.AddDays(_passDays);
#endif
            bool success = id != _passProductId || expiry > DateTime.UtcNow;
            if (success) _fulfill?.Invoke(id, expiry);
            EventBus<IapPurchaseEvent>.Raise(new IapPurchaseEvent { productId = id, success = success });
            CompleteRequest(id, success);
            // Keep the transaction available for retry if the store receipt could not be read.
            return id == _passProductId && !expiry.HasValue
                ? PurchaseProcessingResult.Pending
                : PurchaseProcessingResult.Complete;
        }

        private static DateTime? PassExpiry(Product product)
        {
            try
            {
                var info = new SubscriptionManager(product, null).getSubscriptionInfo();
                if (info == null) return null;
                var expiry = info.getExpireDate();
                return expiry == DateTime.MinValue ? null : expiry.ToUniversalTime();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[IAP] Could not read pass expiry: {e.Message}");
                return null;
            }
        }

        public void OnPurchaseFailed(Product product, PurchaseFailureReason reason) => Fail(product, reason.ToString());

        public void OnPurchaseFailed(Product product, PurchaseFailureDescription description) => Fail(product, description.message);

        private void Fail(Product product, string msg)
        {
            Debug.LogWarning($"[IAP] purchase failed: {msg}");
            EventBus<IapPurchaseEvent>.Raise(new IapPurchaseEvent { productId = product?.definition?.id, success = false, message = msg });
            CompleteRequest(product?.definition?.id, false);
        }

        private void CompleteRequest(string productId, bool success)
        {
            if (_pendingProductId == null || productId != null && _pendingProductId != productId) return;
            var callback = _pending;
            _pending = null;
            _pendingProductId = null;
            callback?.Invoke(success);
        }
    }
}
