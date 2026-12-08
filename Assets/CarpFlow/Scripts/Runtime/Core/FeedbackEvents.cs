namespace CarpFlow.Core
{
    /// <summary>
    /// Value-type execution context for <see cref="FeedbackService.Play(FeedbackId, in FeedbackContext)"/>.
    /// Carries semantic state (combo index, toggle state, progress, direction) so gameplay code
    /// never hardcodes pitches, volumes, or haptic waveforms.
    /// </summary>
    public struct FeedbackContext
    {
        public float PitchMultiplier;
        public float VolumeMultiplier;
        public int StepIndex;
        public float NormalizedProgress;
        public int DirectionSign;
        public bool ToggleOn;
        public bool HasToggleState;
        public bool SuppressSfx;
        public bool SuppressHaptic;

        public static FeedbackContext Default => default;

        public static FeedbackContext WithStep(int stepIndex, float pitchMultiplier = 1f) => new()
        {
            StepIndex = stepIndex,
            PitchMultiplier = pitchMultiplier,
            VolumeMultiplier = 1f,
        };

        public static FeedbackContext WithToggle(bool isOn) => new()
        {
            ToggleOn = isOn,
            HasToggleState = true,
            PitchMultiplier = 1f,
            VolumeMultiplier = 1f,
        };

        public static FeedbackContext WithDirection(int directionSign) => new()
        {
            DirectionSign = directionSign,
            PitchMultiplier = 1f,
            VolumeMultiplier = 1f,
        };

        public static FeedbackContext WithPitch(float pitchMultiplier) => new()
        {
            PitchMultiplier = pitchMultiplier,
            VolumeMultiplier = 1f,
        };

        public static FeedbackContext WithProgress(float normalized01) => new()
        {
            NormalizedProgress = normalized01,
            PitchMultiplier = 1f,
            VolumeMultiplier = 1f,
        };
    }

    /// <summary>Decoupled request event raised on <see cref="EventBus{T}"/> / <see cref="GameEventBus"/> to trigger synchronized SFX + Haptics.</summary>
    public struct FeedbackRequestEvent
    {
        public FeedbackId id;
        public string customKey;
        public FeedbackContext context;
        public float delaySec;

        public static FeedbackRequestEvent Create(FeedbackId id, float delaySec = 0f) => new()
        {
            id = id,
            context = FeedbackContext.Default,
            delaySec = delaySec,
        };

        public static FeedbackRequestEvent Create(FeedbackId id, FeedbackContext context, float delaySec = 0f) => new()
        {
            id = id,
            context = context,
            delaySec = delaySec,
        };
    }

    /// <summary>Cancels active SFX voices, pending delayed triggers, and running haptic patterns for a specific <see cref="FeedbackId"/>.</summary>
    public struct FeedbackCancelEvent
    {
        public FeedbackId id;
    }

    /// <summary>Decoupled request event to transition the Adaptive BGM State Machine.</summary>
    public struct BgmStateRequestEvent
    {
        public BgmStateId state;
        public bool immediate;
    }

    /// <summary>Raised when the active Sound &amp; Music pack changes at runtime or via Config switcher.</summary>
    public struct SoundPackChangedEvent
    {
        public string packId;
    }

    // ------------------------------------------------------------------
    // Semantic Gameplay & UI Touchpoint Events (Zero Audio/Haptic Coupling)
    // ------------------------------------------------------------------

    public struct FishPreClaimedEvent
    {
        public KoiColor color;
        public bool isRainbow;
    }

    public struct FishLandedInPondEvent
    {
        public int laneIndex;
    }

    public struct FishSentToGateEvent
    {
        public KoiColor color;
        public bool isRainbow;
    }

    public struct DragonAscensionSpawnedEvent
    {
        public KoiColor color;
        public bool isRainbow;
    }

    public struct DragonComboChainEvent
    {
        public int comboCount;
        public int tier;
        public KoiColor color;
        public bool isRainbow;
        public UnityEngine.Vector3 portalWorldPos;
        public float windowDuration;
    }

    public struct HintNudgedEvent
    {
        public int laneIndex;
    }

    public struct DifficultyAlertShownEvent
    {
        public LevelDifficulty difficulty;
    }

    public struct PondDirectionReversedEvent
    {
        public int swimDirection;
    }

    public struct PondColorFusedEvent
    {
        public KoiColor fusedColor;
    }

    public struct LaneMechanicFeedbackEvent
    {
        public FeedbackId id;
        public int stepIndex;
        public bool toggleState;
        public bool hasToggleState;
    }

    public struct VictoryStarShownEvent
    {
        public int starIndex;
        public int totalStars;
    }

    public struct CurrencyFlyLandedEvent
    {
        public int landedIndex;
        public int totalCount;
    }

    public struct SpinWheelPegTickEvent
    {
        public float normalizedProgress;
    }
}

