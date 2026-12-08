using System;
using TMPro;
using UnityEngine;

namespace CarpFlow.Localization
{
    /// <summary>
    /// Định nghĩa thông tin một ngôn ngữ được hỗ trợ:
    /// mã định danh (ISO), tên hiển thị, font chữ TextMeshPro, và 2 loại material (Normal vs Outline).
    /// </summary>
    [Serializable]
    public class LanguageDefinition
    {
        [Tooltip("Mã ngôn ngữ chuẩn (ví dụ: 'en', 'vi', 'ja', 'zh', ...)")]
        public string code = "en";

        [Tooltip("Tên hiển thị trên UI dropdown (ví dụ: 'English', 'Tiếng Việt')")]
        public string displayName = "English";

        [Tooltip("Font chữ TextMeshPro tùy chỉnh cho ngôn ngữ này (ví dụ Tiếng Việt dùng font hỗ trợ dấu)")]
        public TMP_FontAsset fontAsset;

        [Tooltip("Material chữ thường (Normal). Nếu để trống sẽ tự động lấy material mặc định của FontAsset")]
        public Material fontMaterial;

        [Tooltip("Material viền chữ (Outline). Dùng cho các tiêu đề, nút bấm hoặc text cần viền nổi bật")]
        public Material outlineMaterial;

        [Tooltip("Hệ số scale kích thước chữ nếu font này to hoặc nhỏ hơn bình thường")]
        [Range(0.5f, 2.0f)]
        public float fontScale = 1.0f;

        /// <summary>
        /// Material chữ thường (Normal).
        /// </summary>
        public Material NormalMaterial => fontMaterial != null ? fontMaterial : (fontAsset != null ? fontAsset.material : null);

        /// <summary>
        /// Material viền chữ (Outline). Tự động fallback về NormalMaterial nếu chưa cấu hình outline.
        /// </summary>
        public Material OutlineMaterial => outlineMaterial != null ? outlineMaterial : NormalMaterial;

        /// <summary>
        /// Lấy Material tương ứng theo lựa chọn: Outline hoặc Normal.
        /// </summary>
        public Material GetMaterial(bool useOutline)
        {
            if (useOutline)
            {
                if (outlineMaterial != null) return outlineMaterial;
                if (fontMaterial != null) return fontMaterial;
                return fontAsset != null ? fontAsset.material : null;
            }
            return fontMaterial != null ? fontMaterial : (fontAsset != null ? fontAsset.material : null);
        }

        public LanguageDefinition() { }

        public LanguageDefinition(string code, string displayName, TMP_FontAsset fontAsset, Material fontMaterial, float fontScale)
        {
            this.code = code;
            this.displayName = displayName;
            this.fontAsset = fontAsset;
            this.fontMaterial = fontMaterial;
            this.outlineMaterial = null;
            this.fontScale = fontScale;
        }

        public LanguageDefinition(string code, string displayName, TMP_FontAsset fontAsset = null, Material fontMaterial = null, Material outlineMaterial = null, float fontScale = 1.0f)
        {
            this.code = code;
            this.displayName = displayName;
            this.fontAsset = fontAsset;
            this.fontMaterial = fontMaterial;
            this.outlineMaterial = outlineMaterial;
            this.fontScale = fontScale;
        }
    }

    /// <summary>
    /// Cặp giá trị ngôn ngữ - nội dung dịch
    /// </summary>
    [Serializable]
    public class LanguageTextPair
    {
        public string code;
        [TextArea(1, 4)]
        public string text;
    }

    /// <summary>
    /// Một bản ghi dịch gồm khóa (Key) và các giá trị tương ứng theo từng mã ngôn ngữ.
    /// </summary>
    [Serializable]
    public class LocalizedStringEntry
    {
        [Tooltip("Khóa dịch duy nhất, ví dụ: 'ui.settings.title'")]
        public string key;

        [Tooltip("Danh sách các bản dịch theo mã ngôn ngữ")]
        public System.Collections.Generic.List<LanguageTextPair> translations = new();

        public string GetText(string langCode, string fallback = null)
        {
            for (int i = 0; i < translations.Count; i++)
            {
                if (translations[i].code.Equals(langCode, StringComparison.OrdinalIgnoreCase))
                    return translations[i].text;
            }
            return fallback;
        }

        public void SetText(string langCode, string text)
        {
            for (int i = 0; i < translations.Count; i++)
            {
                if (translations[i].code.Equals(langCode, StringComparison.OrdinalIgnoreCase))
                {
                    translations[i].text = text;
                    return;
                }
            }
            translations.Add(new LanguageTextPair { code = langCode, text = text });
        }
    }
}
