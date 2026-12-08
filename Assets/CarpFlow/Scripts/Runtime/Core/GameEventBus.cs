using System;
using System.Collections.Generic;
using CarpFlow.Gameplay;
using UnityEngine;

namespace CarpFlow.Core
{
    /// <summary>
    /// Zero-GC static signal bus forwarding to <see cref="EventBus{T}"/>.
    /// Keeps Lane, Pond, TaskBoard, GameHUD, AudioService, and VfxService decoupled.
    /// </summary>
    public static class GameEventBus
    {
        public static void Subscribe<T>(Action<T> handler) where T : struct => EventBus<T>.Subscribe(handler);
        public static void Unsubscribe<T>(Action<T> handler) where T : struct => EventBus<T>.Unsubscribe(handler);
        public static void Raise<T>(T evt) where T : struct => EventBus<T>.Raise(evt);
    }

    public struct PondFishPassedAngleEvent
    {
        public KoiColor color;
        public float prevAngle;
        public float currAngle;
    }

    public struct FeverModeChangedEvent
    {
        public bool active;
        public int stacks;
        public int maxStacks;
        public float remainingTime;
    }

    public struct PondRippleSwipeEvent
    {
        public Vector2 worldPos;
        public float boostMultiplier;
    }
}

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Context passed to <see cref="ILaneMechanic"/> methods for CRUD-friendly lane obstacle extensibility.
    /// </summary>
    public readonly struct LaneContext
    {
        public readonly Lane Lane;
        public readonly BoardContext Board;

        public LaneContext(Lane lane, BoardContext board)
        {
            Lane = lane;
            Board = board;
        }
    }

    /// <summary>
    /// Lightweight value representation of a released Koi fish for <see cref="ILaneMechanic"/>.
    /// </summary>
    public readonly struct KoiData
    {
        public readonly KoiColor Color;
        public readonly bool WasHidden;
        public readonly bool IsRainbow;
        public readonly Fish View;

        public KoiData(Fish f)
        {
            Color = f != null ? f.Color : default;
            WasHidden = f != null && f.Hidden;
            IsRainbow = f != null && f.IsRainbow;
            View = f;
        }
    }

    /// <summary>
    /// Plug-and-play contract for lane obstacles &amp; mechanics (Cloud, Cave, Bamboo, MagneticSchool, JadeSluice, ResonanceBubble...).
    /// </summary>
    public interface ILaneMechanic
    {
        string MechanicId { get; }
        bool CanReleaseHead(LaneContext ctx);
        void OnFishReleased(LaneContext ctx, KoiData releasedFish);
        void OnTaskCompleted(LaneContext ctx, int completedTaskIndex, KoiColor color);
        void OnPondFishPassedGateAngle(LaneContext ctx, KoiColor passingColor, float angleDeg);
        void ClearOrDispel(LaneContext ctx);
    }

    /// <summary>
    /// ScriptableObject base for inspector-configurable <see cref="ILaneMechanic"/> assets.
    /// </summary>
    public abstract class LaneMechanicSO : ScriptableObject, ILaneMechanic
    {
        public abstract string MechanicId { get; }
        public virtual bool CanReleaseHead(LaneContext ctx) => true;
        public virtual void OnFishReleased(LaneContext ctx, KoiData releasedFish) { }
        public virtual void OnTaskCompleted(LaneContext ctx, int completedTaskIndex, KoiColor color) { }
        public virtual void OnPondFishPassedGateAngle(LaneContext ctx, KoiColor passingColor, float angleDeg) { }
        public virtual void ClearOrDispel(LaneContext ctx) { }
    }

    /// <summary>
    /// Context passed to <see cref="IPondModifier"/> methods.
    /// </summary>
    public readonly struct PondContext
    {
        public readonly Pond Pond;
        public readonly BoardLayout Layout;
        public readonly float DeltaTime;

        public PondContext(Pond pond, BoardLayout layout, float dt)
        {
            Pond = pond;
            Layout = layout;
            DeltaTime = dt;
        }
    }

    /// <summary>
    /// Entity wrapper for a fish swimming in the Donut Pond, passed to <see cref="IPondModifier"/>.
    /// </summary>
    public readonly struct PondFishEntity
    {
        public readonly Fish Fish;
        public readonly int Index;
        public float Angle => Fish != null ? Fish.Angle : 0f;
        public KoiColor Color => Fish != null ? Fish.Color : default;

        public PondFishEntity(Fish fish, int index)
        {
            Fish = fish;
            Index = index;
        }
    }

    /// <summary>
    /// Plug-and-play contract for Donut Pond modifiers (RippleSwipe, DragonPearlOverdrive, ColorFusion...).
    /// </summary>
    public interface IPondModifier
    {
        float EvaluateSpeedMultiplier(PondContext ctx, PondFishEntity fish);
        void OnPointerSwipeOnPond(PondContext ctx, Vector2 screenPos, Vector2 delta);
        void OnFishStepAngle(PondContext ctx, PondFishEntity fish, float prevAngle, float currAngle);
    }

    public enum BoosterTargetKind
    {
        None = 0,
        SelectTaskSlot = 1,
        SelectPondFish = 2,
        SelectLane = 3,
    }

    /// <summary>
    /// Plug-and-play contract for in-level boosters driven by <see cref="BoosterConfig"/>.
    /// </summary>
    public interface IBoosterStrategy
    {
        BoosterId Id { get; }
        bool NeedsTarget { get; }
        bool Committed { get; }
        bool IsComplete { get; }
        string LastTarget { get; }
        void Bind(GameController controller);
        string CannotUseReason();
        bool HasValidTargets();
        void Begin();
        void UpdateTargeting();
        bool HandleTap(Vector2 world);
        void Execute();
        void End();
    }
}

