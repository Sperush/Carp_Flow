using System.Collections.Generic;
using CarpFlow.Core;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// 1. RippleSwipeModifier: Swiping along the Donut Pond grants a configurable swim speed boost
    /// and can reverse the pond's swimming direction when swiped in the opposite direction,
    /// plus soft-tick haptics every 35° of swipe arc and shader wake trail.
    /// </summary>
    public class RippleSwipeModifier : IPondModifier
    {
        private const float TickAngleStep = 35f;

        private float _boostUntilTime;
        private float _accumulatedSwipeAngle;
        private float _reverseSwipeAccumDeg;
        private bool _hasLastAngle;
        private float _lastPointerAngle;
        private int _swipeTickStep;

        public float EvaluateSpeedMultiplier(PondContext ctx, PondFishEntity fish)
        {
            if (ctx.Pond != null && ctx.Pond.SuppressSwipeSpeedBoost) return 1f;
            if (Time.unscaledTime >= _boostUntilTime) return 1f;
            return ctx.Pond != null ? ctx.Pond.SwipeBoostMultiplier : 1.45f;
        }

        public void OnPointerSwipeOnPond(PondContext ctx, Vector2 screenPos, Vector2 delta)
        {
            if (ctx.Layout == null || ctx.Pond == null) return;
            var cam = Services.Get<GameController>()?.WorldCamera ?? Camera.main;
            if (cam == null) return;

            Vector2 worldPos = cam.ScreenToWorldPoint(screenPos);
            Vector2 rel = worldPos - ctx.Layout.pondCenter;
            float rx = Mathf.Max(0.1f, ctx.Layout.ringRadius.x);
            float ry = Mathf.Max(0.1f, ctx.Layout.ringRadius.y);
            float normDist = Mathf.Sqrt((rel.x * rel.x) / (rx * rx) + (rel.y * rel.y) / (ry * ry));

            // Trigger across the entire pond surface (0.0 .. 1.65 normalized radius)
            if (normDist > 1.65f)
            {
                _hasLastAngle = false;
                _reverseSwipeAccumDeg = 0f;
                ctx.Pond.EndSwipeTrail();
                return;
            }

            if (delta.sqrMagnitude < 0.01f)
            {
                // Chạm đơn (Tap): phát sóng tròn lan tỏa + khởi tạo điểm gốc cho vệt kéo
                ctx.Pond.AddTapRipple(worldPos);
                ctx.Pond.AddSwipeTrailPoint(worldPos, isNewStroke: true);
            }
            else
            {
                // Kéo tay (Drag/Swipe): vẽ vệt sóng liền mạch nối theo ngón tay (không phát vòng tròn rời rạc)
                ctx.Pond.AddSwipeTrailPoint(worldPos, isNewStroke: !_hasLastAngle);
            }

            float currAngle = Mathf.Repeat(Mathf.Atan2(rel.y, rel.x) * Mathf.Rad2Deg, 360f);
            if (_hasLastAngle && delta.sqrMagnitude >= 0.01f)
            {
                Vector2 prevWorldPos = cam.ScreenToWorldPoint(screenPos - delta);
                float signedSwipeDeg = ComputeSignedSwipeDeg(
                    worldPos, prevWorldPos, ctx.Layout.pondCenter, rx, ry, currAngle, _lastPointerAngle);

                if (ctx.Pond.AllowSwipeReverseDirection &&
                    TryAccumulateSwipeReverse(
                        signedSwipeDeg,
                        ctx.Pond.ReverseSwipeThreshold,
                        ctx.Pond.SwimDirection,
                        ref _reverseSwipeAccumDeg,
                        out int newDir))
                {
                    ctx.Pond.SetSwimDirection(newDir);
                    _swipeTickStep = 0;
                    GameEventBus.Raise(new PondDirectionReversedEvent { swimDirection = newDir });
                }

                if (Mathf.Abs(signedSwipeDeg) > 0.4f || delta.sqrMagnitude > 4f)
                {
                    _boostUntilTime = Time.unscaledTime + ctx.Pond.SwipeBoostDuration;
                    TryAccumulateSwipeTick(signedSwipeDeg, delta, ref _accumulatedSwipeAngle, ref _swipeTickStep);
                    GameEventBus.Raise(new PondRippleSwipeEvent
                    {
                        worldPos = worldPos,
                        boostMultiplier = ctx.Pond.SwipeBoostMultiplier
                    });
                }
            }
            _lastPointerAngle = currAngle;
            _hasLastAngle = true;
        }

        public static float ComputeSignedSwipeDeg(
            Vector2 worldPos,
            Vector2 prevWorldPos,
            Vector2 pondCenter,
            float rx,
            float ry,
            float currAngle,
            float lastPointerAngle)
        {
            float safeRx = Mathf.Max(0.1f, rx);
            float safeRy = Mathf.Max(0.1f, ry);
            Vector2 rel = worldPos - pondCenter;
            float normDist = Mathf.Sqrt((rel.x * rel.x) / (safeRx * safeRx) + (rel.y * rel.y) / (safeRy * safeRy));

            float dAngle = Mathf.DeltaAngle(lastPointerAngle, currAngle);
            Vector2 worldDelta = worldPos - prevWorldPos;
            float rad = currAngle * Mathf.Deg2Rad;
            // Tiếp tuyến chiều ngược kim đồng hồ (CCW = +1) tại vị trí ngón tay
            Vector2 ccwTangent = new Vector2(-Mathf.Sin(rad) * safeRx, Mathf.Cos(rad) * safeRy).normalized;
            float tangentMove = Vector2.Dot(worldDelta, ccwTangent);
            float meanRadius = Mathf.Max(0.5f, 0.5f * (safeRx + safeRy));
            float tangentDeg = (tangentMove / meanRadius) * Mathf.Rad2Deg;

            // Sử dụng góc tiếp tuyến ổn định cả khi vuốt dọc vành hồ lẫn khi vuốt ngang qua vùng tâm
            return normDist > 0.22f ? dAngle : tangentDeg;
        }

        public static bool TryAccumulateSwipeReverse(
            float signedSwipeDeg,
            float reverseThresholdDeg,
            int currentDirection,
            ref float reverseAccumDeg,
            out int newDirection)
        {
            newDirection = currentDirection;
            if (Mathf.Abs(signedSwipeDeg) <= 0.15f) return false;

            int swipeDir = signedSwipeDeg >= 0f ? 1 : -1;
            if (swipeDir == currentDirection)
            {
                reverseAccumDeg = 0f;
                return false;
            }

            reverseAccumDeg += Mathf.Abs(signedSwipeDeg);
            if (reverseAccumDeg < reverseThresholdDeg) return false;

            reverseAccumDeg = 0f;
            newDirection = swipeDir;
            return true;
        }

        public static bool TryAccumulateSwipeTick(
            float signedSwipeDeg,
            Vector2 screenDelta,
            ref float accumulatedSwipeAngle,
            ref int swipeTickStep)
        {
            if (Mathf.Abs(signedSwipeDeg) <= 0.4f && screenDelta.sqrMagnitude <= 4f)
                return false;

            accumulatedSwipeAngle += Mathf.Max(Mathf.Abs(signedSwipeDeg), screenDelta.magnitude * 0.2f);
            if (accumulatedSwipeAngle < TickAngleStep)
                return false;

            accumulatedSwipeAngle %= TickAngleStep;
            int step = swipeTickStep++;
            Services.Get<IFeedbackService>()?.Play(
                FeedbackId.SFX_CORE_POND_SWIPE_TICK,
                FeedbackContext.WithStep(step));
            return true;
        }

        public void OnFishStepAngle(PondContext ctx, PondFishEntity fish, float prevAngle, float currAngle) { }

        public void ResetSwipe()
        {
            _hasLastAngle = false;
            _reverseSwipeAccumDeg = 0f;
            _swipeTickStep = 0;
        }
    }

    /// <summary>
    /// 2. DragonPearlOverdriveModifier: Accumulates spirit energy into the center Dragon Pearl when fish ascend
    /// within &lt; 2.0s of each other. At 8 stacks, triggers 4.0s Fever Mode (2.0x pond swim speed + golden glow).
    /// </summary>
    public class DragonPearlOverdriveModifier : IPondModifier
    {
        public const int MaxStacks = 8;
        public const float ComboWindow = 2.0f;
        public const float FeverDuration = 4.0f;
        public const float FeverSpeedMultiplier = 2.0f;

        private int _stacks;
        private float _lastAscendTime = -10f;
        private float _feverUntilTime = -1f;

        public bool IsFeverActive => Time.unscaledTime < _feverUntilTime;
        public int Stacks => IsFeverActive ? MaxStacks : _stacks;
        public float FeverRemaining => Mathf.Max(0f, _feverUntilTime - Time.unscaledTime);

        public void Reset()
        {
            _stacks = 0;
            _lastAscendTime = -10f;
            _feverUntilTime = -1f;
            GameEventBus.Raise(new FeverModeChangedEvent
            {
                active = false,
                stacks = 0,
                maxStacks = MaxStacks,
                remainingTime = 0f
            });
        }

        public void NotifyFishAscended()
        {
            float now = Time.unscaledTime;
            if (IsFeverActive) return;

            if (now - _lastAscendTime <= ComboWindow)
                _stacks++;
            else
                _stacks = 1;

            _lastAscendTime = now;

            if (_stacks >= MaxStacks)
            {
                _stacks = 0;
                _feverUntilTime = now + FeverDuration;
                GameEventBus.Raise(new FeverModeChangedEvent
                {
                    active = true,
                    stacks = MaxStacks,
                    maxStacks = MaxStacks,
                    remainingTime = FeverDuration
                });
            }
            else
            {
                GameEventBus.Raise(new FeverModeChangedEvent
                {
                    active = false,
                    stacks = _stacks,
                    maxStacks = MaxStacks,
                    remainingTime = 0f
                });
            }
        }

        public void AddBonusStacks(int amount)
        {
            if (amount <= 0 || IsFeverActive) return;
            float now = Time.unscaledTime;
            _stacks += amount;
            _lastAscendTime = now;

            if (_stacks >= MaxStacks)
            {
                _stacks = 0;
                _feverUntilTime = now + FeverDuration;
                GameEventBus.Raise(new FeverModeChangedEvent
                {
                    active = true,
                    stacks = MaxStacks,
                    maxStacks = MaxStacks,
                    remainingTime = FeverDuration
                });
            }
            else
            {
                GameEventBus.Raise(new FeverModeChangedEvent
                {
                    active = false,
                    stacks = _stacks,
                    maxStacks = MaxStacks,
                    remainingTime = 0f
                });
            }
        }

        public float EvaluateSpeedMultiplier(PondContext ctx, PondFishEntity fish)
        {
            return IsFeverActive ? FeverSpeedMultiplier : 1f;
        }

        public void OnPointerSwipeOnPond(PondContext ctx, Vector2 screenPos, Vector2 delta) { }

        public void OnFishStepAngle(PondContext ctx, PondFishEntity fish, float prevAngle, float currAngle) { }
    }

    /// <summary>
    /// 3. ColorFusionModifier: Optional modifier that fuses 2 Mono-color fish touching near 180° into a Bi-color fish
    /// when enabled on special levels and a corresponding Bi-color task is active on the board.
    /// </summary>
    public class ColorFusionModifier : IPondModifier
    {
        public bool Enabled { get; set; } = false;

        public float EvaluateSpeedMultiplier(PondContext ctx, PondFishEntity fish) => 1f;

        public void OnPointerSwipeOnPond(PondContext ctx, Vector2 screenPos, Vector2 delta) { }

        public void OnFishStepAngle(PondContext ctx, PondFishEntity fish, float prevAngle, float currAngle)
        {
            if (!Enabled || ctx.Pond == null || fish.Fish == null) return;
            var fA = fish.Fish;
            if (!fA.Color.IsMono || fA.IsRainbow || fA.State != FishState.Pond) return;
            if (Mathf.Abs(Mathf.DeltaAngle(currAngle, 180f)) > 12f) return;

            var ctrl = Services.Get<GameController>();
            if (ctrl == null || ctrl.Tasks == null) return;

            var list = ctx.Pond.Fish;
            for (int i = 0; i < list.Count; i++)
            {
                var fB = list[i];
                if (fB == null || fB == fA || !fB.Color.IsMono || fB.IsRainbow || fB.State != FishState.Pond) continue;
                if (fB.Color.a == fA.Color.a) continue;
                if (Mathf.Abs(Mathf.DeltaAngle(fB.Angle, currAngle)) <= 22f)
                {
                    var bi = KoiColor.Bi(fA.Color.a, fB.Color.a);
                    if (ctrl.Tasks.FindMatch(bi, false) != null)
                    {
                        fA.SetColor(bi);
                        fA.Flash(0.35f);
                        ctx.Pond.Remove(fB);
                        ctrl.Ctx?.Pool?.Release(fB);
                        Vfx.Spawn(VfxId.StarAppear, fA.transform.position, 0.7f);
                        GameEventBus.Raise(new PondColorFusedEvent { fusedColor = bi });
                        break;
                    }
                }
            }
        }
    }
}

