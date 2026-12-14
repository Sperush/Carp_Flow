using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool.Editor
{
    /// <summary>
    /// Editor-only UI construction primitives used by LevelToolSceneBuilder to populate
    /// the static UI hierarchy and inactive templates directly inside CarpFlow_LevelTool.unity.
    /// </summary>
    public static class EditorUIBuilder
    {
        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        public static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static Image CreatePanel(string name, Transform parent, ToolTheme theme, Color bgColor, bool sliced = true, float ppuMult = 3f, bool raycast = true)
        {
            var rt = CreateRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = raycast;
            if (sliced && theme != null && theme.RoundedRect != null)
            {
                img.sprite = theme.RoundedRect;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = ppuMult;
            }
            return img;
        }

        public static TMP_Text CreateLabel(
            string name,
            Transform parent,
            ToolTheme theme,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft,
            FontStyles style = FontStyles.Normal,
            bool raycast = false)
        {
            var rt = CreateRect(name, parent);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (theme != null && theme.Font != null)
                tmp.font = theme.Font;
            tmp.text = text ?? string.Empty;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.raycastTarget = raycast;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Truncate;
            return tmp;
        }

        public static Button CreateButton(
            string name,
            Transform parent,
            ToolTheme theme,
            string label,
            Color bgColor,
            Color textColor,
            float fontSize = ToolTheme.FontSmall,
            float ppuMult = 4f)
        {
            var img = CreatePanel(name, parent, theme, bgColor, sliced: true, ppuMult: ppuMult, raycast: true);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;

            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.5f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;

            var txt = CreateLabel("Label", img.transform, theme, label, fontSize, textColor, TextAlignmentOptions.Center, FontStyles.Bold, raycast: false);
            Stretch(txt.rectTransform, 8f, 2f, 8f, 2f);
            return btn;
        }

        public static TMP_InputField CreateInputField(
            string name,
            Transform parent,
            ToolTheme theme,
            string placeholderText,
            float fontSize = ToolTheme.FontSmall)
        {
            var bg = CreatePanel(name, parent, theme, ToolTheme.BgCanvas, sliced: true, ppuMult: 4f, raycast: true);
            var viewport = CreateRect("TextArea", bg.transform);
            Stretch(viewport, 10f, 4f, 10f, 4f);
            viewport.gameObject.AddComponent<RectMask2D>();

            var ph = CreateLabel("Placeholder", viewport, theme, placeholderText, fontSize, ToolTheme.TextMuted, TextAlignmentOptions.MidlineLeft);
            Stretch(ph.rectTransform);

            var textComp = CreateLabel("Text", viewport, theme, string.Empty, fontSize, ToolTheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
            Stretch(textComp.rectTransform);
            textComp.textWrappingMode = TextWrappingModes.NoWrap;

            var input = bg.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = viewport;
            input.textComponent = textComp;
            input.placeholder = ph;
            input.fontAsset = theme != null ? theme.Font : null;
            input.pointSize = fontSize;
            input.caretColor = ToolTheme.AccentPrimary;
            input.selectionColor = new Color(0.18f, 0.83f, 0.75f, 0.3f);
            return input;
        }

        public static ScrollRect CreateVerticalScrollView(string name, Transform parent, out RectTransform content, float spacing = 6f, RectOffset padding = null)
        {
            var root = CreateRect(name, parent);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;

            var viewport = CreateRect("Viewport", root);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = Color.clear;
            vpImg.raycastTarget = true;

            content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);

            var vlg = content.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.padding = padding ?? new RectOffset(0, 0, 0, 0);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;
            return scroll;
        }

        public static ScrollRect CreateHorizontalScrollView(string name, Transform parent, out RectTransform content, float spacing = 8f, RectOffset padding = null)
        {
            var root = CreateRect(name, parent);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 36f;

            var viewport = CreateRect("Viewport", root);
            Stretch(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            var vpImg = viewport.gameObject.AddComponent<Image>();
            vpImg.color = Color.clear;
            vpImg.raycastTarget = true;

            content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 0f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 0.5f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);

            var hlg = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = spacing;
            hlg.padding = padding ?? new RectOffset(0, 0, 0, 0);
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            scroll.viewport = viewport;
            scroll.content = content;
            return scroll;
        }

        public static LayoutElement AddLayout(Component comp, float minW = -1f, float prefW = -1f, float flexW = -1f, float minH = -1f, float prefH = -1f, float flexH = -1f)
        {
            var le = comp.gameObject.GetComponent<LayoutElement>() ?? comp.gameObject.AddComponent<LayoutElement>();
            if (minW >= 0f) le.minWidth = minW;
            if (prefW >= 0f) le.preferredWidth = prefW;
            if (flexW >= 0f) le.flexibleWidth = flexW;
            else if (prefW >= 0f) le.flexibleWidth = 0f;

            if (minH >= 0f) le.minHeight = minH;
            if (prefH >= 0f) le.preferredHeight = prefH;
            if (flexH >= 0f) le.flexibleHeight = flexH;
            else if (prefH >= 0f) le.flexibleHeight = 0f;
            return le;
        }
    }
}
