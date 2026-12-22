using System.Collections;
using CarpFlow.Core;
using CarpFlow.Localization;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Loading screen: initializes services, drives the progress bar, and smoothly loads CarpFlow_Main.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        /// <summary>Extra seconds (after the bar fills) to wait for Remote Config before falling back to local values.</summary>
        private const float MaxRemoteConfigWait = 3f;
        [Header("Legacy Progress References")]
        [SerializeField] private SlicedFilledImage progressSlider;
        [SerializeField] private TMP_Text progressText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text versionText;
        [SerializeField] private string nextSceneName = "CarpFlow_Main";
        [SerializeField] private GameConfig config;

        [Header("V4 Figma Splash & Animated Koi Wave Slider")]
        [SerializeField] private KoiWaveSlider koiWaveSlider;
        [SerializeField] private Image bottomReadabilityScrim;
        [SerializeField] private Image statusPillBg;
        [SerializeField] private Image statusPillBorder;
        [SerializeField] private RectTransform logoGroupTop;
        [SerializeField] private RectTransform bottomCluster;

        private bool _driveStatusText;
        private Canvas _rootCanvas;
        private Vector2 _logoBasePos;
        private Vector2 _bottomBasePos;
        private bool _hasSafeBaselines;
        private Rect _lastSafeArea;
        private int _lastScreenW = -1;
        private int _lastScreenH = -1;

        private void Awake()
        {
            Application.runInBackground = true;
            _rootCanvas = GetComponentInParent<Canvas>()?.rootCanvas;
            CacheSafeAreaBaselines();
            if (config != null)
            {
                GameServices.Init(config);
            }
        }

        private void Start()
        {
            if (config != null)
            {
                GameServices.Init(config);
            }

            var themeSvc = Services.Get<ThemeService>();
            if (themeSvc != null)
            {
                themeSvc.ApplyToScene(gameObject.scene);
                if (themeSvc.CurrentV4Theme != null)
                {
                    ApplyV4Theme(themeSvc.CurrentV4Theme);
                }
            }

            if (versionText != null && config != null)
            {
                versionText.text = koiWaveSlider != null
                    ? config.appVersion
                    : $"{config.appVersion}  -  CARP FLOW STUDIO";
            }

            ApplySafeArea();
            StartCoroutine(LoadRoutine());
        }

        private void Update()
        {
            if (Screen.width != _lastScreenW || Screen.height != _lastScreenH || Screen.safeArea != _lastSafeArea)
            {
                ApplySafeArea();
            }
        }

        private void CacheSafeAreaBaselines()
        {
            if (_hasSafeBaselines) return;
            _hasSafeBaselines = true;
            if (logoGroupTop != null) _logoBasePos = logoGroupTop.anchoredPosition;
            if (bottomCluster != null) _bottomBasePos = bottomCluster.anchoredPosition;
        }

        public void ApplySafeArea()
        {
            CacheSafeAreaBaselines();
            int sw = Screen.width > 0 ? Screen.width : 856;
            int sh = Screen.height > 0 ? Screen.height : 1852;
            Rect sa = Screen.safeArea.width > 0f && Screen.safeArea.height > 0f ? Screen.safeArea : new Rect(0f, 0f, sw, sh);
            _lastScreenW = sw;
            _lastScreenH = sh;
            _lastSafeArea = sa;

            var canvasRt = _rootCanvas != null ? _rootCanvas.transform as RectTransform : null;
            float canvasH = canvasRt != null && canvasRt.rect.height > 1f ? canvasRt.rect.height : 1852f;
            float topInset = Mathf.Max(0f, sh - sa.yMax) / sh * canvasH;
            float bottomInset = Mathf.Max(0f, sa.yMin) / sh * canvasH;

            if (logoGroupTop != null)
                logoGroupTop.anchoredPosition = _logoBasePos + new Vector2(0f, -topInset * 0.65f);
            if (bottomCluster != null)
                bottomCluster.anchoredPosition = _bottomBasePos + new Vector2(0f, bottomInset * 0.55f);
        }

        public void ApplyV4Theme(ThemeDefinition theme)
        {
            if (theme == null) return;

            if (bottomReadabilityScrim != null)
                bottomReadabilityScrim.color = new Color(theme.splashScrimColor.r, theme.splashScrimColor.g, theme.splashScrimColor.b, 1f);
            if (statusPillBg != null)
                statusPillBg.color = theme.splashStatusBgColor;
            if (statusPillBorder != null)
                statusPillBorder.color = theme.splashStatusBorderColor;
            if (statusText != null)
                statusText.color = theme.splashStatusTextColor;
            if (versionText != null)
                versionText.color = theme.splashVersionTextColor;
            if (koiWaveSlider != null)
                koiWaveSlider.ApplyTheme(theme);
        }

        private IEnumerator LoadRoutine()
        {
            _driveStatusText = statusText != null && statusText.GetComponent<LoadingDotEffect>() == null;
            if (koiWaveSlider != null) koiWaveSlider.SetProgress(0f, instant: true);
            if (progressSlider != null) progressSlider.fillAmount = 0f;
            if (progressText != null) progressText.text = "0%";
            if (_driveStatusText && statusText != null)
            {
                var mgr = LocalizationManager.Instance;
                statusText.text = mgr != null
                    ? mgr.GetWithFallback("ui.loading.status_fmt", "Loading pond & dragon gate ... 0%", 0)
                    : "Loading pond & dragon gate ... 0%";
                mgr?.ApplyFontAndMaterial(statusText);
            }

            string targetScene = string.IsNullOrEmpty(nextSceneName) ? "CarpFlow_Main" : nextSceneName;
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(targetScene);
            if (loadOp != null) loadOp.allowSceneActivation = false;

            float elapsed = 0f;
            float duration = config != null ? Mathf.Max(0.1f, config.durationLoading) : 1f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float timeProgress = Mathf.Clamp01(elapsed / duration);
                float sceneProgress = loadOp != null ? Mathf.Clamp01(loadOp.progress / 0.9f) : 1f;
                UpdateProgress(Mathf.Min(timeProgress, Mathf.Lerp(0.2f, 1f, sceneProgress)));
                yield return null;
            }

            // Give Remote Config a short extra window so the first session already uses server values.
            if (!RemoteConfig.Remote.IsReady && !Sperush.IRemoteConfig.TryGet(out _))
                _ = RemoteConfig.Remote.RefreshAsync();
            float waitUntil = Time.realtimeSinceStartup + MaxRemoteConfigWait;
            while (!RemoteConfig.Remote.IsReady && Time.realtimeSinceStartup < waitUntil)
                yield return null;

            while (loadOp != null && loadOp.progress < 0.9f)
                yield return null;

            UpdateProgress(1f);
            yield return new WaitForSeconds(0.15f);

            if (loadOp != null)
            {
                loadOp.allowSceneActivation = true;
                while (!loadOp.isDone)
                    yield return null;
            }
            else
            {
                SceneManager.LoadScene(targetScene);
            }
        }

        private void UpdateProgress(float val)
        {
            int pct = Mathf.RoundToInt(val * 100f);
            if (koiWaveSlider != null) koiWaveSlider.SetProgress(val);
            if (progressSlider != null) progressSlider.fillAmount = val;
            if (progressText != null) progressText.text = $"{pct}%";
            if (_driveStatusText && statusText != null)
            {
                var mgr = LocalizationManager.Instance;
                statusText.text = mgr != null
                    ? mgr.GetWithFallback("ui.loading.status_fmt", $"Loading pond & dragon gate ... {pct}%", pct)
                    : $"Loading pond & dragon gate ... {pct}%";
                mgr?.ApplyFontAndMaterial(statusText);
            }
        }
    }
}
