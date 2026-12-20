using UnityEngine;

namespace CarpFlow.Data
{
    /// <summary>Config asset for Event 02: Frost Current (Hàn Băng Đóng Hồ).</summary>
    [CreateAssetMenu(menuName = "CarpFlow/Challenge Events/Frost Current Config", fileName = "Evt_FrostCurrent")]
    public sealed class FrostCurrentEventConfig : ChallengeEventDefinitionSO
    {
        [Header("Frost Shatter & Freeze Tunables")]
        [Range(4, 12)] public int sectorCount = 12;
        [Range(3, 12)] public int breakThreshold = 11;
        [Min(0f)] public float swipeRadiusMin = 0.08f;
        [Min(0.5f)] public float swipeRadiusMax = 1.75f;
        [Min(0f)] public float frozenCausticsSpeed = 0.05f;
        [Min(0f)] public float burstDuration = 3.5f;
        [Min(1f)] public float burstSpeedMultiplier = 1.60f;
        [Min(0.1f)] public float burstCausticsSpeed = 1.65f;
        [Min(0f)] public float blockedLaneSfxCooldownSec = 0.18f;
        [Min(0.5f)] public float crackPitchMin = 0.92f;
        [Min(0.5f)] public float crackPitchMax = 1.56f;

        public override ChallengeEventKind Kind => ChallengeEventKind.FrostCurrent;

        public override Gameplay.IChallengeEventHandler CreateHandler()
            => new Gameplay.FrostCurrentEventHandler(this);

        private void Reset()
        {
            ApplyDefaults();
        }

        public void ApplyDefaults()
        {
            enabled = true;
            weight = 1f;
            duration = 12f;
            sectorCount = 12;
            breakThreshold = 11;
            swipeRadiusMin = 0.08f;
            swipeRadiusMax = 1.75f;
            frozenCausticsSpeed = 0.05f;
            burstDuration = 3.5f;
            burstSpeedMultiplier = 1.60f;
            burstCausticsSpeed = 1.65f;
            blockedLaneSfxCooldownSec = 0.18f;
            crackPitchMin = 0.92f;
            crackPitchMax = 1.56f;
            sfxStart = FeedbackId.SFX_EVT_FROST_FREEZE;
            sfxProgress = FeedbackId.SFX_EVT_FROST_CRACK;
            sfxResolve = FeedbackId.SFX_EVT_FROST_SHATTER;
            sfxBlocked = FeedbackId.SFX_EVT_REVERSE_BOUNCE;
            hud = new ChallengeEventHudMeta
            {
                titleLocKey = "ui.challenge.evt_frost",
                fallbackTitleVi = "HÀN BĂNG",
                fallbackTitleEn = "FROST CURRENT",
                pillSpriteName = "evt_pill_frost",
                fallbackPillColor = new Color32(34, 178, 240, 255),
                showMicroPill = false,
            };
            tutorial = new ChallengeEventTutorialMeta
            {
                enabled = true,
                tutorialId = "challenge_evt_frost",
                messageLocKey = "tut.challenge.evt_frost",
                fallbackMessageVi = "Hồ đã đóng băng! Vuốt vòng quanh mặt nước 360° để đập tan băng!",
                fallbackMessageEn = "The pond is frozen! Swipe 360° around the water to shatter the ice!",
                targetKind = ChallengeEventTutorialTarget.Pond,
                handMode = ChallengeEventTutorialHandMode.SwipeCircle360,
                pauseEventTimer = true,
                dimBackground = true,
                padding = 24f,
            };
        }

        public static FrostCurrentEventConfig CreateRuntimeDefault()
        {
            var cfg = CreateInstance<FrostCurrentEventConfig>();
            cfg.hideFlags = HideFlags.HideAndDontSave;
            cfg.ApplyDefaults();
            return cfg;
        }
    }
}
