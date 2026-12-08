using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow
{
    /// <summary>
    /// Data-driven collection of BGM tracks, synced stems, and full SFX event cues representing a distinct audio mood/pack.
    /// Designed to be switched via Config now and sold or unlocked via Shop / Events later.
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Audio/Sound Pack Definition", fileName = "SoundPack_New")]
    public class SoundPackDefinition : ScriptableObject
    {
        [Serializable]
        public class BgmPackTrack
        {
            public BgmStateId state;
            public AudioClip mainClip;
            public AudioClip climaxStemClip;
            public AudioClip dangerStemClip;
            [Tooltip("Set >= 0 to override the base BgmStateEntry volume; keep < 0 to inherit base volume.")]
            public float volumeOverride = -1f;
        }

        [Serializable]
        public class SfxPackCue
        {
            public FeedbackId id;
            public AudioClip[] clips = Array.Empty<AudioClip>();
            [Range(0.25f, 1.5f)] public float volumeScale = 1f;
        }

        [Header("Identity & Emotion")]
        public string packId = "zen_classic";
        public string displayNameKey = "ui.soundpack.zen_classic";
        public string fallbackDisplayName = "Classic Zen";
        public string moodTag = "Thanh Tịnh";
        [TextArea(2, 4)]
        public string moodDescription = "Calm stone garden courtyard: clear pond resonance, warm Guzheng & Xiao flute.";
        public string musicalKey = "D Major Pentatonic";
        public string bpmSummary = "72 / 96 BPM";
        public Sprite previewIcon;
        public Color accentColor = new Color(0.29f, 0.78f, 0.85f, 1f);

        [Header("Shop & Monetization Ready")]
        public bool unlockedByDefault = true;
        public bool availableInShop = false;
        public int gemPrice = 0;
        public string iapProductId = "";
        [Tooltip("Optional visual theme ID (e.g. 'tet', 'halloween', 'christmas') associated with this sound pack.")]
        public string linkedThemeId = "";
        public bool isChapterExclusive = false;
        public int exclusiveChapterNumber = 0;
        public string shopBadgeTag = "";
        public string shortCardName = "";
        public string shortSubtitle = "";
        [Tooltip("Ultra-compact 1-word label for 5-column Collection SFX grid (e.g. 'Zen', 'Kalimba', 'Lantern').")]
        public string collectionShortName = "";

        [Header("Musical Scale & Mix")]
        public bool overrideScaleRatios = false;
        public float[] pentatonicScaleRatios = { 1.000f, 1.122f, 1.260f, 1.498f, 1.682f, 2.000f };
        public float[] majorTriadRatios = { 1.000f, 1.260f, 1.498f };
        [Range(0.5f, 1.5f)] public float bgmMasterGain = 1f;
        [Range(0.5f, 1.5f)] public float sfxMasterGain = 1f;

        [Header("BGM States & Synced Stems")]
        public List<BgmPackTrack> bgmTracks = new();

        [Header("SFX Event Matrix")]
        public List<SfxPackCue> sfxCues = new();

        [NonSerialized] private Dictionary<BgmStateId, BgmPackTrack> _bgmMap;
        [NonSerialized] private Dictionary<FeedbackId, SfxPackCue> _sfxMap;
        [NonSerialized] private int _cachedBgmCount = -1;
        [NonSerialized] private int _cachedSfxCount = -1;

        private void OnEnable() => InvalidateCache();

        private void OnValidate() => InvalidateCache();

        public void InvalidateCache()
        {
            _bgmMap = null;
            _sfxMap = null;
            _cachedBgmCount = -1;
            _cachedSfxCount = -1;
        }

        private void EnsureMaps()
        {
            int bgmCount = bgmTracks != null ? bgmTracks.Count : 0;
            int sfxCount = sfxCues != null ? sfxCues.Count : 0;
            if (_bgmMap != null && _sfxMap != null && _cachedBgmCount == bgmCount && _cachedSfxCount == sfxCount)
                return;

            _bgmMap = new Dictionary<BgmStateId, BgmPackTrack>(bgmCount);
            if (bgmTracks != null)
            {
                for (int i = 0; i < bgmTracks.Count; i++)
                {
                    var tr = bgmTracks[i];
                    if (tr != null && tr.state != BgmStateId.None)
                        _bgmMap[tr.state] = tr;
                }
            }

            _sfxMap = new Dictionary<FeedbackId, SfxPackCue>(sfxCount);
            if (sfxCues != null)
            {
                for (int i = 0; i < sfxCues.Count; i++)
                {
                    var cue = sfxCues[i];
                    if (cue != null && cue.id != FeedbackId.None)
                        _sfxMap[cue.id] = cue;
                }
            }

            _cachedBgmCount = bgmCount;
            _cachedSfxCount = sfxCount;
        }

        public bool TryGetBgm(BgmStateId state, out BgmPackTrack track)
        {
            EnsureMaps();
            return _bgmMap.TryGetValue(state, out track);
        }

        public bool TryGetSfx(FeedbackId id, out SfxPackCue cue)
        {
            EnsureMaps();
            return _sfxMap.TryGetValue(id, out cue);
        }

        public string GetLocalizedFullName()
        {
            var loc = CarpFlow.Localization.LocalizationManager.Instance;
            return loc != null && !string.IsNullOrEmpty(packId)
                ? loc.GetWithFallback($"ui.sfx.full.{packId}", fallbackDisplayName)
                : fallbackDisplayName;
        }

        public string GetLocalizedCardName()
        {
            string fb = !string.IsNullOrEmpty(shortCardName) ? shortCardName : fallbackDisplayName;
            var loc = CarpFlow.Localization.LocalizationManager.Instance;
            return loc != null && !string.IsNullOrEmpty(packId)
                ? loc.GetWithFallback($"ui.sfx.short.{packId}", fb)
                : fb;
        }

        public string GetLocalizedCollectionName()
        {
            string fb = !string.IsNullOrEmpty(collectionShortName)
                ? collectionShortName
                : (!string.IsNullOrEmpty(shortCardName) ? shortCardName : fallbackDisplayName);
            var loc = CarpFlow.Localization.LocalizationManager.Instance;
            return loc != null && !string.IsNullOrEmpty(packId)
                ? loc.GetWithFallback($"ui.sfx.col.{packId}", fb)
                : fb;
        }

        public string GetLocalizedSubtitle()
        {
            string fb = !string.IsNullOrEmpty(shortSubtitle) ? shortSubtitle : moodTag;
            var loc = CarpFlow.Localization.LocalizationManager.Instance;
            return loc != null && !string.IsNullOrEmpty(packId)
                ? loc.GetWithFallback($"ui.sfx.sub.{packId}", fb)
                : fb;
        }

        public string GetLocalizedBadgeTag()
        {
            if (string.IsNullOrEmpty(shopBadgeTag)) return string.Empty;
            string tagU = shopBadgeTag.Trim().ToUpperInvariant();
            string key = tagU switch
            {
                "HOT" => "ui.sfx.tag.hot",
                "NEW" => "ui.sfx.tag.new",
                "ZEN" => "ui.sfx.tag.zen",
                "FUN" => "ui.sfx.tag.fun",
                "EPIC" => "ui.sfx.tag.epic",
                "CHILL" => "ui.sfx.tag.chill",
                "RETRO" => "ui.sfx.tag.retro",
                "DREAMY" => "ui.sfx.tag.dreamy",
                _ => null
            };
            if (key == null) return tagU;
            var loc = CarpFlow.Localization.LocalizationManager.Instance;
            return loc != null ? loc.GetWithFallback(key, tagU) : tagU;
        }
    }
}
