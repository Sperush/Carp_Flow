using System;
using System.Collections.Generic;
using CarpFlow.Core;
using TMPro;
using UnityEngine;

namespace CarpFlow.Localization
{
    /// <summary>
    /// Service quản lý đa ngôn ngữ và font chữ toàn cục trong game.
    /// Hỗ trợ chuyển đổi ngôn ngữ runtime, thông báo cho toàn bộ UI và tự động đổi Font TextMeshPro.
    /// </summary>
    public class LocalizationManager
    {
        private const string LanguagePrefKey = "carpflow.language";

        private static LocalizationManager _instance;
        public static LocalizationManager Instance
        {
            get
            {
                var registered = Services.Get<LocalizationManager>();
                if (registered != null && _instance != registered)
                {
                    _instance = registered;
                }
                if (_instance == null)
                {
                    _instance = new LocalizationManager();
                }
                _instance.EnsureInitialized();
                return _instance;
            }
        }

        public const string LANG_EN = "en";
        public const string LANG_VI = "vi";
        public const string LANG_KO = "ko";
        public const string LANG_JA = "ja";
        public const string LANG_ZH = "zh";
        public const string LANG_ZH_TW = "zh-TW";

        public static event Action<string> OnLanguageChanged;

        private static bool _osFallbacksRegistered;
        private static readonly List<TMP_FontAsset> _runtimeOsFallbacks = new List<TMP_FontAsset>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticFallbackState()
        {
            _osFallbacksRegistered = false;
            _runtimeOsFallbacks.Clear();
        }

        private LocalizationDatabase _database;
        private string _currentLanguageCode = LANG_EN;
        private LanguageDefinition _numericLanguage;
        private bool _isInitialized;
        private bool _isSyncedWithSave;

        public string CurrentLanguageCode => _currentLanguageCode;
        public LanguageDefinition CurrentLanguage => _database != null ? _database.GetLanguage(_currentLanguageCode) : null;
        public LanguageDefinition NumericLanguage
        {
            get
            {
                EnsureInitialized();
                if (_numericLanguage == null && _database != null)
                {
                    _numericLanguage = _database.GetLanguage(LANG_EN);
                }
                return _numericLanguage;
            }
        }
        public TMP_FontAsset CurrentFont => CurrentLanguage?.fontAsset;
        public Material CurrentFontMaterial => CurrentLanguage?.fontMaterial;
        public Material CurrentNormalMaterial => CurrentLanguage?.NormalMaterial;
        public Material CurrentOutlineMaterial => CurrentLanguage?.OutlineMaterial;
        public Material GetCurrentMaterial(bool useOutline) => CurrentLanguage?.GetMaterial(useOutline);
        public float CurrentFontScale => CurrentLanguage != null ? CurrentLanguage.fontScale : 1.0f;

        public IReadOnlyList<LanguageDefinition> SupportedLanguages
        {
            get
            {
                EnsureInitialized();
                return _database != null ? _database.Languages : Array.Empty<LanguageDefinition>();
            }
        }

        public LocalizationDatabase Database => _database;

        public LocalizationManager(LocalizationDatabase database = null)
        {
            _database = database;
        }

        public void EnsureInitialized(SaveService save = null)
        {
            if (save == null) save = Services.Get<SaveService>();

            if (_isInitialized && _database != null)
            {
                if (save != null && save.Data != null && !_isSyncedWithSave)
                {
                    _isSyncedWithSave = true;
                    string savedLang = save.Data.languageCode;
                    if (!string.IsNullOrEmpty(savedLang) && _database.TryGetLanguage(savedLang, out _))
                    {
                        if (!_currentLanguageCode.Equals(savedLang, StringComparison.OrdinalIgnoreCase))
                        {
                            _currentLanguageCode = savedLang;
                            OnLanguageChanged?.Invoke(_currentLanguageCode);
                            EventBus<LanguageChangedEvent>.Raise(new LanguageChangedEvent { languageCode = _currentLanguageCode });
                        }
                    }
                    else if (!string.IsNullOrEmpty(_currentLanguageCode) && _database.TryGetLanguage(_currentLanguageCode, out _))
                    {
                        save.Data.languageCode = _currentLanguageCode;
                    }
                }
                return;
            }

            // 1. Tải LocalizationDatabase từ Resources
            if (_database == null)
            {
                _database = Resources.Load<LocalizationDatabase>("Localization/LocalizationDatabase")
                         ?? Resources.Load<LocalizationDatabase>("LocalizationDatabase");

#if UNITY_EDITOR
                if (_database == null)
                {
                    _database = UnityEditor.AssetDatabase.LoadAssetAtPath<LocalizationDatabase>("Assets/CarpFlow/Data/LocalizationDatabase.asset")
                             ?? UnityEditor.AssetDatabase.LoadAssetAtPath<LocalizationDatabase>("Assets/CarpFlow/Resources/Localization/LocalizationDatabase.asset");
                }
#endif
            }

            // Fallback runtime nếu chưa tạo asset trong project
            if (_database == null)
            {
                _database = ScriptableObject.CreateInstance<LocalizationDatabase>();
#if UNITY_EDITOR
                _database.PopulateStandardGameTerms();
#endif
            }

#if !UNITY_EDITOR
            CarpFlow.Internal.VaultDataHydrator.EnsureLocalizationHydrated(_database);
#endif
            _database?.EnsureThemeTerms();

            // 2. Xác định ngôn ngữ ban đầu
            string initialLang = null;

            if (save != null && save.Data != null)
            {
                _isSyncedWithSave = true;
                if (!string.IsNullOrEmpty(save.Data.languageCode) && _database.TryGetLanguage(save.Data.languageCode, out _))
                {
                    initialLang = save.Data.languageCode;
                }
            }

            if (string.IsNullOrEmpty(initialLang))
            {
                string prefLang = PlayerPrefs.GetString(LanguagePrefKey, string.Empty);
                if (!string.IsNullOrEmpty(prefLang) && _database.TryGetLanguage(prefLang, out _))
                {
                    initialLang = prefLang;
                }
            }

#if UNITY_EDITOR
            if (string.IsNullOrEmpty(initialLang))
            {
                var assetData = PlayerData.Instance;
                if (assetData != null && !string.IsNullOrEmpty(assetData.languageCode) && _database.TryGetLanguage(assetData.languageCode, out _))
                {
                    initialLang = assetData.languageCode;
                }
            }
#endif

            if (string.IsNullOrEmpty(initialLang))
            {
                // Tự động nhận diện ngôn ngữ hệ thống (Việt, Hàn, Nhật, Trung)
                initialLang = Application.systemLanguage switch
                {
                    SystemLanguage.Vietnamese => LANG_VI,
                    SystemLanguage.Korean => LANG_KO,
                    SystemLanguage.Japanese => LANG_JA,
                    SystemLanguage.ChineseTraditional => LANG_ZH_TW,
                    SystemLanguage.Chinese or SystemLanguage.ChineseSimplified => LANG_ZH,
                    _ => _database != null ? _database.DefaultLanguage : LANG_EN,
                };
            }

            _currentLanguageCode = initialLang;
            _numericLanguage = _database != null ? _database.GetLanguage(LANG_EN) : null;
            _isInitialized = true;
            if (Application.isPlaying)
                EnsureRuntimeOsFontFallbacks();
        }

        private static void EnsureRuntimeOsFontFallbacks()
        {
            if (_osFallbacksRegistered) return;
            _osFallbacksRegistered = true;

            try
            {
                var fallbacks = TMP_Settings.fallbackFontAssets;
                if (fallbacks == null) return;

                string[] installed = Font.GetOSInstalledFontNames();
                if (installed == null || installed.Length == 0) return;

                string[] preferred =
                {
                    "Noto Sans CJK", "Noto Sans CJK JP", "Noto Sans CJK KR", "Noto Sans CJK SC", "Noto Sans CJK TC",
                    "Noto Sans", "Roboto", "Droid Sans Fallback", "Noto Sans Thai", "Noto Sans Arabic",
                    "Segoe UI", "Yu Gothic", "Malgun Gothic", "Microsoft YaHei", "Arial"
                };

                int added = 0;
                for (int p = 0; p < preferred.Length && added < 4; p++)
                {
                    string target = preferred[p];
                    bool found = false;
                    for (int i = 0; i < installed.Length; i++)
                    {
                        if (string.Equals(installed[i], target, StringComparison.OrdinalIgnoreCase))
                        {
                            found = true;
                            break;
                        }
                    }
                    if (!found) continue;

                    bool alreadyPresent = false;
                    for (int f = 0; f < fallbacks.Count; f++)
                    {
                        if (fallbacks[f] != null && fallbacks[f].faceInfo.familyName.Equals(target, StringComparison.OrdinalIgnoreCase))
                        {
                            alreadyPresent = true;
                            break;
                        }
                    }
                    if (alreadyPresent) continue;

                    TMP_FontAsset osAsset = TMP_FontAsset.CreateFontAsset(target, "Regular", 48);
                    if (osAsset == null) continue;
                    osAsset.isMultiAtlasTexturesEnabled = true;
                    fallbacks.Add(osAsset);
                    _runtimeOsFallbacks.Add(osAsset);
                    added++;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Localization] OS font fallback registration skipped: {ex.Message}");
            }
        }

        public void SetLanguage(string languageCode)
        {
            EnsureInitialized();

            if (string.IsNullOrEmpty(languageCode)) return;

            if (!_database.TryGetLanguage(languageCode, out _))
            {
                Debug.LogWarning($"[Localization] Language '{languageCode}' is not registered in database. Defaulting to {_database.DefaultLanguage}.");
                languageCode = _database.DefaultLanguage;
            }

            PlayerPrefs.SetString(LanguagePrefKey, languageCode);
            PlayerPrefs.Save();

            // Cập nhật và lưu vào PlayerData nếu có
            var save = Services.Get<SaveService>();
            if (save != null && save.Data != null)
            {
                save.Data.languageCode = languageCode;
                save.Save();
                _isSyncedWithSave = true;
            }

#if UNITY_EDITOR
            var assetData = PlayerData.Instance;
            if (assetData != null && assetData.languageCode != languageCode)
            {
                assetData.languageCode = languageCode;
                UnityEditor.EditorUtility.SetDirty(assetData);
            }
#endif

            if (_currentLanguageCode.Equals(languageCode, StringComparison.OrdinalIgnoreCase)) return;

            _currentLanguageCode = languageCode;

            // Bắn sự kiện C#
            OnLanguageChanged?.Invoke(_currentLanguageCode);

            // Bắn sự kiện EventBus
            EventBus<LanguageChangedEvent>.Raise(new LanguageChangedEvent { languageCode = _currentLanguageCode });

            Debug.Log($"[Localization] Language changed to: {_currentLanguageCode} (Font: {CurrentFont?.name ?? "Default"})");
        }

        /// <summary>
        /// Lấy chuỗi dịch thô chưa format (dùng để kiểm tra định dạng hoặc lấy template).
        /// </summary>
        public string GetRaw(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            EnsureInitialized();
            return _database != null ? _database.GetTranslation(key, _currentLanguageCode) : key;
        }

        /// <summary>
        /// Lấy văn bản đã dịch theo khóa key và ngôn ngữ hiện tại.
        /// </summary>
        public string Get(string key, params object[] args)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;

            EnsureInitialized();

            string raw = _database != null ? _database.GetTranslation(key, _currentLanguageCode) : key;
            if (args != null && args.Length > 0 && !string.IsNullOrEmpty(raw))
            {
                try
                {
                    return string.Format(raw, args);
                }
                catch (FormatException)
                {
                    return raw;
                }
            }
            return raw;
        }

        /// <summary>
        /// Lấy văn bản đã dịch theo khóa key và ngôn ngữ hiện tại, có fallback tùy chỉnh nếu không tìm thấy key.
        /// </summary>
        public string GetWithFallback(string key, string fallback, params object[] args)
        {
            if (string.IsNullOrEmpty(key)) return fallback ?? string.Empty;

            EnsureInitialized();

            string raw = _database != null ? _database.GetTranslation(key, _currentLanguageCode, fallback) : fallback;
            if (args != null && args.Length > 0 && !string.IsNullOrEmpty(raw))
            {
                try
                {
                    return string.Format(raw, args);
                }
                catch (FormatException)
                {
                    return raw;
                }
            }
            return raw;
        }

        /// <summary>
        /// Lấy Font chữ phù hợp cho một ngôn ngữ cụ thể.
        /// </summary>
        public TMP_FontAsset GetFontForLanguage(string languageCode)
        {
            EnsureInitialized();
            if (_database != null && _database.TryGetLanguage(languageCode, out var def))
            {
                return def.fontAsset;
            }
            return null;
        }

        /// <summary>
        /// Kiểm tra không cấp phát bộ nhớ xem chuỗi có phải dạng "COMBO x..." hoặc chỉ gồm số/ký hiệu số học hay không.
        /// Bỏ qua thẻ rich-text TMP (&lt;...&gt;).
        /// </summary>
        public static bool IsNumericOrComboText(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;

            int len = text.Length;
            int idx = 0;

            char first = NextVisibleChar(text, ref idx, skipWhitespace: true);
            if (first == '\0') return false;

            // Kiểm tra dạng "COMBO" / "COMBO x..."
            if (first == 'C' || first == 'c')
            {
                int comboIdx = idx;
                char c2 = NextVisibleChar(text, ref comboIdx, skipWhitespace: false);
                char c3 = NextVisibleChar(text, ref comboIdx, skipWhitespace: false);
                char c4 = NextVisibleChar(text, ref comboIdx, skipWhitespace: false);
                char c5 = NextVisibleChar(text, ref comboIdx, skipWhitespace: false);

                if ((c2 == 'O' || c2 == 'o') &&
                    (c3 == 'M' || c3 == 'm') &&
                    (c4 == 'B' || c4 == 'b') &&
                    (c5 == 'O' || c5 == 'o'))
                {
                    char next = NextVisibleChar(text, ref comboIdx, skipWhitespace: false);
                    if (next == '\0') return true;
                    if (char.IsWhiteSpace(next) || next == 'x' || next == 'X' || next == '×' ||
                        (next >= '0' && next <= '9') || next == '+' || next == '!')
                    {
                        while (true)
                        {
                            char rem = NextVisibleChar(text, ref comboIdx, skipWhitespace: true);
                            if (rem == '\0') return true;
                            if (!((rem >= '0' && rem <= '9') || rem == 'x' || rem == 'X' || rem == '×' || rem == '+' || rem == '!'))
                                break;
                        }
                    }
                }
            }

            // Kiểm tra chuỗi chỉ chứa số và ký hiệu số học/đếm/tỷ lệ
            bool hasDigit = false;
            idx = 0;
            while (idx < len)
            {
                char ch = NextVisibleChar(text, ref idx, skipWhitespace: true);
                if (ch == '\0') break;

                if (ch >= '0' && ch <= '9')
                {
                    hasDigit = true;
                }
                else if (ch != '+' && ch != '-' && ch != '*' && ch != '/' &&
                         ch != ':' && ch != '%' && ch != '.' && ch != ',' &&
                         ch != '!' && ch != '(' && ch != ')' && ch != '$' &&
                         ch != 'x' && ch != 'X' && ch != '×')
                {
                    return false;
                }
            }

            return hasDigit;
        }

        private static char NextVisibleChar(string text, ref int index, bool skipWhitespace)
        {
            int len = text.Length;
            while (index < len)
            {
                char ch = text[index++];
                if (ch == '<')
                {
                    int close = text.IndexOf('>', index);
                    if (close >= 0)
                    {
                        index = close + 1;
                        continue;
                    }
                }
                if (skipWhitespace && char.IsWhiteSpace(ch))
                {
                    continue;
                }
                return ch;
            }
            return '\0';
        }

        /// <summary>
        /// Luôn áp dụng font LilitaOne (ngôn ngữ "en") cho text dạng số hoặc "COMBO x...".
        /// Chỉ gán lại thuộc tính TMP khi reference thay đổi để tránh rebuild mesh/layout gây lag.
        /// </summary>
        public void ApplyNumericFontAndMaterial(TMP_Text text, bool? useOutline = null)
        {
            if (text == null) return;
            EnsureInitialized();
            ApplyLanguageFontAndMaterial(text, NumericLanguage ?? CurrentLanguage, useOutline);
        }

        /// <summary>
        /// Áp dụng font và material phù hợp cho một TMP_Text bất kỳ.
        /// Tự động dùng LilitaOne nếu nội dung text là "COMBO x..." hoặc chỉ chứa số/ký hiệu số học.
        /// </summary>
        public void ApplyFontAndMaterial(TMP_Text text, bool? useOutline = null)
        {
            if (text == null) return;
            EnsureInitialized();

            LanguageDefinition lang = IsNumericOrComboText(text.text)
                ? (NumericLanguage ?? CurrentLanguage)
                : CurrentLanguage;

            ApplyLanguageFontAndMaterial(text, lang, useOutline);
        }

        /// <summary>
        /// Kiểm tra xem một Material có phải là Outline Material đã cấu hình (hoặc tên có chứa "outline") hay không.
        /// </summary>
        public bool IsOutlineMaterial(Material mat)
        {
            if (mat == null) return false;

            if (_database != null && _database.Languages != null)
            {
                var langs = _database.Languages;
                for (int i = 0; i < langs.Count; i++)
                {
                    var langDef = langs[i];
                    if (langDef == null) continue;
                    if (langDef.outlineMaterial == mat) return true;
                    if (langDef.NormalMaterial == mat) return false;
                }
            }

            return mat.name.IndexOf("outline", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// Áp dụng fontAsset và fontSharedMaterial của một LanguageDefinition cụ thể, tránh gán lại nếu không đổi.
        /// </summary>
        public void ApplyLanguageFontAndMaterial(TMP_Text text, LanguageDefinition lang, bool? useOutline = null)
        {
            if (text == null) return;

            if (lang != null && lang.fontAsset != null)
            {
                bool outline;
                if (useOutline.HasValue)
                {
                    outline = useOutline.Value;
                }
                else if (text.TryGetComponent<LocalizedText>(out var loc))
                {
                    outline = loc.UseOutline;
                }
                else
                {
                    outline = IsOutlineMaterial(text.fontSharedMaterial);
                }

                if (text.font != lang.fontAsset)
                {
                    text.font = lang.fontAsset;
                }

                var mat = lang.GetMaterial(outline);
                if (mat != null && text.fontSharedMaterial != mat)
                {
                    text.fontSharedMaterial = mat;
                }
            }
            else if (CurrentFont != null)
            {
                if (text.font != CurrentFont)
                {
                    text.font = CurrentFont;
                }

                Material fallbackMat = CurrentFontMaterial != null ? CurrentFontMaterial : CurrentFont.material;
                if (fallbackMat != null && text.fontSharedMaterial != fallbackMat)
                {
                    text.fontSharedMaterial = fallbackMat;
                }
            }
        }

        /// <summary>
        /// Selects a script-appropriate primary font for player names (KR/JP/ZH/VI/EN) so mixed-script
        /// leaderboard entries and profile inputs render cleanly with full cross-script fallback support.
        /// Disables TMP richText to prevent tag injection.
        /// </summary>
        public void ApplyPlayerNameFont(TMP_Text text, string playerName)
        {
            if (text == null) return;
            EnsureInitialized();
            if (text.richText) text.richText = false;

            bool useOutline = IsOutlineMaterial(text.fontSharedMaterial);
            string langCode = DetectScriptLanguageCode(playerName);
            LanguageDefinition targetLang = (_database != null ? _database.GetLanguage(langCode) : null) ?? CurrentLanguage;
            ApplyLanguageFontAndMaterial(text, targetLang, useOutline);
        }

        public static string DetectScriptLanguageCode(string value)
        {
            if (string.IsNullOrEmpty(value)) return LANG_EN;

            bool hasHangul = false;
            bool hasKana = false;
            bool hasCjk = false;
            bool hasNonAscii = false;

            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c <= 0x7F) continue;
                hasNonAscii = true;

                if ((c >= '\uAC00' && c <= '\uD7AF') ||
                    (c >= '\u1100' && c <= '\u11FF') ||
                    (c >= '\u3130' && c <= '\u318F'))
                {
                    hasHangul = true;
                    break;
                }
                if ((c >= '\u3040' && c <= '\u30FF') || (c >= '\u31F0' && c <= '\u31FF'))
                {
                    hasKana = true;
                }
                else if ((c >= '\u4E00' && c <= '\u9FFF') || (c >= '\u3400' && c <= '\u4DBF'))
                {
                    hasCjk = true;
                }
            }

            if (hasHangul) return LANG_KO;
            if (hasKana) return LANG_JA;
            if (hasCjk) return LANG_ZH;
            if (hasNonAscii) return LANG_VI;
            return LANG_EN;
        }

        /// <summary>
        /// Áp dụng trực tiếp văn bản, font chữ và material cho một TMP_Text bất kỳ.
        /// </summary>
        public void ApplyTo(TMP_Text text, string key, params object[] args)
        {
            if (text == null) return;

            if (!string.IsNullOrEmpty(key))
            {
                string localized = Get(key, args);
                if (text.text != localized) text.text = localized;
            }
            ApplyFontAndMaterial(text);
        }

        /// <summary>
        /// Áp dụng trực tiếp văn bản, font chữ và material (chọn Outline hoặc Normal) cho một TMP_Text bất kỳ.
        /// </summary>
        public void ApplyTo(TMP_Text text, string key, bool useOutline, params object[] args)
        {
            if (text == null) return;

            if (!string.IsNullOrEmpty(key))
            {
                string localized = Get(key, args);
                if (text.text != localized) text.text = localized;
            }
            ApplyFontAndMaterial(text, useOutline);
        }

        /// <summary>
        /// Sets localized text with fallback and applies the active language font/material in one call.
        /// </summary>
        public static void SetText(TMP_Text label, string key, string fallback, params object[] args)
        {
            if (label == null) return;
            var mgr = Instance;
            string resolved = mgr != null
                ? mgr.GetWithFallback(key, fallback, args)
                : FormatFallback(fallback, args);
            if (label.text != resolved) label.text = resolved;
            mgr?.ApplyFontAndMaterial(label);
        }

        /// <summary>
        /// Sets localized text with explicit outline selection and applies the active language font/material.
        /// </summary>
        public static void SetText(TMP_Text label, string key, string fallback, bool useOutline, params object[] args)
        {
            if (label == null) return;
            var mgr = Instance;
            string resolved = mgr != null
                ? mgr.GetWithFallback(key, fallback, args)
                : FormatFallback(fallback, args);
            if (label.text != resolved) label.text = resolved;
            mgr?.ApplyFontAndMaterial(label, useOutline);
        }

        private static string FormatFallback(string fallback, params object[] args)
        {
            if (string.IsNullOrEmpty(fallback)) return string.Empty;
            if (args == null || args.Length == 0) return fallback;
            try { return string.Format(fallback, args); }
            catch (FormatException) { return fallback; }
        }
    }
}

