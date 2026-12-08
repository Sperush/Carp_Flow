using CarpFlow.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Shared lightweight styling &amp; responsive layout utility for V4 screens and popups.
    /// Keeps theme palette tokens and 9-slice / grid responsive math in one place without duplicating code.
    /// </summary>
    public static class V4ThemePaletteHelper
    {
        public static ThemeDefinition GetActiveTheme(Scene scene)
        {
            if (!ThemeService.IsV4Scene(scene)) return null;
            return Services.Get<ThemeService>()?.CurrentV4Theme;
        }

        public static bool IsSeasonal(ThemeDefinition theme) =>
            theme != null && theme.isV4Theme && !theme.isDefaultTheme;

        public static Color GetPanelFillColor(ThemeDefinition theme)
        {
            if (!IsSeasonal(theme)) return new Color32(10, 32, 72, 238);
            return theme.themeId switch
            {
                "tet" => new Color32(58, 12, 18, 240),
                "christmas" => new Color32(10, 42, 62, 240),
                "halloween" => new Color32(34, 18, 62, 240),
                _ => new Color32(14, 42, 86, 238)
            };
        }

        public static Color GetCardFillColor(ThemeDefinition theme)
        {
            if (!IsSeasonal(theme)) return new Color32(14, 48, 102, 235);
            return theme.themeId switch
            {
                "tet" => new Color32(76, 16, 24, 235),
                "christmas" => new Color32(14, 54, 78, 235),
                "halloween" => new Color32(46, 24, 82, 235),
                _ => new Color32(16, 52, 104, 235)
            };
        }

        public static Color GetTrackFillColor(ThemeDefinition theme)
        {
            if (!IsSeasonal(theme)) return new Color32(8, 25, 56, 235);
            return theme.themeId switch
            {
                "tet" => new Color32(46, 10, 15, 240),
                "christmas" => new Color32(8, 32, 48, 240),
                "halloween" => new Color32(25, 13, 48, 240),
                _ => new Color32(8, 25, 56, 235)
            };
        }

        public static Color GetBorderAccentColor(ThemeDefinition theme)
        {
            if (!IsSeasonal(theme)) return new Color32(62, 158, 236, 255);
            return theme.themeId switch
            {
                "tet" => new Color32(240, 168, 52, 255),
                "christmas" => new Color32(104, 212, 246, 255),
                "halloween" => new Color32(168, 114, 245, 255),
                _ => new Color32(62, 158, 236, 255)
            };
        }

        public static Color GetActiveTabColor(ThemeDefinition theme)
        {
            if (!IsSeasonal(theme)) return new Color32(246, 134, 34, 255);
            return theme.themeId switch
            {
                "tet" => new Color32(246, 134, 34, 255),
                "christmas" => new Color32(246, 134, 34, 255),
                "halloween" => new Color32(246, 134, 34, 255),
                _ => new Color32(246, 134, 34, 255)
            };
        }

        public static Color GetGoldHeaderColor(ThemeDefinition theme) =>
            theme != null && theme.themeId == "christmas"
                ? new Color32(255, 228, 122, 255)
                : new Color32(255, 225, 77, 255);

        public static Color GetFooterMutedColor(ThemeDefinition theme)
        {
            if (!IsSeasonal(theme)) return new Color32(196, 230, 255, 255);
            return theme.themeId switch
            {
                "tet" => new Color32(245, 198, 165, 255),
                "christmas" => new Color32(200, 236, 255, 255),
                "halloween" => new Color32(212, 184, 255, 255),
                _ => new Color32(196, 230, 255, 255)
            };
        }

        public static Color GetCollectionHeroDescColor(ThemeDefinition theme)
        {
            if (!IsSeasonal(theme)) return new Color32(186, 230, 253, 255); // #bae6fd
            return theme.themeId switch
            {
                "tet" => new Color32(247, 227, 192, 255),       // #f7e3c0
                "christmas" => new Color32(190, 235, 249, 255), // #beebf9
                "halloween" => new Color32(216, 194, 245, 255), // #d8c2f5
                _ => new Color32(186, 230, 253, 255)
            };
        }

        public static Color GetCollectionHeroSubIapColor(ThemeDefinition theme)
        {
            if (!IsSeasonal(theme)) return new Color32(148, 163, 184, 255); // #94a3b8
            return theme.themeId switch
            {
                "tet" => new Color32(245, 219, 173, 255),       // #f5dbad
                "christmas" => new Color32(181, 232, 248, 255), // #b5e8f8
                "halloween" => new Color32(210, 185, 244, 255), // #d2b9f4
                _ => new Color32(148, 163, 184, 255)
            };
        }

        public static Color GetCollectionActiveChapterTextColor(ThemeDefinition theme) =>
            GetCollectionHeroDescColor(theme);

        public static Color GetCollectionLockedBadgeTextColor(ThemeDefinition theme)
        {
            if (!IsSeasonal(theme)) return new Color32(203, 213, 225, 255); // #cbd5e1
            return theme.themeId switch
            {
                "tet" => new Color32(246, 223, 182, 255),       // #f6dfb6
                "christmas" => new Color32(181, 232, 248, 255), // #b5e8f8
                "halloween" => new Color32(210, 185, 244, 255), // #d2b9f4
                _ => new Color32(203, 213, 225, 255)
            };
        }

        public static Color GetShopThemeSectionHeaderColor(ThemeDefinition theme)
        {
            if (!IsSeasonal(theme)) return new Color32(147, 197, 253, 255); // #93c5fd
            return theme.themeId switch
            {
                "tet" => new Color32(253, 230, 138, 255),       // #fde68a
                "christmas" => new Color32(186, 230, 253, 255), // #bae6fd
                "halloween" => new Color32(216, 180, 254, 255), // #d8b4fe
                _ => new Color32(147, 197, 253, 255)
            };
        }

        public static Color GetShopThemePreviewBorderColor(ThemeDefinition theme)
        {
            if (!IsSeasonal(theme)) return new Color32(59, 130, 246, 255); // #3b82f6
            return theme.themeId switch
            {
                "tet" => new Color32(234, 170, 42, 255),       // #eaaa2a
                "christmas" => new Color32(60, 195, 236, 255), // #3cc3ec
                "halloween" => new Color32(142, 57, 239, 255), // #8e39ef
                _ => new Color32(59, 130, 246, 255)
            };
        }

        public static Color GetShopThemeLockedIconColor(ThemeDefinition theme)
        {
            if (!IsSeasonal(theme)) return new Color32(203, 213, 225, 255); // #cbd5e1
            return theme.themeId switch
            {
                "tet" => new Color32(252, 165, 165, 255),       // #fca5a5
                "christmas" => new Color32(125, 211, 252, 255), // #7dd3fc
                "halloween" => new Color32(192, 132, 252, 255), // #c084fc
                _ => new Color32(203, 213, 225, 255)
            };
        }

        public static Color GetShopThemeSubIapColor(ThemeDefinition theme) =>
            new Color32(253, 230, 138, 255); // #fde68a across all 4 Figma themes

        public static Color GetChapterPillTextColor(int chapterNumber) => chapterNumber switch
        {
            1 => new Color32(187, 247, 208, 255), // #bbf7d0
            2 => new Color32(253, 230, 138, 255), // #fde68a
            3 => new Color32(186, 230, 253, 255), // #bae6fd
            4 => new Color32(221, 214, 254, 255), // #ddd6fe
            _ => Color.white
        };

        public static void ApplyThemedSprite(
            Image img,
            ThemeDefinition theme,
            string canonicalKey,
            Sprite fallback,
            bool slicedFit = true)
        {
            if (img == null) return;
            Sprite s = ResolveSprite(theme, canonicalKey, fallback);
            if (s == null) return;
            img.color = Color.white;
            if (slicedFit)
            {
                ApplySlicedFit(img, s);
            }
            else
            {
                img.sprite = s;
                img.type = Image.Type.Simple;
                img.pixelsPerUnitMultiplier = 1f;
            }
        }

        public static Color GetSectionHeaderColor(ThemeDefinition theme) =>
            theme != null ? theme.v4SectionHeaderColor : new Color32(107, 212, 255, 255);

        public static Color GetSecondaryTextColor(ThemeDefinition theme) =>
            theme != null ? theme.v4SecondaryTextColor : new Color32(190, 225, 255, 255);

        public static Color GetMutedTextColor(ThemeDefinition theme) =>
            theme != null ? theme.v4MutedTextColor : new Color32(174, 215, 246, 255);

        public static Color GetDisabledTextColor(ThemeDefinition theme) =>
            theme != null ? theme.v4DisabledTextColor : new Color32(127, 162, 199, 255);

        public static Sprite ResolveSprite(ThemeDefinition theme, string canonicalName, Sprite fallback)
        {
            if (theme != null && !string.IsNullOrEmpty(canonicalName) && theme.TryGetSprite(canonicalName, out var themed) && themed != null)
                return themed;
            return fallback;
        }

        public static void ApplySlicedFit(Image img, Sprite sprite)
        {
            if (img == null || sprite == null) return;
            img.sprite = sprite;
            if (sprite.border == Vector4.zero)
            {
                img.type = Image.Type.Simple;
                img.pixelsPerUnitMultiplier = 1f;
                return;
            }

            img.type = Image.Type.Sliced;
            var rt = img.rectTransform;
            float w = rt.rect.width > 1f ? rt.rect.width : rt.sizeDelta.x;
            float h = rt.rect.height > 1f ? rt.rect.height : rt.sizeDelta.y;
            if (h > 1f)
            {
                float mult = sprite.rect.height / h;
                float hBorder = sprite.border.x + sprite.border.z;
                if (w > 1f && hBorder > 0f)
                    mult = Mathf.Max(mult, hBorder / (w * 0.92f));
                img.pixelsPerUnitMultiplier = Mathf.Clamp(mult, 0.2f, 8f);
            }
        }

        public static void ApplyGridCellWidth(
            GridLayoutGroup grid,
            RectTransform viewportOrContainer,
            int columns,
            float spacingX,
            float spacingY,
            int padH,
            float cellHeight)
        {
            if (grid == null || viewportOrContainer == null || columns <= 0) return;
            float availW = viewportOrContainer.rect.width;
            if (availW <= 10f && viewportOrContainer.parent is RectTransform parentRt)
                availW = parentRt.rect.width;
            if (availW <= 10f) availW = 796f;

            if (viewportOrContainer == grid.transform.parent &&
                viewportOrContainer.TryGetComponent<HorizontalOrVerticalLayoutGroup>(out var hv))
            {
                availW -= (hv.padding.left + hv.padding.right);
            }

            float usable = Mathf.Max(200f, availW - padH * 2f);
            float cellW = Mathf.Floor((usable - spacingX * (columns - 1)) / columns);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = columns;
            grid.spacing = new Vector2(spacingX, spacingY);
            grid.cellSize = new Vector2(cellW, cellHeight);
            LayoutRebuilder.MarkLayoutForRebuild(grid.transform as RectTransform);
        }

        public static void ApplyTmpStyle(TMP_Text text, bool outline = false)
        {
            if (text == null) return;
            Localization.LocalizationManager.Instance?.ApplyFontAndMaterial(text, outline);
        }
    }
}
