using System.Text;
using GoogleMobileAds.Api;
using Sperush;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Sperush.Advertisement.Admob
{
    /// <summary>
    /// Panel debug AdMob: xem ad unit đã cấu hình và thử show qua <see cref="IAdService"/> (tương tự flow Panel MAX).
    /// </summary>
    class PanelAdMobDebugger : MonoBehaviour
    {
        const int SortOrder = 40000;

        Text _infoText;
        Font _font;

        static PanelAdMobDebugger _openInstance;

        void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null)
            {
                _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
        }

        void Update()
        {
            RefreshInfoText();
        }

        void RefreshInfoText()
        {
            if (_infoText == null)
            {
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine("<b>SperushSetting — AdmobAdData</b>");
            AppendAdUnitBlock(sb, TryGetSettingAdmobData());
            sb.AppendLine();
            sb.AppendLine("<b>AdConfig_AdmobDefault</b>");
            AppendAdUnitBlock(sb, TryGetAdConfigData());
            sb.AppendLine();
            sb.AppendLine("<b>Remote Config</b>");
            AppendRemotePlatformLine(sb);
            sb.AppendLine();
            sb.AppendLine("<b>IAdService</b>");
            if (IAdService.Exist)
            {
                var ads = IAdService.Instance;
                sb.AppendLine($"Interstitial ready: {ads.IsInterstitialReady}");
                sb.AppendLine($"Rewarded ready: {ads.IsRewardedVideoReady}");
                sb.AppendLine($"Banner showing: {ads.IsBannerShowing}");
                sb.AppendLine($"Banner height: {ads.BannerHeight:F0}");
            }
            else
            {
                sb.AppendLine("(chưa đăng ký IAdService)");
            }

            sb.AppendLine();
            sb.AppendLine($"<b>AdStatic.ActiveAdProvider</b>: {AdStatic.ActiveAdProvider}");

            _infoText.text = sb.ToString();
        }

        static AdUnitData TryGetSettingAdmobData()
        {
            try
            {
                return SperushSetting.Instance != null ? SperushSetting.Instance.AdmobAdData : null;
            }
            catch
            {
                return null;
            }
        }

        static AdUnitData TryGetAdConfigData()
        {
            try
            {
                return AdConfig_AdmobDefault.Instance != null ? AdConfig_AdmobDefault.Instance.AdUnitData : null;
            }
            catch
            {
                return null;
            }
        }

        static void AppendRemotePlatformLine(StringBuilder sb)
        {
            if (!IRemoteConfig.Exist)
            {
                sb.AppendLine("ad_platform_provider: (IRemoteConfig không có)");
                return;
            }

            var v = IRemoteConfig.Instance.GetRemoteConfigData("ad_platform_provider", "");
            sb.AppendLine(string.IsNullOrEmpty(v) ? "ad_platform_provider: (empty)" : $"ad_platform_provider: {v}");
        }

        static void AppendAdUnitBlock(StringBuilder sb, AdUnitData d)
        {
            if (d == null)
            {
                sb.AppendLine("(null / không đọc được)");
                return;
            }

            sb.AppendLine($"interstitialId: {Fmt(d.interstitialId)}");
            sb.AppendLine($"rewardedVideoId: {Fmt(d.rewardedVideoId)}");
            sb.AppendLine($"bannerId: {Fmt(d.bannerId)}");
            sb.AppendLine($"IsDataValid: {d.IsDataValid()}");
        }

        static string Fmt(string s) => string.IsNullOrEmpty(s) ? "<color=#888>(empty)</color>" : s;

        internal static void Show()
        {
            if (_openInstance != null)
            {
                _openInstance.transform.SetAsLastSibling();
                return;
            }

            EnsureEventSystem();

            var root = new GameObject(nameof(PanelAdMobDebugger));
            DontDestroyOnLoad(root);
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortOrder;
            root.AddComponent<GraphicRaycaster>();
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            var panel = root.AddComponent<PanelAdMobDebugger>();
            _openInstance = panel;
            panel.BuildUi();
        }

        static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null)
            {
                return;
            }

            var es = new GameObject("EventSystem");
            DontDestroyOnLoad(es);
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        void BuildUi()
        {
            var canvas = GetComponent<Canvas>();

            var dim = CreateUiObject("Dim", canvas.transform);
            StretchFull(dim.GetComponent<RectTransform>());
            dim.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
            dim.AddComponent<Button>().onClick.AddListener(Close);

            var card = CreateUiObject("Card", canvas.transform);
            var cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.05f, 0.08f);
            cardRt.anchorMax = new Vector2(0.95f, 0.92f);
            cardRt.offsetMin = Vector2.zero;
            cardRt.offsetMax = Vector2.zero;
            card.AddComponent<Image>().color = new Color(0.12f, 0.12f, 0.14f, 0.98f);
            var cardLayout = card.AddComponent<VerticalLayoutGroup>();
            cardLayout.padding = new RectOffset(12, 12, 12, 12);
            cardLayout.spacing = 8;
            cardLayout.childAlignment = TextAnchor.UpperCenter;
            cardLayout.childControlHeight = true;
            cardLayout.childForceExpandHeight = false;
            cardLayout.childControlWidth = true;
            cardLayout.childForceExpandWidth = true;

            var scrollGo = CreateUiObject("Scroll", card.transform);
            var scrollLe = scrollGo.AddComponent<LayoutElement>();
            scrollLe.flexibleHeight = 1f;
            scrollLe.minHeight = 200f;
            scrollGo.GetComponent<RectTransform>().sizeDelta = Vector2.zero;
            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            var viewport = CreateUiObject("Viewport", scrollGo.transform);
            StretchFull(viewport.GetComponent<RectTransform>());
            viewport.AddComponent<Image>().color = new Color(0.08f, 0.08f, 0.1f, 1f);
            viewport.AddComponent<Mask>().showMaskGraphic = false;
            scroll.viewport = viewport.GetComponent<RectTransform>();

            var content = CreateUiObject("Content", viewport.transform);
            var contentRt = content.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0, 0);
            content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = contentRt;

            var textGo = CreateUiObject("InfoText", content.transform);
            textGo.AddComponent<LayoutElement>().minHeight = 320f;
            textGo.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 0);
            _infoText = textGo.AddComponent<Text>();
            _infoText.font = _font;
            _infoText.fontSize = 24;
            _infoText.color = Color.white;
            _infoText.supportRichText = true;
            _infoText.alignment = TextAnchor.UpperLeft;
            _infoText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _infoText.verticalOverflow = VerticalWrapMode.Overflow;

            var btnHost = CreateUiObject("Buttons", card.transform);
            btnHost.AddComponent<LayoutElement>().preferredHeight = 340f;
            var btnV = btnHost.AddComponent<VerticalLayoutGroup>();
            btnV.spacing = 6;
            btnV.childAlignment = TextAnchor.MiddleCenter;
            btnV.childControlHeight = true;
            btnV.childForceExpandHeight = false;
            btnV.childControlWidth = true;
            btnV.childForceExpandWidth = true;
            btnV.padding = new RectOffset(4, 4, 4, 4);

            AddButton(btnHost.transform, "Đóng", Close);
            AddButton(btnHost.transform, "Show Interstitial", () => TryAd(s => s.ShowInterstitial("admob_panel", () => { })));
            AddButton(btnHost.transform, "Show Rewarded", () => TryAd(s => s.ShowRewardedVideo("admob_panel", () => { })));
            AddButton(btnHost.transform, "Show Banner", () => TryAd(s => s.ShowBanner()));
            AddButton(btnHost.transform, "Hide Banner", () => TryAd(s => s.HideBanner()));
            AddButton(btnHost.transform, "AdMob Inspector", OpenInspector);

            RefreshInfoText();
        }

        static void TryAd(System.Action<IAdService> action)
        {
            if (!IAdService.Exist)
            {
                Debug.LogWarning("[PanelAdMobDebugger] IAdService chưa có.");
                return;
            }

            action(IAdService.Instance);
        }

        static void OpenInspector()
        {
            MobileAds.OpenAdInspector(error =>
            {
                if (error != null)
                {
                    Debug.LogWarning("[PanelAdMobDebugger] Ad Inspector: " + error.GetMessage());
                }
            });
        }

        void Close()
        {
            if (_openInstance == this)
            {
                _openInstance = null;
            }

            Destroy(gameObject);
        }

        void AddButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            var row = CreateUiObject(label, parent);
            row.AddComponent<LayoutElement>().preferredHeight = 48f;
            row.AddComponent<Image>().color = new Color(0.22f, 0.45f, 0.75f, 1f);
            var btn = row.AddComponent<Button>();
            btn.onClick.AddListener(onClick);

            var textGo = CreateUiObject("Text", row.transform);
            StretchFull(textGo.GetComponent<RectTransform>());
            var txt = textGo.AddComponent<Text>();
            txt.font = _font;
            txt.fontSize = 26;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.text = label;
        }

        static GameObject CreateUiObject(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            return go;
        }

        static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        void OnDestroy()
        {
            if (_openInstance == this)
            {
                _openInstance = null;
            }
        }
    }
}
