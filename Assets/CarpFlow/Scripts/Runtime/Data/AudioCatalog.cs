using System;
using UnityEngine;

namespace CarpFlow
{
    [CreateAssetMenu(menuName = "CarpFlow/Audio Catalog", fileName = "AudioCatalog")]
    public class AudioCatalog : ScriptableObject
    {
        [Serializable]
        public class SfxEntry
        {
            public SfxId id;
            public AudioClip[] clips;
            [Range(0, 1)] public float volume = 1f;
            [Range(0, 0.5f)] public float pitchJitter = 0.05f;
            [Tooltip("Minimum seconds between two plays of this sound (anti-spam).")]
            public float cooldown = 0.03f;
        }

        [Serializable]
        public class MusicEntry
        {
            public MusicId id;
            public AudioClip clip;
            [Range(0, 1)] public float volume = 0.5f;
        }

        public SfxEntry[] sfx = Array.Empty<SfxEntry>();
        public MusicEntry[] music = Array.Empty<MusicEntry>();

        public SfxEntry Get(SfxId id)
        {
            foreach (var e in sfx)
                if (e.id == id)
                    return e;
            return null;
        }

        public MusicEntry Get(MusicId id)
        {
            foreach (var e in music)
                if (e.id == id)
                    return e;
            return null;
        }
    }
}
