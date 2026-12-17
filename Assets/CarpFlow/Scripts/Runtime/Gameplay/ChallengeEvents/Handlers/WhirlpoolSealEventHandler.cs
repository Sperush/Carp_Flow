using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Data;
using DG.Tweening;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Handler for Event 03: Whirlpool Seal (Sóng Dữ Phong Ấn Làn).
    /// Zero-GC: reuses its lane buffer and <see cref="WhirlpoolLaneLock"/> instance across triggers.
    /// </summary>
    public sealed class WhirlpoolSealEventHandler : ChallengeEventHandlerBase<WhirlpoolSealEventConfig>
    {
        private sealed class WhirlpoolLaneLock : ILaneMechanic
        {
            public string MechanicId => "WhirlpoolSeal";
            public bool CanReleaseHead(LaneContext ctx) => false;
            public void OnFishReleased(LaneContext ctx, KoiData releasedFish) { }
            public void OnTaskCompleted(LaneContext ctx, int completedTaskIndex, KoiColor color) { }
            public void OnPondFishPassedGateAngle(LaneContext ctx, KoiColor passingColor, float angleDeg) { }
            public void ClearOrDispel(LaneContext ctx) { }
        }

        private readonly List<Lane> _eligibleBuf = new(4);
        private readonly WhirlpoolLaneLock _reusableLock = new();
        private Lane _sealedLane;
        private int _tapCount;
        private int _dragonCount;
        private bool _active;

        public WhirlpoolSealEventHandler(WhirlpoolSealEventConfig config) : base(config) { }

        public override int TargetSteps => Config.tapTarget;
        public override int CurrentStep => _tapCount;
        public override int SealedLaneIndex => _sealedLane != null ? _sealedLane.Index : -1;

        public override bool CanStart(IChallengeEventContext ctx)
            => base.CanStart(ctx) && ctx.UnlockedNonEmptyLaneCount >= Config.minUnlockedLanesRequired;

        public override bool IsLaneSealed(Lane lane) => _active && lane != null && lane == _sealedLane;

        public override Vector3 GetAnchorPosition(IChallengeEventContext ctx)
            => _sealedLane != null ? GetLaneHeadAnchor(_sealedLane, ctx) : ctx.PondCenterWorld;

        public override bool OnStart(IChallengeEventContext ctx)
        {
            if (ctx.Lanes == null) return false;
            _eligibleBuf.Clear();
            for (int i = 0; i < ctx.Lanes.Count; i++)
            {
                var l = ctx.Lanes[i];
                if (l != null && !l.IsEmpty && !l.IsLocked)
                    _eligibleBuf.Add(l);
            }
            if (_eligibleBuf.Count < Config.minUnlockedLanesRequired) return false;

            int pick = ctx.Rng != null ? ctx.Rng.Next(_eligibleBuf.Count) : Random.Range(0, _eligibleBuf.Count);
            _sealedLane = _eligibleBuf[pick];
            _tapCount = 0;
            _dragonCount = 0;
            _active = true;

            _sealedLane.AddMechanic(_reusableLock);
            _sealedLane.Shake();
            ctx.PlayFeedback(Config.sfxStart);
            return true;
        }

        public override void OnEnd(IChallengeEventContext ctx, bool resolvedEarly, float rewardDuration, int rewardStacks)
        {
            var lane = _sealedLane;
            ReleaseLock();
            if (resolvedEarly)
            {
                if (lane != null && lane.Head != null)
                {
                    lane.Head.transform.DOKill(true);
                    lane.Head.transform.DOPunchScale(new Vector3(0.20f, 0.24f, 0f), 0.26f, 6);
                }
                ctx.PlayFeedback(Config.sfxResolve);
            }
        }

        public override void OnReset(IChallengeEventContext ctx)
        {
            ReleaseLock();
        }

        public override bool TryHandleTap(IChallengeEventContext ctx, Vector2 worldPos, Lane hitLane)
        {
            if (!_active || _sealedLane == null) return false;

            Vector3 vortexCenter = GetLaneHeadAnchor(_sealedLane, ctx);
            bool tappedVortex = hitLane == _sealedLane || Vector2.Distance(worldPos, vortexCenter) <= Config.vortexTapRadius;
            if (!tappedVortex) return false;

            _tapCount++;
            _sealedLane.Shake();
            ctx.PlayFeedback(Config.sfxProgress, FeedbackContext.WithStep(_tapCount - 1));
            ctx.ReportProgress(_tapCount, Config.tapTarget, vortexCenter);

            if (_tapCount >= Config.tapTarget)
            {
                ctx.CompleteActiveEarly(0f);
            }
            return true;
        }

        public override void OnFishAscended(IChallengeEventContext ctx)
        {
            if (!_active) return;
            _dragonCount++;
            if (_dragonCount >= Config.dragonBreakTarget)
            {
                ctx.CompleteActiveEarly(0f);
            }
        }

        private void ReleaseLock()
        {
            _active = false;
            if (_sealedLane != null)
            {
                _sealedLane.RemoveMechanic(_reusableLock);
                _sealedLane = null;
            }
            _tapCount = 0;
            _dragonCount = 0;
        }

        private static Vector3 GetLaneHeadAnchor(Lane lane, IChallengeEventContext ctx)
        {
            if (lane == null) return ctx.PondCenterWorld;
            if (lane.Head != null) return lane.Head.transform.position;
            return lane.SlotPos(0);
        }
    }
}
