using System.Collections.Generic;
using System.Linq;
using CarpFlow.Core;
using CarpFlow.Gameplay;
using UnityEngine;

namespace CarpFlow.Tutorial
{
    /// <summary>
    /// Resolves a step's target into (1) a screen rect – used for the hand, the bubble and the tap-through area –
    /// and (2) the objects to lift above the dim panel. The only tutorial file that knows gameplay types:
    /// add a case here for each new <see cref="TutorialTargetKind"/>.
    /// </summary>
    public static class TutorialTargets
    {
        private const float FishHalf = 0.6f;
        private const float SlotHalf = 0.62f;

        public static bool TryResolve(TutorialStep step, string anchorKey, out Rect screenRect, List<Transform> highlights)
        {
            screenRect = default;
            highlights.Clear();
            if (step.target == TutorialTargetKind.None) return false;

            if (step.target == TutorialTargetKind.UIAnchor)
            {
                if (!TutorialAnchor.TryGet(anchorKey, out var rt)) return false;
                highlights.Add(rt);
                screenRect = UIScreenRect(rt);
                return true;
            }

            var ctrl = Services.Get<GameController>();
            if (ctrl == null || ctrl.Ctx == null) return false;
            var cam = ctrl.WorldCamera != null ? ctrl.WorldCamera : Camera.main;
            if (cam == null || !TryWorld(ctrl, step, highlights, out var world)) return false;

            screenRect = WorldToScreenRect(cam, world);
            return true;
        }

        public static bool TryGetPondScreenRect(out Rect screenRect)
        {
            screenRect = default;
            var ctrl = Services.Get<GameController>();
            if (ctrl == null || ctrl.Ctx == null) return false;
            var cam = ctrl.WorldCamera != null ? ctrl.WorldCamera : Camera.main;
            var layout = ctrl.Ctx.Layout;
            if (cam == null || layout == null) return false;

            var world = Around(layout.pondCenter, layout.ringRadius.x + FishHalf, layout.ringRadius.y + FishHalf);
            screenRect = WorldToScreenRect(cam, world);
            return true;
        }

        private static Rect WorldToScreenRect(Camera cam, Rect world)
        {
            Vector2 a = cam.WorldToScreenPoint(new Vector3(world.xMin, world.yMin, 0f));
            Vector2 b = cam.WorldToScreenPoint(new Vector3(world.xMax, world.yMax, 0f));
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        private static bool TryWorld(GameController ctrl, TutorialStep step, List<Transform> hl, out Rect world)
        {
            world = default;
            var layout = ctrl.Ctx.Layout;
            switch (step.target)
            {
                case TutorialTargetKind.LaneHead:
                {
                    var lane = PickLane(ctrl, step.index, l => l.CanRelease);
                    if (lane == null || lane.Head == null) return false;
                    hl.Add(lane.Head.transform);
                    world = Around(lane.QueuePos(0), layout.laneHitWidth * 0.5f, FishHalf);
                    return true;
                }
                case TutorialTargetKind.Lane:
                {
                    var lane = PickLane(ctrl, step.index, l => !l.IsEmpty);
                    if (lane == null) return false;
                    hl.Add(lane.transform); // mechanic visuals live under the lane
                    hl.AddRange(lane.Queue.Where(f => f != null).Select(f => f.transform));
                    world = lane.HitRect;
                    return true;
                }
                case TutorialTargetKind.TaskSlot:
                {
                    var slots = ctrl.Tasks.Slots;
                    TaskSlot slot = step.index >= 0 && step.index < ctrl.Tasks.SlotCount
                        ? slots[step.index]
                        : slots.Take(ctrl.Tasks.SlotCount).FirstOrDefault(s => s != null && s.Available > 0);
                    if (slot == null) return false;
                    if (step.index < 0)
                    {
                        foreach (var s in slots.Take(ctrl.Tasks.SlotCount))
                        {
                            if (s != null && s.Available > 0) hl.Add(s.transform);
                        }
                    }
                    else
                    {
                        hl.Add(slot.transform);
                    }
                    float h = SlotHalf * Mathf.Max(0.5f, slot.transform.lossyScale.x / 0.7f);
                    world = Around(slot.transform.position, h, h);
                    return true;
                }
                case TutorialTargetKind.Pond:
                    if (ctrl.Pond != null && ctrl.Pond.Fish != null)
                        hl.AddRange(ctrl.Pond.Fish.Where(f => f != null).Select(f => f.transform));
                    if (ctrl.Ctx.Pool != null && ctrl.Ctx.Pool.Active != null)
                        hl.AddRange(ctrl.Ctx.Pool.Active
                            .Where(f => f != null && (f.State == FishState.ToPond || f.State == FishState.ToGate))
                            .Select(f => f.transform));
                    if (ctrl.Gate != null)
                        hl.Add(ctrl.Gate.transform);
                    if (ctrl.Tasks != null && ctrl.Tasks.Slots != null)
                        hl.AddRange(ctrl.Tasks.Slots.Take(ctrl.Tasks.SlotCount)
                            .Where(s => s != null && s.IsActive)
                            .Select(s => s.transform));
                    world = Around(layout.pondCenter, layout.ringRadius.x + FishHalf, layout.ringRadius.y + FishHalf);
                    return true;
                case TutorialTargetKind.CloudFish:
                {
                    var fish = ctrl.Lanes.SelectMany(l => l.Queue).FirstOrDefault(f => f != null && f.Hidden);
                    if (fish == null) return false;
                    hl.Add(fish.transform);
                    world = Around(fish.transform.position, FishHalf, FishHalf);
                    return true;
                }
                case TutorialTargetKind.Cave:
                    return TryMechanic<CaveMechanic>(ctrl, hl, out world);
                case TutorialTargetKind.Bamboo:
                    return TryMechanic<BambooMechanic>(ctrl, hl, out world);
                case TutorialTargetKind.MagneticSchool:
                    return TryMagneticSchool(ctrl, step.index, hl, out world);
                case TutorialTargetKind.PondFish:
                {
                    if (ctrl.Pond == null || ctrl.Pond.Fish == null) return false;
                    var fish = ctrl.Pond.Fish.FirstOrDefault(f => f != null && f.IsSelectable)
                               ?? ctrl.Pond.Fish.FirstOrDefault(f => f != null && !f.IsRainbow && f.State == FishState.Pond);
                    if (fish == null) return false;
                    hl.Add(fish.transform);
                    world = Around(fish.transform.position, FishHalf, FishHalf);
                    return true;
                }
                default:
                    return false;
            }
        }

        public static bool IsMagneticSchoolAtHeadReady(GameController ctrl)
        {
            if (ctrl == null || ctrl.Lanes == null) return false;
            foreach (var lane in ctrl.Lanes)
            {
                if (lane == null || lane.Head == null || lane.Head.LinkedSchoolCount <= 1) continue;
                if (lane.Head.State != FishState.Lane) continue;
                if (Vector2.Distance(lane.Head.transform.position, lane.QueuePos(0)) <= 0.08f)
                    return true;
            }
            return false;
        }

        private static bool TryMagneticSchool(GameController ctrl, int laneIndex, List<Transform> hl, out Rect world)
        {
            world = default;
            Lane targetLane = null;

            IEnumerable<Lane> candidates = (laneIndex >= 0 && laneIndex < ctrl.Lanes.Count)
                ? new[] { ctrl.Lanes[laneIndex] }
                : ctrl.Lanes;

            foreach (var lane in candidates)
            {
                if (lane != null && lane.Head != null && lane.Head.LinkedSchoolCount > 1 && lane.Head.State == FishState.Lane)
                {
                    targetLane = lane;
                    break;
                }
            }

            if (targetLane == null || targetLane.Queue == null || targetLane.Queue.Count == 0) return false;

            var view = targetLane.Mechanics.OfType<MagneticSchoolMechanic>()
                .Select(m => m.ViewTransform)
                .FirstOrDefault(v => v != null);
            if (view != null) hl.Add(view);

            int schoolCount = Mathf.Min(targetLane.Head.LinkedSchoolCount, targetLane.Queue.Count);
            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < schoolCount; i++)
            {
                var f = targetLane.Queue[i];
                if (f == null) continue;
                hl.Add(f.transform);
                var p = f.transform.position;
                minX = Mathf.Min(minX, p.x - FishHalf);
                minY = Mathf.Min(minY, p.y - FishHalf);
                maxX = Mathf.Max(maxX, p.x + FishHalf);
                maxY = Mathf.Max(maxY, p.y + FishHalf);
            }

            if (minX > maxX || minY > maxY) return false;
            world = Rect.MinMaxRect(minX, minY, maxX, maxY);
            return true;
        }

        private static bool TryMechanic<T>(GameController ctrl, List<Transform> hl, out Rect world) where T : LaneMechanic
        {
            world = default;
            foreach (var lane in ctrl.Lanes)
            {
                var view = lane.Mechanics.OfType<T>().Select(m => m.ViewTransform).FirstOrDefault(v => v != null);
                if (view == null) continue;
                hl.Add(view);
                world = Around(view.position, FishHalf + 0.1f, FishHalf + 0.1f);
                return true;
            }
            return false;
        }

        private static Lane PickLane(GameController ctrl, int index, System.Func<Lane, bool> auto)
        {
            if (index >= 0 && index < ctrl.Lanes.Count) return ctrl.Lanes[index];
            return ctrl.Lanes.FirstOrDefault(auto);
        }

        private static Rect UIScreenRect(RectTransform rt)
        {
            var canvas = rt.GetComponentInParent<Canvas>();
            Camera cam = null;
            if (canvas != null)
            {
                canvas = canvas.rootCanvas;
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) cam = canvas.worldCamera;
            }

            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return Rect.MinMaxRect(Mathf.Min(min.x, max.x), Mathf.Min(min.y, max.y), Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
        }

        public static bool LevelHas(GameController ctrl, TutorialMechanic mechanic)
        {
            if (ctrl == null) return false;
            return mechanic switch
            {
                TutorialMechanic.Cloud => ctrl.Lanes.Any(l =>
                    l.Queue.Any(f => f != null && f.Hidden) ||
                    l.Pending.Any(p => p != null && p.cloud) ||
                    l.Hidden.Any(h => h.cloud)),
                TutorialMechanic.Cave => ctrl.Lanes.Any(l => l.Mechanics.OfType<CaveMechanic>().Any()),
                TutorialMechanic.Bamboo => ctrl.Lanes.Any(l => l.Mechanics.OfType<BambooMechanic>().Any()),
                TutorialMechanic.MagneticSchool => ctrl.Lanes.Any(l =>
                    l.Queue.Any(f => f != null && f.LinkedSchoolCount > 1) ||
                    l.Pending.Any(p => p != null && p.magneticSchoolCount > 1) ||
                    l.Hidden.Any(h => h != null && h.magneticSchoolCount > 1)),
                _ => false,
            };
        }

        public static bool TryResolveChallengeEventTarget(
            CarpFlow.Data.ChallengeEventTutorialTarget targetKind,
            ChallengeEventKind eventKind,
            int sealedLaneIndex,
            out Rect screenRect,
            List<Transform> highlights)
        {
            screenRect = default;
            highlights.Clear();

            var ctrl = Services.Get<GameController>();
            if (ctrl == null || ctrl.Ctx == null) return false;
            var cam = ctrl.WorldCamera != null ? ctrl.WorldCamera : Camera.main;
            var layout = ctrl.Ctx.Layout;
            if (cam == null || layout == null) return false;

            // Lift Challenge Event HUD pill & MicroPill above DarkPanel so timer/title stay legible.
            var pill = Object.FindFirstObjectByType<UI.ChallengeEventHudPill>(FindObjectsInactive.Exclude);
            if (pill != null) highlights.Add(pill.transform);

            var vfxRig = ctrl.ChallengeEvents != null ? ctrl.ChallengeEvents.GetComponent<ChallengeEventVfxRig>() : null;
            vfxRig?.CollectHighlightTargets(eventKind, highlights);

            if (targetKind == CarpFlow.Data.ChallengeEventTutorialTarget.SealedLaneHead)
            {
                Lane sealedLane = null;
                if (ctrl.Lanes != null && sealedLaneIndex >= 0 && sealedLaneIndex < ctrl.Lanes.Count)
                    sealedLane = ctrl.Lanes[sealedLaneIndex];
                if (sealedLane == null && ctrl.Lanes != null)
                    sealedLane = ctrl.Lanes.FirstOrDefault(l => l != null && ctrl.ChallengeEvents != null && ctrl.ChallengeEvents.IsLaneSealed(l));

                Vector3 anchor = sealedLane != null
                    ? (sealedLane.Head != null ? sealedLane.Head.transform.position : sealedLane.SlotPos(0))
                    : new Vector3(layout.pondCenter.x, layout.pondCenter.y, 0f);

                if (sealedLane != null && sealedLane.Head != null)
                    highlights.Add(sealedLane.Head.transform);

                screenRect = WorldToScreenRect(cam, Around(anchor, 1.35f, 1.35f));
                return true;
            }

            if (ctrl.Pond != null)
            {
                if (ctrl.Pond.WaterRenderer != null)
                    highlights.Add(ctrl.Pond.WaterRenderer.transform);
                if (ctrl.Pond.Fish != null)
                    highlights.AddRange(ctrl.Pond.Fish.Where(f => f != null).Select(f => f.transform));
            }
            if (ctrl.Ctx.Pool != null && ctrl.Ctx.Pool.Active != null)
            {
                highlights.AddRange(ctrl.Ctx.Pool.Active
                    .Where(f => f != null && (f.State == FishState.ToPond || f.State == FishState.ToGate))
                    .Select(f => f.transform));
            }
            if (ctrl.Gate != null) highlights.Add(ctrl.Gate.transform);
            if (ctrl.Tasks != null && ctrl.Tasks.Slots != null)
            {
                highlights.AddRange(ctrl.Tasks.Slots.Take(ctrl.Tasks.SlotCount)
                    .Where(s => s != null && s.IsActive)
                    .Select(s => s.transform));
            }
            if (TutorialAnchor.TryGet("capacity", out var capRt))
                highlights.Add(capRt);

            var pondWorld = Around(layout.pondCenter, layout.ringRadius.x + 1.15f, layout.ringRadius.y + 1.15f);
            screenRect = WorldToScreenRect(cam, pondWorld);
            return true;
        }

        private static Rect Around(Vector2 c, float hx, float hy) => Rect.MinMaxRect(c.x - hx, c.y - hy, c.x + hx, c.y + hy);
    }
}
