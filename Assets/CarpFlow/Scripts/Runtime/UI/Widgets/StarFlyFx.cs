using System;
using CarpFlow.Core;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Star-fly effect for Daily Missions: bursts star icons from a claimed task card
    /// into the top StarBadge, updating milestone progress incrementally as each star lands.
    /// </summary>
    public static class StarFlyFx
    {
        public static int ComputeVisualCount(int totalPoints)
        {
            if (totalPoints <= 0) return 0;
            return Mathf.Min(totalPoints, Mathf.Clamp(Mathf.CeilToInt(totalPoints / 3f), 5, 8));
        }

        public static int[] SplitPoints(int totalPoints, int visualCount)
        {
            if (visualCount <= 0 || totalPoints <= 0) return Array.Empty<int>();
            int[] result = new int[visualCount];
            int baseVal = totalPoints / visualCount;
            int rem = totalPoints % visualCount;
            for (int i = 0; i < visualCount; i++)
                result[i] = baseVal + (i < rem ? 1 : 0);
            return result;
        }

        public static RectTransform EnsureLayer(Transform parent, string layerName = "StarFlyLayer")
        {
            if (parent == null) return null;
            var existing = parent.Find(layerName) as RectTransform;
            if (existing == null)
            {
                var go = new GameObject(layerName, typeof(RectTransform));
                existing = (RectTransform)go.transform;
                existing.SetParent(parent, false);
                existing.anchorMin = Vector2.zero;
                existing.anchorMax = Vector2.one;
                existing.offsetMin = Vector2.zero;
                existing.offsetMax = Vector2.zero;
            }
            existing.gameObject.SetActive(true);
            existing.SetAsLastSibling();
            return existing;
        }

        public static void Play(
            RectTransform layer,
            Vector3 fromWorld,
            RectTransform targetRt,
            Sprite starSprite,
            int totalPoints,
            Action<int, int, int> onStarLanded,
            Action onComplete = null,
            float starSize = 60f)
        {
            if (!Application.isPlaying || layer == null || targetRt == null || totalPoints <= 0)
            {
                onStarLanded?.Invoke(Mathf.Max(0, totalPoints), 1, 1);
                onComplete?.Invoke();
                return;
            }

            int count = ComputeVisualCount(totalPoints);
            int[] chunks = SplitPoints(totalPoints, count);
            if (count <= 0)
            {
                onComplete?.Invoke();
                return;
            }

            layer.gameObject.SetActive(true);
            layer.SetAsLastSibling();

            Vector3 targetPos = targetRt.position;
            float unit = layer.lossyScale.x > 0.0001f ? layer.lossyScale.x : 1f;
            int landed = 0;

            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("FlyStar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(layer, false);
                rt.sizeDelta = new Vector2(starSize, starSize);
                rt.position = fromWorld;
                rt.localScale = Vector3.zero;
                rt.localEulerAngles = new Vector3(0f, 0f, UnityEngine.Random.Range(-28f, 28f));

                var img = go.GetComponent<Image>();
                img.sprite = starSprite;
                img.preserveAspect = true;
                img.raycastTarget = false;

                Vector3 burst = fromWorld + (Vector3)(UnityEngine.Random.insideUnitCircle * 135f * unit);
                int idx = i;
                int chunk = chunks[i];

                DOTween.Sequence()
                    .SetUpdate(true)
                    .SetTarget(go)
                    .Append(rt.DOScale(1.08f, 0.24f).SetEase(Ease.OutBack))
                    .Join(rt.DOMove(burst, 0.28f).SetEase(Ease.OutCubic))
                    .AppendInterval(0.04f + idx * 0.055f)
                    .Append(rt.DOMove(targetPos, 0.42f).SetEase(Ease.InCubic))
                    .Join(rt.DOScale(0.76f, 0.42f).SetEase(Ease.InQuad))
                    .Join(rt.DOLocalRotate(new Vector3(0f, 0f, -180f), 0.42f, RotateMode.FastBeyond360).SetEase(Ease.InCubic))
                    .OnComplete(() =>
                    {
                        landed++;
                        if (go != null) UnityEngine.Object.Destroy(go);
                        onStarLanded?.Invoke(chunk, landed, count);
                        EventBus<CurrencyFlyLandedEvent>.Raise(new CurrencyFlyLandedEvent
                        {
                            landedIndex = landed,
                            totalCount = count,
                        });
                        if (landed >= count)
                            onComplete?.Invoke();
                    });
            }
        }

        public static void ClearLayer(RectTransform layer)
        {
            if (layer == null) return;
            for (int i = layer.childCount - 1; i >= 0; i--)
            {
                var child = layer.GetChild(i).gameObject;
                DOTween.Kill(child);
                if (Application.isPlaying) UnityEngine.Object.Destroy(child);
                else UnityEngine.Object.DestroyImmediate(child);
            }
        }
    }
}
