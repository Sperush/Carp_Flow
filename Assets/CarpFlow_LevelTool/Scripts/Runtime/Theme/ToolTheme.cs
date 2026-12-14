using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Centralized Zen-Slate Studio palette, typography, and shared asset references for the Level Tool UI.
    /// </summary>
    public sealed class ToolTheme
    {
        // Zen-Slate Studio Palette
        public static readonly Color BgCanvas = Hex("#0E1726");
        public static readonly Color SurfacePanel = Hex("#162235");
        public static readonly Color SurfaceCard = Hex("#1F3047");
        public static readonly Color SurfaceCardHover = Hex("#283E5C");
        public static readonly Color SurfaceSelected = Hex("#193D4D");
        public static readonly Color SurfaceCaveTint = Hex("#1A2438");
        public static readonly Color Border = Hex("#2C415E");
        public static readonly Color BorderActive = Hex("#2DD4BF");

        public static readonly Color AccentPrimary = Hex("#2DD4BF");
        public static readonly Color AccentPrimaryDark = Hex("#0B1722");
        public static readonly Color AccentSecondary = Hex("#38BDF8");

        public static readonly Color Success = Hex("#34D399");
        public static readonly Color SuccessBg = new Color(0.20f, 0.83f, 0.60f, 0.16f);
        public static readonly Color Warning = Hex("#FBBF24");
        public static readonly Color WarningBg = new Color(0.98f, 0.75f, 0.14f, 0.18f);
        public static readonly Color Danger = Hex("#F87171");
        public static readonly Color DangerBg = new Color(0.97f, 0.44f, 0.44f, 0.18f);

        public static readonly Color TextPrimary = Hex("#F1F5F9");
        public static readonly Color TextSecondary = Hex("#94A3B8");
        public static readonly Color TextMuted = Hex("#64748B");

        // Typography
        public const float FontTitle = 20f;
        public const float FontHeader = 16f;
        public const float FontBody = 15f;
        public const float FontSmall = 13.5f;
        public const float FontBadge = 12.5f;

        private static readonly string[] ColorNamesVi =
        {
            "Đỏ", "Vàng", "Cam", "Lục", "Lam", "Tím", "Hồng"
        };

        public TMP_FontAsset Font;
        public Sprite RoundedRect;
        public Sprite Circle;
        public Sprite KoiSprite;
        public Material KoiUiMaterial;
        public Sprite CloudIcon;
        public Sprite CaveIcon;
        public Sprite BambooIcon;
        public KoiPalette Palette;
        public KoiMaterialCache MaterialCache;

        public Color GetBaseColor(int index)
        {
            if (Palette != null && Palette.entries != null && Palette.entries.Length > 0)
                return Palette.Get(index);
            return Color.white;
        }

        public static string GetColorShortName(KoiColor c)
        {
            c = c.Normalized();
            string a = c.a < ColorNamesVi.Length ? ColorNamesVi[c.a] : c.a.ToString();
            if (c.IsMono) return a;
            string b = c.b < ColorNamesVi.Length ? ColorNamesVi[c.b] : c.b.ToString();
            return $"{a}-{b}";
        }

        public static string GetDifficultyLabelVi(LevelDifficulty d) => d switch
        {
            LevelDifficulty.Normal => "Normal",
            LevelDifficulty.Bonus => "Bonus",
            LevelDifficulty.Hard => "Hard",
            LevelDifficulty.SuperHard => "SuperHard",
            _ => d.ToString()
        };

        public static Color GetDifficultyColor(LevelDifficulty d) => d switch
        {
            LevelDifficulty.Normal => AccentSecondary,
            LevelDifficulty.Bonus => Success,
            LevelDifficulty.Hard => Warning,
            LevelDifficulty.SuperHard => Danger,
            _ => TextSecondary
        };

        public static void SetButtonColors(Button btn, Color bg, Color fg)
        {
            if (btn == null) return;
            if (btn.targetGraphic is Image img)
                img.color = bg;
            var txt = btn.GetComponentInChildren<TMP_Text>(true);
            if (txt != null)
                txt.color = fg;
        }

        private static Color Hex(string hex) =>
            ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.white;
    }
}
