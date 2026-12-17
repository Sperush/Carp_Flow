using CarpFlow.Data;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Strategy contract for one modular Challenge Surprise Event.
    /// Implementations encapsulate their own state, eligibility, pond speed modifiers, and input hooks.
    /// </summary>
    public interface IChallengeEventHandler
    {
        ChallengeEventKind Kind { get; }
        ChallengeEventDefinitionSO Definition { get; }
        bool IsEnabled { get; }
        float Weight { get; }
        float Duration { get; }
        int TargetSteps { get; }
        int CurrentStep { get; }
        int SealedLaneIndex { get; }
        bool IsPondFrozen { get; }
        bool IsGateDirectionBlocked { get; }

        bool CanStart(IChallengeEventContext ctx);
        Vector3 GetAnchorPosition(IChallengeEventContext ctx);
        int GetDirectionHint(IChallengeEventContext ctx);
        bool IsLaneSealed(Lane lane);

        bool OnStart(IChallengeEventContext ctx);
        void OnEnd(IChallengeEventContext ctx, bool resolvedEarly, float rewardDuration, int rewardStacks);
        void OnReset(IChallengeEventContext ctx);

        float EvaluateSpeedMultiplier(IChallengeEventContext ctx, PondFishEntity fish, bool isActiveHandler);
        void TickPostReward(IChallengeEventContext ctx);

        bool TryHandleTap(IChallengeEventContext ctx, Vector2 worldPos, Lane hitLane);
        bool TryInterceptGateEntry(IChallengeEventContext ctx, Fish fish, TaskSlot slot);
        void OnPondRippleSwipe(IChallengeEventContext ctx, Vector2 worldPos);
        void OnPondSwipeEnded(IChallengeEventContext ctx);
        void OnPondDirectionReversed(IChallengeEventContext ctx, int newSwimDir);
        void OnFishAscended(IChallengeEventContext ctx);
        void OnFrozenLaneTapped(IChallengeEventContext ctx);
    }

    /// <summary>Typed base handler providing safe default no-ops for modular Challenge Events.</summary>
    public abstract class ChallengeEventHandlerBase<TConfig> : IChallengeEventHandler
        where TConfig : ChallengeEventDefinitionSO
    {
        protected readonly TConfig Config;

        protected ChallengeEventHandlerBase(TConfig config)
        {
            Config = config;
        }

        public virtual ChallengeEventKind Kind => Config != null ? Config.Kind : ChallengeEventKind.None;
        public ChallengeEventDefinitionSO Definition => Config;
        public virtual bool IsEnabled => Config != null && Config.enabled;
        public virtual float Weight => Config != null ? Mathf.Max(0.01f, Config.weight) : 1f;
        public virtual float Duration => Config != null ? Mathf.Max(1f, Config.duration) : 12f;
        public virtual int TargetSteps => 1;
        public virtual int CurrentStep => 0;
        public virtual int SealedLaneIndex => -1;
        public virtual bool IsPondFrozen => false;
        public virtual bool IsGateDirectionBlocked => false;

        public virtual bool CanStart(IChallengeEventContext ctx) => ctx != null && ctx.Pond != null;
        public virtual Vector3 GetAnchorPosition(IChallengeEventContext ctx) => ctx != null ? ctx.PondCenterWorld : Vector3.zero;
        public virtual int GetDirectionHint(IChallengeEventContext ctx) => ctx != null && ctx.Pond != null ? ctx.Pond.SwimDirection : 1;
        public virtual bool IsLaneSealed(Lane lane) => false;

        public abstract bool OnStart(IChallengeEventContext ctx);
        public virtual void OnEnd(IChallengeEventContext ctx, bool resolvedEarly, float rewardDuration, int rewardStacks) { }
        public virtual void OnReset(IChallengeEventContext ctx) { }

        public virtual float EvaluateSpeedMultiplier(IChallengeEventContext ctx, PondFishEntity fish, bool isActiveHandler) => 1f;
        public virtual void TickPostReward(IChallengeEventContext ctx) { }

        public virtual bool TryHandleTap(IChallengeEventContext ctx, Vector2 worldPos, Lane hitLane) => false;
        public virtual bool TryInterceptGateEntry(IChallengeEventContext ctx, Fish fish, TaskSlot slot) => false;
        public virtual void OnPondRippleSwipe(IChallengeEventContext ctx, Vector2 worldPos) { }
        public virtual void OnPondSwipeEnded(IChallengeEventContext ctx) { }
        public virtual void OnPondDirectionReversed(IChallengeEventContext ctx, int newSwimDir) { }
        public virtual void OnFishAscended(IChallengeEventContext ctx) { }
        public virtual void OnFrozenLaneTapped(IChallengeEventContext ctx) { }
    }
}
