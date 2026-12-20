using CarpFlow.Core;
using CarpFlow.Data;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Handler for Event 02: Frost Current (Hàn Băng Đóng Hồ).
    /// Freezes pond fish movement &amp; lane releases until swiped 360° around the water ring.
    /// </summary>
    public sealed class FrostCurrentEventHandler : ChallengeEventHandlerBase<FrostCurrentEventConfig>
    {
        private readonly float[] _sectors;
        private int _brokenCount;
        private bool _hasLastAngle;
        private float _lastAngle;
        private float _burstUntil = -10f;
        private float _lastBlockedSfxTime = -10f;
        private bool _active;

        public FrostCurrentEventHandler(FrostCurrentEventConfig config) : base(config)
        {
            _sectors = new float[12];
        }

        public override int TargetSteps => Mathf.Clamp(Config.sectorCount, 4, _sectors.Length);
        public override int CurrentStep => _brokenCount;
        public override bool IsPondFrozen => _active;

        public override bool OnStart(IChallengeEventContext ctx)
        {
            if (ctx.Pond == null) return false;
            _active = true;
            _hasLastAngle = false;
            _brokenCount = 0;
            ClearSectors();

            ctx.Pond.IsFrozen = true;
            Fish.PondFrozen = true;
            ctx.Pond.SetWaterCausticsOverride(Config.frozenCausticsSpeed, 1f);
            ctx.PlayFeedback(Config.sfxStart);
            return true;
        }

        public override void OnEnd(IChallengeEventContext ctx, bool resolvedEarly, float rewardDuration, int rewardStacks)
        {
            Unfreeze(ctx);
            if (resolvedEarly)
                ctx.PlayFeedback(Config.sfxResolve);
            else
                ctx.Pond?.SetWaterCausticsOverride(1f, 1f);
        }

        public override void OnReset(IChallengeEventContext ctx)
        {
            Unfreeze(ctx);
            _burstUntil = -10f;
            _hasLastAngle = false;
            _brokenCount = 0;
            ClearSectors();
        }

        public override float EvaluateSpeedMultiplier(IChallengeEventContext ctx, PondFishEntity fish, bool isActiveHandler)
        {
            if (isActiveHandler) return 0f;
            return ctx.NowUnscaled < _burstUntil ? Config.burstSpeedMultiplier : 1f;
        }

        public override void TickPostReward(IChallengeEventContext ctx)
        {
            if (_burstUntil > 0f && ctx.NowUnscaled >= _burstUntil)
            {
                _burstUntil = -10f;
                if (!ctx.IsAnyEventActive)
                    ctx.Pond?.SetWaterCausticsOverride(1f, 1f);
            }
        }

        public override bool TryHandleTap(IChallengeEventContext ctx, Vector2 worldPos, Lane hitLane)
        {
            if (_active && hitLane == null)
            {
                BreakAtWorldPos(ctx, worldPos, isTap: true);
                return false; // preserve normal tap ripple + drag start
            }
            return false;
        }

        public override void OnPondRippleSwipe(IChallengeEventContext ctx, Vector2 worldPos)
        {
            if (_active)
                BreakAtWorldPos(ctx, worldPos, isTap: false);
        }

        public override void OnPondSwipeEnded(IChallengeEventContext ctx)
        {
            _hasLastAngle = false;
        }

        public override void OnFrozenLaneTapped(IChallengeEventContext ctx)
        {
            if (ctx.NowUnscaled - _lastBlockedSfxTime < Config.blockedLaneSfxCooldownSec) return;
            _lastBlockedSfxTime = ctx.NowUnscaled;
            ctx.PlayFeedback(Config.sfxBlocked);
        }

        private void Unfreeze(IChallengeEventContext ctx)
        {
            _active = false;
            if (ctx.Pond != null)
                ctx.Pond.IsFrozen = false;
            Fish.PondFrozen = false;
        }

        private void ClearSectors()
        {
            for (int i = 0; i < _sectors.Length; i++) _sectors[i] = 0f;
        }

        private void BreakAtWorldPos(IChallengeEventContext ctx, Vector2 worldPos, bool isTap)
        {
            if (ctx.Layout == null || !_active) return;

            Vector2 rel = worldPos - ctx.Layout.pondCenter;
            float rx = Mathf.Max(0.1f, ctx.Layout.ringRadius.x);
            float ry = Mathf.Max(0.1f, ctx.Layout.ringRadius.y);
            float normDist = Mathf.Sqrt((rel.x * rel.x) / (rx * rx) + (rel.y * rel.y) / (ry * ry));
            if (normDist > Config.swipeRadiusMax || normDist < Config.swipeRadiusMin) return;

            float ang = Mathf.Repeat(Mathf.Atan2(rel.y, rel.x) * Mathf.Rad2Deg, 360f);
            bool anyBroken = false;

            if (_hasLastAngle && !isTap)
            {
                float delta = Mathf.DeltaAngle(_lastAngle, ang);
                float absDelta = Mathf.Abs(delta);
                if (absDelta < 120f)
                {
                    int subSteps = Mathf.Max(1, Mathf.CeilToInt(absDelta / 10f));
                    for (int s = 1; s <= subSteps; s++)
                    {
                        float sampleAng = Mathf.Repeat(_lastAngle + delta * (s / (float)subSteps), 360f);
                        if (MarkSectorAtAngle(sampleAng)) anyBroken = true;
                    }
                }
                else if (MarkSectorAtAngle(ang))
                {
                    anyBroken = true;
                }
            }
            else if (MarkSectorAtAngle(ang))
            {
                anyBroken = true;
            }

            _lastAngle = ang;
            _hasLastAngle = !isTap;

            if (!anyBroken) return;

            int sectorTotal = TargetSteps;
            int breakThreshold = Mathf.Clamp(Config.breakThreshold, 1, sectorTotal);
            ctx.NotifyFrostSectors(_sectors, worldPos);

            if (_brokenCount < breakThreshold)
            {
                float pitch = Mathf.Lerp(Config.crackPitchMin, Config.crackPitchMax, _brokenCount / (float)sectorTotal);
                ctx.PlayFeedback(Config.sfxProgress, FeedbackContext.WithPitch(pitch));
                ctx.ReportProgress(_brokenCount, sectorTotal, worldPos);
            }
            else
            {
                for (int i = 0; i < _sectors.Length; i++) _sectors[i] = 1f;
                _brokenCount = sectorTotal;
                ctx.NotifyFrostSectors(_sectors, worldPos);
                _burstUntil = ctx.NowUnscaled + Config.burstDuration;
                ctx.Pond?.SetWaterCausticsOverride(Config.burstCausticsSpeed, 1f);
                ctx.CompleteActiveEarly(Config.burstDuration);
            }
        }

        private bool MarkSectorAtAngle(float angleDeg)
        {
            int total = TargetSteps;
            int idx = Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(angleDeg, 360f) / (360f / total)), 0, total - 1);
            bool newlyBroken = _sectors[idx] < 0.9f;
            if (newlyBroken)
            {
                _sectors[idx] = 1f;
                _brokenCount++;
                int prev = (idx + total - 1) % total;
                int next = (idx + 1) % total;
                if (_sectors[prev] < 0.5f) _sectors[prev] = 0.5f;
                if (_sectors[next] < 0.5f) _sectors[next] = 0.5f;
            }
            return newlyBroken;
        }
    }
}
