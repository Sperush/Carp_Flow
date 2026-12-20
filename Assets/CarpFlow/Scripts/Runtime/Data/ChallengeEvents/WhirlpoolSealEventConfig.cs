using UnityEngine;

namespace CarpFlow.Data
{
    /// <summary>Config asset for Event 03: Whirlpool Seal (Sóng Dữ Phong Ấn Làn).</summary>
    [CreateAssetMenu(menuName = "CarpFlow/Challenge Events/Whirlpool Seal Config", fileName = "Evt_WhirlpoolSeal")]
    public sealed class WhirlpoolSealEventConfig : ChallengeEventDefinitionSO
    {
        [Header("Whirlpool Seal Tunables")]
        [Min(1)] public int tapTarget = 3;
        [Min(1)] public int dragonBreakTarget = 2;
        [Min(2)] public int minUnlockedLanesRequired = 2;
        [Min(0.2f)] public float vortexTapRadius = 1.25f;

        public override ChallengeEventKind Kind => ChallengeEventKind.WhirlpoolSeal;

        public override Gameplay.IChallengeEventHandler CreateHandler()
            => new Gameplay.WhirlpoolSealEventHandler(this);

        private void Reset()
        {
            ApplyDefaults();
        }

        public void ApplyDefaults()
        {
            enabled = true;
            weight = 1f;
            duration = 10f;
            tapTarget = 3;
            dragonBreakTarget = 2;
            minUnlockedLanesRequired = 2;
            vortexTapRadius = 1.25f;
            sfxStart = FeedbackId.SFX_EVT_VORTEX_SPAWN;
            sfxProgress = FeedbackId.SFX_EVT_VORTEX_HIT;
            sfxResolve = FeedbackId.SFX_EVT_VORTEX_BREAK;
            sfxBlocked = FeedbackId.None;
            hud = new ChallengeEventHudMeta
            {
                titleLocKey = "ui.challenge.evt_whirlpool",
                fallbackTitleVi = "PHONG ẤN",
                fallbackTitleEn = "LANE SEAL",
                pillSpriteName = "evt_pill_whirlpool",
                fallbackPillColor = new Color32(240, 144, 24, 255),
                showMicroPill = false,
            };
            tutorial = new ChallengeEventTutorialMeta
            {
                enabled = true,
                tutorialId = "challenge_evt_whirlpool",
                messageLocKey = "tut.challenge.evt_whirlpool",
                fallbackMessageVi = "Làn cá bị xoáy nước phong ấn! Chạm 3 lần vào xoáy nước để phá vỡ!",
                fallbackMessageEn = "A lane is sealed by a whirlpool! Tap the whirlpool 3 times to break it!",
                targetKind = ChallengeEventTutorialTarget.SealedLaneHead,
                handMode = ChallengeEventTutorialHandMode.Tap,
                pauseEventTimer = true,
                dimBackground = true,
                padding = 28f,
            };
        }

        public static WhirlpoolSealEventConfig CreateRuntimeDefault()
        {
            var cfg = CreateInstance<WhirlpoolSealEventConfig>();
            cfg.hideFlags = HideFlags.HideAndDontSave;
            cfg.ApplyDefaults();
            return cfg;
        }
    }
}
