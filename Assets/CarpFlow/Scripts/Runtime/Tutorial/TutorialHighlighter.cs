using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace CarpFlow.Tutorial
{
    /// <summary>
    /// Lifts objects above the tutorial dim panel by changing their sorting order only ("set layer"):
    /// world objects get a <see cref="SortingGroup"/>, UI elements get an override-sorting <see cref="Canvas"/>
    /// (+ <see cref="GraphicRaycaster"/> so they stay clickable). Everything is restored on <see cref="Clear"/>.
    /// </summary>
    public class TutorialHighlighter
    {
        private abstract class Entry
        {
            public abstract bool IsValid { get; }
            public abstract void Enforce();
            public abstract void Restore();
        }

        private sealed class WorldEntry : Entry
        {
            public SortingGroup Group;
            public bool Added;
            public int PrevOrder;
            public int PrevLayer;
            public int TargetOrder;
            public int TargetLayer;

            public override bool IsValid => Group != null;

            public override void Enforce()
            {
                if (Group == null) return;
                Group.sortingLayerID = TargetLayer;
                Group.sortingOrder = TargetOrder;
            }

            public override void Restore()
            {
                if (Group == null) return;
                if (Added) Object.DestroyImmediate(Group);
                else
                {
                    Group.sortingOrder = PrevOrder;
                    Group.sortingLayerID = PrevLayer;
                }
            }
        }

        private sealed class UIEntry : Entry
        {
            public Canvas Canvas;
            public GraphicRaycaster Raycaster;
            public bool AddedCanvas;
            public bool AddedRaycaster;
            public bool PrevOverride;
            public int PrevOrder;
            public int PrevLayer;
            public int TargetOrder;
            public int TargetLayer;

            public override bool IsValid => Canvas != null;

            public override void Enforce()
            {
                if (Canvas == null) return;
                Canvas.overrideSorting = true;
                Canvas.sortingLayerID = TargetLayer;
                Canvas.sortingOrder = TargetOrder;
            }

            public override void Restore()
            {
                if (AddedRaycaster && Raycaster != null) Object.DestroyImmediate(Raycaster);
                if (Canvas == null) return;
                if (AddedCanvas) Object.DestroyImmediate(Canvas);
                else
                {
                    Canvas.overrideSorting = PrevOverride;
                    Canvas.sortingOrder = PrevOrder;
                    Canvas.sortingLayerID = PrevLayer;
                }
            }
        }

        private readonly Dictionary<Transform, Entry> _active = new();
        private readonly List<Transform> _remove = new();
        private int _sortingLayerId;
        private int _order;

        public TutorialHighlighter(int sortingLayerId, int order)
        {
            _sortingLayerId = sortingLayerId;
            _order = order;
        }

        /// <summary>Highlights exactly <paramref name="targets"/>; anything highlighted before but not in the list is restored.</summary>
        public void Set(IReadOnlyCollection<Transform> targets)
        {
            _remove.Clear();
            foreach (var kv in _active)
            {
                if (kv.Key == null || !kv.Value.IsValid || !Contains(targets, kv.Key)) _remove.Add(kv.Key);
            }
            foreach (var t in _remove)
            {
                _active[t].Restore();
                _active.Remove(t);
            }

            foreach (var t in targets)
            {
                if (t == null) continue;
                if (_active.TryGetValue(t, out var existing))
                {
                    existing.Enforce();
                    continue;
                }
                _active[t] = t is RectTransform rt && rt.GetComponentInParent<Canvas>(true) != null ? LiftUI(rt) : LiftWorld(t);
            }
        }

        public void Clear()
        {
            foreach (var e in _active.Values) e.Restore();
            _active.Clear();
        }

        private Entry LiftWorld(Transform t)
        {
            var e = new WorldEntry { Group = t.GetComponent<SortingGroup>() };
            if (e.Group == null)
            {
                e.Group = t.gameObject.AddComponent<SortingGroup>();
                e.Added = true;
            }
            e.PrevOrder = e.Group.sortingOrder;
            e.PrevLayer = e.Group.sortingLayerID;
            int baseOrder;
            if (e.Added)
            {
                var r = t.GetComponentInChildren<Renderer>();
                baseOrder = r != null ? r.sortingOrder : 0;
            }
            else
            {
                if (e.PrevOrder == 11) e.PrevOrder = 10;
                baseOrder = e.PrevOrder;
            }
            e.TargetLayer = _sortingLayerId;
            e.TargetOrder = _order + Mathf.Clamp(baseOrder, -20, 50);
            e.Enforce();
            return e;
        }

        private Entry LiftUI(RectTransform rt)
        {
            var e = new UIEntry { Canvas = rt.GetComponent<Canvas>() };
            if (e.Canvas == null)
            {
                e.Canvas = rt.gameObject.AddComponent<Canvas>();
                e.AddedCanvas = true;
            }
            e.PrevOverride = e.Canvas.overrideSorting;
            e.PrevOrder = e.Canvas.sortingOrder;
            e.PrevLayer = e.Canvas.sortingLayerID;
            e.TargetLayer = _sortingLayerId;
            e.TargetOrder = _order;
            e.Enforce();

            e.Raycaster = rt.GetComponent<GraphicRaycaster>();
            if (e.Raycaster == null)
            {
                e.Raycaster = rt.gameObject.AddComponent<GraphicRaycaster>();
                e.AddedRaycaster = true;
            }
            return e;
        }

        private static bool Contains(IReadOnlyCollection<Transform> list, Transform t)
        {
            foreach (var x in list) if (x == t) return true;
            return false;
        }
    }
}
