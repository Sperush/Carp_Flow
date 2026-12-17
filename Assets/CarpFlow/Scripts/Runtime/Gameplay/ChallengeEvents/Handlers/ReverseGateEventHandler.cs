using CarpFlow.Data;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Handler for Event 01: Reverse Gate (Nghịch Lưu Long Môn).
    /// Blocks gate entry in the wrong swim direction while keeping fish swimming smoothly
    /// around the pond loop without backward recoil until swiped in reverse.
    /// </summary>
    public sealed class ReverseGateEventHandler : ChallengeEventHandlerBase<ReverseGateEventConfig>
    {
        private int _requiredSwimDir;
        private float _boostUntil = -10f;
        private float _lastBounceSfxTime = -10f;
        private bool _active;

        public ReverseGateEventHandler(ReverseGateEventConfig config) : base(config) { }

        public override bool IsGateDirectionBlocked => _active && _requiredSwimDir != 0;

        public override Vector3 GetAnchorPosition(IChallengeEventContext ctx)
            => ctx.Gate != null ? ctx.Gate.PortalPosition : ctx.PondCenterWorld;

        public override int GetDirectionHint(IChallengeEventContext ctx)
            => _requiredSwimDir != 0 ? _requiredSwimDir : base.GetDirectionHint(ctx);

        public override bool OnStart(IChallengeEventContext ctx)
        {
            if (ctx.Pond == null) return false;
            _active = true;
            _requiredSwimDir = -ctx.Pond.SwimDirection;
            ctx.PlayFeedback(Config.sfxStart);
            return true;
        }

        public override void OnEnd(IChallengeEventContext ctx, bool resolvedEarly, float rewardDuration, int rewardStacks)
        {
            _active = false;
            _requiredSwimDir = 0;
            if (resolvedEarly)
                ctx.PlayFeedback(Config.sfxResolve);
        }

        public override void OnReset(IChallengeEventContext ctx)
        {
            _active = false;
            _requiredSwimDir = 0;
            _boostUntil = -10f;
        }

        public override float EvaluateSpeedMultiplier(IChallengeEventContext ctx, PondFishEntity fish, bool isActiveHandler)
        {
            return ctx.NowUnscaled < _boostUntil ? Config.boostSpeedMultiplier : 1f;
        }

        public override void TickPostReward(IChallengeEventContext ctx)
        {
            if (_boostUntil > 0f && ctx.NowUnscaled >= _boostUntil)
            {
                _boostUntil = -10f;
                if (!ctx.IsAnyEventActive)
                    ctx.Pond?.SetWaterCausticsOverride(1f, 1f);
            }
        }

        public override bool TryInterceptGateEntry(IChallengeEventContext ctx, Fish fish, TaskSlot slot)
        {
            if (!_active || fish == null || ctx.Pond == null || ctx.Pond.SwimDirection == _requiredSwimDir)
                return false;

            fish.Flash(0.18f);
            Vector3 bouncePos = ctx.Gate != null ? ctx.Gate.PortalPosition : fish.transform.position;
            ctx.NotifyGateBounce(bouncePos);

            if (ctx.NowUnscaled - _lastBounceSfxTime >= Config.bounceSfxCooldownSec)
            {
                _lastBounceSfxTime = ctx.NowUnscaled;
                ctx.PlayFeedback(Config.sfxBlocked);
            }
            return true;
        }

        public override void OnPondDirectionReversed(IChallengeEventContext ctx, int newSwimDir)
        {
            if (!_active || newSwimDir != _requiredSwimDir) return;

            _boostUntil = ctx.NowUnscaled + Config.boostDuration;
            ctx.Pond?.SetWaterCausticsOverride(Config.causticsBoostSpeed, newSwimDir < 0 ? -1f : 1f);
            ctx.CompleteActiveEarly(Config.boostDuration);
        }
    }
}
