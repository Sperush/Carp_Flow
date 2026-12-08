using System.Collections.Generic;
using System.Linq;
using CarpFlow.Core;
using DG.Tweening;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Base class for in-level boosters implementing <see cref="IBoosterStrategy"/>.
    /// To add a booster: add a <see cref="BoosterId"/>, a definition in BoosterConfig,
    /// subclass this and register it in <see cref="Create"/>.
    /// </summary>
    public abstract class Booster : IBoosterStrategy
    {
        protected GameController G;

        public abstract BoosterId Id { get; }

        /// <summary>True if the player must pick targets on the board.</summary>
        public virtual bool NeedsTarget => true;

        /// <summary>True once targets were partially applied (can no longer be cancelled for free).</summary>
        public virtual bool Committed => false;

        /// <summary>True when all required targets have been selected (or no further targets remain).</summary>
        public virtual bool IsComplete => true;

        public void Bind(GameController g) => G = g;

        /// <summary>Id of the last target picked in <see cref="HandleTap"/> ("s{slot}" / "p{pondIndex}"), for the action log.</summary>
        public string LastTarget { get; protected set; } = "";

        /// <summary>Returns a user-facing reason when the booster can't be used right now, else null.</summary>
        public virtual string CannotUseReason() => null;

        /// <summary>Returns true if there is at least one valid selectable target for this booster right now.</summary>
        public virtual bool HasValidTargets() => true;

        /// <summary>Updates selectable state of targets if board state changed while targeting.</summary>
        public virtual void UpdateTargeting() { }

        public virtual void Begin() { }

        /// <summary>Handle a board tap while targeting. Return true when the booster is fully applied.</summary>
        public virtual bool HandleTap(Vector2 world) => true;

        /// <summary>Applies non-targeted boosters.</summary>
        public virtual void Execute() { }

        public virtual void End() { }

        public static Booster Create(BoosterId id) => id switch
        {
            BoosterId.DragonStorm => new DragonStormBooster(),
            BoosterId.RainbowFish => new RainbowFishBooster(),
            BoosterId.Vortex => new VortexBooster(),
            _ => null,
        };
    }

    /// <summary>Booster 1 - Dragon Storm: pick a task slot, it is completed instantly using matching fish (pond first).</summary>
    public class DragonStormBooster : Booster
    {
        public override BoosterId Id => BoosterId.DragonStorm;

        public override bool HasValidTargets() =>
            G != null && G.Tasks != null && G.Tasks.Slots != null &&
            G.Tasks.Slots.Take(G.Tasks.SlotCount).Any(s => s != null && s.Available > 0);

        public override string CannotUseReason() =>
            HasValidTargets() ? null : "Không có ô nhiệm vụ nào để giải cứu!";

        public override void Begin()
        {
            UpdateTargeting();
        }

        public override void UpdateTargeting()
        {
            if (G == null || G.Tasks == null || G.Tasks.Slots == null) return;
            for (int i = 0; i < G.Tasks.SlotCount; i++)
            {
                var s = G.Tasks.Slots[i];
                if (s != null) s.SetSelectable(s.Available > 0);
            }
        }

        public override bool HandleTap(Vector2 world)
        {
            for (int i = 0; i < G.Tasks.SlotCount; i++)
            {
                var s = G.Tasks.Slots[i];
                if (s == null || s.Available <= 0 || !s.HitTest(world)) continue;
                LastTarget = "s" + i;
                G.CompleteSlotWithStorm(s);
                return true;
            }
            return false;
        }

        public override void End()
        {
            if (G == null || G.Tasks == null || G.Tasks.Slots == null) return;
            foreach (var s in G.Tasks.Slots)
            {
                if (s != null) s.SetSelectable(false);
            }
        }
    }

    /// <summary>Booster 2 - Rainbow Fish: pick up to N pond fish; they match any waiting task slot.</summary>
    public class RainbowFishBooster : Booster
    {
        private int _converted;
        private int _target;

        public override BoosterId Id => BoosterId.RainbowFish;
        public override bool Committed => _converted > 0;
        public override bool IsComplete => _converted >= _target || !HasValidTargets();

        private IEnumerable<Fish> Candidates =>
            (G != null && G.Pond != null && G.Pond.Fish != null)
                ? G.Pond.Fish.Where(f => f != null && !f.IsRainbow && f.State == FishState.Pond)
                : Enumerable.Empty<Fish>();

        public override bool HasValidTargets() => Candidates.Any();

        public override string CannotUseReason() =>
            HasValidTargets() ? null : "Hồ cá đang trống! Hãy cho cá vào hồ trước khi dùng.";

        public override void Begin()
        {
            _converted = 0;
            _target = GameServices.Config?.boosters != null
                ? Mathf.Max(1, GameServices.Config.boosters.rainbowFishCount)
                : 3;
            UpdateTargeting();
        }

        public override void UpdateTargeting()
        {
            if (G == null || G.Pond == null || G.Pond.Fish == null) return;
            foreach (var f in G.Pond.Fish)
            {
                if (f != null) f.SetSelectable(!f.IsRainbow && f.State == FishState.Pond);
            }
        }

        public override bool HandleTap(Vector2 world)
        {
            var hit = Candidates
                .Select(f => new { Fish = f, Dist = Vector2.Distance(world, (Vector2)f.transform.position) })
                .Where(x => x.Fish.HitTest(world) || x.Dist < 1.4f)
                .OrderBy(x => x.Dist)
                .Select(x => x.Fish)
                .FirstOrDefault();

            if (hit == null) return false;
            LastTarget = "p" + IndexInPond(hit);
            ConvertSingleFish(hit);
            if (!IsComplete)
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_BOOST_RAINBOW_BLESS);
            return true;
        }

        private void ConvertSingleFish(Fish f)
        {
            f.SetSelectable(false);
            f.MakeRainbow();
            Vfx.Spawn(VfxId.StarAppear, f.transform.position, 0.6f);
            _converted++;
        }

        public override void End()
        {
            if (G == null || G.Pond == null || G.Pond.Fish == null) return;
            foreach (var f in G.Pond.Fish)
            {
                if (f != null) f.SetSelectable(false);
            }
        }

        private int IndexInPond(Fish fish)
        {
            var list = G.Pond.Fish;
            for (int i = 0; i < list.Count; i++) if (list[i] == fish) return i;
            return -1;
        }
    }

    /// <summary>Booster 3 - Five-color Vortex: shuffles all lane fish, clears clouds and tries to put useful fish at lane heads.</summary>
    public class VortexBooster : Booster
    {
        public override BoosterId Id => BoosterId.Vortex;
        public override bool NeedsTarget => false;

        private void CollectShufflable(List<Fish> visibleFish, List<FishSpec> pendingSpecs)
        {
            if (G == null || G.Lanes == null) return;
            foreach (var l in G.Lanes)
            {
                if (l == null || l.IsLocked) continue;
                for (int i = 0; i < l.Queue.Count; i++)
                {
                    var f = l.Queue[i];
                    if (f != null && f.State == FishState.Lane)
                        visibleFish.Add(f);
                }
                for (int i = 0; i < l.Pending.Count; i++)
                {
                    if (l.Pending[i] != null)
                        pendingSpecs.Add(l.Pending[i]);
                }
            }
        }

        public override bool HasValidTargets()
        {
            if (G == null || G.Lanes == null) return false;
            int count = 0;
            foreach (var l in G.Lanes)
            {
                if (l == null || l.IsLocked) continue;
                for (int i = 0; i < l.Queue.Count; i++)
                {
                    var f = l.Queue[i];
                    if (f != null && f.State == FishState.Lane) count++;
                }
                count += l.Pending.Count;
                if (count >= 2) return true;
            }
            return false;
        }

        public override string CannotUseReason() =>
            HasValidTargets() ? null : "Không có đủ cá để xáo trộn!";

        public override void Execute()
        {
            var visibleFish = new List<Fish>();
            var pendingSpecs = new List<FishSpec>();
            CollectShufflable(visibleFish, pendingSpecs);

            var colors = new List<KoiColor>(visibleFish.Count + pendingSpecs.Count);
            for (int i = 0; i < visibleFish.Count; i++) colors.Add(visibleFish[i].Color);
            for (int i = 0; i < pendingSpecs.Count; i++) colors.Add(pendingSpecs[i].color);

            LevelGenerator.Shuffle(colors, G.Rng); // seeded per attempt -> replayable
            for (int i = 0; i < visibleFish.Count; i++)
            {
                visibleFish[i].Reveal();
                visibleFish[i].SetColor(colors[i]);
            }
            for (int i = 0; i < pendingSpecs.Count; i++)
            {
                pendingSpecs[i].cloud = false;
                pendingSpecs[i].color = colors[visibleFish.Count + i];
            }

            // Smart pass: make lane heads match a waiting task when possible.
            var heads = G.Lanes.Where(l => l != null && !l.IsLocked && l.Head != null).Select(l => l.Head).ToList();
            foreach (var head in heads)
            {
                if (G.Tasks.FindMatch(head.Color, false) != null) continue;
                var swapFish = visibleFish.FirstOrDefault(f => !heads.Contains(f) && G.Tasks.FindMatch(f.Color, false) != null);
                if (swapFish != null)
                {
                    var c = head.Color;
                    head.SetColor(swapFish.Color);
                    swapFish.SetColor(c);
                    continue;
                }
                var swapSpec = pendingSpecs.FirstOrDefault(s => G.Tasks.FindMatch(s.color, false) != null);
                if (swapSpec != null)
                {
                    var c = head.Color;
                    head.SetColor(swapSpec.color);
                    swapSpec.color = c;
                    continue;
                }
                break;
            }

            foreach (var f in visibleFish)
            {
                f.transform.DOKill(true);
                f.transform.DOPunchRotation(new Vector3(0, 0, 360f), 0.6f, 1, 0.5f);
                f.Flash(0.4f);
            }
            foreach (var lane in G.Lanes)
            {
                if (lane == null) continue;
                lane.ClearOrDispelMechanics();
                Vfx.Spawn(VfxId.Reveal, lane.SlotPos(1), 0.9f);
            }
        }
    }
}
