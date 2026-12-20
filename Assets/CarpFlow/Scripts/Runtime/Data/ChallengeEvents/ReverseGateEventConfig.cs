using UnityEngine;

namespace CarpFlow.Data
{
    /// <summary>Config asset for Event 01: Reverse Gate (Nghịch Lưu Long Môn).</summary>
    [CreateAssetMenu(menuName = "CarpFlow/Challenge Events/Reverse Gate Config", fileName = "Evt_ReverseGate")]
    public sealed class ReverseGateEventConfig : ChallengeEventDefinitionSO
    {
        [Header("Reverse Gate Tunables")]
        [Min(0f)] public float boostDuration = 3.0f;
        [Min(1f)] public float boostSpeedMultiplier = 1.35f;
        [Min(0.1f)] public float causticsBoostSpeed = 1.35f;
        [Min(0f)] public float bounceSfxCooldownSec = 0.35f;

        public override ChallengeEventKind Kind => ChallengeEventKind.ReverseGate;

        public override Gameplay.IChallengeEventHandler CreateHandler()
            => new Gameplay.ReverseGateEventHandler(this);

        private void Reset()
        {
            ApplyDefaults();
        }

        public void ApplyDefaults()
        {
            enabled = true;
            weight = 1f;
            duration = 12f;
            boostDuration = 3.0f;
            boostSpeedMultiplier = 1.35f;
            causticsBoostSpeed = 1.35f;
            bounceSfxCooldownSec = 0.35f;
            sfxStart = FeedbackId.SFX_EVT_REVERSE_ON;
            sfxProgress = FeedbackId.None;
            sfxResolve = FeedbackId.SFX_EVT_REVERSE_BREAK;
            sfxBlocked = FeedbackId.SFX_EVT_REVERSE_BOUNCE;
            hud = new ChallengeEventHudMeta
            {
                titleLocKey = "ui.challenge.evt_reverse",
                fallbackTitleVi = "NGHỊCH LƯU",
                fallbackTitleEn = "REVERSE GATE",
                pillSpriteName = "evt_pill_reverse",
                fallbackPillColor = new Color32(220, 44, 62, 255),
                showMicroPill = false,
            };
            tutorial = new ChallengeEventTutorialMeta
            {
                enabled = true,
                tutorialId = "challenge_evt_reverse",
                messageLocKey = "tut.challenge.evt_reverse",
                fallbackMessageVi = "Cổng Rồng đảo chiều! Vuốt mặt hồ ngược chiều bơi để phá phong ấn và tăng tốc!",
                fallbackMessageEn = "Dragon Gate reversed! Swipe the pond in the opposite direction to break the seal and boost speed!",
                targetKind = ChallengeEventTutorialTarget.Pond,
                handMode = ChallengeEventTutorialHandMode.SwipeFollowDirection,
                pauseEventTimer = true,
                dimBackground = true,
                padding = 24f,
            };
        }

        public static ReverseGateEventConfig CreateRuntimeDefault()
        {
            var cfg = CreateInstance<ReverseGateEventConfig>();
            cfg.hideFlags = HideFlags.HideAndDontSave;
            cfg.ApplyDefaults();
            return cfg;
        }
    }
}
