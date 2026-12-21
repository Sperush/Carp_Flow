using System.Collections.Generic;
using System.IO;
using CarpFlow.Localization;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    public static class LocalizationDatabaseCreator
    {
        private const string ResourceDir = "Assets/CarpFlow/Resources/Localization";
        private const string AssetPath = "Assets/CarpFlow/Resources/Localization/LocalizationDatabase.asset";
        private const string DefaultLalezarFontPath = "Assets/CarpFlow/Art/Fonts/Lalezar-Regular SDF.asset";
        private const string EnglishFontPath = "Assets/CarpFlow/Fonts/LilitaOne-Regular  SDF.asset";
        private const string EnglishOutlineMatPath = "Assets/CarpFlow/Fonts/LilitaOne-Regular Outline Atlas Material.mat";
        private const string VietnameseFontPath = "Assets/CarpFlow/Art/Fonts/PANTON-SPERUSH SDF.asset";
        private const string VietnameseOutlineMatPath = "Assets/CarpFlow/Art/Fonts/PANTON-SPERUSH Outline.mat";
        private const string KoreanFontPath = "Assets/CarpFlow/Fonts/Jua-Regular SDF.asset";
        private const string KoreanOutlineMatPath = "Assets/CarpFlow/Fonts/Jua-Regular Outline Atlas Material.mat";
        private const string JapaneseFontPath = "Assets/CarpFlow/Fonts/MochiyPopOne-Regular SDF.asset";
        private const string JapaneseOutlineMatPath = "Assets/CarpFlow/Fonts/MochiyPopOne-Regular Outline Atlas Material.mat";
        private const string ChineseFontPath = "Assets/CarpFlow/Fonts/DouyinSansBold SDF.asset";
        private const string ChineseOutlineMatPath = "Assets/CarpFlow/Fonts/DouyinSansBold Outline Atlas Material.mat";
        private const string FallbackFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string AllVietnameseCharacters =
            "aàáảãạăằắẳẵặâầấẩẫậeèéẻẽẹêềếểễệiìíỉĩịoòóỏõọôồốổỗộơờớởỡợuùúủũụưừứửữựyỳýỷỹỵđ" +
            "AÀÁẢÃẠĂẰẮẲẴẶÂẦẤẨẪẬEÈÉẺẼẸÊỀẾỂỄỆIÌÍỈĨỊOÒÓỎÕỌÔỒỐỔỖỘƠỜỚỞỠỢUÙÚỦŨỤƯỪỨỬỮỰYỲÝỶỸỴĐ";

        [MenuItem("CarpFlow/Create or Update Localization Database", priority = 20)]
        public static LocalizationDatabase CreateOrUpdateDatabase()
        {
            if (!Directory.Exists(ResourceDir))
            {
                Directory.CreateDirectory(ResourceDir);
                AssetDatabase.Refresh();
            }

            var db = AssetDatabase.LoadAssetAtPath<LocalizationDatabase>(AssetPath);
            if (db == null)
            {
                db = ScriptableObject.CreateInstance<LocalizationDatabase>();
                AssetDatabase.CreateAsset(db, AssetPath);
            }

            // Load fonts & materials
            var fallbackFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackFontPath);
            var lalezarFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DefaultLalezarFontPath);

            var enFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(EnglishFontPath) ?? fallbackFont;
            var enOutlineMat = AssetDatabase.LoadAssetAtPath<Material>(EnglishOutlineMatPath);
            EnableMultiAtlasIfDynamic(enFont);

            var viFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(VietnameseFontPath) ?? fallbackFont;
            var viOutlineMat = AssetDatabase.LoadAssetAtPath<Material>(VietnameseOutlineMatPath);
            EnsureMinimumAtlasSize(viFont, 2048);
            EnableMultiAtlasIfDynamic(viFont);

            if (lalezarFont != null)
            {
                EnsureMinimumAtlasSize(lalezarFont, 2048);
                EnableMultiAtlasIfDynamic(lalezarFont);
            }

            var koFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KoreanFontPath) ?? fallbackFont;
            EnableMultiAtlasIfDynamic(koFont);
            var koOutlineMat = GetOrCreateOutlineMaterial(koFont, KoreanOutlineMatPath, enOutlineMat);

            var jaFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(JapaneseFontPath) ?? fallbackFont;
            EnableMultiAtlasIfDynamic(jaFont);
            var jaOutlineMat = GetOrCreateOutlineMaterial(jaFont, JapaneseOutlineMatPath, enOutlineMat);

            var zhFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ChineseFontPath) ?? fallbackFont;
            EnableMultiAtlasIfDynamic(zhFont);
            var zhOutlineMat = GetOrCreateOutlineMaterial(zhFont, ChineseOutlineMatPath, enOutlineMat);

            ConfigureLanguageFallbacks(fallbackFont, enFont, viFont, koFont, jaFont, zhFont);
            if (lalezarFont != null)
            {
                ConfigureExtraFontFallbacks(lalezarFont, fallbackFont, viFont, enFont, koFont, jaFont, zhFont);
            }

            // Setup languages via SerializedObject to persist
            var so = new SerializedObject(db);
            var defaultLangProp = so.FindProperty("defaultLanguage");
            if (defaultLangProp != null) defaultLangProp.stringValue = "en";

            var langsProp = so.FindProperty("languages");
            if (langsProp != null)
            {
                langsProp.ClearArray();
                langsProp.arraySize = 6;

                SetLanguageElement(langsProp.GetArrayElementAtIndex(0), "en", "English", enFont, enOutlineMat);
                SetLanguageElement(langsProp.GetArrayElementAtIndex(1), "vi", "Vietnamese", viFont, viOutlineMat);
                SetLanguageElement(langsProp.GetArrayElementAtIndex(2), "ko", "Korea", koFont, koOutlineMat);
                SetLanguageElement(langsProp.GetArrayElementAtIndex(3), "ja", "Japan", jaFont, jaOutlineMat);
                SetLanguageElement(langsProp.GetArrayElementAtIndex(4), "zh", "Chinese (CN)", zhFont, zhOutlineMat);
                SetLanguageElement(langsProp.GetArrayElementAtIndex(5), "zh-TW", "Chinese (TW/HK)", jaFont, jaOutlineMat);
            }

            so.ApplyModifiedProperties();

            // Populate default game terms
            db.PopulateStandardGameTerms();

            PrewarmDynamicFontAtlases(db, enFont, enOutlineMat, viFont, viOutlineMat, koFont, koOutlineMat, jaFont, jaOutlineMat, zhFont, zhOutlineMat, lalezarFont);

            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Localization] Database ready at: {AssetPath}\n" +
                      $"- English: Font={enFont?.name}, Normal={enFont?.material?.name}, Outline={enOutlineMat?.name}\n" +
                      $"- Vietnamese: Font={viFont?.name}, Normal={viFont?.material?.name}, Outline={viOutlineMat?.name}\n" +
                      $"- Korean: Font={koFont?.name}, Normal={koFont?.material?.name}, Outline={koOutlineMat?.name}\n" +
                      $"- Japanese: Font={jaFont?.name}, Normal={jaFont?.material?.name}, Outline={jaOutlineMat?.name}\n" +
                      $"- Chinese: Font={zhFont?.name}, Normal={zhFont?.material?.name}, Outline={zhOutlineMat?.name}");
            return db;
        }

        private static void PrewarmDynamicFontAtlases(
            LocalizationDatabase db,
            TMP_FontAsset enFont,
            Material enOutlineMat,
            TMP_FontAsset viFont,
            Material viOutlineMat,
            TMP_FontAsset koFont,
            Material koOutlineMat,
            TMP_FontAsset jaFont,
            Material jaOutlineMat,
            TMP_FontAsset zhFont,
            Material zhOutlineMat,
            TMP_FontAsset lalezarFont)
        {
            PrewarmDynamicFontAtlas(db, "en", enFont, enOutlineMat);
            PrewarmDynamicFontAtlas(db, "vi", viFont, viOutlineMat);
            PrewarmDynamicFontAtlas(db, "ko", koFont, koOutlineMat);
            PrewarmDynamicFontAtlas(db, "ja", jaFont, jaOutlineMat);
            PrewarmDynamicFontAtlas(db, "zh", zhFont, zhOutlineMat);
            PrewarmDynamicFontAtlas(db, "vi", lalezarFont, null);
        }

        private static void PrewarmDynamicFontAtlas(
            LocalizationDatabase db,
            string langCode,
            TMP_FontAsset font,
            Material outlineMat)
        {
            if (db == null || font == null) return;
            if (font.atlasPopulationMode != AtlasPopulationMode.Dynamic) return;

            var fontSo = new SerializedObject(font);
            var clearProp = fontSo.FindProperty("m_ClearDynamicDataOnBuild");
            if (clearProp != null && clearProp.boolValue)
            {
                clearProp.boolValue = false;
                fontSo.ApplyModifiedPropertiesWithoutUndo();
            }

            string chars = CollectLanguageCharacters(db, langCode);
            font.TryAddCharacters(chars, out string missingCharacters, false);

            if (outlineMat != null && font.material != null)
            {
                SyncMaterialAtlasProperties(outlineMat, font.material);
                EditorUtility.SetDirty(outlineMat);
            }

            if (font.atlasTextures != null)
            {
                for (int i = 0; i < font.atlasTextures.Length; i++)
                {
                    if (font.atlasTextures[i] != null)
                        EditorUtility.SetDirty(font.atlasTextures[i]);
                }
            }

            EditorUtility.SetDirty(font);

            Debug.Log($"[Localization] Prewarmed '{langCode}' in '{font.name}': {chars.Length} unique chars requested, " +
                      $"lookupCount={font.characterLookupTable?.Count ?? 0}, atlasCount={font.atlasTextures?.Length ?? 0}, " +
                      $"missing={missingCharacters?.Length ?? 0}" +
                      (string.IsNullOrEmpty(missingCharacters) ? string.Empty : $" ({missingCharacters})"));
        }

        private static string CollectLanguageCharacters(LocalizationDatabase db, string langCode)
        {
            var uniqueChars = new System.Collections.Generic.HashSet<char>();
            var sb = new System.Text.StringBuilder(512);

            void AddChar(char c)
            {
                if (c < ' ') return;
                if (uniqueChars.Add(c))
                    sb.Append(c);
            }

            void AddChars(string source)
            {
                if (string.IsNullOrEmpty(source)) return;
                for (int i = 0; i < source.Length; i++)
                    AddChar(source[i]);
            }

            for (int c = 32; c <= 126; c++)
                AddChar((char)c);

            AddChars("–—…×÷°©™♥★✓→←「」『』、。・〜！？，。！？：；、“”‘’（）【】《》·");

            if (string.Equals(langCode, "vi", System.StringComparison.OrdinalIgnoreCase))
                AddChars(AllVietnameseCharacters);

            var languages = db.Languages;
            if (languages != null)
            {
                for (int i = 0; i < languages.Count; i++)
                {
                    var lang = languages[i];
                    if (lang != null && string.Equals(lang.code, langCode, System.StringComparison.OrdinalIgnoreCase))
                        AddChars(lang.displayName);
                }
            }

            var entries = db.Entries;
            if (entries != null)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    if (entry?.translations == null) continue;
                    for (int j = 0; j < entry.translations.Count; j++)
                    {
                        var pair = entry.translations[j];
                        if (pair != null && string.Equals(pair.code, langCode, System.StringComparison.OrdinalIgnoreCase))
                            AddChars(pair.text);
                    }
                }
            }

            return sb.ToString();
        }

        private static void SyncMaterialAtlasProperties(Material targetMat, Material baseMat)
        {
            if (targetMat == null || baseMat == null) return;

            if (baseMat.HasProperty(ShaderUtilities.ID_MainTex))
                targetMat.SetTexture(ShaderUtilities.ID_MainTex, baseMat.GetTexture(ShaderUtilities.ID_MainTex));
            if (baseMat.HasProperty(ShaderUtilities.ID_GradientScale))
                targetMat.SetFloat(ShaderUtilities.ID_GradientScale, baseMat.GetFloat(ShaderUtilities.ID_GradientScale));
            if (baseMat.HasProperty(ShaderUtilities.ID_TextureWidth))
                targetMat.SetFloat(ShaderUtilities.ID_TextureWidth, baseMat.GetFloat(ShaderUtilities.ID_TextureWidth));
            if (baseMat.HasProperty(ShaderUtilities.ID_TextureHeight))
                targetMat.SetFloat(ShaderUtilities.ID_TextureHeight, baseMat.GetFloat(ShaderUtilities.ID_TextureHeight));
            if (baseMat.HasProperty(ShaderUtilities.ID_ScaleRatio_A))
                targetMat.SetFloat(ShaderUtilities.ID_ScaleRatio_A, baseMat.GetFloat(ShaderUtilities.ID_ScaleRatio_A));
            if (baseMat.HasProperty(ShaderUtilities.ID_ScaleRatio_B))
                targetMat.SetFloat(ShaderUtilities.ID_ScaleRatio_B, baseMat.GetFloat(ShaderUtilities.ID_ScaleRatio_B));
            if (baseMat.HasProperty(ShaderUtilities.ID_ScaleRatio_C))
                targetMat.SetFloat(ShaderUtilities.ID_ScaleRatio_C, baseMat.GetFloat(ShaderUtilities.ID_ScaleRatio_C));
        }

        private static void SetLanguageElement(SerializedProperty elem, string code, string displayName, TMP_FontAsset font, Material outlineMat)
        {
            elem.FindPropertyRelative("code").stringValue = code;
            elem.FindPropertyRelative("displayName").stringValue = displayName;
            elem.FindPropertyRelative("fontAsset").objectReferenceValue = font;
            elem.FindPropertyRelative("fontMaterial").objectReferenceValue = font != null ? font.material : null;
            elem.FindPropertyRelative("outlineMaterial").objectReferenceValue = outlineMat;
            elem.FindPropertyRelative("fontScale").floatValue = 1.0f;
        }

        private static void EnsureMinimumAtlasSize(TMP_FontAsset font, int minSize)
        {
            if (font == null || font.atlasPopulationMode != AtlasPopulationMode.Dynamic) return;
            if (font.atlasWidth >= minSize && font.atlasHeight >= minSize) return;

            var fontSo = new SerializedObject(font);
            var wProp = fontSo.FindProperty("m_AtlasWidth");
            var hProp = fontSo.FindProperty("m_AtlasHeight");
            if (wProp != null) wProp.intValue = minSize;
            if (hProp != null) hProp.intValue = minSize;
            fontSo.ApplyModifiedPropertiesWithoutUndo();

            if (font.atlasTextures != null && font.atlasTextures.Length > 0 && font.atlasTextures[0] != null)
            {
                var tex0 = font.atlasTextures[0];
                if (tex0.width != minSize || tex0.height != minSize)
                {
                    tex0.Reinitialize(minSize, minSize);
                    tex0.Apply(false, false);
                }
            }

            font.ClearFontAssetData(false);

            if (font.material != null)
            {
                if (font.atlasTextures != null && font.atlasTextures.Length > 0 && font.atlasTextures[0] != null)
                    font.material.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTextures[0]);
                font.material.SetFloat(ShaderUtilities.ID_TextureWidth, minSize);
                font.material.SetFloat(ShaderUtilities.ID_TextureHeight, minSize);
                EditorUtility.SetDirty(font.material);
            }

            EditorUtility.SetDirty(font);
        }

        private static void EnableMultiAtlasIfDynamic(TMP_FontAsset font)
        {
            if (font == null) return;
            if (font.atlasPopulationMode == AtlasPopulationMode.Dynamic && !font.isMultiAtlasTexturesEnabled)
            {
                font.isMultiAtlasTexturesEnabled = true;
                EditorUtility.SetDirty(font);
            }
        }

        private static Material GetOrCreateOutlineMaterial(TMP_FontAsset font, string outlineMatPath, Material referenceOutlineMat)
        {
            if (font == null || font.material == null) return null;

            Material baseMat = font.material;
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(outlineMatPath);
            if (mat == null)
            {
                mat = new Material(baseMat)
                {
                    name = Path.GetFileNameWithoutExtension(outlineMatPath)
                };
                AssetDatabase.CreateAsset(mat, outlineMatPath);
            }
            else
            {
                mat.shader = baseMat.shader;
                SyncMaterialAtlasProperties(mat, baseMat);
            }

            float outlineWidth = 0.25f;
            Color outlineColor = Color.black;
            if (referenceOutlineMat != null)
            {
                if (referenceOutlineMat.HasProperty(ShaderUtilities.ID_OutlineWidth))
                    outlineWidth = referenceOutlineMat.GetFloat(ShaderUtilities.ID_OutlineWidth);
                if (referenceOutlineMat.HasProperty(ShaderUtilities.ID_OutlineColor))
                    outlineColor = referenceOutlineMat.GetColor(ShaderUtilities.ID_OutlineColor);
                mat.shaderKeywords = referenceOutlineMat.shaderKeywords;
            }

            if (mat.HasProperty(ShaderUtilities.ID_OutlineWidth))
                mat.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineWidth);
            if (mat.HasProperty(ShaderUtilities.ID_OutlineColor))
                mat.SetColor(ShaderUtilities.ID_OutlineColor, outlineColor);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ConfigureLanguageFallbacks(TMP_FontAsset genericFallback, params TMP_FontAsset[] fonts)
        {
            for (int i = 0; i < fonts.Length; i++)
            {
                var font = fonts[i];
                if (font == null) continue;

                var others = new List<TMP_FontAsset>();
                for (int j = 0; j < fonts.Length; j++)
                {
                    if (i != j && fonts[j] != null) others.Add(fonts[j]);
                }
                ConfigureExtraFontFallbacks(font, genericFallback, others.ToArray());
            }
        }

        private static void ConfigureExtraFontFallbacks(TMP_FontAsset font, TMP_FontAsset genericFallback, params TMP_FontAsset[] preferredFallbacks)
        {
            if (font == null) return;
            if (font.fallbackFontAssetTable == null)
                font.fallbackFontAssetTable = new List<TMP_FontAsset>();

            bool hadGenericFallback = genericFallback != null && font.fallbackFontAssetTable.Contains(genericFallback);
            bool changed = false;

            if (hadGenericFallback)
            {
                font.fallbackFontAssetTable.RemoveAll(f => f == null || f == genericFallback);
                changed = true;
            }

            for (int j = 0; j < preferredFallbacks.Length; j++)
            {
                var other = preferredFallbacks[j];
                if (other != null && other != font && !font.fallbackFontAssetTable.Contains(other))
                {
                    font.fallbackFontAssetTable.Add(other);
                    changed = true;
                }
            }

            if (hadGenericFallback && !font.fallbackFontAssetTable.Contains(genericFallback))
            {
                font.fallbackFontAssetTable.Add(genericFallback);
                changed = true;
            }

            if (changed)
                EditorUtility.SetDirty(font);
        }
    }
}
