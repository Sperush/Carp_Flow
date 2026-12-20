using System.Collections.Generic;
using System.Linq;
using CarpFlow.Core;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Base class for lane obstacles implementing <see cref="ILaneMechanic"/>.
    /// To add a new mechanic: add its data to <see cref="LaneSpec"/> or create a <see cref="LaneMechanicSO"/>,
    /// subclass this, and register it in <see cref="CreateFor"/>.
    /// </summary>
    public abstract class LaneMechanic : ILaneMechanic
    {
        protected const float OverlayZ = -1.8f;

        protected Lane Lane;
        protected BoardContext Ctx => Lane != null ? Lane.Ctx : null;

        public virtual string MechanicId => GetType().Name;
        public virtual bool BlocksRelease => false;

        /// <summary>The mechanic's visual (used by tutorials to point at / highlight it). Null when it has none.</summary>
        public virtual Transform ViewTransform => null;

        /// <summary>Lane slot index occupied by this mechanic's visual (queued fish skip it), or -1.</summary>
        public virtual int ReservedSlot => -1;

        public void Attach(Lane lane)
        {
            Lane = lane;
            OnAttach();
        }

        protected virtual void OnAttach() { }
        public virtual void OnFishRemovedAt(int queueOrPendingIndex) { }
        public virtual void OnHeadReleased() { }
        public virtual void OnHeadChanged(Fish head) { }
        public virtual void OnTaskCompleted(int taskIndex) { }
        public virtual void OnRelayout() { }
        public virtual void Dispose() { }

        // ILaneMechanic contract implementation
        public virtual bool CanReleaseHead(LaneContext ctx) => !BlocksRelease;

        public virtual void OnFishReleased(LaneContext ctx, KoiData releasedFish)
        {
            OnHeadReleased();
        }

        public virtual void OnTaskCompleted(LaneContext ctx, int completedTaskIndex, KoiColor color)
        {
            OnTaskCompleted(completedTaskIndex);
        }

        public virtual void OnPondFishPassedGateAngle(LaneContext ctx, KoiColor passingColor, float angleDeg) { }

        public virtual void ClearOrDispel(LaneContext ctx) { }

        /// <summary>Instantiates a mechanic view prefab under the lane at a world position.</summary>
        protected T SpawnView<T>(T prefab, Vector3 worldPos) where T : Component
        {
            if (prefab == null || Lane == null)
            {
                return null;
            }
            var view = Object.Instantiate(prefab, Lane.transform, false);
            view.transform.position = new Vector3(worldPos.x, worldPos.y, OverlayZ);
            Core.Services.Get<Core.ThemeService>()?.ApplyToGameObject(view.gameObject);
            return view;
        }

        public static IEnumerable<LaneMechanic> CreateFor(LaneSpec spec)
        {
            yield return new CloudMechanic();
            if (spec.caveCount > 0) yield return new CaveMechanic();
            if (spec.bambooTask >= 0) yield return new BambooMechanic(spec.bambooTask);
            if (spec.fish != null && spec.fish.Any(f => f != null && f.magneticSchoolCount > 1))
                yield return new MagneticSchoolMechanic();
            // Tạm thời comment JadeSluiceMechanic & ResonanceBubbleMechanic vì ảnh hưởng đến độ khó của màn
            // if (spec.jadeSluiceState > 0)
            //     yield return new JadeSluiceMechanic(spec.jadeSluiceState == 1);
            // if (spec.fish != null && spec.fish.Any(f => f != null && f.resonanceBubble))
            //     yield return new ResonanceBubbleMechanic();
        }
    }

    /// <summary>Cloud Trap: a clouded fish reveals its color once it becomes the lane head.</summary>
    public class CloudMechanic : LaneMechanic
    {
        public override string MechanicId => "Cloud";

        public override void OnHeadChanged(Fish head)
        {
            if (head == null || !head.Hidden) return;
            head.Reveal();
            Vfx.Spawn(VfxId.Reveal, head.transform.position, 0.6f);
            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_MECH_CLOUD_REVEAL);
        }

        public override void ClearOrDispel(LaneContext ctx)
        {
            if (ctx.Lane == null) return;
            foreach (var f in ctx.Lane.Queue)
            {
                if (f != null && f.Hidden) f.Reveal();
            }
            var pending = ctx.Lane.Pending;
            for (int i = 0; i < pending.Count; i++)
            {
                if (pending[i] != null) pending[i].cloud = false;
            }
        }
    }

    /// <summary>
    /// Underwater Cave: sits behind <see cref="LaneSpec.ResolvedCaveFrontCount"/> front fish (default 1, or mid-lane).
    /// As fish in front of it leave, the cave slides upward toward slot 1; once directly behind head is empty,
    /// it pushes its next hidden fish out to the front. When empty it closes and rear fish move up.
    /// </summary>
    public class CaveMechanic : LaneMechanic
    {
        private CaveView _view;
        private int _frontRemaining;
        private bool _closed;

        public override string MechanicId => "Cave";
        public override Transform ViewTransform => !_closed && _view != null ? _view.transform : null;
        public override int ReservedSlot => _closed ? -1 : Mathf.Max(1, _frontRemaining);

        protected override void OnAttach()
        {
            _frontRemaining = Lane.Spec != null ? Lane.Spec.ResolvedCaveFrontCount : 1;
            _view = SpawnView(Ctx.Config.cavePrefab, Lane.SlotPos(Mathf.Max(1, _frontRemaining)));
            if (_frontRemaining <= 0) Emit(animate: false);
            SyncViewPosition(animate: false);
            Refresh();
        }

        public override void OnFishRemovedAt(int queueOrPendingIndex)
        {
            if (_closed) return;
            if (queueOrPendingIndex < _frontRemaining)
                _frontRemaining = Mathf.Max(0, _frontRemaining - 1);
        }

        public override void OnHeadReleased()
        {
            // Emit next hidden fish only once no front fish remain ahead of the cave.
            if (_closed || _frontRemaining > 0) return;
            Emit(animate: true);
        }

        public override void OnRelayout()
        {
            if (_closed) return;
            SyncViewPosition(animate: true);
            Refresh();
            if (Lane.Hidden.Count == 0) Close();
        }

        private void Emit(bool animate)
        {
            if (Lane.Hidden.Count == 0)
            {
                Close();
                return;
            }

            var spec = Lane.Hidden[0];
            Lane.Hidden.RemoveAt(0);
            var pos = _view != null ? _view.SpawnPosition : Lane.SlotPos(1);
            pos.z = Fish.DefaultZ;
            var f = Ctx.Pool.Get(spec.color, spec.cloud, Ctx.Palette, pos);
            f.LinkedSchoolCount = spec.magneticSchoolCount;
            // f.HasResonanceBubble = spec.resonanceBubble;
            Lane.InsertFront(f);
            _frontRemaining = 1;

            if (animate && _view != null && _view.gameObject.activeSelf)
            {
                _view.PlayEmit();
                Services.Get<IFeedbackService>()?.Play(
                    FeedbackId.SFX_MECH_CAVE_EMIT,
                    FeedbackContext.WithStep(Mathf.Max(0, 4 - Lane.Hidden.Count)));
            }
            SyncViewPosition(animate: animate);
            Refresh();
            if (Lane.Hidden.Count == 0) Close();
        }

        private void SyncViewPosition(bool animate)
        {
            if (_view == null || _closed) return;
            int slot = ReservedSlot;
            bool shouldShow = slot < Lane.MaxVisibleFish;
            if (!shouldShow)
            {
                _view.transform.DOKill();
                _view.gameObject.SetActive(false);
                return;
            }

            Vector3 targetPos = Lane.SlotPos(slot);
            targetPos.z = OverlayZ;
            if (!_view.gameObject.activeSelf)
            {
                _view.gameObject.SetActive(true);
                var spawnPos = Lane.SlotPos(Lane.MaxVisibleFish);
                spawnPos.z = OverlayZ;
                _view.transform.position = spawnPos;
            }

            _view.transform.DOKill();
            if (animate)
                _view.transform.DOMove(targetPos, 0.22f).SetEase(Ease.OutQuad);
            else
                _view.transform.position = targetPos;
        }

        private void Refresh()
        {
            if (_view != null) _view.SetCount(Lane.Hidden.Count);
        }

        private void Close()
        {
            if (_closed) return;
            _closed = true;
            if (_view != null)
            {
                if (_view.gameObject.activeSelf) _view.Close();
                else _view.gameObject.SetActive(false);
            }
            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_MECH_CAVE_CLOSE);
        }

        public override void Dispose()
        {
            if (_view != null) Object.Destroy(_view.gameObject);
        }
    }

    /// <summary>
    /// Feng-shui Bamboo: the lane is blocked until the linked task (by index) is completed.
    /// A rope is tied from the bamboo to the task slot currently showing that task.
    /// </summary>
    public class BambooMechanic : LaneMechanic
    {
        private readonly int _taskIndex;
        private bool _unlocked;
        private BambooView _view;

        public BambooMechanic(int taskIndex) => _taskIndex = taskIndex;

        public override string MechanicId => "Bamboo";
        public override bool BlocksRelease => !_unlocked;
        public override Transform ViewTransform => _view != null && !_unlocked ? _view.transform : null;

        protected override void OnAttach()
        {
            _view = SpawnView(Ctx.Config.bambooPrefab, Lane.SlotPos(0));
            if (_view != null) _view.Bind(Ctx.Controller.Tasks, _taskIndex);
        }

        public override void OnTaskCompleted(int taskIndex)
        {
            if (_unlocked || taskIndex != _taskIndex) return;
            Unlock();
        }

        public override void ClearOrDispel(LaneContext ctx)
        {
            // Bamboo lock requires task completion, not dispelled by Vortex
        }

        private void Unlock()
        {
            if (_unlocked) return;
            _unlocked = true;
            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_MECH_BAMBOO_UNLOCK);
            if (_view != null)
            {
                Vfx.Spawn(VfxId.Unlock, _view.EffectPosition, 0.8f);
                _view.PlayUnlock();
            }
            Lane.Ctx.Controller.OnLaneUnlocked(Lane);
        }

        public override void Dispose()
        {
            if (_view != null) Object.Destroy(_view.gameObject);
        }
    }

    /// <summary>
    /// Magnetic School (Đàn cá kéo đuôi 3–4 con):
    /// When the head fish has LinkedSchoolCount > 1, releasing the head automatically chains the next (N-1) fish
    /// into the pond with 65ms stagger and Light Haptics per fish, provided the pond has enough capacity for the school.
    /// Includes a visual spirit tether (LineRenderer) connecting the linked fish nose-to-tail and a "xN" badge on the leader.
    /// </summary>
    public class MagneticSchoolMechanic : LaneMechanic
    {
        private bool _chaining;
        private MagneticSchoolLaneView _visual;

        public override string MechanicId => "MagneticSchool";
        public override Transform ViewTransform => _visual != null ? _visual.transform : null;

        protected override void OnAttach()
        {
            if (Lane == null) return;
            var go = new GameObject("MagneticSchoolVisual");
            go.transform.SetParent(Lane.transform, false);
            _visual = go.AddComponent<MagneticSchoolLaneView>();
            _visual.Bind(Lane);
        }

        public override bool CanReleaseHead(LaneContext ctx)
        {
            if (_chaining || ctx.Lane == null || ctx.Lane.Head == null) return true;
            int schoolSize = Mathf.Max(1, ctx.Lane.Head.LinkedSchoolCount);
            if (schoolSize <= 1) return true;
            var pond = ctx.Board?.Controller?.Pond;
            if (pond == null) return true;
            int freeSlots = pond.Capacity - pond.Count;
            return freeSlots >= Mathf.Min(schoolSize, ctx.Lane.QueuedCount);
        }

        public override void OnFishReleased(LaneContext ctx, KoiData releasedFish)
        {
            if (_chaining || ctx.Lane == null || releasedFish.View == null) return;
            int schoolSize = releasedFish.View.LinkedSchoolCount;
            if (schoolSize <= 1) return;

            // Khi cá đầu đàn đã phóng đi, xóa cờ LinkedSchoolCount trên chính nó để không vẽ dây treo trên hồ
            releasedFish.View.LinkedSchoolCount = 0;

            int followCount = Mathf.Min(schoolSize - 1, ctx.Lane.QueuedCount);
            if (followCount <= 0) return;

            _chaining = true;
            var ctrl = ctx.Board?.Controller;
            var lane = ctx.Lane;
            for (int i = 0; i < followCount; i++)
            {
                int chainStep = i;
                float delay = (i + 1) * 0.065f;
                DOVirtual.DelayedCall(delay, () =>
                {
                    if (ctrl == null || lane == null || lane.IsEmpty || ctrl.Pond == null || ctrl.Pond.IsFull) return;
                    var nextFish = lane.PopHead();
                    if (nextFish != null)
                    {
                        nextFish.LinkedSchoolCount = 0;
                        Services.Get<IFeedbackService>()?.Play(
                            FeedbackId.SFX_MECH_SCHOOL_CHAIN,
                            FeedbackContext.WithStep(chainStep));
                        ctrl.ReleaseChainFishToPond(nextFish, lane.Index);
                    }
                }).SetTarget(lane);
            }
            DOVirtual.DelayedCall(followCount * 0.065f + 0.02f, () => _chaining = false).SetTarget(lane);
        }

        public override void ClearOrDispel(LaneContext ctx)
        {
            if (ctx.Lane == null) return;
            foreach (var f in ctx.Lane.Queue)
                if (f != null) f.LinkedSchoolCount = 0;
            var pending = ctx.Lane.Pending;
            for (int i = 0; i < pending.Count; i++)
            {
                if (pending[i] != null) pending[i].magneticSchoolCount = 0;
            }
        }

        public override void Dispose()
        {
            if (_visual != null) Object.Destroy(_visual.gameObject);
        }
    }

    /// <summary>
    /// Vẽ dây linh quang nối đuôi giữa các con cá trong cùng một Đàn Cá Đồng Tâm (Magnetic School)
    /// để người chơi nhận diện ngay lập tức.
    /// </summary>
    public class MagneticSchoolLaneView : MonoBehaviour
    {
        private class ChainVisual
        {
            public GameObject root;
            public LineRenderer tether;
        }

        private Lane _lane;
        private Material _lineMat;
        private readonly List<ChainVisual> _chains = new();
        private readonly List<Fish> _schoolBuffer = new(6);

        public void Bind(Lane lane)
        {
            _lane = lane;
            var shader = Shader.Find("Sprites/Default");
            if (shader != null) _lineMat = new Material(shader);
        }

        private void LateUpdate()
        {
            if (_lane == null || _lane.Queue == null)
            {
                SetActiveChains(0);
                return;
            }

            var queue = _lane.Queue;
            int chainIdx = 0;

            for (int i = 0; i < queue.Count; i++)
            {
                var leader = queue[i];
                if (leader == null || leader.LinkedSchoolCount <= 1 || leader.State != FishState.Lane)
                    continue;

                int count = Mathf.Min(leader.LinkedSchoolCount, queue.Count - i);
                if (count <= 1) continue;

                _schoolBuffer.Clear();
                for (int k = 0; k < count; k++)
                {
                    var member = queue[i + k];
                    if (member != null && member.State == FishState.Lane)
                        _schoolBuffer.Add(member);
                }

                if (_schoolBuffer.Count > 1)
                {
                    var cv = GetOrCreateChain(chainIdx++);
                    UpdateChainVisual(cv, _schoolBuffer);
                }

                i += count - 1;
            }

            SetActiveChains(chainIdx);
        }

        private ChainVisual GetOrCreateChain(int index)
        {
            while (_chains.Count <= index)
            {
                var go = new GameObject($"SchoolChain_{_chains.Count}");
                go.transform.SetParent(transform, false);

                var lr = go.AddComponent<LineRenderer>();
                lr.useWorldSpace = true;
                lr.material = _lineMat;
                lr.textureMode = LineTextureMode.Stretch;
                lr.numCapVertices = 4;
                lr.numCornerVertices = 4;
                lr.sortingOrder = SortOrder.LaneFish + 4;
                lr.widthCurve = new AnimationCurve(
                    new Keyframe(0f, 0.11f),
                    new Keyframe(0.5f, 0.075f),
                    new Keyframe(1f, 0.09f));

                _chains.Add(new ChainVisual
                {
                    root = go,
                    tether = lr
                });
            }
            var item = _chains[index];
            if (!item.root.activeSelf) item.root.SetActive(true);
            return item;
        }

        private void SetActiveChains(int activeCount)
        {
            for (int i = activeCount; i < _chains.Count; i++)
            {
                if (_chains[i].root != null && _chains[i].root.activeSelf)
                    _chains[i].root.SetActive(false);
            }
        }

        private void UpdateChainVisual(ChainVisual cv, List<Fish> members)
        {
            const int subSteps = 6;
            int totalPts = (members.Count - 1) * subSteps + 1;
            if (cv.tether.positionCount != totalPts)
                cv.tether.positionCount = totalPts;

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5.5f);
            Color startCol = Color.Lerp(new Color(1f, 0.85f, 0.28f, 0.92f), new Color(1f, 0.96f, 0.58f, 1f), pulse);
            Color endCol = Color.Lerp(new Color(0.25f, 0.92f, 0.82f, 0.82f), new Color(0.55f, 1f, 0.92f, 0.95f), pulse);
            cv.tether.startColor = startCol;
            cv.tether.endColor = endCol;

            int ptIdx = 0;
            for (int seg = 0; seg < members.Count - 1; seg++)
            {
                Vector3 a = members[seg].transform.position;
                Vector3 b = members[seg + 1].transform.position;
                a.z = -1.8f;
                b.z = -1.8f;

                int steps = (seg == members.Count - 2) ? subSteps : (subSteps - 1);
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)subSteps;
                    Vector3 p = Vector3.Lerp(a, b, t);
                    // Sóng lượn nhẹ dọc sợi dây nối đuôi để nhìn mềm mại dưới nước
                    float wave = Mathf.Sin(t * Mathf.PI) * Mathf.Sin(Time.time * 6.0f + seg * 1.4f) * 0.075f;
                    p.x += wave;
                    cv.tether.SetPosition(ptIdx++, p);
                }
            }
        }

        private void OnDestroy()
        {
            if (_lineMat != null) Destroy(_lineMat);
        }
    }

    /// <summary>
    /// Jade Sluice (Cửa phai ngọc đóng/mở luân phiên):
    /// Toggles open/closed state whenever any fish is released on the board (or when dispelled).
    /// </summary>
    public class JadeSluiceMechanic : LaneMechanic
    {
        private bool _isOpen;
        private GameObject _gateVisual;
        private SpriteRenderer _barRenderer;

        public JadeSluiceMechanic(bool startsOpen)
        {
            _isOpen = startsOpen;
        }

        public override string MechanicId => "JadeSluice";
        public override bool BlocksRelease => !_isOpen;

        protected override void OnAttach()
        {
            CreateVisual();
            EventBus<FishReleasedEvent>.Subscribe(OnAnyFishReleased);
            UpdateVisual(instant: true);
        }

        private void CreateVisual()
        {
            if (Lane == null || Ctx == null) return;
            _gateVisual = new GameObject("JadeSluiceGate");
            _gateVisual.transform.SetParent(Lane.transform, false);
            _gateVisual.transform.position = Lane.SlotPos(0) + new Vector3(0f, 0.42f, OverlayZ);
            _barRenderer = _gateVisual.AddComponent<SpriteRenderer>();
            _barRenderer.sprite = Ctx.Config.cloudSprite != null ? Ctx.Config.cloudSprite : Ctx.Config.koiSprite;
            _barRenderer.sortingOrder = SortOrder.LaneMechanic + 15;
            _gateVisual.transform.localScale = new Vector3(0.85f, 0.22f, 1f);
        }

        private void OnAnyFishReleased(FishReleasedEvent e)
        {
            if (Lane == null || Lane.IsEmpty) return;
            _isOpen = !_isOpen;
            Services.Get<IFeedbackService>()?.Play(
                FeedbackId.SFX_MECH_JADE_SLUICE,
                FeedbackContext.WithToggle(_isOpen));
            UpdateVisual(instant: false);
        }

        private void UpdateVisual(bool instant)
        {
            if (_barRenderer == null) return;
            Color openCol = new Color(0.18f, 0.88f, 0.72f, 0.35f);
            Color closedCol = new Color(0.11f, 0.56f, 0.64f, 0.95f);
            Vector3 openScale = new Vector3(0.35f, 0.14f, 1f);
            Vector3 closedScale = new Vector3(0.92f, 0.24f, 1f);

            _barRenderer.DOKill();
            _gateVisual.transform.DOKill();
            if (instant)
            {
                _barRenderer.color = _isOpen ? openCol : closedCol;
                _gateVisual.transform.localScale = _isOpen ? openScale : closedScale;
            }
            else
            {
                _barRenderer.DOColor(_isOpen ? openCol : closedCol, 0.18f);
                _gateVisual.transform.DOScale(_isOpen ? openScale : closedScale, 0.18f).SetEase(Ease.OutBack);
            }
        }

        public override void ClearOrDispel(LaneContext ctx)
        {
            _isOpen = true;
            UpdateVisual(instant: false);
        }

        public override void Dispose()
        {
            EventBus<FishReleasedEvent>.Unsubscribe(OnAnyFishReleased);
            if (_gateVisual != null) Object.Destroy(_gateVisual);
        }
    }

    /// <summary>
    /// Resonance Bubble (Bọt nước cộng hưởng):
    /// Blocks the head fish if it is encased in a bubble until a fish of the same color swims past the lane's entry angle in the Pond
    /// (or when a task of the same color is completed, or Vortex dispels it).
    /// </summary>
    public class ResonanceBubbleMechanic : LaneMechanic
    {
        public override string MechanicId => "ResonanceBubble";

        public override bool BlocksRelease => Lane != null && Lane.Head != null && Lane.Head.HasResonanceBubble;

        public override void OnPondFishPassedGateAngle(LaneContext ctx, KoiColor passingColor, float angleDeg)
        {
            if (ctx.Lane == null || ctx.Lane.Head == null || !ctx.Lane.Head.HasResonanceBubble) return;
            float laneEntryAngle = ctx.Board.Layout.EntryAngle(ctx.Lane.Index, ctx.Board.LaneCount);
            if (Mathf.Abs(Mathf.DeltaAngle(angleDeg, laneEntryAngle)) <= 24f &&
                (ctx.Lane.Head.Color == passingColor || ctx.Lane.Head.Color.a == passingColor.a || ctx.Lane.Head.Color.b == passingColor.b))
            {
                PopHeadBubble(ctx.Lane);
            }
        }

        public override void OnTaskCompleted(LaneContext ctx, int completedTaskIndex, KoiColor color)
        {
            if (ctx.Lane == null || ctx.Lane.Head == null || !ctx.Lane.Head.HasResonanceBubble) return;
            if (ctx.Lane.Head.Color == color || ctx.Lane.Head.Color.a == color.a || ctx.Lane.Head.Color.b == color.b)
            {
                PopHeadBubble(ctx.Lane);
            }
        }

        public override void ClearOrDispel(LaneContext ctx)
        {
            if (ctx.Lane == null) return;
            foreach (var f in ctx.Lane.Queue)
            {
                if (f != null && f.HasResonanceBubble) f.PopResonanceBubble();
            }
            var pending = ctx.Lane.Pending;
            for (int i = 0; i < pending.Count; i++)
            {
                if (pending[i] != null) pending[i].resonanceBubble = false;
            }
        }

        private void PopHeadBubble(Lane lane)
        {
            if (lane.Head == null || !lane.Head.HasResonanceBubble) return;
            lane.Head.PopResonanceBubble();
            Vfx.Spawn(VfxId.Splash, lane.Head.transform.position, 0.55f);
            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_MECH_BUBBLE_POP);
            lane.Ctx?.Controller?.OnLaneUnlocked(lane);
        }
    }
}
