using UnityEngine;

namespace CarpFlow.Data
{
    /// <summary>
    /// Polymorphic ScriptableObject definition for one Challenge Surprise Event.
    /// Subclasses store event-specific tunables and instantiate their decoupled runtime handler.
    /// To add a new Challenge Event: create a config SO + handler pair and drop the asset into
    /// <see cref="ChallengeEventConfig.events"/>.
    /// </summary>
    public abstract class ChallengeEventDefinitionSO : ScriptableObject
    {
        [Header("General")]
        public bool enabled = true;
        [Min(0.05f)] public float weight = 1f;
        [Min(1f)] public float duration = 12f;

        [Header("HUD Presentation")]
        public ChallengeEventHudMeta hud;

        [Header("First-Encounter Tutorial")]
        public ChallengeEventTutorialMeta tutorial;

        [Header("Audio Feedback")]
        public FeedbackId sfxStart = FeedbackId.None;
        public FeedbackId sfxProgress = FeedbackId.None;
        public FeedbackId sfxResolve = FeedbackId.None;
        public FeedbackId sfxBlocked = FeedbackId.None;

        public abstract ChallengeEventKind Kind { get; }
        public abstract Gameplay.IChallengeEventHandler CreateHandler();
    }
}
