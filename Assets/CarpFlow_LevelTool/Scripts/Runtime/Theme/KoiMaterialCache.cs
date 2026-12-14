using System;
using System.Collections.Generic;
using CarpFlow.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Caches at most 28 instanced UI Koi materials (7 mono + 21 bi-color) to eliminate per-card allocations.
    /// </summary>
    public sealed class KoiMaterialCache : IDisposable
    {
        private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
        private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int LumBoostId = Shader.PropertyToID("_LumBoost");
        private static readonly int GrayscaleId = Shader.PropertyToID("_Grayscale");
        private static readonly int RainbowId = Shader.PropertyToID("_Rainbow");
        private static readonly int BlessingIntensityId = Shader.PropertyToID("_BlessingIntensity");
        private static readonly int TierGlowId = Shader.PropertyToID("_TierGlow");
        private static readonly int SpineAId = Shader.PropertyToID("_SpineA");
        private static readonly int SpineBId = Shader.PropertyToID("_SpineB");

        private readonly Material _baseMat;
        private readonly KoiPalette _palette;
        private readonly Dictionary<int, Material> _cache = new();
        private readonly Vector4 _spineA;
        private readonly Vector4 _spineB;

        public KoiMaterialCache(Material baseMat, KoiPalette palette)
        {
            _baseMat = baseMat;
            _palette = palette;
            Fish.GetSpineVectors(45, out _spineA, out _spineB);
        }

        public Material Get(KoiColor color)
        {
            if (_baseMat == null) return null;
            color = color.Normalized();
            int key = color.Key;
            if (_cache.TryGetValue(key, out var mat) && mat != null)
                return mat;

            mat = new Material(_baseMat)
            {
                hideFlags = HideFlags.DontSave
            };

            Color colA = _palette != null ? _palette.Get(color.a) : Color.white;
            Color colB = _palette != null ? _palette.Get(color.b) : colA;

            mat.SetColor(ColorAId, colA);
            mat.SetColor(ColorBId, colB);
            mat.SetFloat(SeedId, color.PatternSeed);
            mat.SetFloat(LumBoostId, 1.2f);
            mat.SetFloat(GrayscaleId, 0f);
            mat.SetFloat(RainbowId, 0f);
            mat.SetFloat(BlessingIntensityId, 0f);
            mat.SetFloat(TierGlowId, 0f);
            mat.SetVector(SpineAId, _spineA);
            mat.SetVector(SpineBId, _spineB);

            _cache[key] = mat;
            return mat;
        }

        public void Dispose()
        {
            foreach (var kv in _cache)
            {
                if (kv.Value == null) continue;
                if (Application.isPlaying) Object.Destroy(kv.Value);
                else Object.DestroyImmediate(kv.Value);
            }
            _cache.Clear();
        }
    }
}
