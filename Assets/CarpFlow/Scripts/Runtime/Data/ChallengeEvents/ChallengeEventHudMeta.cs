using System;
using UnityEngine;

namespace CarpFlow.Data
{
    /// <summary>
    /// Visual presentation metadata carried inside <see cref="CarpFlow.ChallengeEventStartedEvent"/>
    /// so UI pills stay completely decoupled from concrete event types and config assets.
    /// </summary>
    [Serializable]
    public struct ChallengeEventHudMeta
    {
        [Header("Top Event Pill")]
        public string titleLocKey;
        public string fallbackTitleVi;
        public string fallbackTitleEn;
        public string pillSpriteName;
        public Color32 fallbackPillColor;

        [Header("Progress Micro Pill")]
        public bool showMicroPill;
        public string microIconSpriteName;
        public string microPipOnSpriteName;
        public string microPipOffSpriteName;
        [Range(0, 4)] public int microPipCount;
        public bool showMicroCountText;
        public Color32 fallbackPipOnColor;
    }
}
