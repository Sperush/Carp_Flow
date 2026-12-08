using System;
using System.Collections;
using CarpFlow.Core;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Coin-fly effect: shows the overlay CurrencyView (Canvas/CurrencyView), bursts coins from a point
    /// and flies them into the currency icon, counting the label up as each coin lands.
    /// </summary>
    public static class CoinFlyFx
    {
        private const int OverlaySortingOrder = 500;
        private const int MaxCoins = 10;

        private static CurrencyView _overlay;
        private static RectTransform _layer;
        private static int _running;
        private static int _pinned;

        /// <param name="fromWorld">World position of the reward icon the coins start from.</param>
        /// <param name="amount">Gems granted (already added to the economy).</param>
        public static void Play(Vector3 fromWorld, int amount, Action onComplete = null)
        {
            var router = Services.Get<UIRouter>();
            var view = router != null ? FindOverlay(router) : null;
            if (amount <= 0 || view == null)
            {
                onComplete?.Invoke();
                return;
            }
            router.StartCoroutine(Routine(router, view, fromWorld, amount, onComplete));
        }

        public static void PinOverlay()
        {
            _pinned++;
            var router = Services.Get<UIRouter>();
            var view = router != null ? FindOverlay(router) : null;
            if (view == null) return;
            ShowOverlay(view);
            view.RefreshHearts();
            if (_running == 0)
            {
                var eco = Services.Get<EconomyService>();
                view.SetShown(eco?.Gems ?? 0);
            }
        }

        public static void UnpinOverlay()
        {
            _pinned = Mathf.Max(0, _pinned - 1);
            if (_pinned > 0 || _running > 0) return;
            var router = Services.Get<UIRouter>();
            var view = router != null ? FindOverlay(router) : null;
            if (view != null && view.gameObject.activeSelf) HideOverlay(view);
        }

        public static void HideOverlayIfIdle()
        {
            if (_pinned > 0 || _running > 0) return;
            var router = Services.Get<UIRouter>();
            var view = router != null ? FindOverlay(router) : null;
            if (view != null && view.gameObject.activeSelf) view.gameObject.SetActive(false);
        }

        private static CurrencyView FindOverlay(UIRouter router)
        {
            if (_overlay != null) return _overlay;
            CurrencyView fallback = null;
            foreach (var v in router.GetComponentsInChildren<CurrencyView>(true))
            {
                fallback ??= v;
                if (!IsInsideView(v.transform)) { _overlay = v; break; }
            }
            if (_overlay == null) _overlay = fallback;
            return _overlay;
        }

        /// <summary>True when the transform belongs to a screen/popup (we want the standalone one).</summary>
        private static bool IsInsideView(Transform t)
        {
            for (var p = t.parent; p != null; p = p.parent)
                if (p.GetComponent<UIView>() != null) return true;
            return false;
        }

        private static RectTransform GetLayer(UIRouter router, CurrencyView view)
        {
            if (_layer != null) return _layer;
            var parent = view.transform.parent != null ? view.transform.parent : router.transform;
            var go = new GameObject("CoinFlyLayer", typeof(RectTransform));
            _layer = (RectTransform)go.transform;
            _layer.SetParent(parent, false);
            _layer.anchorMin = Vector2.zero;
            _layer.anchorMax = Vector2.one;
            _layer.offsetMin = Vector2.zero;
            _layer.offsetMax = Vector2.zero;
            go.AddComponent<Canvas>();
            return _layer;
        }

        private static void EnsureOnTop(GameObject go, int order, bool needsRaycaster = false)
        {
            var canvas = go.GetComponent<Canvas>();
            if (canvas == null) canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = order;
            if (needsRaycaster && go.GetComponent<GraphicRaycaster>() == null)
                go.AddComponent<GraphicRaycaster>();
        }

        private static void ShowOverlay(CurrencyView view)
        {
            var go = view.gameObject;
            var group = go.GetComponent<CanvasGroup>();
            if (group == null) group = go.AddComponent<CanvasGroup>();
            bool interactive = view.HasInteractiveButtons;
            group.blocksRaycasts = interactive;
            group.interactable = interactive;

            bool wasActive = go.activeSelf;
            go.SetActive(true);
            // Own canvas so screens shown afterwards (SetAsLastSibling) never cover it.
            EnsureOnTop(go, OverlaySortingOrder, needsRaycaster: interactive);

            group.DOKill();
            if (Application.isPlaying)
            {
                if (!wasActive) group.alpha = 0f;
                group.DOFade(1f, 0.2f).SetUpdate(true);
            }
            else
            {
                group.alpha = 1f;
            }
        }

        private static void HideOverlay(CurrencyView view)
        {
            var group = view.GetComponent<CanvasGroup>();
            if (group == null || !Application.isPlaying)
            {
                view.gameObject.SetActive(false);
                return;
            }
            group.DOKill();
            group.DOFade(0f, 0.25f).SetUpdate(true).OnComplete(() =>
            {
                if (_running == 0 && _pinned == 0) view.gameObject.SetActive(false);
            });
        }

        private static IEnumerator Routine(UIRouter router, CurrencyView view, Vector3 from, int amount, Action onComplete)
        {
            _running++;
            var eco = Services.Get<EconomyService>();
            int end = eco?.Gems ?? amount;
            int start = Mathf.Max(0, end - amount);

            ShowOverlay(view);
            CurrencyView.Hold();
            view.SetShown(start);

            var layer = GetLayer(router, view);
            layer.gameObject.SetActive(true);
            layer.SetAsLastSibling();
            EnsureOnTop(layer.gameObject, OverlaySortingOrder + 1);

            yield return null; // let the overlay layout settle before reading the icon position

            int count = Mathf.Clamp(amount, 1, MaxCoins);
            float unit = layer.lossyScale.x; // world units per canvas unit
            var sprite = view.IconSprite;
            var iconRt = view.Icon as RectTransform;
            Vector2 size = iconRt != null && iconRt.rect.width > 1f ? iconRt.rect.size : new Vector2(72f, 72f);
            Vector3 target = view.Icon.position;
            int landed = 0;

            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("FlyCoin", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(layer, false);
                rt.sizeDelta = size;
                rt.position = from;
                rt.localScale = Vector3.zero;
                var img = go.GetComponent<Image>();
                img.sprite = sprite;
                img.preserveAspect = true;
                img.raycastTarget = false;

                Vector3 burst = from + (Vector3)(UnityEngine.Random.insideUnitCircle * 170f * unit);
                int index = i;
                DOTween.Sequence()
                    .SetUpdate(true)
                    .SetTarget(go)
                    .Append(rt.DOScale(1f, 0.25f).SetEase(Ease.OutBack))
                    .Join(rt.DOMove(burst, 0.3f).SetEase(Ease.OutCubic))
                    .AppendInterval(0.05f + index * 0.06f)
                    .Append(rt.DOMove(target, 0.45f).SetEase(Ease.InCubic))
                    .Join(rt.DOScale(0.75f, 0.45f).SetEase(Ease.InQuad))
                    .OnComplete(() =>
                    {
                        landed++;
                        UnityEngine.Object.Destroy(go);
                        if (view == null) return;
                        view.SetShown(start + Mathf.RoundToInt((float)amount * landed / count));
                        view.Punch();
                        EventBus<CurrencyFlyLandedEvent>.Raise(new CurrencyFlyLandedEvent
                        {
                            landedIndex = landed,
                            totalCount = count,
                        });
                    });
            }

            float timeout = 3f;
            while (landed < count && timeout > 0f)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            view.SetShown(eco?.Gems ?? end);
            CurrencyView.Release();

            yield return new WaitForSecondsRealtime(0.7f);
            _running--;
            if (_running == 0 && _pinned == 0) HideOverlay(view);
            onComplete?.Invoke();
        }
    }
}
