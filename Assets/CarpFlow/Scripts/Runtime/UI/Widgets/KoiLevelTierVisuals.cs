using CarpFlow.Data;
using UnityEngine;

namespace CarpFlow.UI
{
    /// <summary>
    /// Defines level-escalating visual prestige for Koi via non-obstructing framing effects (halos,
    /// orbiting star motes, backdrop rays), Sanctuary pedestal/card/tray accents, Home pond size &amp; halo,
    /// and cached procedural celebration sprites while keeping the fish's own colors clear.
    /// </summary>
    public static class KoiLevelTierVisuals
    {
        public struct KoiTierStyle
        {
            public int level;
            public bool isMax;
            public Color tierColor;
            public Color secondaryColor;
            public Color badgeTextColor;
            public string tierTitle;
            public float shaderGlow;
            public float shaderSpeed;
            public bool prismatic;
            public float auraAlpha;
            public float ringAlpha;
            public float ringSpinSpeed;
            public float pulseAmp;
            public float pulseFreq;
            public float pedestalScale;
            public float pondScale;
            public float pondAuraAlpha;
            public float burstScalePeak;
            public int burstRings;
            public int burstSparks;
            public float shakeAmp;
            public bool showStarburstRays;
            public int orbitMoteCount;
            public float orbitSpeed;
            public bool hasInnerHalo;
            public float backdropRaysAlpha;
        }

        private static Sprite _softGlowSprite;
        private static Sprite _shockwaveRingSprite;
        private static Sprite _starSparkleSprite;
        private static Sprite _starburstRaysSprite;

        public static KoiTierStyle GetStyle(int level, KoiFoodConfig config = null, bool isMaxOverride = false)
        {
            int maxCfgLv = config != null ? config.MaxLevel : 5;
            int clampedLv = Mathf.Clamp(level, 1, Mathf.Max(5, maxCfgLv));
            bool isMax = isMaxOverride || (clampedLv >= maxCfgLv && maxCfgLv > 1);

            Color configTint = Color.clear;
            if (config != null)
            {
                var tier = config.GetTier(clampedLv);
                if (tier != null && tier.auraTint.a > 0.01f)
                    configTint = tier.auraTint;
            }

            switch (clampedLv)
            {
                case 1:
                {
                    Color c = configTint.a > 0f ? configTint : new Color32(124, 232, 255, 255);
                    return new KoiTierStyle
                    {
                        level = 1,
                        isMax = isMax,
                        tierColor = c,
                        secondaryColor = new Color(0.84f, 0.97f, 1f, 1f),
                        badgeTextColor = new Color32(148, 232, 255, 255),
                        tierTitle = "AWAKENED",
                        shaderGlow = 0.00f,
                        shaderSpeed = 1.6f,
                        prismatic = isMax,
                        auraAlpha = 0.36f,
                        ringAlpha = 0.48f,
                        ringSpinSpeed = 0f,
                        pulseAmp = 0.015f,
                        pulseFreq = 1.4f,
                        pedestalScale = 1.00f,
                        pondScale = 1.00f,
                        pondAuraAlpha = 0.00f,
                        burstScalePeak = 1.18f,
                        burstRings = 1,
                        burstSparks = 8,
                        shakeAmp = 0f,
                        showStarburstRays = false,
                        orbitMoteCount = 0,
                        orbitSpeed = 0f,
                        hasInnerHalo = false,
                        backdropRaysAlpha = 0f
                    };
                }
                case 2:
                {
                    Color c = configTint.a > 0f ? configTint : new Color32(82, 235, 114, 255);
                    return new KoiTierStyle
                    {
                        level = 2,
                        isMax = isMax,
                        tierColor = c,
                        secondaryColor = new Color(0.75f, 1f, 0.85f, 1f),
                        badgeTextColor = new Color32(145, 255, 178, 255),
                        tierTitle = "JADE SPIRIT",
                        shaderGlow = 0.00f,
                        shaderSpeed = 2.2f,
                        prismatic = isMax,
                        auraAlpha = 0.44f,
                        ringAlpha = 0.68f,
                        ringSpinSpeed = 14f,
                        pulseAmp = 0.032f,
                        pulseFreq = 1.8f,
                        pedestalScale = 1.03f,
                        pondScale = 1.22f,
                        pondAuraAlpha = 0.28f,
                        burstScalePeak = 1.24f,
                        burstRings = 1,
                        burstSparks = 12,
                        shakeAmp = 3.5f,
                        showStarburstRays = false,
                        orbitMoteCount = 2,
                        orbitSpeed = 28f,
                        hasInnerHalo = false,
                        backdropRaysAlpha = 0f
                    };
                }
                case 3:
                {
                    Color c = configTint.a > 0f ? configTint : new Color32(255, 213, 79, 255);
                    return new KoiTierStyle
                    {
                        level = 3,
                        isMax = isMax,
                        tierColor = c,
                        secondaryColor = new Color(1f, 0.95f, 0.70f, 1f),
                        badgeTextColor = new Color32(255, 224, 92, 255),
                        tierTitle = "IMPERIAL GOLD",
                        shaderGlow = 0.00f,
                        shaderSpeed = 2.9f,
                        prismatic = isMax,
                        auraAlpha = 0.52f,
                        ringAlpha = 0.84f,
                        ringSpinSpeed = 26f,
                        pulseAmp = 0.048f,
                        pulseFreq = 2.2f,
                        pedestalScale = 1.06f,
                        pondScale = 1.44f,
                        pondAuraAlpha = 0.42f,
                        burstScalePeak = 1.30f,
                        burstRings = 2,
                        burstSparks = 18,
                        shakeAmp = 5.5f,
                        showStarburstRays = false,
                        orbitMoteCount = 3,
                        orbitSpeed = 40f,
                        hasInnerHalo = true,
                        backdropRaysAlpha = 0f
                    };
                }
                case 4:
                {
                    Color c = configTint.a > 0f ? configTint : new Color32(255, 136, 68, 255);
                    return new KoiTierStyle
                    {
                        level = 4,
                        isMax = isMax,
                        tierColor = c,
                        secondaryColor = new Color(1f, 0.86f, 0.45f, 1f),
                        badgeTextColor = new Color32(255, 196, 112, 255),
                        tierTitle = "SOLAR PHOENIX",
                        shaderGlow = 0.00f,
                        shaderSpeed = 3.7f,
                        prismatic = isMax,
                        auraAlpha = 0.58f,
                        ringAlpha = 0.94f,
                        ringSpinSpeed = 42f,
                        pulseAmp = 0.062f,
                        pulseFreq = 2.7f,
                        pedestalScale = 1.09f,
                        pondScale = 1.68f,
                        pondAuraAlpha = 0.56f,
                        burstScalePeak = 1.36f,
                        burstRings = 2,
                        burstSparks = 24,
                        shakeAmp = 8.0f,
                        showStarburstRays = true,
                        orbitMoteCount = 4,
                        orbitSpeed = 54f,
                        hasInnerHalo = true,
                        backdropRaysAlpha = 0.18f
                    };
                }
                default:
                {
                    Color c = configTint.a > 0f ? configTint : new Color32(228, 120, 255, 255);
                    return new KoiTierStyle
                    {
                        level = clampedLv,
                        isMax = true,
                        tierColor = c,
                        secondaryColor = new Color(1f, 0.88f, 0.42f, 1f),
                        badgeTextColor = new Color32(255, 232, 128, 255),
                        tierTitle = "CELESTIAL MAX",
                        shaderGlow = 0.00f,
                        shaderSpeed = 4.5f,
                        prismatic = true,
                        auraAlpha = 0.64f,
                        ringAlpha = 1.00f,
                        ringSpinSpeed = 62f,
                        pulseAmp = 0.075f,
                        pulseFreq = 3.2f,
                        pedestalScale = 1.13f,
                        pondScale = 2.00f,
                        pondAuraAlpha = 0.72f,
                        burstScalePeak = 1.44f,
                        burstRings = 3,
                        burstSparks = 32,
                        shakeAmp = 11.0f,
                        showStarburstRays = true,
                        orbitMoteCount = 5,
                        orbitSpeed = 72f,
                        hasInnerHalo = true,
                        backdropRaysAlpha = 0.26f
                    };
                }
            }
        }

        public static float GetPondScale(int level, KoiFoodConfig config = null)
        {
            return GetStyle(level, config).pondScale;
        }

        public static float GetPondScale(int level, int exp, int expRequired, bool isMaxLevel, KoiFoodConfig config = null)
        {
            var cur = GetStyle(level, config, isMaxLevel);
            if (isMaxLevel || expRequired <= 0) return cur.pondScale;
            float t = Mathf.Clamp01((float)exp / expRequired);
            float span = cur.level <= 2 ? 0.18f : (cur.level == 3 ? 0.20f : 0.22f);
            return Mathf.Lerp(cur.pondScale, cur.pondScale + span, t);
        }

        public static Sprite GetSoftGlowSprite()
        {
            if (_softGlowSprite != null) return _softGlowSprite;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "KoiTierSoftGlowTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float falloff = Mathf.Clamp01(1f - r);
                    float a = falloff * falloff * (0.45f + 0.55f * falloff);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _softGlowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _softGlowSprite.name = "KoiTierSoftGlow";
            return _softGlowSprite;
        }

        public static Sprite GetShockwaveRingSprite()
        {
            if (_shockwaveRingSprite != null) return _shockwaveRingSprite;

            const int size = 96;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "KoiTierShockwaveTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ringDist = Mathf.Abs(r - 0.78f);
                    float core = Mathf.Exp(-(ringDist * ringDist) / 0.0045f);
                    float bloom = Mathf.Exp(-(ringDist * ringDist) / 0.022f) * 0.45f;
                    float edgeFade = Mathf.Clamp01((1.0f - r) * 5.0f);
                    float a = Mathf.Clamp01((core + bloom) * edgeFade);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _shockwaveRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _shockwaveRingSprite.name = "KoiTierShockwaveRing";
            return _shockwaveRingSprite;
        }

        public static Sprite GetStarSparkleSprite()
        {
            if (_starSparkleSprite != null) return _starSparkleSprite;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "KoiTierStarSparkleTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs((x - half) / half);
                    float dy = Mathf.Abs((y - half) / half);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float hArm = Mathf.Exp(-dy * 10.5f) * Mathf.Clamp01(1f - dx);
                    float vArm = Mathf.Exp(-dx * 10.5f) * Mathf.Clamp01(1f - dy);
                    float centerCore = Mathf.Clamp01(1f - r * 2.2f);
                    centerCore *= centerCore;
                    float a = Mathf.Clamp01(Mathf.Max(Mathf.Max(hArm, vArm), centerCore) * Mathf.Clamp01((1f - r) * 2.5f + 0.1f));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _starSparkleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _starSparkleSprite.name = "KoiTierStarSparkle";
            return _starSparkleSprite;
        }

        public static Sprite GetStarburstRaysSprite()
        {
            if (_starburstRaysSprite != null) return _starburstRaysSprite;

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "KoiTierStarburstTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            float half = (size - 1) * 0.5f;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx);
                    float rays8 = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 4f)), 6f);
                    float raysSub = Mathf.Pow(Mathf.Abs(Mathf.Sin(angle * 4f)), 10f) * 0.45f;
                    float radialFade = Mathf.Clamp01(1f - r);
                    radialFade = radialFade * radialFade;
                    float centerGlow = Mathf.Clamp01(1f - r * 2.6f);
                    float a = Mathf.Clamp01((rays8 + raysSub) * radialFade * 0.9f + centerGlow * centerGlow * 0.65f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _starburstRaysSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _starburstRaysSprite.name = "KoiTierStarburstRays";
            return _starburstRaysSprite;
        }
    }
}
