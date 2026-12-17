namespace CarpFlow
{
    /// <summary>All booster types. Append new values at the end (values are persisted in save data).</summary>
    public enum BoosterId
    {
        DragonStorm = 0,
        RainbowFish = 1,
        Vortex = 2,
    }

    public enum LevelDifficulty
    {
        Normal,
        Bonus,
        Hard,
        SuperHard,
    }

    public enum SfxId
    {
        UiClick,
        FishTap,
        Splash,
        Blocked,
        FishToGate,
        DragonAscend,
        TaskComplete,
        Warning,
        Booster,
        Win,
        Lose,
        Confetti,
        LevelStart,
        Reward,
    }

    public enum MusicId
    {
        None,
        Menu,
        Game,
    }

    public enum HapticKind
    {
        Light,
        Medium,
        Heavy,
        Success,
        Failure,
        Selection,
        Warning,
    }

    public enum VfxId
    {
        Splash,
        GateBurst,
        TaskComplete,
        Unlock,
        Confetti,
        CoinSpark,
        Reveal,
        StarAppear,
        Click, // finger tap marker (vfx_click) – shown on every recorded tap when watching a replay
    }

    /// <summary>
    /// Standardized Event IDs defined in docs/AUDIO_HAPTIC_MANIFEST.md.
    /// Synchronizes SFX + Haptics + BGM Ducking through <see cref="Core.FeedbackService"/>.
    /// </summary>
    public enum FeedbackId
    {
        None = 0,

        // 2.1 UI & Navigation
        UI_BTN_TAP = 100,
        UI_BTN_PLAY_START = 101,
        UI_TAB_SWITCH = 102,
        UI_TAB_LOCKED = 103,
        UI_POPUP_OPEN = 104,
        UI_POPUP_CLOSE = 105,
        UI_TOGGLE_SWITCH = 106,
        UI_SPEED_TOGGLE = 107,
        UI_TOAST_POP = 108,
        UI_TUTORIAL_PROMPT = 109,

        // 2.2 Core Loop & Pond Interaction
        SFX_CORE_LEVEL_START = 200,
        SFX_CORE_DIFFICULTY_ALERT = 201,
        SFX_CORE_FISH_TAP = 202,
        SFX_CORE_PRECLAIM_SPARK = 203,
        SFX_CORE_POND_SPLASH = 204,
        SFX_CORE_POND_SWIPE_TICK = 205,
        SFX_CORE_POND_REVERSE = 206,
        SFX_CORE_FISH_TO_GATE = 207,
        SFX_CORE_DRAGON_ASCEND = 208,
        SFX_CORE_TASK_COMPLETE = 209,
        SFX_CORE_HINT_NUDGE = 210,

        // 2.3 Lane Mechanics, Pond Modifiers & Boosters
        SFX_MECH_LANE_LOCKED = 300,
        SFX_MECH_BAMBOO_UNLOCK = 301,
        SFX_MECH_CLOUD_REVEAL = 302,
        SFX_MECH_CAVE_EMIT = 303,
        SFX_MECH_CAVE_CLOSE = 304,
        SFX_MECH_SCHOOL_CHAIN = 305,
        SFX_MECH_JADE_SLUICE = 306,
        SFX_MECH_BUBBLE_POP = 307,
        SFX_MECH_COLOR_FUSION = 308,
        SFX_BOOST_TARGET_START = 309,
        SFX_BOOST_DRAGON_STORM = 310,
        SFX_BOOST_RAINBOW_BLESS = 311,
        SFX_BOOST_VORTEX_SWIRL = 312,

        // 2.3b Challenge Surprise Events
        SFX_EVT_REVERSE_ON = 350,
        SFX_EVT_REVERSE_BOUNCE = 351,
        SFX_EVT_REVERSE_BREAK = 352,
        SFX_EVT_FROST_FREEZE = 353,
        SFX_EVT_FROST_CRACK = 354,
        SFX_EVT_FROST_SHATTER = 355,
        SFX_EVT_VORTEX_SPAWN = 356,
        SFX_EVT_VORTEX_HIT = 357,
        SFX_EVT_VORTEX_BREAK = 358,
        SFX_EVT_STORM_ON = 359,
        SFX_EVT_STORM_CRACK = 360,
        SFX_EVT_STORM_BREAK = 361,

        // 2.4 Combo, Streak & Fever Overdrive
        SFX_COMBO_ASCEND_CHAIN = 400,
        SFX_COMBO_PEARL_CHARGE = 401,
        SFX_COMBO_FEVER_IGNITE = 402,
        SFX_COMBO_FEVER_END = 403,

        // 2.5 Danger & Lose Grace Warnings
        SFX_DANGER_LAST_SLOT = 500,
        SFX_DANGER_POND_FULL_TAP = 501,
        SFX_DANGER_GRACE_TICK = 502,

        // 2.6 Win / Lose / Revive Results
        SFX_RESULT_WIN_FANFARE = 600,
        SFX_RESULT_CONFETTI_BURST = 601,
        SFX_RESULT_STAR_HIT = 602,
        SFX_RESULT_LOSE_SIGH = 603,
        SFX_RESULT_REVIVE_BLESS = 604,

        // 2.7 Meta, Shop, Gacha & Fish Codex
        SFX_META_COIN_FLY_LAND = 700,
        SFX_META_REWARD_POPUP = 701,
        SFX_META_SHOP_PURCHASE = 702,
        SFX_META_SPIN_PEG_TICK = 703,
        SFX_META_CHEST_OPEN_SEQ = 704,
        SFX_META_CODEX_SLIDE = 705,
        SFX_META_BLESSING_RITUAL = 706,
        SFX_META_ZEN_POND_TOUCH = 707,
    }

    /// <summary>Voice priority (1 = highest / never culled, 5 = ambient / culled first).</summary>
    public enum SoundPriority
    {
        P1_Critical = 1,
        P2_High = 2,
        P3_Medium = 3,
        P4_Low = 4,
        P5_Ambient = 5,
    }

    /// <summary>4-Tier BGM Sidechain Ducking classification from the Audio Manifest.</summary>
    public enum DuckingTier
    {
        None = 0,
        TierC_Transparent = 1,
        TierB_MusicalAccent = 2,
        TierA_DeepHero = 3,
        TierS_FullStageCut = 4,
    }

    /// <summary>Adaptive BGM states supporting horizontal crossfading + vertical stem layering + Focus LPF.</summary>
    public enum BgmStateId
    {
        None = 0,
        BGM_MENU_ZEN = 1,
        BGM_CODEX_SANCTUARY = 2,
        BGM_GAME_FLOW = 3,
        BGM_GAME_CLIMAX = 4,
        BGM_GAME_DANGER = 5,
        BGM_GAME_FOCUS = 6,
        BGM_RESULT_WIN = 7,
        BGM_RESULT_LOSE = 8,
    }

    public enum HapticStepMode
    {
        Transient = 0,
        Continuous = 1,
    }

    /// <summary>Data-driven deterministic pitch curve modes so gameplay code never hardcodes pitch arrays.</summary>
    public enum PitchScaleMode
    {
        None = 0,
        PentatonicCombo = 1,
        MajorTriadStep = 2,
        LinearStep = 3,
        StateTogglePair = 4,
        InverseLinearStep = 5,
        DirectionPair = 6,
    }

    /// <summary>Surprise dynamic mechanics triggered mid-stage in Challenge mode.</summary>
    public enum ChallengeEventKind
    {
        None = 0,
        ReverseGate = 1,
        FrostCurrent = 2,
        WhirlpoolSeal = 3,
        ShrinkingPond = 4,
    }
}
