using TMPro;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>Shared references handed to board pieces (lanes, mechanics, boosters).</summary>
    public class BoardContext
    {
        public GameController Controller;
        public BoardLayout Layout;
        public FishPool Pool;
        public KoiPalette Palette;
        public GameConfig Config;
        public LevelDefinition Level;
        public int LaneCount;

        public SpriteRenderer CreateSprite(string name, Transform parent, Sprite sprite, Vector3 pos, Vector3 scale, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        public SpriteRenderer CreateKoiIcon(string name, Transform parent, KoiColor color, Vector3 localPos, float scale, int order)
        {
            var sr = CreateSprite(name, parent, Config.koiSprite, localPos, Vector3.one * scale, order);
            sr.sharedMaterial = Config.koiMaterial;
            KoiTint.Apply(sr, color, Palette);
            return sr;
        }

        public TextMeshPro CreateText(string name, Transform parent, string text, Vector3 localPos, float size, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var t = go.AddComponent<TextMeshPro>();
            t.font = Config.font;
            t.text = text;
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.rectTransform.sizeDelta = new Vector2(2f, 1f);
            t.sortingOrder = order;
            t.outlineWidth = 0.25f;
            t.outlineColor = new Color32(20, 50, 80, 255);
            return t;
        }
    }

    /// <summary>Applies koi colors to any SpriteRenderer that uses the KoiTint material.</summary>
    public static class KoiTint
    {
        private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
        private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int ColorIndexAId = Shader.PropertyToID("_ColorIndexA");
        private static readonly int ColorIndexBId = Shader.PropertyToID("_ColorIndexB");
        private static readonly int ColorblindGlyphsId = Shader.PropertyToID("_ColorblindGlyphs");
        private static MaterialPropertyBlock _mpb;

        public static void Apply(SpriteRenderer sr, KoiColor c, KoiPalette palette, float seed = -1f)
        {
            _mpb ??= new MaterialPropertyBlock();
            bool glyphsOn = CarpFlow.Core.Services.Get<CarpFlow.Core.SaveService>()?.Data?.colorblindGlyphs == true;
            sr.GetPropertyBlock(_mpb);
            _mpb.SetColor(ColorAId, palette.Get(c.a));
            _mpb.SetColor(ColorBId, palette.Get(c.b));
            _mpb.SetFloat(SeedId, seed >= 0f ? seed : c.PatternSeed);
            _mpb.SetFloat(ColorIndexAId, c.a);
            _mpb.SetFloat(ColorIndexBId, c.b);
            _mpb.SetFloat(ColorblindGlyphsId, glyphsOn ? 1f : 0f);
            sr.SetPropertyBlock(_mpb);
        }
    }
}
