using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>Task queue + the 2-4 visible task slots under the gate.</summary>
    public class TaskBoard : MonoBehaviour
    {
        [SerializeField] private TaskSlot slotPrefab;
        [SerializeField] private Transform slotContainer;
        [Tooltip("Khoảng cách giữa các ô nhiệm vụ (chiều ngang)")]
        [SerializeField] private float slotSpacing = 1.5f;

        private TaskSlot[] _slots = Array.Empty<TaskSlot>();
        private readonly List<TaskSlot> _slotPool = new(4);
        private readonly Queue<SpriteRenderer> _sparkPool = new();
        private List<TaskSpec> _tasks;
        private int _next;
        private int _slotCount;
        private int _completed;

        public event Action<int> TaskCompleted;

        public IReadOnlyList<TaskSlot> Slots => _slots;
        public int SlotCount => _slotCount;
        public int TaskCount => _tasks?.Count ?? 0;
        public int CompletedCount => _completed;
        public bool AllDone => _tasks != null && _completed >= _tasks.Count;

        public void Setup(LevelDefinition level, BoardLayout layout, KoiPalette palette)
        {
            _tasks = level.tasks;
            _slotCount = Mathf.Clamp(level.slotCount, 1, 4); // Max 4 visible slots
            _next = 0;
            _completed = 0;

            Transform parent = slotContainer != null ? slotContainer : transform;
            if (_slots == null || _slots.Length != _slotCount)
            {
                _slots = new TaskSlot[_slotCount];
            }

            for (int i = 0; i < _slotCount; i++)
            {
                TaskSlot s = i < _slotPool.Count ? _slotPool[i] : null;
                if (s == null)
                {
                    s = Instantiate(slotPrefab, parent);
                    CarpFlow.Internal.VaultSpriteRestorer.RestoreGameObject(s.gameObject);
                    Core.Services.Get<Core.ThemeService>()?.ApplyToGameObject(s.gameObject);
                    if (i < _slotPool.Count) _slotPool[i] = s;
                    else _slotPool.Add(s);
                }

                s.gameObject.SetActive(true);
                float xPos = (i - (_slotCount - 1) * 0.5f) * slotSpacing;
                s.transform.localPosition = new Vector3(xPos, 0f, 0f);

                s.Init(palette);
                AssignNext(s, false);
                _slots[i] = s;
            }

            for (int i = _slotCount; i < _slotPool.Count; i++)
            {
                var unused = _slotPool[i];
                if (unused != null)
                {
                    unused.SetEmpty();
                    unused.gameObject.SetActive(false);
                }
            }
        }

        private void AssignNext(TaskSlot slot, bool animate)
        {
            if (_next < _tasks.Count) slot.Assign(_next, _tasks[_next++], animate);
            else slot.SetEmpty();
        }

        /// <summary>Best slot for a fish (exact color first; rainbow fish accept any active slot).</summary>
        public TaskSlot FindMatch(KoiColor color, bool rainbow)
        {
            TaskSlot any = null;
            for (int i = 0; i < _slotCount; i++)
            {
                var s = _slots[i];
                if (s.Available <= 0) continue;
                if (s.Color == color) return s;
                if (rainbow && any == null) any = s;
            }
            return any;
        }

        public bool AnyMatch(Fish f) => FindMatch(f.Color, f.IsRainbow) != null;

        /// <summary>
        /// Finds an active slot that still has unclaimed need for this fish color and triggers immediate Pre-Claim feedback.
        /// If launchPos is provided, flies a pooled spirit spark from the lane head to the slot in 0.18s.
        /// </summary>
        public TaskSlot TryPreClaim(KoiColor color, bool rainbow, Vector3? launchPos = null)
        {
            TaskSlot any = null;
            for (int i = 0; i < _slotCount; i++)
            {
                var s = _slots[i];
                if (s == null || s.UnclaimedAvailable <= 0) continue;
                if (s.Color == color)
                {
                    s.PlayPreClaimPulse();
                    if (launchPos.HasValue) FlyPreClaimSpark(launchPos.Value, s, color);
                    Core.EventBus<Core.FishPreClaimedEvent>.Raise(new Core.FishPreClaimedEvent { color = color, isRainbow = rainbow });
                    return s;
                }
                if (rainbow && any == null) any = s;
            }
            if (any != null)
            {
                any.PlayPreClaimPulse();
                if (launchPos.HasValue) FlyPreClaimSpark(launchPos.Value, any, color);
                Core.EventBus<Core.FishPreClaimedEvent>.Raise(new Core.FishPreClaimedEvent { color = color, isRainbow = rainbow });
            }
            return any;
        }

        private void FlyPreClaimSpark(Vector3 fromWorld, TaskSlot targetSlot, KoiColor color)
        {
            if (targetSlot == null) return;
            SpriteRenderer spark = null;
            while (_sparkPool.Count > 0 && spark == null) spark = _sparkPool.Dequeue();
            if (spark == null)
            {
                var go = new GameObject("PreClaimSpark");
                go.transform.SetParent(transform, false);
                spark = go.AddComponent<SpriteRenderer>();
                var cfg = Core.GameServices.Config;
                if (cfg != null) spark.sprite = cfg.gemIcon != null ? cfg.gemIcon : cfg.cloudSprite;
                spark.sortingOrder = SortOrder.Highlight + 5;
            }
            var palette = Core.GameServices.Config?.palette;
            var col = palette != null ? palette.Get(color.a) : new Color(1f, 0.92f, 0.45f, 1f);
            col.a = 0.95f;
            spark.color = col;
            spark.transform.DOKill();
            spark.transform.position = fromWorld;
            spark.transform.localScale = new Vector3(0.18f, 0.32f, 1f);
            spark.gameObject.SetActive(true);

            Vector3 toWorld = targetSlot.transform.position;
            Vector3 dir = toWorld - fromWorld;
            if (dir.sqrMagnitude > 0.001f)
            {
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                spark.transform.rotation = Quaternion.Euler(0, 0, angle);
            }

            spark.transform.DOMove(toWorld, 0.18f).SetEase(Ease.OutQuad).OnComplete(() =>
            {
                if (spark != null)
                {
                    spark.gameObject.SetActive(false);
                    _sparkPool.Enqueue(spark);
                }
            });
        }

        /// <summary>Delivers a fish to a slot and handles task completion / queue advance.</summary>
        public void Deliver(TaskSlot slot)
        {
            if (!slot.Deliver()) return;
            int idx = slot.TaskIndex;
            _completed++;
            slot.transform.DOKill(true);
            slot.transform.DOPunchScale(Vector3.one * 0.35f, 0.35f, 8).OnComplete(() => AssignNext(slot, true));
            TaskCompleted?.Invoke(idx);
        }

        public void Clear()
        {
            foreach (var s in _slots)
            {
                if (s == null) continue;
                s.transform.DOKill();
                s.SetSelectable(false);
            }
        }
    }
}
