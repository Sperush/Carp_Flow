using System.Collections.Generic;
using CarpFlow.Core;
using DG.Tweening;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// A stream lane: a queue of koi (index 0 = head) plus optional mechanics (cloud, cave, bamboo, magnetic school, jade sluice, resonance bubble...).
    /// Mechanics are plug-ins (<see cref="ILaneMechanic"/> / <see cref="LaneMechanic"/>) so new obstacles don't require changes here.
    /// </summary>
    public class Lane : MonoBehaviour
    {
        public const int MaxVisibleFish = 4;

        private readonly List<Fish> _queue = new();
        private readonly List<FishSpec> _pending = new();
        private readonly List<LaneMechanic> _mechanics = new();
        private readonly List<ILaneMechanic> _externalMechanics = new();

        public int Index { get; private set; }
        public BoardContext Ctx { get; private set; }
        public LaneSpec Spec { get; private set; }
        public IReadOnlyList<Fish> Queue => _queue;
        public List<FishSpec> Pending => _pending;
        public int PendingCount => _pending.Count;
        public int QueuedCount => _queue.Count + _pending.Count;
        public IReadOnlyList<LaneMechanic> Mechanics => _mechanics;
        public LaneContext Context => new LaneContext(this, Ctx);

        /// <summary>Fish still hidden in a cave (if any). Mutable so boosters can take or recolor them.</summary>
        public List<FishSpec> Hidden { get; } = new();

        public Fish Head => _queue.Count > 0 ? _queue[0] : null;
        public bool IsEmpty => _queue.Count == 0 && _pending.Count == 0 && Hidden.Count == 0;
        public int TotalCount => _queue.Count + _pending.Count + Hidden.Count;

        public bool IsLocked
        {
            get
            {
                var ctx = Context;
                foreach (var m in _mechanics)
                    if (m != null && !m.CanReleaseHead(ctx))
                        return true;
                foreach (var ext in _externalMechanics)
                    if (ext != null && !ext.CanReleaseHead(ctx))
                        return true;
                return false;
            }
        }

        public bool HoldHeadForTutorial { get; set; }

        public bool HasPondAngleMechanic
        {
            get
            {
                for (int i = 0; i < _mechanics.Count; i++)
                {
                    if (_mechanics[i] is ResonanceBubbleMechanic) return true;
                }
                for (int i = 0; i < _externalMechanics.Count; i++)
                {
                    if (_externalMechanics[i] != null) return true;
                }
                return false;
            }
        }

        public bool CanRelease => !HoldHeadForTutorial && !IsLocked && Head != null && Head.State == FishState.Lane;

        public float X => Ctx.Layout.LaneX(Index, Ctx.LaneCount);

        public void AddMechanic(ILaneMechanic mechanic)
        {
            if (mechanic == null) return;
            if (mechanic is LaneMechanic lm)
            {
                lm.Attach(this);
                _mechanics.Add(lm);
            }
            else
            {
                _externalMechanics.Add(mechanic);
            }
        }

        public void RemoveMechanic(ILaneMechanic mechanic)
        {
            if (mechanic == null) return;
            if (mechanic is LaneMechanic lm)
            {
                _mechanics.Remove(lm);
                lm.Dispose();
            }
            else
            {
                _externalMechanics.Remove(mechanic);
            }
        }

        public void Build(LaneSpec spec, int index, BoardContext ctx)
        {
            HoldHeadForTutorial = false;
            Spec = spec;
            Index = index;
            Ctx = ctx;
            name = $"Lane_{index}";
            _pending.Clear();
            int visible = spec.fish.Count - Mathf.Clamp(spec.caveCount, 0, spec.fish.Count);
            for (int i = 0; i < spec.fish.Count; i++)
            {
                var fs = spec.fish[i];
                if (i >= visible)
                {
                    Hidden.Add(fs.Clone());
                    continue;
                }
                if (_queue.Count < MaxVisibleFish)
                {
                    var f = ctx.Pool.Get(fs.color, fs.cloud, ctx.Palette, SlotPos(i));
                    f.Lane = this;
                    f.LinkedSchoolCount = fs.magneticSchoolCount;
                    // f.HasResonanceBubble = fs.resonanceBubble;
                    f.FaceUp();
                    _queue.Add(f);
                }
                else
                {
                    _pending.Add(fs.Clone());
                }
            }

            foreach (var m in LaneMechanic.CreateFor(spec))
            {
                if (m == null) continue;
                m.Attach(this);
                _mechanics.Add(m);
            }

            // Mechanics may reserve slots (cave) or add fish: snap everyone to their final slot.
            for (int i = 0; i < _queue.Count; i++) _queue[i].transform.position = QueuePos(i);

            NotifyHeadChanged();
        }

        public Vector3 SlotPos(int i) => Ctx.Layout.LanePos(Index, Ctx.LaneCount, i);

        /// <summary>World position of the i-th queued fish, skipping slots reserved by mechanics (e.g. the cave).</summary>
        public Vector3 QueuePos(int i)
        {
            int slot = i;
            foreach (var m in _mechanics)
            {
                if (m == null) continue;
                int r = m.ReservedSlot;
                if (r >= 0 && slot >= r) slot++;
            }
            return SlotPos(slot);
        }

        public Rect HitRect => Ctx.Layout.LaneHitRect(Index, Ctx.LaneCount);

        public bool Contains(Vector2 world) => HitRect.Contains(world);

        /// <summary>Spawns queued fish from Pending into _queue up to MaxVisibleFish.</summary>
        public void RefillVisibleWindow(bool spawnBelowForSlideIn = true)
        {
            while (_queue.Count < MaxVisibleFish && _pending.Count > 0)
            {
                var fs = _pending[0];
                _pending.RemoveAt(0);
                Vector3 pos = QueuePos(_queue.Count);
                if (spawnBelowForSlideIn) pos.y -= Ctx.Layout.laneSpacing;
                var f = Ctx.Pool.Get(fs.color, fs.cloud, Ctx.Palette, pos);
                f.Lane = this;
                f.LinkedSchoolCount = fs.magneticSchoolCount;
                f.FaceUp();
                _queue.Add(f);
            }
        }

        /// <summary>Removes a pending spec at index and spawns a revealed pooled Fish at the tail position.</summary>
        public Fish PopPendingAt(int pendingIndex)
        {
            if (pendingIndex < 0 || pendingIndex >= _pending.Count) return null;
            int absIdx = _queue.Count + pendingIndex;
            var fs = _pending[pendingIndex];
            _pending.RemoveAt(pendingIndex);
            foreach (var m in _mechanics) m?.OnFishRemovedAt(absIdx);
            var f = Ctx.Pool.Get(fs.color, false, Ctx.Palette, QueuePos(_queue.Count));
            f.FaceUp();
            return f;
        }

        /// <summary>Removes and returns the head fish. Caller animates it to the pond.</summary>
        public Fish PopHead()
        {
            var f = Head;
            if (f == null) return null;
            var koiData = new KoiData(f);
            _queue.RemoveAt(0);
            f.Lane = null;
            var ctx = Context;
            foreach (var m in _mechanics) m?.OnFishRemovedAt(0);
            foreach (var m in _mechanics) m?.OnFishReleased(ctx, koiData);
            foreach (var ext in _externalMechanics) ext?.OnFishReleased(ctx, koiData);
            RefillVisibleWindow(spawnBelowForSlideIn: true);
            Relayout();
            NotifyHeadChanged();
            return f;
        }

        /// <summary>Removes an arbitrary queued fish (boosters).</summary>
        public void Remove(Fish f)
        {
            int i = _queue.IndexOf(f);
            if (i < 0) return;
            var koiData = new KoiData(f);
            _queue.RemoveAt(i);
            f.Lane = null;
            var ctx = Context;
            foreach (var m in _mechanics) m?.OnFishRemovedAt(i);
            foreach (var m in _mechanics) m?.OnFishReleased(ctx, koiData);
            foreach (var ext in _externalMechanics) ext?.OnFishReleased(ctx, koiData);
            RefillVisibleWindow(spawnBelowForSlideIn: true);
            Relayout();
            NotifyHeadChanged();
        }

        /// <summary>Appends a fish at the tail (used by the cave mechanic).</summary>
        public void Append(Fish f)
        {
            f.Lane = this;
            f.FaceUp();
            _queue.Add(f);
        }

        /// <summary>Puts a fish at the head of the lane (used by the cave mechanic).</summary>
        public void InsertFront(Fish f)
        {
            f.Lane = this;
            f.FaceUp();
            _queue.Insert(0, f);
        }

        public void Relayout(float duration = 0.22f)
        {
            for (int i = 0; i < _queue.Count; i++)
            {
                var f = _queue[i];
                if (f == null) continue;
                f.transform.DOKill();
                f.transform.localScale = Vector3.one;
                float delay = i * 0.03f;
                f.BoostWiggle(0.28f);
                f.transform.DOMove(QueuePos(i), duration).SetEase(Ease.OutQuad).SetDelay(delay);
                f.transform.DOPunchScale(new Vector3(-0.04f, 0.06f, 0f), duration, 4, 0.5f).SetDelay(delay);
            }
            foreach (var m in _mechanics) m?.OnRelayout();
        }

        public Vector3 GetCaveWorldPos()
        {
            foreach (var m in _mechanics)
            {
                if (m is CaveMechanic cm && cm.ViewTransform != null)
                    return cm.ViewTransform.position;
            }
            int fallbackSlot = Spec != null ? Mathf.Max(1, Spec.ResolvedCaveFrontCount) : 1;
            return SlotPos(fallbackSlot);
        }

        public void NotifyHeadChanged()
        {
            foreach (var m in _mechanics) m?.OnHeadChanged(Head);
        }

        public void NotifyTaskCompleted(int taskIndex, KoiColor color = default)
        {
            var ctx = Context;
            foreach (var m in _mechanics) m?.OnTaskCompleted(ctx, taskIndex, color);
            foreach (var ext in _externalMechanics) ext?.OnTaskCompleted(ctx, taskIndex, color);
        }

        public void NotifyPondFishPassedAngle(KoiColor passingColor, float angleDeg)
        {
            var ctx = Context;
            foreach (var m in _mechanics) m?.OnPondFishPassedGateAngle(ctx, passingColor, angleDeg);
            foreach (var ext in _externalMechanics) ext?.OnPondFishPassedGateAngle(ctx, passingColor, angleDeg);
        }

        public void ClearOrDispelMechanics()
        {
            var ctx = Context;
            foreach (var m in _mechanics) m?.ClearOrDispel(ctx);
            foreach (var ext in _externalMechanics) ext?.ClearOrDispel(ctx);
        }

        public void Shake()
        {
            foreach (var f in _queue)
            {
                if (f == null) continue;
                f.transform.DOKill(true);
                f.transform.DOPunchPosition(new Vector3(0.12f, 0, 0), 0.3f, 12);
            }
        }

        public void Clear()
        {
            HoldHeadForTutorial = false;
            foreach (var m in _mechanics) m?.Dispose();
            _mechanics.Clear();
            _externalMechanics.Clear();
            foreach (var f in _queue) Ctx.Pool.Release(f);
            _queue.Clear();
            _pending.Clear();
            Hidden.Clear();
        }
    }
}
