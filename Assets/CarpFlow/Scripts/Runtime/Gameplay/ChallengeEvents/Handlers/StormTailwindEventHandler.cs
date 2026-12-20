using CarpFlow.Core;
using CarpFlow.Data;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Handler for Event 04: Storm Tailwind (Mắt Bão Thuận Chiều).
    /// Locks pond flow reversal and swipe boost while active so fish truly slow down
    /// (default 0.12x -> 0.38x -> 0.72x -> 1.55x burst) and wrong-way swipes can never secretly
    /// flip swim direction or count on a second swipe.
    /// </summary>
    public sealed class StormTailwindEventHandler : ChallengeEventHandlerBase<StormTailwindEventConfig>
    {
        private int _step;
        private int _targetFlowDir;
        private bool _savedPondLocks;
        private bool _prevAllowReverse;
        private bool _hasSwipeAnchor;
        private Vector2 _lastWorld;
        private float _lastAngle;
        private float _accumDeg;
        private float _wrongDirAccumDeg;
        private float _lastStepTime = -10f;
        private float _lastWrongSfxTime = -10f;
        private float _lastEventTime = -10f;
        private float _burstUntil = -10f;
        private bool _active;

        public StormTailwindEventHandler(StormTailwindEventConfig config) : base(config) { }

        public override int TargetSteps => Config.SwipeTarget;
        public override int CurrentStep => _step;

        public override bool CanStart(IChallengeEventContext ctx)
            => base.CanStart(ctx) && (ctx.Pond.Count > 0 || ctx.RemainingFishCount > 4);

        public override int GetDirectionHint(IChallengeEventContext ctx)
            => _targetFlowDir != 0 ? _targetFlowDir : base.GetDirectionHint(ctx);

        public override bool OnStart(IChallengeEventContext ctx)
        {
            if (ctx.Pond == null) return false;
            _active = true;
            _step = 0;
            _hasSwipeAnchor = false;
            _accumDeg = 0f;
            _wrongDirAccumDeg = 0f;

            _targetFlowDir = ctx.Pond.SwimDirection >= 0 ? 1 : -1;
            _prevAllowReverse = ctx.Pond.AllowSwipeReverseDirection;
            _savedPondLocks = true;
            ctx.Pond.AllowSwipeReverseDirection = false;
            ctx.Pond.SuppressSwipeSpeedBoost = true;
            ctx.Pond.RippleSwipe?.ResetSwipe();

            float initSpeed = Config.GetStepSpeedMultiplier(0);
            Fish.PondSwimAnimScale = ComputeAnimScale(initSpeed);
            ctx.Pond.SetWaterCausticsOverride(Config.initialCausticsSpeed, _targetFlowDir >= 0 ? 1f : -1f);
            ctx.PlayFeedback(Config.sfxStart);
            return true;
        }

        public override void OnEnd(IChallengeEventContext ctx, bool resolvedEarly, float rewardDuration, int rewardStacks)
        {
            _active = false;
            _hasSwipeAnchor = false;
            _accumDeg = 0f;
            RestorePondLocks(ctx);

            if (resolvedEarly)
            {
                ctx.Pond?.DragonPearl?.AddBonusStacks(rewardStacks > 0 ? rewardStacks : Config.pearlRewardStacks);
                ctx.PlayFeedback(Config.sfxResolve);
            }
            else
            {
                ctx.Pond?.SetWaterCausticsOverride(1f, 1f);
            }
        }

        public override void OnReset(IChallengeEventContext ctx)
        {
            _active = false;
            _step = 0;
            _hasSwipeAnchor = false;
            _accumDeg = 0f;
            _burstUntil = -10f;
            RestorePondLocks(ctx);
        }

        public override float EvaluateSpeedMultiplier(IChallengeEventContext ctx, PondFishEntity fish, bool isActiveHandler)
        {
            if (isActiveHandler)
                return Config.GetStepSpeedMultiplier(_step);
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

        public override void OnPondSwipeEnded(IChallengeEventContext ctx)
        {
            _hasSwipeAnchor = false;
            _accumDeg = 0f;
            _wrongDirAccumDeg = 0f;
        }

        public override void OnPondRippleSwipe(IChallengeEventContext ctx, Vector2 worldPos)
        {
            if (!_active || ctx.Layout == null || ctx.Pond == null) return;

            Vector2 rel = worldPos - ctx.Layout.pondCenter;
            float rx = Mathf.Max(0.1f, ctx.Layout.ringRadius.x);
            float ry = Mathf.Max(0.1f, ctx.Layout.ringRadius.y);
            float normDist = Mathf.Sqrt((rel.x * rel.x) / (rx * rx) + (rel.y * rel.y) / (ry * ry));
            if (normDist > Config.swipeMaxNormDist)
            {
                _hasSwipeAnchor = false;
                _accumDeg = 0f;
                _wrongDirAccumDeg = 0f;
                return;
            }

            float now = ctx.NowUnscaled;
            if (now - _lastEventTime > Config.swipeIdleResetSec)
            {
                _hasSwipeAnchor = false;
                _accumDeg = 0f;
                _wrongDirAccumDeg = 0f;
            }
            _lastEventTime = now;

            float currAngle = Mathf.Repeat(Mathf.Atan2(rel.y, rel.x) * Mathf.Rad2Deg, 360f);
            if (_hasSwipeAnchor)
            {
                float signedDeg = RippleSwipeModifier.ComputeSignedSwipeDeg(
                    worldPos, _lastWorld, ctx.Layout.pondCenter, rx, ry, currAngle, _lastAngle);

                int dir = _targetFlowDir != 0 ? _targetFlowDir : ctx.Pond.SwimDirection;
                if (signedDeg * dir > 0.35f)
                {
                    _wrongDirAccumDeg = 0f;
                    _accumDeg += Mathf.Abs(signedDeg);
                }
                else if (signedDeg * dir < -0.8f)
                {
                    _accumDeg = 0f;
                    _wrongDirAccumDeg += Mathf.Abs(signedDeg);
                    if (_wrongDirAccumDeg >= 28f && now - _lastWrongSfxTime >= 0.35f)
                    {
                        _wrongDirAccumDeg = 0f;
                        _lastWrongSfxTime = now;
                        ctx.PlayFeedback(Config.sfxBlocked);
                    }
                }

                int target = Config.SwipeTarget;
                if (_accumDeg >= Config.swipeArcDeg && now - _lastStepTime >= Config.swipeCooldownSec)
                {
                    _accumDeg = 0f;
                    _wrongDirAccumDeg = 0f;
                    _lastStepTime = now;
                    _step++;

                    for (int i = 0; i < ctx.Pond.Fish.Count; i++)
                        ctx.Pond.Fish[i]?.BoostWiggle(0.45f);

                    if (_step < target)
                    {
                        float nextSpeed = Config.GetStepSpeedMultiplier(_step);
                        Fish.PondSwimAnimScale = ComputeAnimScale(nextSpeed);
                        ctx.PlayFeedback(Config.sfxProgress, FeedbackContext.WithStep(_step - 1));
                        ctx.Pond.SetWaterCausticsOverride(
                            Mathf.Max(0.12f, nextSpeed + Config.causticsStepDelta),
                            dir >= 0 ? 1f : -1f);
                        ctx.ReportProgress(_step, target, worldPos);
                    }
                    else
                    {
                        _burstUntil = now + Config.burstDuration;
                        ctx.Pond.SetWaterCausticsOverride(Config.burstCausticsSpeed, dir >= 0 ? 1f : -1f);
                        ctx.CompleteActiveEarly(Config.burstDuration, Config.pearlRewardStacks);
                    }
                }
            }

            _lastWorld = worldPos;
            _lastAngle = currAngle;
            _hasSwipeAnchor = true;
        }

        private void RestorePondLocks(IChallengeEventContext ctx)
        {
            if (ctx.Pond != null)
            {
                if (_savedPondLocks)
                    ctx.Pond.AllowSwipeReverseDirection = _prevAllowReverse;
                ctx.Pond.SuppressSwipeSpeedBoost = false;
            }
            _savedPondLocks = false;
            _targetFlowDir = 0;
            _wrongDirAccumDeg = 0f;
            Fish.PondSwimAnimScale = 1f;
        }

        private static float ComputeAnimScale(float speedMul)
            => Mathf.Lerp(0.32f, 1f, Mathf.Clamp01(speedMul));
    }
}
