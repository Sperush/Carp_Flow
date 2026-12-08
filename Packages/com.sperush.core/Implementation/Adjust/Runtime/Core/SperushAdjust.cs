using System;
using System.Collections.Generic;
using System.Linq;
using AdjustSdk;
using JetBrains.Annotations;
using UnityEngine;
#if SPERUSH_IAP_PURCHASING_4 || SPERUSH_IAP_PURCHASING_5
using UnityEngine.Purchasing;
#endif

namespace Sperush.Adjust
{
    partial class SperushAdjust : MonoBehaviour, IAdjustService, IAdjustEventCallbackListProvider
    {
        internal static SperushAdjust Instance { get; private set; }

        private readonly string[] _iapCampaigns = { "iap", "diversity_iap" };
        private readonly string[] _blendedCampaigns = { "blended", "bld", "hybrid", "diversity_blended" };
        private readonly string[] _googleCampaigns = { "gg", "diversity_gg" };
        private readonly string[] _tapjoyCampaigns = { "tapjoy" };
        private readonly string _MintegralCampaigns = "mtg";
        private readonly string _ApplovinCampaigns = "alv";
        private readonly string _GoogleCampaigns = "gg";
        private readonly string _orangicCampaign = "organic";
        private readonly string[] _googleCampaignsExclude = { "br", "mx" };

        [SerializeField] private string editorCampaign = "editor_campaign";
        [SerializeField] private string editorAdjustId = "editor_adjust_id";

        public string AppToken { get; private set; }
        public string IAPToken { get; private set; }
        public AdjustEnvironment Environment { get; private set; }

        private AdjustConfigData _configData;

        private List<EventWithStatus> _eventWithStatusList = new List<EventWithStatus>();
        [CanBeNull] public string CampaignName { get; private set; }
        [CanBeNull] public string AdjustId { get; private set; }

        private void Awake()
        {
            Instance = this;
            IAdjustService.Set(this);
            IAdjustEventCallbackListProvider.Set(this);
        }

        private void Start()
        {
            InitAdjust();

#if SPERUSH_IAP_PURCHASING_4 || SPERUSH_IAP_PURCHASING_5
            InitPurchasing();
#endif
        }

        void InitAdjust()
        {
            _configData = SperushSetting.Instance.AdjustData;

            AppToken = _configData.AppToken;
            IAPToken = _configData.IapToken;
            if (string.IsNullOrEmpty(AppToken))
            {
                AdjustDebugger.LogError("AppToken is not set, please check SperushSetting.Instance.AdjustData");
                return;
            }

#if DEVELOPMENT_BUILD
            Environment = AdjustEnvironment.Sandbox;
#else
            Environment = IsForceSandboxMode ? AdjustEnvironment.Sandbox : _configData.Environment;
#endif
            AdjustSdk.AdjustConfig adjustConfig = new AdjustSdk.AdjustConfig(_configData.AppToken, Environment);
#if DEVELOPMENT_BUILD
            adjustConfig.LogLevel = AdjustLogLevel.Verbose;
#else
            adjustConfig.LogLevel = _configData.LogLevel;
#endif
            adjustConfig.EventSuccessDelegate += EventSuccessCallback;
            adjustConfig.EventFailureDelegate += EventFailureCallback;
            adjustConfig.AttributionChangedDelegate += AttributionChangedDelegate;

            AdjustSdk.Adjust.InitSdk(adjustConfig);
            AdjustSdk.Adjust.GetAdid(OnGetAdId);
            AdjustSdk.Adjust.GetAttribution(OnGetAttribution);
            AdjustDebugger.LogInfo("Init Adjust: " + AppToken + "-" + Environment);
        }

        private void EventFailureCallback(AdjustEventFailure failEvent)
        {
            AdjustDebugger.LogInfo("Adjust Failed Event: " + failEvent.EventToken);
            AdjustDebugger.LogInfo(failEvent.Timestamp);
            var eventWithStatus = new EventWithStatus
            {
                EventToken = failEvent.EventToken,
                Timestamp = failEvent.Timestamp,
                IsSuccess = false,
                Message = failEvent.Message,
                JsonResponse = failEvent.JsonResponse
            };
            _eventWithStatusList.Add(eventWithStatus);
        }

        private void EventSuccessCallback(AdjustEventSuccess successEvent)
        {
            AdjustDebugger.LogInfo("Adjust Success Event: " + successEvent.EventToken);
            AdjustDebugger.LogInfo(successEvent.Timestamp);
            var eventWithStatus = new EventWithStatus
            {
                EventToken = successEvent.EventToken,
                Timestamp = successEvent.Timestamp,
                IsSuccess = true,
                Message = successEvent.Message,
                JsonResponse = successEvent.JsonResponse
            };
            _eventWithStatusList.Add(eventWithStatus);
        }

#if SPERUSH_IAP_PURCHASING_4 || SPERUSH_IAP_PURCHASING_5
        void InitPurchasing()
        {
            if (!IIapService.Exist)
            {
                AdjustDebugger.LogWarning("IapService is not exist, please check if you have implemented IIapService.");
                return;
            }

            IIapService.Instance.RegisterOnPurchaseSuccess(TrackEventIap);
        }
#endif


        private void OnGetAdId(string adId)
        {
            if (string.IsNullOrEmpty(adId)) return;
            AdjustId = adId;
            AdjustDebugger.LogInfo("Adjust AdId: " + adId);
        }

        private void AttributionChangedDelegate(AdjustAttribution attribution)
        {
            AdjustDebugger.LogInfo("Adjust Attribution Changed: " + attribution.Campaign);
            OnGetAttribution(attribution);
        }

        private void OnGetAttribution(AdjustAttribution attribution)
        {
            AdjustDebugger.LogInfo("Adjust Attribution Changed");
            if (attribution == null) return;
            AdjustDebugger.LogInfo("Adjust Attribution Changed: " + attribution.Campaign);
            if (string.IsNullOrEmpty(attribution.Campaign)) return;
            CampaignName = attribution.Campaign;
            if (string.IsNullOrEmpty(CampaignName)) return;
            AdjustDebugger.LogInfo("Adjust Campaign: " + CampaignName);
        }

        public void TrackAdRevenue(AdjustAdRevenue adRevenue)
        {
            // if (AntiCheat.IsCheater) return;
            AdjustSdk.Adjust.TrackAdRevenue(adRevenue);
        }

        public void TrackEvent(string adjustToken)
        {
            // if (AntiCheat.IsCheater) return;
            var adjustEvent = new AdjustEvent(adjustToken);
            AdjustSdk.Adjust.TrackEvent(adjustEvent);
  
        }
#if SPERUSH_IAP_PURCHASING_5                       
        public void TrackEventIap(Order order)
        {
            if (AntiCheat.IsCheater) return;
            if (order == null)
            {
                AdjustDebugger.LogWarning("TrackEventIap (IAP v5): order is null.");
                return;
            }
            if (AntiCheat.IsCheater) return;
            var product = order.CartOrdered?.Items()?.FirstOrDefault()?.Product;
            var orderInfo = order.Info;
            var lPrice =
                product?.metadata?.localizedPrice ?? 0;
            var price = decimal.ToDouble(lPrice);
            var currencyCode =
                product?.metadata?.isoCurrencyCode ?? "";
            var transactionId = orderInfo?.TransactionID ?? "";
            var productId = product?.definition?.id ?? "";
            var receiptDict = (Dictionary<string,
                object>)MiniJson.JsonDecode(orderInfo?.Receipt ?? "");
            var payload = (null != receiptDict && receiptDict.ContainsKey("Payload"))
                ? (string)receiptDict["Payload"]
                : "";

            var adjustEvent = new AdjustEvent(_configData.IapToken);
            adjustEvent.SetRevenue(price * 0.65f, currencyCode);
            adjustEvent.ProductId = productId;
            adjustEvent.AddCallbackParameter("tax_included", "TRUE");
            adjustEvent.AddCallbackParameter("tax_amount", "0.65");

#if UNITY_IOS
            adjustEvent.TransactionId = transactionId;
            AdjustSdk.Adjust.VerifyAndTrackAppStorePurchase(adjustEvent,OnVerifyAndTrackPlayStorePurchase);
#elif UNITY_ANDROID || UNITY_STANDALONE_WIN

            var jsonDetailsDict = (!string.IsNullOrEmpty(payload))
                ? (Dictionary<string, object>)MiniJson.JsonDecode(payload)
                : null;
            var json = (jsonDetailsDict != null && jsonDetailsDict.ContainsKey("json"))
                ? (string)jsonDetailsDict["json"]
                : "";
            var gpDetailsDict = (!string.IsNullOrEmpty(json))
                ? (Dictionary<string, object>)MiniJson.JsonDecode(json)
                : null;
            var purchaseToken = (null != gpDetailsDict && gpDetailsDict.ContainsKey("purchaseToken"))
                ? (string)gpDetailsDict["purchaseToken"]
                : "";
            adjustEvent.PurchaseToken = purchaseToken;
            AdjustSdk.Adjust.VerifyAndTrackPlayStorePurchase(adjustEvent, OnVerifyAndTrackPlayStorePurchase);
#endif
            AdjustDebugger.LogInfo(
                $"Track IAP: {productId}, price: {price}, currency: {currencyCode}, transactionId: {transactionId}, payload: {payload}, purchaseToken: {adjustEvent.PurchaseToken}");
        }
#elif SPERUSH_IAP_PURCHASING_4
        public void TrackEventIap(PurchaseEventArgs purchaseEventArgs)
        {
            AdjustDebugger.LogInfo("Verify IAP: " + purchaseEventArgs.purchasedProduct.definition.id);
            // if (AntiCheat.IsCheater) return;

            var lPrice =
                purchaseEventArgs.purchasedProduct.metadata.localizedPrice;
            var price = decimal.ToDouble(lPrice);
            var currencyCode =
                purchaseEventArgs.purchasedProduct.metadata.isoCurrencyCode;
            var transactionId = purchaseEventArgs.purchasedProduct.transactionID;
            var productId = purchaseEventArgs.purchasedProduct.definition.id;
            var receiptDict = (Dictionary<string,
                object>)MiniJson.JsonDecode(purchaseEventArgs.purchasedProduct.receipt);
            var payload = (null != receiptDict && receiptDict.ContainsKey("Payload"))
                ? (string)receiptDict["Payload"]
                : "";

            var adjustEvent = new AdjustEvent(_configData.IapToken);
            adjustEvent.SetRevenue(price * 0.65f, currencyCode);
            adjustEvent.ProductId = productId;
            adjustEvent.AddCallbackParameter("tax_included", "TRUE");
            adjustEvent.AddCallbackParameter("tax_amount", "0.65");

#if UNITY_IOS
            adjustEvent.TransactionId = transactionId;
            AdjustSdk.Adjust.VerifyAndTrackAppStorePurchase(adjustEvent,OnVerifyAndTrackPlayStorePurchase);
#elif UNITY_ANDROID || UNITY_STANDALONE_WIN

            var jsonDetailsDict = (!string.IsNullOrEmpty(payload))
                ? (Dictionary<string, object>)MiniJson.JsonDecode(payload)
                : null;
            var json = (jsonDetailsDict != null && jsonDetailsDict.ContainsKey("json"))
                ? (string)jsonDetailsDict["json"]
                : "";
            var gpDetailsDict = (!string.IsNullOrEmpty(json))
                ? (Dictionary<string, object>)MiniJson.JsonDecode(json)
                : null;
            var purchaseToken = (null != gpDetailsDict && gpDetailsDict.ContainsKey("purchaseToken"))
                ? (string)gpDetailsDict["purchaseToken"]
                : "";
            adjustEvent.PurchaseToken = purchaseToken;
            AdjustSdk.Adjust.VerifyAndTrackPlayStorePurchase(adjustEvent, OnVerifyAndTrackPlayStorePurchase);
#endif
            AdjustDebugger.LogInfo(
                $"Track IAP: {productId}, price: {price}, currency: {currencyCode}, transactionId: {transactionId}, payload: {payload}, purchaseToken: {adjustEvent.PurchaseToken}");
        }

#endif

        void OnVerifyAndTrackPlayStorePurchase(AdjustPurchaseVerificationResult result)
        {
            AdjustDebugger.LogInfo("Verification status: " + result.VerificationStatus);
            AdjustDebugger.LogInfo("Code: " + result.Code);
            AdjustDebugger.LogInfo("Message: " + result.Message);
        }

        public string GetCampaign()
        {
            return Application.isEditor ? editorCampaign :
                string.IsNullOrEmpty(CampaignName) ? null : CampaignName;
        }

        public string GetAdjustId()
        {
            return Application.isEditor ? editorAdjustId :
                string.IsNullOrEmpty(AdjustId) ? null : AdjustId;
        }

        public ECampaignType GetCampaignType()
        {
            if (string.IsNullOrEmpty(CampaignName) || string.IsNullOrWhiteSpace(CampaignName))
                return ECampaignType.Organic;

            var lowerCampName = CampaignName.ToLower();

            if (IsContains(_blendedCampaigns, lowerCampName))
            {
                return ECampaignType.Blended;
            }

            if (IsContains(_iapCampaigns, lowerCampName))
            {
                return ECampaignType.Iap;
            }

            if (IsContains(_googleCampaigns, lowerCampName) && IsContains(_googleCampaignsExclude, lowerCampName))
            {
                return ECampaignType.Ads;
            }

            if (IsContains(_googleCampaigns, lowerCampName) && !IsContains(_googleCampaignsExclude, lowerCampName))
            {
                return ECampaignType.Google;
            }

            if (IsContains(_tapjoyCampaigns, lowerCampName))
            {
                return ECampaignType.Tapjoy;
            }

            if (lowerCampName.Contains(_orangicCampaign))
            {
                return ECampaignType.Organic;
            }

            return ECampaignType.Ads;


            bool IsContains(string[] array, string value)
            {
                return array.Any(value.Contains);
            }
        }

        public ECampaignType GetCampaignTypeV2()
        {
            if (string.IsNullOrEmpty(CampaignName) || string.IsNullOrWhiteSpace(CampaignName))
                return ECampaignType.Organic;
            var split = CampaignName.ToLower().Split('_');
            var lowerCampName = split[0].ToLower();
            if (IsContains(_GoogleCampaigns, lowerCampName))
                return ECampaignType.Google;
            if (IsContains(_MintegralCampaigns, lowerCampName))
                return ECampaignType.Mintegral;
            if (IsContains(_ApplovinCampaigns, lowerCampName))
                return ECampaignType.Applovin;
            return ECampaignType.Organic;
            bool IsContains(string array, string value)
            {
                return array.Any(value.Contains);
            }
        }

        List<EventWithStatus> IAdjustEventCallbackListProvider.CallbackEventList => _eventWithStatusList;
    }

    // Class để wrap event với status

    struct EventWithStatus
    {
        public string EventToken { get; set; }
        public string Timestamp { get; set; }
        public bool IsSuccess { get; set; }
        public string Message { get; set; }

        public Dictionary<string, object> JsonResponse { get; set; }

        public string Status => IsSuccess
            ? "<color=#00FF00><b>✓ SUCCESS</b></color>"
            : "<color=#FF0000><b>✗ FAILURE</b></color>";

        public string TokenFormatted => $"<color=#FFFFFF>Token: {EventToken}</color>";
        public string TimeFormatted => $"<color=#FFFFFF>Time: {Timestamp}</color>";
        public string MessageFormatted => $"<color=#FFFFFF>Message: {Message}</color>";
    }
}