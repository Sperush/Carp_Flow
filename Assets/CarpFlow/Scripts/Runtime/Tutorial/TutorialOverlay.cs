using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.Tutorial
{
    /// <summary>
    /// Pure view, built in code so it needs no prefab:
    /// - a full-screen DarkPanel canvas (Screen Space - Camera, same setup as the scene's DarkPanel). Targets are
    ///   highlighted by lifting their sorting order above it (see <see cref="TutorialHighlighter"/>);
    ///   the panel only lets taps through over the target area so world objects stay tappable.
    /// - an always-on-top canvas with the bobbing hand, message bubble and skip button.
    /// Knows nothing about gameplay – it only receives a screen rect and texts.
    /// </summary>
    public class TutorialOverlay : MonoBehaviour
    {
        public event Action Tapped;
        public event Action SkipRequested;

        private TutorialConfig _cfg;
        private Canvas _canvas;
        private RectTransform _root;
        private CanvasGroup _group;
        private Canvas _darkCanvas;
        private Image _darkPanel;
        private TapThrough _tapThrough;
        private GameObject _catcher;
        private RectTransform _handRoot;
        private RectTransform _hand;
        private RectTransform _bubble;
        private TMP_Text _message;
        private TMP_Text _hint;
        private GameObject _skip;
        private TMP_Text _skipLabel;
        private string _currentRawMessage;

        private bool _dim;
        private bool _showHand;
        private bool _hasMessage;
        private bool _inputLocked;
        private int _swipeDir;
        private int _activeTweenSwipeDir;
        private float? _lockedBubbleY;
        private Tween _handTween;
        private Tween _hintTween;

        public static TutorialOverlay Create(TutorialConfig cfg, Transform parent)
        {
            var go = new GameObject("[Tutorial Overlay]", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var overlay = go.AddComponent<TutorialOverlay>();
            overlay.Build(cfg, parent);
            return overlay;
        }

        /// <summary>Lets the dark panel taps through inside the target rect (screen pixels).</summary>
        private sealed class TapThrough : MonoBehaviour, ICanvasRaycastFilter
        {
            public Rect? Hole;
            public bool Locked;
            public bool IsRaycastLocationValid(Vector2 sp, Camera cam) => Locked || !(Hole.HasValue && Hole.Value.Contains(sp));
        }

        private void OnEnable()
        {
            Localization.LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        }

        private void OnDisable()
        {
            Localization.LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged(string code)
        {
            var manager = Localization.LocalizationManager.Instance;
            if (_skipLabel != null && _cfg != null)
            {
                _skipLabel.text = manager != null ? manager.Get(_cfg.skipText) : _cfg.skipText;
                manager?.ApplyFontAndMaterial(_skipLabel);
            }
            if (_hasMessage && !string.IsNullOrEmpty(_currentRawMessage))
            {
                if (_message != null)
                {
                    _message.text = manager != null ? manager.Get(_currentRawMessage) : _currentRawMessage;
                    manager?.ApplyFontAndMaterial(_message);
                }
                if (_hint != null && _cfg != null)
                {
                    _hint.text = manager != null ? manager.Get(_cfg.tapToContinueText) : _cfg.tapToContinueText;
                    manager?.ApplyFontAndMaterial(_hint);
                }
                if (_bubble != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_bubble);
                }
            }
        }

        // ------------------------------------------------------------------ public API
        public void Present(string message, bool dim, bool showHand, bool tapAnywhere)
        {
            bool wasHidden = !gameObject.activeSelf;
            gameObject.SetActive(true);
            SetDimEnabled(dim);
            _showHand = showHand;
            _hasMessage = !string.IsNullOrEmpty(message);
            _inputLocked = false;
            if (_tapThrough != null) _tapThrough.Locked = false;
            _lockedBubbleY = null;
            _swipeDir = 0;
            _activeTweenSwipeDir = 0;

            _catcher.SetActive(tapAnywhere);
            _skip.SetActive(_cfg.allowSkip && (dim || tapAnywhere || _hasMessage));

            var manager = Localization.LocalizationManager.Instance;
            if (_skipLabel != null && _cfg != null)
            {
                string skipTxt = manager != null ? manager.Get(_cfg.skipText) : _cfg.skipText;
                _skipLabel.text = skipTxt;
                manager?.ApplyFontAndMaterial(_skipLabel);
            }

            _bubble.gameObject.SetActive(_hasMessage);
            _currentRawMessage = message;
            if (_hasMessage)
            {
                string localizedMsg = manager != null ? manager.Get(message) : message;
                _message.text = localizedMsg;
                manager?.ApplyFontAndMaterial(_message);

                _hint.gameObject.SetActive(tapAnywhere);
                string hintTxt = manager != null ? manager.Get(_cfg.tapToContinueText) : _cfg.tapToContinueText;
                _hint.text = hintTxt;
                manager?.ApplyFontAndMaterial(_hint);

                LayoutRebuilder.ForceRebuildLayoutImmediate(_bubble);
                _bubble.DOKill();
                _bubble.localScale = Vector3.one * 0.85f;
                _bubble.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);
            }

            _hintTween?.Kill();
            if (tapAnywhere)
            {
                _hint.alpha = 1f;
                _hintTween = _hint.DOFade(0.35f, 0.7f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
            }

            if (wasHidden)
            {
                _group.DOKill();
                _group.alpha = 0f;
                _group.DOFade(1f, 0.2f).SetUpdate(true);
            }
            SetTarget(null, 0f);
        }

        public void SetInputLocked(bool locked)
        {
            if (_inputLocked == locked && _tapThrough != null && _tapThrough.Locked == locked) return;
            _inputLocked = locked;
            if (_tapThrough != null) _tapThrough.Locked = locked;
            if (!_hasMessage || !_catcher.activeSelf) return;
            _hintTween?.Kill();
            _hintTween = null;
            if (locked)
            {
                _hint.alpha = 0f;
            }
            else
            {
                _hint.alpha = 1f;
                _hintTween = _hint.DOFade(0.35f, 0.7f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
            }
        }

        public void SetDimEnabled(bool on)
        {
            if (_dim == on && _darkCanvas.gameObject.activeSelf == on) return;
            _dim = on;
            _darkCanvas.gameObject.SetActive(on);
            if (!on) return;
            _darkCanvas.sortingLayerID = SortingLayer.NameToID(_cfg.sortingLayer);
            _darkCanvas.sortingOrder = _cfg.dimSortingOrder;
            _darkPanel.DOKill();
            var c = _cfg.dimColor;
            _darkPanel.color = new Color(c.r, c.g, c.b, 0f);
            _darkPanel.DOFade(c.a, 0.2f).SetUpdate(true);
        }

        /// <summary>Camera the dark panel renders with (must be the gameplay camera so sorting orders interleave).</summary>
        public void SetCamera(Camera cam)
        {
            if (cam != null)
            {
                _darkCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                _darkCanvas.worldCamera = cam;
                _darkCanvas.planeDistance = _cfg.dimPlaneDistance;
            }
            else
            {
                _darkCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            _darkCanvas.sortingLayerID = SortingLayer.NameToID(_cfg.sortingLayer);
            _darkCanvas.sortingOrder = _cfg.dimSortingOrder;
        }

        /// <summary>Configures hand animation mode: 0 = tap bobbing, +1 = CCW pond swipe arc, -1 = CW pond swipe arc, 2 = 360° circle.</summary>
        public void SetHandSwipeDirection(int swipeDir)
        {
            int normalized = swipeDir == 2 ? 2 : (swipeDir > 0 ? 1 : (swipeDir < 0 ? -1 : 0));
            if (_swipeDir == normalized) return;
            _swipeDir = normalized;
            if (_swipeDir != _activeTweenSwipeDir)
            {
                _handTween?.Kill();
                _handTween = null;
            }
        }

        /// <summary>Called every frame by the director so the hole follows moving targets.</summary>
        public void SetTarget(Rect? screenRect, float padding, Rect? bubbleScreenRect = null)
        {
            float k = 1f / Mathf.Max(0.0001f, _canvas.scaleFactor);
            float w = _root.rect.width;
            float h = _root.rect.height;

            Rect? hole = ToCanvasRect(screenRect, padding, k);
            Rect? bubbleHole = bubbleScreenRect.HasValue ? ToCanvasRect(bubbleScreenRect, padding, k) : hole;

            _tapThrough.Hole = hole.HasValue
                ? Rect.MinMaxRect(hole.Value.xMin / k, hole.Value.yMin / k, hole.Value.xMax / k, hole.Value.yMax / k)
                : null;
            LayoutHand(hole);
            LayoutBubble(bubbleHole, w, h, bubbleScreenRect.HasValue);
        }

        private static Rect? ToCanvasRect(Rect? screenRect, float padding, float k)
        {
            if (!screenRect.HasValue) return null;
            var s = screenRect.Value;
            return Rect.MinMaxRect(s.xMin * k - padding, s.yMin * k - padding, s.xMax * k + padding, s.yMax * k + padding);
        }

        public void Hide()
        {
            _handTween?.Kill();
            _hintTween?.Kill();
            _handTween = null;
            _bubble.DOKill();
            _group.DOKill();
            _darkPanel.DOKill();
            _dim = false;
            _inputLocked = false;
            if (_tapThrough != null) _tapThrough.Locked = false;
            _darkCanvas.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ layout

        private void LayoutHand(Rect? hole)
        {
            bool on = _showHand && hole.HasValue && _cfg.handSprite != null;
            if (_handRoot.gameObject.activeSelf != on)
            {
                _handRoot.gameObject.SetActive(on);
                _handTween?.Kill();
                _handTween = null;
            }
            if (!on) return;

            _handRoot.anchoredPosition = hole.Value.center;
            if (_handTween == null)
            {
                _activeTweenSwipeDir = _swipeDir;
                if (_swipeDir == 2)
                {
                    float rx = Mathf.Max(140f, hole.Value.width * 0.36f);
                    float ry = Mathf.Max(130f, hole.Value.height * 0.36f);
                    Vector2 CirclePos(float deg)
                    {
                        float rad = deg * Mathf.Deg2Rad;
                        return new Vector2(Mathf.Cos(rad) * rx, Mathf.Sin(rad) * ry) + _cfg.handOffset;
                    }

                    _hand.anchoredPosition = CirclePos(-90f);
                    _hand.localScale = Vector3.one * 0.90f;
                    _handTween = DOTween.Sequence().SetUpdate(true).SetLoops(-1, LoopType.Restart)
                        .AppendCallback(() =>
                        {
                            _hand.anchoredPosition = CirclePos(-90f);
                            _hand.localScale = Vector3.one;
                        })
                        .Append(_hand.DOScale(0.86f, 0.12f).SetEase(Ease.OutSine))
                        .Append(DOVirtual.Float(-90f, 270f, 1.55f, deg =>
                        {
                            _hand.anchoredPosition = CirclePos(deg);
                        }).SetEase(Ease.Linear))
                        .Append(_hand.DOScale(1f, 0.12f).SetEase(Ease.InSine))
                        .AppendInterval(0.25f);
                }
                else if (_swipeDir != 0)
                {
                    float rx = Mathf.Max(140f, hole.Value.width * 0.34f);
                    float ry = Mathf.Max(130f, hole.Value.height * 0.34f);
                    float startDeg = _swipeDir > 0 ? -135f : -45f;
                    float endDeg = _swipeDir > 0 ? -45f : -135f;
                    Vector2 ArcPos(float deg)
                    {
                        float rad = deg * Mathf.Deg2Rad;
                        return new Vector2(Mathf.Cos(rad) * rx, Mathf.Sin(rad) * ry) + _cfg.handOffset;
                    }

                    _hand.anchoredPosition = ArcPos(startDeg);
                    _hand.localScale = Vector3.one * 0.92f;
                    _handTween = DOTween.Sequence().SetUpdate(true).SetLoops(-1, LoopType.Restart)
                        .AppendCallback(() =>
                        {
                            _hand.anchoredPosition = ArcPos(startDeg);
                            _hand.localScale = Vector3.one;
                        })
                        .Append(_hand.DOScale(0.88f, 0.12f).SetEase(Ease.OutSine))
                        .Append(DOVirtual.Float(0f, 1f, 0.85f, t =>
                        {
                            float deg = Mathf.Lerp(startDeg, endDeg, t);
                            _hand.anchoredPosition = ArcPos(deg);
                        }).SetEase(Ease.InOutSine))
                        .Append(_hand.DOScale(1f, 0.15f).SetEase(Ease.InSine))
                        .AppendInterval(0.3f);
                }
                else
                {
                    _hand.anchoredPosition = _cfg.handOffset + _cfg.handBob;
                    _hand.localScale = Vector3.one;
                    _handTween = DOTween.Sequence().SetUpdate(true).SetLoops(-1, LoopType.Yoyo)
                        .Append(_hand.DOAnchorPos(_cfg.handOffset, _cfg.handBobDuration).SetEase(Ease.InOutSine))
                        .Join(_hand.DOScale(0.88f, _cfg.handBobDuration).SetEase(Ease.InOutSine));
                }
            }
        }

        private void LayoutBubble(Rect? hole, float w, float h, bool lockBubbleY)
        {
            if (!_hasMessage) return;
            float bh = _bubble.rect.height;
            const float gap = 40f;
            float minY = bh * 0.5f + gap;
            float maxY = Mathf.Max(minY, h - bh * 0.5f - 160f);
            float y;
            if (lockBubbleY && _lockedBubbleY.HasValue)
            {
                y = _lockedBubbleY.Value;
            }
            else
            {
                if (!hole.HasValue)
                {
                    y = h * 0.4f;
                }
                else
                {
                    var r = hole.Value;
                    bool targetInTopHalf = r.center.y > h * 0.5f;
                    float handMinY = r.center.y + _cfg.handOffset.y + Mathf.Min(0f, _cfg.handBob.y) - _cfg.handSize.y * 0.5f;
                    float handMaxY = r.center.y + _cfg.handOffset.y + Mathf.Max(0f, _cfg.handBob.y) + _cfg.handSize.y * 0.5f;
                    float bottomEdge = _showHand ? Mathf.Min(r.yMin, handMinY) : r.yMin;
                    float topEdge = _showHand ? Mathf.Max(r.yMax, handMaxY) : r.yMax;
                    float belowY = bottomEdge - gap - bh * 0.5f;
                    float aboveY = topEdge + gap + bh * 0.5f;
                    y = targetInTopHalf
                        ? (belowY >= minY ? belowY : aboveY)
                        : (aboveY <= maxY ? aboveY : belowY);
                    y = Mathf.Clamp(y, minY, maxY);
                    if (lockBubbleY) _lockedBubbleY = y;
                }
            }
            y = Mathf.Clamp(y, minY, maxY);
            _bubble.anchoredPosition = new Vector2(w * 0.5f, y);
        }

        // ------------------------------------------------------------------ build
        private void Build(TutorialConfig cfg, Transform parent)
        {
            _cfg = cfg;
            gameObject.layer = 5; // UI

            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 900;
            AddScaler(gameObject);
            gameObject.AddComponent<GraphicRaycaster>();
            _group = gameObject.AddComponent<CanvasGroup>();
            _root = (RectTransform)transform;

            BuildDarkPanel(cfg, parent);

            var catcherImg = NewImage("TapCatcher", _root, Color.clear, true);
            Stretch(catcherImg.rectTransform);
            var btn = catcherImg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                if (!_inputLocked) Tapped?.Invoke();
            });
            _catcher = catcherImg.gameObject;

            BuildBubble(cfg);

            _handRoot = NewRect("HandRoot", _root);
            var handImg = NewImage("Hand", _handRoot, Color.white, false);
            handImg.sprite = cfg.handSprite;
            handImg.preserveAspect = true;
            _hand = handImg.rectTransform;
            _hand.anchorMin = _hand.anchorMax = _hand.pivot = new Vector2(0.5f, 0.5f);
            _hand.sizeDelta = cfg.handSize;
            _hand.localRotation = Quaternion.Euler(0f, 0f, cfg.handRotation);

            BuildSkip(cfg);
            Hide();
        }

        private void BuildDarkPanel(TutorialConfig cfg, Transform parent)
        {
            // Separate root canvas: like the scene's DarkPanel it renders with the gameplay camera, so its
            // sorting order sits between normal objects and highlighted ones.
            var go = new GameObject("[Tutorial DarkPanel]", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            _darkCanvas = go.AddComponent<Canvas>();
            AddScaler(go);
            go.AddComponent<GraphicRaycaster>();

            _darkPanel = NewImage("Panel", go.transform, cfg.dimColor, true);
            Stretch(_darkPanel.rectTransform);
            _tapThrough = _darkPanel.gameObject.AddComponent<TapThrough>();

            SetCamera(null);
            go.SetActive(false);
        }

        private static void AddScaler(GameObject go)
        {
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        private void BuildBubble(TutorialConfig cfg)
        {
            var img = NewImage("Bubble", _root, cfg.bubbleColor, false);
            if (cfg.bubbleSprite != null)
            {
                img.sprite = cfg.bubbleSprite;
                img.type = Image.Type.Sliced;
            }
            _bubble = img.rectTransform;
            _bubble.pivot = new Vector2(0.5f, 0.5f);
            _bubble.sizeDelta = new Vector2(cfg.bubbleWidth, 200f);

            var layout = img.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(48, 48, 36, 36);
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = img.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _message = NewText("Message", _bubble, cfg, cfg.fontSize, cfg.textColor);
            _hint = NewText("Hint", _bubble, cfg, cfg.fontSize * 0.7f, new Color(cfg.textColor.r, cfg.textColor.g, cfg.textColor.b, 0.7f));
        }

        private void BuildSkip(TutorialConfig cfg)
        {
            var img = NewImage("Skip", _root, new Color(0f, 0f, 0f, 0.35f), true);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-36f, -150f);
            rt.sizeDelta = new Vector2(220f, 84f);
            var btn = img.gameObject.AddComponent<Button>();
            btn.onClick.AddListener(() => SkipRequested?.Invoke());
            var label = NewText("Label", rt, cfg, 36f, Color.white);
            Stretch(label.rectTransform);
            _skipLabel = label;
            var manager = Localization.LocalizationManager.Instance;
            label.text = manager != null ? manager.Get(cfg.skipText) : cfg.skipText;
            if (manager?.CurrentFont != null) label.font = manager.CurrentFont;
            _skip = img.gameObject;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.zero;
            return rt;
        }

        private static Image NewImage(string name, Transform parent, Color color, bool raycast)
        {
            var img = NewRect(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        private static TMP_Text NewText(string name, Transform parent, TutorialConfig cfg, float size, Color color)
        {
            var t = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            var font = cfg.font != null ? cfg.font : Core.GameServices.Config != null ? Core.GameServices.Config.font : null;
            if (font != null) t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.raycastTarget = false;
            return t;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private void OnDestroy()
        {
            _handTween?.Kill();
            _hintTween?.Kill();
            if (_darkCanvas != null) Destroy(_darkCanvas.gameObject);
        }
    }
}
