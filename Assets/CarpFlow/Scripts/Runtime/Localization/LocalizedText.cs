using System;
using TMPro;
using UnityEngine;

namespace CarpFlow.Localization
{
    /// <summary>
    /// Component gắn vào bất kỳ TMP_Text / TextMeshProUGUI nào trong UI.
    /// Tự động lắng nghe thay đổi ngôn ngữ, dịch văn bản và đổi font chữ cùng material (Normal/Outline) tương ứng.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    public class LocalizedText : MonoBehaviour
    {
        [Header("Font & Material")]
        [Tooltip("Tự động thay đổi font chữ theo thiết lập của ngôn ngữ")]
        [SerializeField] private bool changeFont = true;

        [Tooltip("Sử dụng material viền chữ (Outline) thay vì material thường (Normal)")]
        [SerializeField] private bool useOutline = false;

        [Header("Localization Content")]
        [Tooltip("Khóa dịch trong LocalizationDatabase (ví dụ: 'ui.settings.title'). Để trống nếu chỉ muốn quản lý Font/Material")]
        [SerializeField] private string key;

        [Tooltip("Tự động chuyển đổi thành chữ hoa (UPPERCASE)")]
        [SerializeField] private bool toUpper = false;

        [Header("Fallback")]
        [Tooltip("Font gốc mặc định dùng làm dự phòng")]
        [SerializeField] private TMP_FontAsset defaultFont;

        private TMP_Text _text;
        private object[] _formatArgs;
        private float _originalFontSize;
        private bool _hasOriginalFontSize;

        public bool UseOutline
        {
            get => useOutline;
            set
            {
                if (useOutline != value)
                {
                    useOutline = value;
                    Refresh();
                }
            }
        }

        public bool ChangeFont
        {
            get => changeFont;
            set
            {
                if (changeFont != value)
                {
                    changeFont = value;
                    Refresh();
                }
            }
        }

        public string Key
        {
            get => key;
            set
            {
                key = value;
                Refresh();
            }
        }

        public TMP_Text TextComponent
        {
            get
            {
                if (_text == null) _text = GetComponent<TMP_Text>();
                return _text;
            }
        }

        private void Reset()
        {
            CacheReferences();
            if (_text != null && _text.fontSharedMaterial != null)
            {
                string matName = _text.fontSharedMaterial.name;
                if (matName.IndexOf("outline", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    useOutline = true;
                }
            }
        }

        private void Awake()
        {
            CacheReferences();
        }

        private void CacheReferences()
        {
            if (_text == null) _text = GetComponent<TMP_Text>();
            if (_text != null)
            {
                if (defaultFont == null) defaultFont = _text.font;
                if (!_hasOriginalFontSize)
                {
                    _originalFontSize = _text.fontSize;
                    _hasOriginalFontSize = true;
                }
            }
        }

        private void OnEnable()
        {
            CacheReferences();
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
            Refresh();
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged(string newLanguageCode)
        {
            Refresh();
        }

        /// <summary>
        /// Gán tham số format động cho chuỗi (ví dụ: "Level {0}" -> SetArgs(5))
        /// </summary>
        public void SetArgs(params object[] args)
        {
            _formatArgs = args;
            Refresh();
        }

        public void SetKeyAndArgs(string newKey, params object[] args)
        {
            key = newKey;
            _formatArgs = args;
            Refresh();
        }

        public void Refresh()
        {
            CacheReferences();
            if (_text == null) return;

            var manager = LocalizationManager.Instance;
            if (manager == null) return;

            bool hasLocalizedText = false;
            string localized = null;

            // 1. Tính trước nội dung dịch để biết chuỗi thuộc dạng số/COMBO hay chữ thường
            if (!string.IsNullOrEmpty(key))
            {
                string raw = manager.GetRaw(key);
                if ((_formatArgs != null && _formatArgs.Length > 0) || string.IsNullOrEmpty(raw) || !raw.Contains("{0}"))
                {
                    localized = manager.Get(key, _formatArgs);
                    if (toUpper && !string.IsNullOrEmpty(localized))
                    {
                        localized = localized.ToUpper();
                    }
                    hasLocalizedText = true;
                }
            }

            string effectiveText = hasLocalizedText ? localized : _text.text;
            bool changed = false;

            // 2. Áp dụng Font chữ và Material (ưu tiên LilitaOne nếu là số hoặc "COMBO x...")
            if (changeFont)
            {
                bool useNumericFont = LocalizationManager.IsNumericOrComboText(effectiveText);
                var langDef = (useNumericFont ? manager.NumericLanguage : manager.CurrentLanguage) ?? manager.CurrentLanguage;

                if (langDef != null && langDef.fontAsset != null)
                {
                    if (_text.font != langDef.fontAsset)
                    {
                        _text.font = langDef.fontAsset;
                        changed = true;
                    }

                    var targetMat = langDef.GetMaterial(useOutline);
                    if (targetMat != null && _text.fontSharedMaterial != targetMat)
                    {
                        _text.fontSharedMaterial = targetMat;
                        changed = true;
                    }

                    if (_hasOriginalFontSize && langDef.fontScale > 0f)
                    {
                        float targetSize = _originalFontSize * langDef.fontScale;
                        if (!Mathf.Approximately(_text.fontSize, targetSize))
                        {
                            _text.fontSize = targetSize;
                            changed = true;
                        }
                    }
                }
                else if (defaultFont != null)
                {
                    if (_text.font != defaultFont)
                    {
                        _text.font = defaultFont;
                        changed = true;
                    }
                    if (defaultFont.material != null && _text.fontSharedMaterial != defaultFont.material)
                    {
                        _text.fontSharedMaterial = defaultFont.material;
                        changed = true;
                    }
                    if (_hasOriginalFontSize && !Mathf.Approximately(_text.fontSize, _originalFontSize))
                    {
                        _text.fontSize = _originalFontSize;
                        changed = true;
                    }
                }
            }

            // 3. Áp dụng nội dung dịch (tránh gán lại nếu chuỗi không đổi)
            if (hasLocalizedText && _text.text != localized)
            {
                _text.text = localized;
                changed = true;
            }

            if (changed)
            {
                MarkLayout();
            }
        }

        private void MarkLayout()
        {
            if (transform is RectTransform rt)
            {
                UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild(rt);
                if (rt.parent is RectTransform parentRt)
                {
                    UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild(parentRt);
                }
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            CacheReferences();
            if (!Application.isPlaying)
            {
                Refresh();
            }
        }
#endif
    }
}
