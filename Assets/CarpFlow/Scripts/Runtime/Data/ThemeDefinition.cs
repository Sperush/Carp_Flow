using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow
{
    public enum AmbientParticleStyle
    {
        Petal = 0,
        Snowflake = 1,
        Wisp = 2
    }

    /// <summary>
    /// Data-driven visual theme asset (sprites, HUD tints, Water2D shader colors, and ambient festive particles).
    /// Create new themes via CarpFlow/Theme/Theme Definition or the Theme Manager window.
    /// </summary>
    [CreateAssetMenu(menuName = "CarpFlow/Theme/Theme Definition", fileName = "Theme_New")]
    public class ThemeDefinition : ScriptableObject
    {
        [Serializable]
        public struct SpriteOverride
        {
            [Tooltip("Canonical sprite name of the base asset (e.g. bg_home, panel_big, btn_play).")]
            public string spriteName;
            [Tooltip("Original default sprite used as fallback when switching back to default theme.")]
            public Sprite defaultSprite;
            [Tooltip("Replacement sprite for this theme.")]
            public Sprite themedSprite;
        }

        [Header("Identity")]
        public string themeId = "default";
        public string displayNameKey = "ui.theme.default";
        public string fallbackDisplayName = "Default";
        public Sprite previewIcon;
        public bool isDefaultTheme;

        [Header("HUD & UI Tints")]
        [Tooltip("Tint applied to GameHUD bottom bar image (bar_bottom_game).")]
        public Color hudBottomBarTint = new Color(0.8443396f, 0.868689f, 1f, 1f);
        public Color normalCapacityColor = new Color32(0, 190, 240, 255);
        public Color warningCapacityColor = new Color32(245, 70, 70, 255);

        [Header("Pond Water Shader Colors")]
        public bool overrideWaterColors;
        public Color waterShallowColor = new Color(0.5568628f, 0.85810244f, 0.8784314f, 1f);
        public Color waterDeepColor = new Color(0.3019608f, 0.6407578f, 0.76862746f, 1f);
        public Color waterEdgeColor = new Color(0.24313724f, 0.546561f, 0.5764706f, 0.8f);
        public Color waterCausticColor = new Color(0.92f, 1f, 0.98f, 0.85f);
        public Color waterRippleCrestColor = new Color(0.92f, 0.98f, 1.0f, 1f);

        [Header("Ambient Festive Petals")]
        public bool enableFestivePetals;
        public Color petalPrimaryColor = new Color(1f, 0.52f, 0.64f, 0.92f);
        public Color petalSecondaryColor = new Color(1f, 0.84f, 0.18f, 0.92f);

        [Header("UI Text & Container Contrast Colors")]
        public Color popupSubtleTextColor = new Color32(0, 96, 140, 255);
        public Color popupSecondaryTextColor = new Color32(199, 217, 255, 255);
        public Color fishTitleAccentColor = new Color32(255, 74, 109, 255);
        public Color dropdownTextColor = new Color32(255, 248, 228, 255);
        public Color dropdownBoxTint = new Color32(14, 60, 78, 235);
        public Color dropdownHandleColor = new Color32(0, 220, 255, 255);
        public Color dailyTaskListWellColor = new Color32(89, 166, 204, 153);
        public Color dailyTaskItemCardColor = new Color32(184, 224, 242, 255);
        public Color dailyTaskProgressBgColor = new Color32(0, 105, 118, 255);
        public Color dailyStreakBannerColor = new Color32(28, 69, 99, 250);

        [Header("V4 Seasonal Theme Styling")]
        public bool isV4Theme;
        public Sprite homePlayButtonSprite;
        public Color homePlayButtonTextColor = Color.white;
        public bool homePlayButtonTextOutline = true;
        public Sprite homeWinStreakFillSprite;
        public Sprite spinBonusFillSprite;
        public Color tabSelectedTextColor = Color.white;
        public Color tabUnselectedTextColor = new Color32(197, 220, 255, 255);
        public Material zenWaterMaterial;
        public bool overrideZenWaterColors;
        public Color zenWaterShallowColor = new Color(0.592f, 0.890f, 0.890f, 1f);
        public Color zenWaterDeepColor = new Color(0.114f, 0.561f, 0.643f, 1f);
        public Color zenWaterRippleCrestColor = new Color(0.92f, 0.98f, 1.0f, 1f);
        public float zenWaterCausticsIntensity = 0.172f;
        public AmbientParticleStyle ambientParticleStyle = AmbientParticleStyle.Petal;
        public Texture2D ambientMainSheet;
        public Texture2D ambientBatSheet;
        public Texture2D ambientWispSheet;
        public Color v4AccentTextColor = new Color32(124, 232, 255, 255);
        public Color v4DimmerColor = new Color(8f / 255f, 16f / 255f, 36f / 255f, 0.74f);
        public Color v4SectionHeaderColor = new Color32(107, 212, 255, 255);
        public Color v4SecondaryTextColor = new Color32(190, 225, 255, 255);
        public Color v4MutedTextColor = new Color32(174, 215, 246, 255);
        public Color v4DisabledTextColor = new Color32(127, 162, 199, 255);
        public Color v4EmptySlotIconColor = new Color32(75, 127, 168, 255);
        public Color v4AvatarLockedInnerColor = new Color32(15, 43, 86, 255);

        [Header("V4 TabBar & Splash Styling")]
        public Color tabDividerColor = new Color(1f, 1f, 1f, 0.14f);
        public Color splashScrimColor = new Color32(2, 18, 34, 255);
        public Color splashStatusBgColor = new Color(3f / 255f, 29f / 255f, 54f / 255f, 0.58f);
        public Color splashStatusBorderColor = new Color(107f / 255f, 227f / 255f, 255f / 255f, 0.34f);
        public Color splashStatusTextColor = Color.white;
        public Color splashTrackBgColor = new Color(4f / 255f, 26f / 255f, 50f / 255f, 0.90f);
        public Color splashTrackRimColor = new Color(95f / 255f, 228f / 255f, 255f / 255f, 0.92f);
        public Color splashWaveBackColor = new Color(3f / 255f, 105f / 255f, 161f / 255f, 0.56f);
        public Color splashWaveColor0 = new Color32(2, 132, 199, 255);
        public Color splashWaveColor1 = new Color32(6, 214, 232, 255);
        public Color splashWaveColor2 = new Color32(124, 247, 255, 255);
        public Color splashWaveFoamColor = new Color(230f / 255f, 254f / 255f, 255f / 255f, 0.90f);
        public Color splashAccentColor = new Color32(111, 244, 255, 255);
        public Color splashDropWhiteColor = Color.white;
        public Color splashPercentOutlineColor = new Color32(3, 24, 44, 255);
        public Color splashVersionTextColor = new Color(220f / 255f, 240f / 255f, 255f / 255f, 0.96f);

        [Header("Sprite Overrides")]
        public List<SpriteOverride> spriteOverrides = new();

        [NonSerialized] private Dictionary<string, Sprite> _overrideMap;
        [NonSerialized] private int _cachedCount = -1;

        private void OnEnable()
        {
            InvalidateCache();
        }

        private void OnValidate()
        {
            InvalidateCache();
        }

        public void InvalidateCache()
        {
            _overrideMap = null;
            _cachedCount = -1;
        }

        private void EnsureMap()
        {
            int count = spriteOverrides != null ? spriteOverrides.Count : 0;
            if (_overrideMap != null && _cachedCount == count) return;

            _overrideMap = new Dictionary<string, Sprite>(Mathf.Max(16, count), StringComparer.Ordinal);
            _cachedCount = count;

            if (spriteOverrides == null) return;
            for (int i = 0; i < count; i++)
            {
                var entry = spriteOverrides[i];
                if (string.IsNullOrEmpty(entry.spriteName)) continue;
                Sprite target = entry.themedSprite != null ? entry.themedSprite : entry.defaultSprite;
                if (target != null)
                {
                    _overrideMap[entry.spriteName] = target;
                }
            }
        }

        /// <summary>O(1) lookup for a themed sprite matching the canonical base sprite name.</summary>
        public bool TryGetSprite(string spriteName, out Sprite sprite)
        {
            if (string.IsNullOrEmpty(spriteName))
            {
                sprite = null;
                return false;
            }
            EnsureMap();
            return _overrideMap.TryGetValue(spriteName, out sprite) && sprite != null;
        }

        public void CollectDefaultSprites(Dictionary<string, Sprite> destination)
        {
            if (destination == null || spriteOverrides == null) return;
            for (int i = 0; i < spriteOverrides.Count; i++)
            {
                var entry = spriteOverrides[i];
                if (!string.IsNullOrEmpty(entry.spriteName) && entry.defaultSprite != null)
                {
                    destination[entry.spriteName] = entry.defaultSprite;
                }
            }
        }

        public void SetSpriteOverride(string spriteName, Sprite defaultSprite, Sprite themedSprite)
        {
            if (string.IsNullOrEmpty(spriteName)) return;
            if (spriteOverrides == null) spriteOverrides = new List<SpriteOverride>();

            for (int i = 0; i < spriteOverrides.Count; i++)
            {
                if (string.Equals(spriteOverrides[i].spriteName, spriteName, StringComparison.Ordinal))
                {
                    spriteOverrides[i] = new SpriteOverride
                    {
                        spriteName = spriteName,
                        defaultSprite = defaultSprite != null ? defaultSprite : spriteOverrides[i].defaultSprite,
                        themedSprite = themedSprite
                    };
                    InvalidateCache();
                    return;
                }
            }

            spriteOverrides.Add(new SpriteOverride
            {
                spriteName = spriteName,
                defaultSprite = defaultSprite,
                themedSprite = themedSprite
            });
            InvalidateCache();
        }

        public bool RemoveSpriteOverride(string spriteName)
        {
            if (string.IsNullOrEmpty(spriteName) || spriteOverrides == null) return false;
            for (int i = spriteOverrides.Count - 1; i >= 0; i--)
            {
                if (string.Equals(spriteOverrides[i].spriteName, spriteName, StringComparison.Ordinal))
                {
                    spriteOverrides.RemoveAt(i);
                    InvalidateCache();
                    return true;
                }
            }
            return false;
        }
    }
}
