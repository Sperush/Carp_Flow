using System;
using UnityEngine;

namespace CarpFlow.Data
{
    public enum ChallengeEventTutorialTarget
    {
        Pond = 0,
        SealedLaneHead = 1,
    }

    public enum ChallengeEventTutorialHandMode
    {
        None = 0,
        Tap = 1,
        SwipeFollowDirection = 2,
        SwipeCircle360 = 3,
    }

    /// <summary>
    /// Config-driven first-encounter tutorial settings carried inside
    /// <see cref="CarpFlow.ChallengeEventStartedEvent"/> so the tutorial system
    /// handles any Challenge Event without hardcoding event logic.
    /// </summary>
    [Serializable]
    public struct ChallengeEventTutorialMeta
    {
        public bool enabled;
        [Tooltip("Unique ID stored in SaveService.Data.tutorialsDone. Change ID to re-show.")]
        public string tutorialId;
        public string messageLocKey;
        [TextArea(2, 3)] public string fallbackMessageVi;
        [TextArea(2, 3)] public string fallbackMessageEn;
        public ChallengeEventTutorialTarget targetKind;
        public ChallengeEventTutorialHandMode handMode;
        [Tooltip("Pauses the Challenge Event countdown timer while the first-time tutorial is active.")]
        public bool pauseEventTimer;
        public bool dimBackground;
        [Min(0f)] public float padding;
    }
}
