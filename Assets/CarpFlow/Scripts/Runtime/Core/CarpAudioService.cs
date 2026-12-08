using UnityEngine;

namespace CarpFlow.Core
{
    /// <summary>
    /// Backward-compatible audio adapter forwarding legacy <see cref="SfxId"/> and <see cref="MusicId"/> calls
    /// into the unified <see cref="FeedbackService"/>.
    /// </summary>
    public class AudioService : MonoBehaviour
    {
        private FeedbackService _feedback;

        public void Bind(FeedbackService feedback)
        {
            _feedback = feedback;
        }

        public void Init(AudioCatalog catalog, SaveService save)
        {
            if (_feedback == null)
                _feedback = Services.Get<FeedbackService>();

            if (_feedback == null)
            {
                _feedback = gameObject.AddComponent<FeedbackService>();
                _feedback.Init(null, catalog, save);
                Services.Register(_feedback);
            }
        }

        public void PlayMusic(MusicId id) => _feedback?.PlayLegacyMusic(id);

        public void Play(SfxId id, float pitch = 1f) => _feedback?.PlayLegacySfx(id, pitch);

        public void PlayDelayed(SfxId id, float delay, float pitch = 1f)
        {
            if (_feedback == null) return;
            if (_feedback.RuntimeData != null && _feedback.RuntimeData.TryMapLegacySfx(id, out var fbId))
            {
                _feedback.PlayDelayed(fbId, delay, new FeedbackContext
                {
                    PitchMultiplier = pitch,
                    VolumeMultiplier = 1f,
                    SuppressHaptic = true,
                });
            }
        }
    }

    /// <summary>
    /// Static convenience facade supporting both standardized <see cref="FeedbackId"/> cues (SFX + Haptics)
    /// and legacy <see cref="SfxId"/> / <see cref="MusicId"/> calls.
    /// </summary>
    public static class Sfx
    {
        public static void Feedback(FeedbackId id) => Services.Get<FeedbackService>()?.Play(id);
        public static void Feedback(FeedbackId id, in FeedbackContext ctx) => Services.Get<FeedbackService>()?.Play(id, ctx);
        public static void Play(SfxId id, float pitch = 1f) => Services.Get<FeedbackService>()?.PlayLegacySfx(id, pitch);
        public static void PlayDelayed(SfxId id, float delay, float pitch = 1f) => Services.Get<AudioService>()?.PlayDelayed(id, delay, pitch);
        public static void Music(MusicId id) => Services.Get<FeedbackService>()?.PlayLegacyMusic(id);
        public static void Bgm(BgmStateId state, bool immediate = false) => Services.Get<FeedbackService>()?.SetBgmState(state, immediate);
    }
}
