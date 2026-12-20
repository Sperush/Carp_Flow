using UnityEngine;

namespace CarpFlow.Data
{
    /// <summary>Config asset for Event 04: Storm Tailwind (Mắt Bão Thuận Chiều).</summary>
    [CreateAssetMenu(menuName = "CarpFlow/Challenge Events/Storm Tailwind Config", fileName = "Evt_StormTailwind")]
    public sealed class StormTailwindEventConfig : ChallengeEventDefinitionSO
    {
        [Header("Wind Slowdown & Tailwind Acceleration")]
        [Tooltip("Speed multiplier per tailwind step (index 0 = initial slow speed, each swipe advances index). Length sets required swipe count.")]
        public float[] stepSpeedMultipliers = { 0.12f, 0.38f, 0.72f };
        [Min(5f)] public float swipeArcDeg = 48.0f;
        [Min(0.05f)] public float swipeCooldownSec = 0.28f;
        [Min(0.05f)] public float swipeIdleResetSec = 0.18f;
        [Min(0.5f)] public float swipeMaxNormDist = 1.75f;
        [Min(0.05f)] public float initialCausticsSpeed = 0.12f;
        [Min(0.01f)] public float causticsStepDelta = 0.28f;

        [Header("Completion Reward")]
        [Min(0f)] public float burstDuration = 3.5f;
        [Min(1f)] public float burstSpeedMultiplier = 1.55f;
        [Min(0.1f)] public float burstCausticsSpeed = 1.65f;
        [Min(0)] public int pearlRewardStacks = 2;

        public int SwipeTarget => stepSpeedMultipliers != null && stepSpeedMultipliers.Length > 0
            ? stepSpeedMultipliers.Length
            : 3;

        public float GetStepSpeedMultiplier(int step)
        {
            if (stepSpeedMultipliers == null || stepSpeedMultipliers.Length == 0)
                return 0.14f;
            int idx = Mathf.Clamp(step, 0, stepSpeedMultipliers.Length - 1);
            return Mathf.Max(0.01f, stepSpeedMultipliers[idx]);
        }

        public override ChallengeEventKind Kind => ChallengeEventKind.ShrinkingPond;

        public override Gameplay.IChallengeEventHandler CreateHandler()
            => new Gameplay.StormTailwindEventHandler(this);

        private void Reset()
        {
            ApplyDefaults();
        }

        public void ApplyDefaults()
        {
            enabled = true;
            weight = 1f;
            duration = 12f;
            stepSpeedMultipliers = new[] { 0.12f, 0.38f, 0.72f };
            swipeArcDeg = 48.0f;
            swipeCooldownSec = 0.28f;
            swipeIdleResetSec = 0.18f;
            swipeMaxNormDist = 1.75f;
            initialCausticsSpeed = 0.12f;
            causticsStepDelta = 0.28f;
            burstDuration = 3.5f;
            burstSpeedMultiplier = 1.55f;
            burstCausticsSpeed = 1.65f;
            pearlRewardStacks = 2;
            sfxStart = FeedbackId.SFX_EVT_STORM_ON;
            sfxProgress = FeedbackId.SFX_EVT_STORM_CRACK;
            sfxResolve = FeedbackId.SFX_EVT_STORM_BREAK;
            sfxBlocked = FeedbackId.SFX_EVT_REVERSE_BOUNCE;
            hud = new ChallengeEventHudMeta
            {
                titleLocKey = "ui.challenge.evt_storm",
                fallbackTitleVi = "MẮT BÃO",
                fallbackTitleEn = "WIND STORM",
                pillSpriteName = "evt_pill_storm",
                fallbackPillColor = new Color32(146, 56, 242, 255),
                showMicroPill = true,
                microIconSpriteName = "evt_icon_storm",
                microPipOnSpriteName = "evt_pip_gold",
                microPipOffSpriteName = "evt_pip_off",
                microPipCount = 3,
                showMicroCountText = false,
                fallbackPipOnColor = new Color32(255, 220, 88, 255),
            };
            tutorial = new ChallengeEventTutorialMeta
            {
                enabled = true,
                tutorialId = "challenge_evt_storm",
                messageLocKey = "tut.challenge.evt_storm",
                fallbackMessageVi = "Mắt Bão làm cá bơi rất chậm! Vuốt 3 lần theo chiều mũi tên để tăng tốc và nhận +2 Ngọc Rồng!",
                fallbackMessageEn = "Wind Storm slows fish way down! Swipe 3 times along the arrow to speed up and earn +2 Dragon Pearls!",
                targetKind = ChallengeEventTutorialTarget.Pond,
                handMode = ChallengeEventTutorialHandMode.SwipeFollowDirection,
                pauseEventTimer = true,
                dimBackground = true,
                padding = 24f,
            };
        }

        public static StormTailwindEventConfig CreateRuntimeDefault()
        {
            var cfg = CreateInstance<StormTailwindEventConfig>();
            cfg.hideFlags = HideFlags.HideAndDontSave;
            cfg.ApplyDefaults();
            return cfg;
        }
    }
}
