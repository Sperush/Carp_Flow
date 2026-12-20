using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.Gameplay;
using CarpFlow.Localization;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Displays the active Challenge Event top pill and optional progress micro-pill,
    /// driven entirely by <see cref="ChallengeEventHudMeta"/> payloads over <see cref="EventBus{T}"/>.
    /// Zero coupling to concrete event classes or <see cref="ChallengeEventVfxRig"/>.
    /// </summary>
    public sealed class ChallengeEventHudPill : MonoBehaviour
    {
        private static readonly Vector3[] WorldCornerBuf = new Vector3[4];
        private static Sprite s_fallbackPillSprite;
        private static Sprite s_fallbackDotSprite;

        private RectTransform _rootRt;
        private RectTransform _capacityBarAnchor;

        private RectTransform _pillRoot;
        private CanvasGroup _pillCg;
        private Image _pillBgImg;
        private TMP_Text _titleText;
        private TMP_Text _timerText;

        private RectTransform _microRoot;
        private Image _microBgImg;
        private Image _microIconImg;
        private readonly Image[] _microPips = new Image[4];
        private TMP_Text _microCountText;

        private ChallengeEventKind _activeKind;
        private ChallengeEventHudMeta _activeMeta;
        private bool _initialized;

        public void EnsureInitialized(RectTransform capacityBarAnchor = null)
        {
            if (capacityBarAnchor != null) _capacityBarAnchor = capacityBarAnchor;
            if (_initialized) return;
            _initialized = true;

            EnsureFallbackSprites();
            BuildRig();
            HideImmediate();
        }

        private void OnEnable()
        {
            EventBus<ChallengeEventStartedEvent>.Subscribe(OnStarted);
            EventBus<ChallengeEventProgressEvent>.Subscribe(OnProgress);
            EventBus<ChallengeEventEndedEvent>.Subscribe(OnEnded);
            EventBus<GameStateChangedEvent>.Subscribe(OnGameStateChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            EventBus<ChallengeEventStartedEvent>.Unsubscribe(OnStarted);
            EventBus<ChallengeEventProgressEvent>.Unsubscribe(OnProgress);
            EventBus<ChallengeEventEndedEvent>.Unsubscribe(OnEnded);
            EventBus<GameStateChangedEvent>.Unsubscribe(OnGameStateChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnLanguageChanged(string _)
        {
            if (_initialized && _activeKind != ChallengeEventKind.None)
                ApplyTitleText();
        }

        public void HideImmediate()
        {
            _activeKind = ChallengeEventKind.None;
            if (_pillCg != null)
            {
                _pillCg.DOKill();
                _pillCg.alpha = 0f;
            }
            if (_pillRoot != null)
            {
                _pillRoot.DOKill();
                _pillRoot.gameObject.SetActive(false);
            }
            if (_microRoot != null)
            {
                _microRoot.DOKill();
                _microRoot.gameObject.SetActive(false);
            }
        }

        private void OnGameStateChanged(GameStateChangedEvent e)
        {
            if (e.state is GameState.Idle or GameState.Won or GameState.Lost)
            {
                HideImmediate();
            }
        }

        private void OnStarted(ChallengeEventStartedEvent e)
        {
            EnsureInitialized();
            if (e.kind == ChallengeEventKind.None)
            {
                HideImmediate();
                return;
            }

            _activeKind = e.kind;
            _activeMeta = e.hudMeta;

            Sprite pillSp = ChallengeEventAssetCache.LoadSprite(_activeMeta.pillSpriteName);
            if (_pillBgImg != null)
            {
                if (pillSp != null)
                {
                    _pillBgImg.sprite = pillSp;
                    _pillBgImg.type = Image.Type.Simple;
                    _pillBgImg.preserveAspect = true;
                    _pillBgImg.color = Color.white;
                }
                else
                {
                    _pillBgImg.sprite = s_fallbackPillSprite;
                    _pillBgImg.type = Image.Type.Sliced;
                    _pillBgImg.color = _activeMeta.fallbackPillColor.a > 0
                        ? (Color)_activeMeta.fallbackPillColor
                        : new Color32(45, 90, 175, 255);
                }
            }

            ApplyTitleText();

            UpdateTimerLabel(e.duration);
            PositionMicroPillBelowCapacityBar();
            UpdateMicroPill(0, e.targetSteps);

            if (_pillRoot != null)
            {
                _pillRoot.DOKill();
                if (_pillCg != null)
                {
                    _pillCg.DOKill();
                    _pillCg.alpha = 1f;
                }
                _pillRoot.gameObject.SetActive(true);
                _pillRoot.localScale = Vector3.one * 0.72f;
                _pillRoot.DOScale(1f, 0.28f).SetEase(Ease.OutBack).SetUpdate(true);
            }
        }

        private void ApplyTitleText()
        {
            if (_titleText == null || _activeKind == ChallengeEventKind.None) return;
            var loc = LocalizationManager.Instance;
            bool isVi = loc == null || loc.CurrentLanguageCode.Equals("vi", System.StringComparison.OrdinalIgnoreCase);
            string fallback = isVi ? _activeMeta.fallbackTitleVi : _activeMeta.fallbackTitleEn;
            if (string.IsNullOrEmpty(fallback)) fallback = _activeKind.ToString().ToUpperInvariant();
            _titleText.text = !string.IsNullOrEmpty(_activeMeta.titleLocKey) && loc != null
                ? loc.GetWithFallback(_activeMeta.titleLocKey, fallback)
                : fallback;
            loc?.ApplyFontAndMaterial(_titleText, true);
        }

        private void OnProgress(ChallengeEventProgressEvent e)
        {
            if (!_initialized || e.kind != _activeKind) return;
            UpdateTimerLabel(e.remainingTime);
            if (e.isStepChange)
                UpdateMicroPill(e.currentStep, e.targetSteps);
        }

        private void OnEnded(ChallengeEventEndedEvent e)
        {
            if (!_initialized) return;
            _activeKind = ChallengeEventKind.None;

            if (_microRoot != null && _microRoot.gameObject.activeSelf)
            {
                _microRoot.DOKill();
                _microRoot.DOScale(0f, 0.16f).SetEase(Ease.InBack).SetUpdate(true)
                    .OnComplete(() => _microRoot.gameObject.SetActive(false));
            }

            if (_pillRoot != null && _pillRoot.gameObject.activeSelf)
            {
                _pillRoot.DOKill();
                if (e.resolvedEarly)
                {
                    _pillRoot.DOPunchScale(Vector3.one * 0.14f, 0.18f, 4).SetUpdate(true);
                }
                if (_pillCg != null)
                {
                    _pillCg.DOKill();
                    _pillCg.DOFade(0f, 0.20f).SetDelay(e.resolvedEarly ? 0.12f : 0f).SetUpdate(true)
                        .OnComplete(() => _pillRoot.gameObject.SetActive(false));
                }
                else
                {
                    _pillRoot.gameObject.SetActive(false);
                }
            }
        }

        private void UpdateTimerLabel(float remaining)
        {
            if (_timerText == null) return;
            int sec = Mathf.Max(0, Mathf.CeilToInt(remaining));
            _timerText.text = $"{sec}s";
            _timerText.color = sec <= 3 ? new Color32(255, 225, 105, 255) : Color.white;
        }

        private void UpdateMicroPill(int step, int maxSteps)
        {
            if (_microRoot == null) return;

            if (!_activeMeta.showMicroPill)
            {
                _microRoot.gameObject.SetActive(false);
                return;
            }

            if (_microIconImg != null)
            {
                Sprite iconSp = ChallengeEventAssetCache.LoadSprite(_activeMeta.microIconSpriteName);
                _microIconImg.enabled = iconSp != null;
                if (iconSp != null) _microIconImg.sprite = iconSp;
            }

            int totalPips = Mathf.Clamp(_activeMeta.microPipCount, 0, _microPips.Length);
            int litPips = (maxSteps > totalPips && totalPips > 0)
                ? Mathf.Clamp(Mathf.CeilToInt((step / (float)Mathf.Max(1, maxSteps)) * totalPips), 0, totalPips)
                : Mathf.Clamp(step, 0, totalPips);

            Sprite onSprite = ChallengeEventAssetCache.LoadSprite(_activeMeta.microPipOnSpriteName) ?? s_fallbackDotSprite;
            Sprite offSprite = ChallengeEventAssetCache.LoadSprite(_activeMeta.microPipOffSpriteName) ?? s_fallbackDotSprite;
            Color onFallbackCol = _activeMeta.fallbackPipOnColor.a > 0
                ? (Color)_activeMeta.fallbackPipOnColor
                : new Color32(255, 220, 88, 255);

            for (int i = 0; i < _microPips.Length; i++)
            {
                var pip = _microPips[i];
                if (pip == null) continue;
                bool visible = i < totalPips;
                pip.gameObject.SetActive(visible);
                if (!visible) continue;

                bool lit = i < litPips;
                pip.sprite = lit ? onSprite : offSprite;
                if (onSprite == s_fallbackDotSprite)
                {
                    pip.color = lit ? onFallbackCol : new Color32(42, 74, 128, 255);
                }
                else
                {
                    pip.color = Color.white;
                }
            }

            bool showCount = _activeMeta.showMicroCountText;
            if (_microCountText != null)
            {
                _microCountText.gameObject.SetActive(showCount);
                if (showCount)
                {
                    _microCountText.text = $"{Mathf.Clamp(step, 0, Mathf.Max(1, maxSteps))}/{Mathf.Max(1, maxSteps)}";
                }
            }

            if (_microBgImg != null)
            {
                _microBgImg.preserveAspect = false;
            }
            _microRoot.sizeDelta = showCount ? new Vector2(216f, 44f) : new Vector2(156f, 44f);
            bool wasActive = _microRoot.gameObject.activeSelf;
            _microRoot.gameObject.SetActive(true);
            _microRoot.DOKill(true);
            if (!wasActive)
            {
                _microRoot.localScale = Vector3.one * 0.75f;
                _microRoot.DOScale(1f, 0.24f).SetEase(Ease.OutBack).SetUpdate(true);
            }
            else if (step > 0)
            {
                _microRoot.DOPunchScale(Vector3.one * 0.14f, 0.20f, 5).SetUpdate(true);
            }
        }

        private void PositionMicroPillBelowCapacityBar()
        {
            if (_microRoot == null) return;
            if (_rootRt == null) _rootRt = transform as RectTransform;

            RectTransform anchor = _capacityBarAnchor;
            if (anchor == null)
            {
                var ctrl = Services.Get<GameController>();
                if (ctrl != null)
                {
                    var found = ctrl.transform.Find("CapacitySlider") ?? ctrl.transform.Find("BoardCanvas/CapacitySlider");
                    if (found is RectTransform frt) anchor = frt;
                }
            }

            if (anchor != null && _rootRt != null)
            {
                anchor.GetWorldCorners(WorldCornerBuf);
                // Bottom-center of CapacitySlider in world space
                Vector3 bottomWorld = (WorldCornerBuf[0] + WorldCornerBuf[3]) * 0.5f;
                var ctrl = Services.Get<GameController>();
                Camera worldCam = ctrl != null && ctrl.WorldCamera != null ? ctrl.WorldCamera : Camera.main;
                var rootCanvas = GetComponentInParent<Canvas>(true)?.rootCanvas;
                Camera uiCam = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                    ? (rootCanvas.worldCamera != null ? rootCanvas.worldCamera : worldCam)
                    : null;

                if (worldCam != null)
                {
                    Vector2 screenPt = RectTransformUtility.WorldToScreenPoint(worldCam, bottomWorld);
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_rootRt, screenPt, uiCam, out Vector2 localPt))
                    {
                        _microRoot.anchoredPosition = new Vector2(localPt.x, localPt.y - 34f);
                        return;
                    }
                }
            }

            // Fallback offset well below centered CapacitySlider
            _microRoot.anchoredPosition = new Vector2(0f, -135f);
        }

        private void BuildRig()
        {
            _rootRt = transform as RectTransform;
            var loc = LocalizationManager.Instance;

            // Main Concentric Jelly-Bevel Event Pill (exact aspect of 232x38 Figma plate -> 416x68 canvas units)
            var pillGo = new GameObject("ChallengeEventPill", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            _pillRoot = (RectTransform)pillGo.transform;
            _pillRoot.SetParent(transform, false);
            _pillRoot.anchorMin = new Vector2(0.5f, 1f);
            _pillRoot.anchorMax = new Vector2(0.5f, 1f);
            _pillRoot.pivot = new Vector2(0.5f, 1f);
            _pillRoot.anchoredPosition = new Vector2(0f, -214f);
            _pillRoot.sizeDelta = new Vector2(468f, 80f);

            _pillCg = pillGo.GetComponent<CanvasGroup>();
            _pillCg.blocksRaycasts = false;
            _pillCg.interactable = false;

            _pillBgImg = pillGo.GetComponent<Image>();
            _pillBgImg.raycastTarget = false;

            // Title Label inside middle band (between left orb & right timer chip)
            var titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            var titleRt = (RectTransform)titleGo.transform;
            titleRt.SetParent(_pillRoot, false);
            titleRt.anchorMin = Vector2.zero;
            titleRt.anchorMax = Vector2.one;
            titleRt.offsetMin = new Vector2(74f, 6f);
            titleRt.offsetMax = new Vector2(-104f, -4f);
            _titleText = titleGo.GetComponent<TextMeshProUGUI>();
            _titleText.alignment = TextAlignmentOptions.Center;
            _titleText.fontSize = 28f;
            _titleText.enableAutoSizing = true;
            _titleText.fontSizeMin = 20f;
            _titleText.fontSizeMax = 28f;
            _titleText.fontStyle = FontStyles.Bold;
            _titleText.color = Color.white;
            _titleText.textWrappingMode = TextWrappingModes.NoWrap;
            _titleText.raycastTarget = false;
            loc?.ApplyFontAndMaterial(_titleText, true);

            // Timer Label inside right dark-navy chip slot
            var timerGo = new GameObject("TimerLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            var timerRt = (RectTransform)timerGo.transform;
            timerRt.SetParent(_pillRoot, false);
            timerRt.anchorMin = new Vector2(1f, 0.5f);
            timerRt.anchorMax = new Vector2(1f, 0.5f);
            timerRt.pivot = new Vector2(1f, 0.5f);
            timerRt.anchoredPosition = new Vector2(-14f, 1f);
            timerRt.sizeDelta = new Vector2(88f, 46f);
            _timerText = timerGo.GetComponent<TextMeshProUGUI>();
            _timerText.alignment = TextAlignmentOptions.Center;
            _timerText.fontSize = 25f;
            _timerText.enableAutoSizing = true;
            _timerText.fontSizeMin = 18f;
            _timerText.fontSizeMax = 25f;
            _timerText.fontStyle = FontStyles.Bold;
            _timerText.color = Color.white;
            _timerText.raycastTarget = false;
            loc?.ApplyNumericFontAndMaterial(_timerText, true);

            // Secondary Navy-Gold Micro Pill placed cleanly below CapacitySlider
            var microGo = new GameObject("ChallengeMicroPill", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            _microRoot = (RectTransform)microGo.transform;
            _microRoot.SetParent(transform, false);
            _microRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _microRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _microRoot.pivot = new Vector2(0.5f, 0.5f);
            _microRoot.anchoredPosition = new Vector2(0f, -135f);
            _microRoot.sizeDelta = new Vector2(228f, 54f);

            _microBgImg = microGo.GetComponent<Image>();
            Sprite microBg = ChallengeEventAssetCache.LoadSprite("evt_micro_pill_bg", new Vector4(26f, 0f, 26f, 0f));
            if (microBg != null)
            {
                _microBgImg.sprite = microBg;
                _microBgImg.type = Image.Type.Sliced;
                _microBgImg.preserveAspect = false;
                _microBgImg.color = Color.white;
            }
            else
            {
                _microBgImg.sprite = s_fallbackPillSprite;
                _microBgImg.type = Image.Type.Sliced;
                _microBgImg.color = new Color32(13, 36, 84, 245);
            }
            _microBgImg.raycastTarget = false;

            var hlg = microGo.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 6f;
            hlg.padding = new RectOffset(18, 18, 6, 6);
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            var iconRt = (RectTransform)iconGo.transform;
            iconRt.SetParent(_microRoot, false);
            iconRt.sizeDelta = new Vector2(28f, 28f);
            _microIconImg = iconGo.GetComponent<Image>();
            _microIconImg.preserveAspect = true;
            _microIconImg.raycastTarget = false;

            for (int i = 0; i < _microPips.Length; i++)
            {
                var pipGo = new GameObject($"Pip_{i}", typeof(RectTransform), typeof(Image));
                var pipRt = (RectTransform)pipGo.transform;
                pipRt.SetParent(_microRoot, false);
                pipRt.sizeDelta = new Vector2(16f, 16f);
                var pipImg = pipGo.GetComponent<Image>();
                pipImg.preserveAspect = true;
                pipImg.raycastTarget = false;
                _microPips[i] = pipImg;
            }

            var cntGo = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI));
            var cntRt = (RectTransform)cntGo.transform;
            cntRt.SetParent(_microRoot, false);
            cntRt.sizeDelta = new Vector2(68f, 36f);
            _microCountText = cntGo.GetComponent<TextMeshProUGUI>();
            _microCountText.alignment = TextAlignmentOptions.Center;
            _microCountText.fontSize = 24f;
            _microCountText.fontStyle = FontStyles.Bold;
            _microCountText.color = new Color32(180, 245, 255, 255);
            _microCountText.raycastTarget = false;
            loc?.ApplyNumericFontAndMaterial(_microCountText, true);
        }

        private static void EnsureFallbackSprites()
        {
            if (s_fallbackPillSprite == null) s_fallbackPillSprite = CreatePillSprite(64, 32);
            if (s_fallbackDotSprite == null) s_fallbackDotSprite = CreateCircleSprite(32);
        }

        private static Sprite CreatePillSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "Proc_ChallengeUiPill", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave,
            };
            float radius = (h - 2) * 0.5f;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float py = y - (h - 1) * 0.5f;
                for (int x = 0; x < w; x++)
                {
                    float pxCoord = x - (w - 1) * 0.5f;
                    float dx = Mathf.Max(0f, Mathf.Abs(pxCoord) - ((w - 2) * 0.5f - radius));
                    float d = Mathf.Sqrt(dx * dx + py * py);
                    float a = 1f - Mathf.SmoothStep(radius - 1.2f, radius, d);
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float border = radius + 1f;
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, 0f, border, 0f));
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static Sprite CreateCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Proc_ChallengeUiDot", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave,
            };
            float half = (size - 1) * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 1f - Mathf.SmoothStep(0.84f, 0.98f, r);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }
    }
}
