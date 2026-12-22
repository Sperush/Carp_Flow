using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CarpFlow.Data;
using CarpFlow.Localization;
using CarpFlow.SecurityTools;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Full Android build size optimizer for Carp Flow (Phase 1 + Phase 2):
    /// - Pass A: Player/IL2CPP/Engine stripping settings + strip unused SENTIS_ANALYTICS_ENABLED define
    /// - Pass B: Tiered Android ASTC 6x6 / 8x8 texture compression &amp; maxTextureSize
    /// - Pass C: Android AudioImporter overrides (Vorbis quality 0.35, SFX Mono 22kHz, BGM Stereo 32kHz Streaming/CompressedInMemory)
    /// - Pass D1: Static bake PANTON-SPERUSH SDF (ASCII + Vietnamese + UI symbols + en/vi localization) and detach TTF source ref so 12.78 MB TTF is not shipped
    /// - Pass D2: Dynamic TMP font assets (clear pre-baked atlases + enable m_ClearDynamicDataOnBuild)
    /// - Pass E: 3D FBX model compression
    /// Also provides <see cref="BuildVerifyApk"/> for clean verification builds without mutating custom keystore settings.
    /// </summary>
    public static class CarpFlowBuildSizeOptimizer
    {
        private static readonly string[] TextureRoots =
        {
            "Assets/CarpFlow/Art",
            "Assets/CarpFlow/Models",
            "Assets/CarpFlow/Resources/Art",
            "Assets/Stylized 3D Animated Chests – FREE Demo",
        };

        private static readonly string[] AudioRoots =
        {
            "Assets/CarpFlow/Audio",
            "Assets/CarpFlow/Resources/Audio",
        };

        private const string VerifyApkPath = "Build/ADR/KoiFlow_Optimized_Verify.apk";
        private const string PantonSdfPath = "Assets/CarpFlow/Art/Fonts/PANTON-SPERUSH SDF.asset";
        private const string PantonTtfPath = "Assets/CarpFlow/Art/Fonts/PANTON-SPERUSH.ttf";

        [MenuItem("CarpFlow/Tools/Optimize Build Size (All)")]
        public static void OptimizeAll()
        {
            Debug.Log("[BuildSizeOptimizer] ===== STARTING FULL OPTIMIZATION =====");
            OptimizePlayerSettings();
            OptimizeTextures();
            OptimizeAudio();
            OptimizeStaticPantonFont();
            OptimizeDynamicTmpFonts();
            OptimizeModels();
            Debug.Log("[BuildSizeOptimizer] ===== FULL OPTIMIZATION COMPLETE =====");
        }

        [MenuItem("CarpFlow/Tools/Build Verify Optimized APK (Debug Signed)")]
        public static void BuildVerifyApk()
        {
            bool prevUseCustomKeystore = PlayerSettings.Android.useCustomKeystore;
            bool prevBuildAppBundle = EditorUserBuildSettings.buildAppBundle;
            BuildReport report = null;

            try
            {
                PlayerSettings.Android.useCustomKeystore = false;
                EditorUserBuildSettings.buildAppBundle = false;
                EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

                string[] scenes = EditorBuildSettings.scenes
                    .Where(s => s != null && s.enabled && !string.IsNullOrEmpty(s.path))
                    .Select(s => s.path)
                    .ToArray();

                string outDir = Path.GetDirectoryName(VerifyApkPath);
                if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
                    Directory.CreateDirectory(outDir);

                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = VerifyApkPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.None,
                };

                Debug.Log($"[BuildSizeOptimizer] Building verification APK -> {VerifyApkPath} ({scenes.Length} scenes, BuildOptions.None, debug signing in memory)...");
                CarpFlowSecurityBuildProcessor.PreparePreBuild(options.target, options.options);
                report = BuildPipeline.BuildPlayer(options);

                if (report != null)
                {
                    Debug.Log($"[BuildSizeOptimizer] Build result={report.summary.result}, totalSize={report.summary.totalSize / (1024f * 1024f):F2} MB, totalTime={report.summary.totalTime.TotalSeconds:F1}s, errors={report.summary.totalErrors}, warnings={report.summary.totalWarnings}");
                    LogTopPackedAssets(report, 25);
                }
            }
            finally
            {
                CarpFlowSecurityBuildProcessor.CleanupPostBuild();
                PlayerSettings.Android.useCustomKeystore = prevUseCustomKeystore;
                EditorUserBuildSettings.buildAppBundle = prevBuildAppBundle;
                // Intentionally do NOT call AssetDatabase.SaveAssets() here so ProjectSettings preserves androidUseCustomKeystore: 1.
            }

            if (Application.isBatchMode)
            {
                if (report == null || report.summary.result != BuildResult.Succeeded)
                {
                    Debug.LogError("[BuildSizeOptimizer] Verification APK build FAILED.");
                    EditorApplication.Exit(1);
                }
            }
        }

        public static void OptimizePlayerSettings()
        {
            var prevSubtarget = EditorUserBuildSettings.androidBuildSubtarget;
            var prevIl2CppGen = PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.Android);
            var prevStripEngine = PlayerSettings.stripEngineCode;
            var prevStripMesh = PlayerSettings.stripUnusedMeshComponents;
            var prevManagedStrip = PlayerSettings.GetManagedStrippingLevel(NamedBuildTarget.Android);

            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.stripUnusedMeshComponents = true;
            // Keep Managed Stripping Level at Medium to avoid breaking reflection-heavy ad/analytics SDKs.

            string definesRaw = PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android);
            bool sentisRemoved = false;
            if (!string.IsNullOrEmpty(definesRaw))
            {
                var tokens = definesRaw
                    .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => t.Trim())
                    .ToList();
                int removed = tokens.RemoveAll(t => string.Equals(t, "SENTIS_ANALYTICS_ENABLED", StringComparison.OrdinalIgnoreCase));
                if (removed > 0)
                {
                    PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, string.Join(";", tokens));
                    sentisRemoved = true;
                }
            }

            Debug.Log(
                $"[BuildSizeOptimizer][Pass A - PlayerSettings] " +
                $"subtarget: {prevSubtarget} -> {EditorUserBuildSettings.androidBuildSubtarget} | " +
                $"il2cppCodeGen: {prevIl2CppGen} -> {PlayerSettings.GetIl2CppCodeGeneration(NamedBuildTarget.Android)} | " +
                $"stripEngineCode: {prevStripEngine} -> {PlayerSettings.stripEngineCode} | " +
                $"stripUnusedMeshComponents: {prevStripMesh} -> {PlayerSettings.stripUnusedMeshComponents} | " +
                $"sentisDefineRemoved: {sentisRemoved} | " +
                $"managedStrippingLevel(unchanged): {prevManagedStrip}");
        }

        private static readonly string[] CrispUiChromeKeywords =
        {
            "card", "frame", "border", "panel", "pill", "btn", "badge", "modal",
            "tab", "slot", "bar", "box", "chip", "track", "fill", "excl",
            "header", "toast", "popup", "hero_bg", "info", "banner", "ribbon",
            "button", "strip", "row", "tile", "slider", "dialog", "ring", "outline",
            "avatar_frame", "dock", "tray", "field", "input", "status", "timestar",
            "prog_", "avatar", "plate", "tag_", "_tag", "mask", "podium", "crest",
            "shell", "spin_rim", "spin_wheel", "logo_carpflow", "_node_"
        };

        private static readonly string[] SoftOrBackdropKeywords =
        {
            "glow", "shadow", "aura", "_rays", "sunray", "flare", "sunburst", "vignette",
            "mist", "fog", "cloud", "particle", "v4_bg_", "bg_home", "bg_game",
            "bgr_", "water", "thumb", "poster", "heroposter", "v4_theme_hero_"
        };

        private static readonly string[] HighCrispChromeKeywords =
        {
            "card", "frame", "border", "pill", "btn", "badge", "hero_bg", "excl_ch",
            "slot", "tab", "chip", "track", "fill", "tile", "bar", "avatar_frame"
        };

        public static bool IsCrispUiChrome(string lowerPath, string fileLower)
        {
            if (!(lowerPath.Contains("/ui_v4/") || lowerPath.Contains("/themes_v4/") || lowerPath.Contains("/challengeevents/")))
                return false;

            if ((fileLower.Contains("border") || fileLower.Contains("mask")) &&
                !fileLower.Contains("glow") &&
                !fileLower.Contains("shadow"))
                return true;

            for (int i = 0; i < SoftOrBackdropKeywords.Length; i++)
            {
                if (fileLower.Contains(SoftOrBackdropKeywords[i]))
                    return false;
            }

            for (int i = 0; i < CrispUiChromeKeywords.Length; i++)
            {
                if (fileLower.Contains(CrispUiChromeKeywords[i]))
                    return true;
            }

            return false;
        }

        private static bool ContainsHighCrispChromeKeyword(string fileLower)
        {
            for (int i = 0; i < HighCrispChromeKeywords.Length; i++)
            {
                if (fileLower.Contains(HighCrispChromeKeywords[i]))
                    return true;
            }
            return false;
        }

        public static (TextureImporterFormat format, int maxSize) ClassifyTextureForAndroid(string assetPath, TextureImporter imp)
        {
            string norm = assetPath.Replace('\\', '/');
            string lower = norm.ToLowerInvariant();
            string fileLower = Path.GetFileNameWithoutExtension(norm).ToLowerInvariant();

            // 1. Frame-by-frame sprite animations (56+ frames -> huge savings at 256 ASTC_8x8)
            if (lower.Contains("/fishdifficult/") || lower.Contains("/koi_frame/"))
                return (TextureImporterFormat.ASTC_8x8, 256);

            // 2. Normal maps
            if (imp != null && imp.textureType == TextureImporterType.NormalMap)
                return (TextureImporterFormat.ASTC_6x6, 512);

            // 3. Crisp bordered / 9-sliced UI chrome (MUST run BEFORE glow/VFX and thumb/preview fallbacks so no border is ever downgraded!)
            bool isActiveUiFolder = lower.Contains("/ui_v4/") || lower.Contains("/themes_v4/") || lower.Contains("/challengeevents/");
            bool isLegacyActiveUi = lower.Contains("/art/ui/");
            bool has9Slice = imp != null && imp.spriteBorder != Vector4.zero;
            if ((has9Slice && (isActiveUiFolder || isLegacyActiveUi)) || (isActiveUiFolder && IsCrispUiChrome(lower, fileLower)))
            {
                int srcW = 1024, srcH = 1024;
                if (imp != null)
                    imp.GetSourceTextureWidthAndHeight(out srcW, out srcH);
                int maxDim = Mathf.Max(srcW, srcH);
                int nativeCap = maxDim <= 512 ? 512 : (maxDim <= 1024 ? 1024 : 2048);
                return (TextureImporterFormat.ASTC_4x4, nativeCap);
            }

            // 4. Glows / sunbursts / soft VFX / particles / shadows
            if (fileLower.Contains("glow") ||
                fileLower.Contains("sunburst") ||
                fileLower.Contains("_rays") ||
                fileLower.Contains("sunray") ||
                fileLower.Contains("aura") ||
                fileLower.Contains("flare") ||
                fileLower.Contains("vignette") ||
                fileLower.Contains("mist") ||
                fileLower.Contains("fog") ||
                fileLower.Contains("cloud") ||
                fileLower.Contains("shadow") ||
                fileLower.Contains("particle") ||
                fileLower.Contains("water_3x3") ||
                lower.Contains("/vfx/"))
                return (TextureImporterFormat.ASTC_8x8, 512);

            // 5. Thumbnails & chapter preview art (ASTC 6x6 @ 512 so art inside cards stays clean without 8x8 mush)
            if (fileLower.Contains("roadmap_thumb") || fileLower.Contains("thumb") || fileLower.Contains("preview"))
                return (TextureImporterFormat.ASTC_6x6, 512);

            // 5b. Theme unlock artwork (990x714 hero art inside unlock modal)
            if (fileLower.Contains("v4_theme_unlock_art_"))
                return (TextureImporterFormat.ASTC_6x6, 1024);

            // 6. Full-screen backdrops, backgrounds, water, hero banners
            if (fileLower.StartsWith("v4_bg_") ||
                fileLower.StartsWith("bg_") ||
                fileLower.StartsWith("bgr_") ||
                fileLower.Contains("water") ||
                lower.Contains("/backgrounds/") ||
                lower.Contains("/backdrops/") ||
                fileLower.Contains("v4_theme_hero_") ||
                fileLower.Contains("heroposter"))
                return (TextureImporterFormat.ASTC_8x8, 1024);

            // 7. Seasonal theme assets (/Themes_V4/ and /Themes/)
            if (lower.Contains("/themes_v4/") || lower.Contains("/themes/"))
            {
                if (fileLower.Contains("gate") || fileLower.Contains("panel_big"))
                    return (TextureImporterFormat.ASTC_8x8, 1024);
                return (TextureImporterFormat.ASTC_8x8, 512);
            }

            // 8. 3D Model textures
            if (lower.Contains("/models/") || lower.Contains("stylized 3d animated chests"))
                return (TextureImporterFormat.ASTC_6x6, 512);

            // 9. Large hero UI chrome (spin wheel/rim, big panels, modal frames, board/pond/gate/dragon/roadmap)
            if (lower.Contains("/ui_v4/") || lower.Contains("/ui/") || lower.Contains("/gameplay/") || lower.Contains("/popups/"))
            {
                if (fileLower.Contains("spin_rim") ||
                    fileLower.Contains("spin_wheel") ||
                    fileLower.Contains("panel_big") ||
                    fileLower.Contains("modal_frame") ||
                    fileLower.Contains("board") ||
                    fileLower.Contains("pond") ||
                    fileLower.Contains("gate") ||
                    fileLower.Contains("dragon") ||
                    fileLower.Contains("roadmap"))
                    return (TextureImporterFormat.ASTC_6x6, 1024);

                return (TextureImporterFormat.ASTC_6x6, 512);
            }

            // 10. Default fallback
            return (TextureImporterFormat.ASTC_6x6, 512);
        }

        public static void OptimizeTextures()
        {
            var validRoots = TextureRoots.Where(AssetDatabase.IsValidFolder).ToArray();
            if (validRoots.Length == 0)
            {
                Debug.Log("[BuildSizeOptimizer][Pass B - Textures] No valid texture roots found.");
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Texture2D", validRoots);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var toReimport = new List<TextureImporter>(guids.Length);

            int skippedIcons = 0;
            int uncompressedFixed = 0;
            int mipmapDisabled = 0;
            int astc6x6_512 = 0;
            int astc6x6_1024 = 0;
            int astc8x8_256 = 0;
            int astc8x8_512 = 0;
            int astc8x8_1024 = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (string.IsNullOrEmpty(path)) continue;
                    string norm = path.Replace('\\', '/');
                    if (!seen.Add(norm)) continue;

                    // Keep launcher/app icons crisp.
                    if (norm.StartsWith("Assets/CarpFlow/Art/AppIcons/", StringComparison.OrdinalIgnoreCase) ||
                        norm.Equals("Assets/CarpFlow/Art/logo_app.png", StringComparison.OrdinalIgnoreCase))
                    {
                        skippedIcons++;
                        continue;
                    }

                    var imp = AssetImporter.GetAtPath(norm) as TextureImporter;
                    if (imp == null) continue;

                    var (targetFmt, targetMax) = ClassifyTextureForAndroid(norm, imp);
                    if (targetFmt == TextureImporterFormat.ASTC_8x8)
                    {
                        if (targetMax <= 256) astc8x8_256++;
                        else if (targetMax <= 512) astc8x8_512++;
                        else astc8x8_1024++;
                    }
                    else
                    {
                        if (targetMax <= 512) astc6x6_512++;
                        else astc6x6_1024++;
                    }

                    bool dirty = false;

                    if (imp.textureCompression == TextureImporterCompression.Uncompressed)
                    {
                        imp.textureCompression = TextureImporterCompression.Compressed;
                        imp.crunchedCompression = false;
                        uncompressedFixed++;
                        dirty = true;
                    }

                    if (imp.textureType == TextureImporterType.Sprite && imp.mipmapEnabled)
                    {
                        imp.mipmapEnabled = false;
                        mipmapDisabled++;
                        dirty = true;
                    }

                    int targetQuality = (targetFmt == TextureImporterFormat.ASTC_4x4 || targetFmt == TextureImporterFormat.ASTC_5x5) ? 100 : 50;
                    var android = imp.GetPlatformTextureSettings("Android");
                    bool needsAndroid =
                        !android.overridden ||
                        android.maxTextureSize != targetMax ||
                        android.format != targetFmt ||
                        android.compressionQuality != targetQuality ||
                        android.resizeAlgorithm != TextureResizeAlgorithm.Mitchell;

                    if (needsAndroid)
                    {
                        android.name = "Android";
                        android.overridden = true;
                        android.maxTextureSize = targetMax;
                        android.format = targetFmt;
                        android.compressionQuality = targetQuality;
                        android.resizeAlgorithm = TextureResizeAlgorithm.Mitchell;
                        imp.SetPlatformTextureSettings(android);
                        dirty = true;
                    }

                    if (dirty)
                        toReimport.Add(imp);
                }

                for (int i = 0; i < toReimport.Count; i++)
                {
                    toReimport[i].SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            Debug.Log(
                $"[BuildSizeOptimizer][Pass B - Textures] scanned={seen.Count}, reimported={toReimport.Count}, " +
                $"uncompressedFixed={uncompressedFixed}, mipmapDisabled={mipmapDisabled}, " +
                $"astc8x8(256={astc8x8_256}, 512={astc8x8_512}, 1024={astc8x8_1024}), " +
                $"astc6x6(512={astc6x6_512}, 1024={astc6x6_1024}), skippedIcons={skippedIcons}");
        }

        public static void OptimizeAudio()
        {
            var validRoots = AudioRoots.Where(AssetDatabase.IsValidFolder).ToArray();
            if (validRoots.Length == 0)
            {
                Debug.Log("[BuildSizeOptimizer][Pass C - Audio] No valid audio roots found.");
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:AudioClip", validRoots);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var toReimport = new List<AudioImporter>(guids.Length);

            int bgmStreamingCount = 0;
            int bgmStemCount = 0;
            int sfxMonoCount = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (string.IsNullOrEmpty(path)) continue;
                    string norm = path.Replace('\\', '/');
                    if (!seen.Add(norm)) continue;

                    var imp = AssetImporter.GetAtPath(norm) as AudioImporter;
                    if (imp == null) continue;

                    string fileName = Path.GetFileName(norm);
                    bool isBgm =
                        fileName.StartsWith("BGM_", StringComparison.OrdinalIgnoreCase) ||
                        fileName.StartsWith("bgm_", StringComparison.OrdinalIgnoreCase);
                    bool isSyncedBgmStem =
                        fileName.Equals("BGM_GAME_FLOW.wav", StringComparison.OrdinalIgnoreCase) ||
                        fileName.StartsWith("BGM_STEM_", StringComparison.OrdinalIgnoreCase);

                    bool targetMono = !isBgm;
                    var targetLoad = isBgm
                        ? (isSyncedBgmStem ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.Streaming)
                        : AudioClipLoadType.DecompressOnLoad;
                    uint targetSampleRate = isBgm ? 32000u : 22050u;
                    const float targetAndroidQuality = 0.35f;
                    const float targetDefaultQuality = 0.45f;

                    if (isBgm)
                    {
                        if (isSyncedBgmStem) bgmStemCount++;
                        else bgmStreamingCount++;
                    }
                    else
                    {
                        sfxMonoCount++;
                    }

                    bool dirty = false;
                    var defaultSettings = imp.defaultSampleSettings;
                    if (imp.forceToMono != targetMono ||
                        defaultSettings.loadType != targetLoad ||
                        defaultSettings.compressionFormat != AudioCompressionFormat.Vorbis ||
                        Mathf.Abs(defaultSettings.quality - targetDefaultQuality) > 0.02f)
                    {
                        imp.forceToMono = targetMono;
                        defaultSettings.loadType = targetLoad;
                        defaultSettings.compressionFormat = AudioCompressionFormat.Vorbis;
                        defaultSettings.quality = targetDefaultQuality;
                        imp.defaultSampleSettings = defaultSettings;
                        dirty = true;
                    }

                    bool hasAndroid = imp.ContainsSampleSettingsOverride("Android");
                    var android = hasAndroid ? imp.GetOverrideSampleSettings("Android") : defaultSettings;
                    if (!hasAndroid ||
                        android.loadType != targetLoad ||
                        android.compressionFormat != AudioCompressionFormat.Vorbis ||
                        Mathf.Abs(android.quality - targetAndroidQuality) > 0.02f ||
                        android.sampleRateSetting != AudioSampleRateSetting.OverrideSampleRate ||
                        android.sampleRateOverride != targetSampleRate)
                    {
                        android.loadType = targetLoad;
                        android.compressionFormat = AudioCompressionFormat.Vorbis;
                        android.quality = targetAndroidQuality;
                        android.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                        android.sampleRateOverride = targetSampleRate;
                        imp.SetOverrideSampleSettings("Android", android);
                        dirty = true;
                    }

                    if (dirty)
                        toReimport.Add(imp);
                }

                for (int i = 0; i < toReimport.Count; i++)
                {
                    toReimport[i].SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            Debug.Log(
                $"[BuildSizeOptimizer][Pass C - Audio] scanned={seen.Count}, reimported={toReimport.Count}, " +
                $"bgmStreaming={bgmStreamingCount}, bgmStemsCompressedInMem={bgmStemCount}, sfxMono22kHz={sfxMonoCount}");
        }

        public static void OptimizeStaticPantonFont()
        {
            var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PantonSdfPath);
            var ttf = AssetDatabase.LoadAssetAtPath<Font>(PantonTtfPath);
            if (fontAsset == null || ttf == null)
            {
                Debug.LogError($"[BuildSizeOptimizer][Pass D1 - PantonStatic] Missing fontAsset ({fontAsset != null}) or ttf ({ttf != null}).");
                return;
            }

            string charSet = BuildPantonCharacterSet();
            Debug.Log($"[BuildSizeOptimizer][Pass D1 - PantonStatic] Preparing static bake with {charSet.Length} unique characters...");

            int width = 2048;
            int height = 1024;
            string missing = string.Empty;
            BakePantonOnce(fontAsset, ttf, charSet, width, height, out missing);

            if ((fontAsset.characterTable == null || fontAsset.characterTable.Count < 200) ||
                GetMissingCriticalGlyphs(missing).Count > 0 ||
                (fontAsset.atlasTextures != null && fontAsset.atlasTextures.Length > 1))
            {
                width = 2048;
                height = 2048;
                Debug.Log($"[BuildSizeOptimizer][Pass D1 - PantonStatic] Retrying bake at {width}x{height} to fit all glyphs in single atlas...");
                BakePantonOnce(fontAsset, ttf, charSet, width, height, out missing);
            }

            if (fontAsset.characterTable == null || fontAsset.characterTable.Count < 200)
            {
                Debug.LogError($"[BuildSizeOptimizer][Pass D1 - PantonStatic] Bake failed or too few glyphs ({fontAsset.characterTable?.Count ?? 0}). Aborting detach of TTF.");
                return;
            }

            // Fail-safe: ensure no basic ASCII or Vietnamese character is missing before detaching TTF.
            var missingCritical = GetMissingCriticalGlyphs(missing);
            if (missingCritical.Count > 0)
            {
                Debug.LogError($"[BuildSizeOptimizer][Pass D1 - PantonStatic] Missing {missingCritical.Count} critical ASCII/Vietnamese glyphs: '{new string(missingCritical.ToArray())}'. Aborting detach of TTF.");
                return;
            }

            // Switch to Static and detach sourceFontFile so 12.78 MB PANTON-SPERUSH.ttf is NOT shipped in the APK.
            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;
            var so = new SerializedObject(fontAsset);
            var clearProp = so.FindProperty("m_ClearDynamicDataOnBuild");
            if (clearProp != null) clearProp.boolValue = false;
            var multiProp = so.FindProperty("m_IsMultiAtlasTexturesEnabled");
            if (multiProp != null) multiProp.boolValue = false;
            var srcObjProp = so.FindProperty("m_SourceFontFile");
            if (srcObjProp != null) srcObjProp.objectReferenceValue = null;
            var srcGuidProp = so.FindProperty("m_SourceFontFileGUID");
            if (srcGuidProp != null) srcGuidProp.stringValue = string.Empty;
            var modeProp = so.FindProperty("m_AtlasPopulationMode");
            if (modeProp != null) modeProp.intValue = (int)AtlasPopulationMode.Static;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssetIfDirty(fontAsset);

            // Read back verification
            var verifySo = new SerializedObject(fontAsset);
            var verifySrc = verifySo.FindProperty("m_SourceFontFile")?.objectReferenceValue;
            var verifyGuid = verifySo.FindProperty("m_SourceFontFileGUID")?.stringValue ?? string.Empty;
            var verifyMode = (AtlasPopulationMode)(verifySo.FindProperty("m_AtlasPopulationMode")?.intValue ?? -1);
            var verifyClear = verifySo.FindProperty("m_ClearDynamicDataOnBuild")?.boolValue ?? true;
            long assetBytes = File.Exists(PantonSdfPath) ? new FileInfo(PantonSdfPath).Length : 0L;

            Debug.Log(
                $"[BuildSizeOptimizer][Pass D1 - PantonStatic] BAKED & DETACHED {PantonSdfPath} | " +
                $"size={assetBytes / (1024f * 1024f):F2} MB | atlas={width}x{height} [{FormatAtlasList(fontAsset.atlasTextures)}] | " +
                $"glyphs={fontAsset.characterTable.Count} | missingCount={missing.Length} missing='{missing}' | " +
                $"mode={verifyMode}, clearOnBuild={verifyClear}, sourceFontNull={verifySrc == null}, sourceGuid='{verifyGuid}'");
        }

        private static List<char> GetMissingCriticalGlyphs(string missing)
        {
            var list = new List<char>();
            if (string.IsNullOrEmpty(missing)) return list;
            const string viChars =
                "ÀÁÂÃÈÉÊÌÍÒÓÔÕÙÚÝàáâãèéêìíòóôõùúý" +
                "ĂăĐđĨĩŨũƠơƯư" +
                "ẠạẢảẤấẦầẨẩẪẫẬậẮắẰằẲẳẴẵẶặ" +
                "ẸẹẺẻẼẽẾếỀềỂểỄễỆệ" +
                "ỈỉỊị" +
                "ỌọỎỏỐốỒồỔổỖỗỘộỚớỜờỞởỠỡỢợ" +
                "ỤụỦủỨứỪừỬửỮữỰự" +
                "ỲỳỴỵỶỷỸỹ";
            foreach (char c in missing)
            {
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || viChars.IndexOf(c) >= 0)
                    list.Add(c);
            }
            return list;
        }

        private static bool BakePantonOnce(TMP_FontAsset fontAsset, Font ttf, string charSet, int width, int height, out string missing)
        {
            var so = new SerializedObject(fontAsset);
            var srcObjProp = so.FindProperty("m_SourceFontFile");
            if (srcObjProp != null) srcObjProp.objectReferenceValue = ttf;
            var srcGuidProp = so.FindProperty("m_SourceFontFileGUID");
            if (srcGuidProp != null) srcGuidProp.stringValue = AssetDatabase.AssetPathToGUID(PantonTtfPath);
            var wProp = so.FindProperty("m_AtlasWidth");
            if (wProp != null) wProp.intValue = width;
            var hProp = so.FindProperty("m_AtlasHeight");
            if (hProp != null) hProp.intValue = height;
            var modeProp = so.FindProperty("m_AtlasPopulationMode");
            if (modeProp != null) modeProp.intValue = (int)AtlasPopulationMode.Dynamic;
            var clearProp = so.FindProperty("m_ClearDynamicDataOnBuild");
            if (clearProp != null) clearProp.boolValue = false;
            var multiProp = so.FindProperty("m_IsMultiAtlasTexturesEnabled");
            if (multiProp != null) multiProp.boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();

            fontAsset.ClearFontAssetData(setAtlasSizeToZero: false);
            if (fontAsset.atlasTexture != null && (fontAsset.atlasTexture.width != width || fontAsset.atlasTexture.height != height))
            {
                fontAsset.atlasTexture.Reinitialize(width, height);
            }
            fontAsset.ReadFontAssetDefinition();
            return fontAsset.TryAddCharacters(charSet, out missing);
        }

        private static string BuildPantonCharacterSet()
        {
            var chars = new SortedSet<char>();

            // Printable ASCII
            for (char c = (char)32; c <= (char)126; c++)
                chars.Add(c);

            // Full Vietnamese alphabet (upper & lower)
            const string viChars =
                "ÀÁÂÃÈÉÊÌÍÒÓÔÕÙÚÝàáâãèéêìíòóôõùúý" +
                "ĂăĐđĨĩŨũƠơƯư" +
                "ẠạẢảẤấẦầẨẩẪẫẬậẮắẰằẲẳẴẵẶặ" +
                "ẸẹẺẻẼẽẾếỀềỂểỄễỆệ" +
                "ỈỉỊị" +
                "ỌọỎỏỐốỒồỔổỖỗỘộỚớỜờỞởỠỡỢợ" +
                "ỤụỦủỨứỪừỬửỮữỰự" +
                "ỲỳỴỵỶỷỸỹ";
            foreach (char c in viChars) chars.Add(c);

            // Common UI symbols
            const string symbols = "₫€£¥©®™•…—–×÷±∞★☆♥♦♣♠✓✗✕→←↑↓▲▼►◄°%‰§";
            foreach (char c in symbols) chars.Add(c);

            // All en/vi characters from LocalizationDatabase
            var locDb = AssetDatabase.LoadAssetAtPath<LocalizationDatabase>("Assets/CarpFlow/Resources/Localization/LocalizationDatabase.asset");
            if (locDb != null && locDb.Entries != null)
            {
                for (int i = 0; i < locDb.Entries.Count; i++)
                {
                    var entry = locDb.Entries[i];
                    if (entry == null) continue;
                    AddStringChars(chars, entry.key);
                    if (entry.translations == null) continue;
                    for (int t = 0; t < entry.translations.Count; t++)
                    {
                        var tr = entry.translations[t];
                        if (string.Equals(tr.code, "en", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(tr.code, "vi", StringComparison.OrdinalIgnoreCase))
                        {
                            AddStringChars(chars, tr.text);
                        }
                    }
                }
            }

            // FishCollectionConfig display strings
            var fishCfg = AssetDatabase.LoadAssetAtPath<FishCollectionConfig>("Assets/CarpFlow/Data/FishCollectionConfig.asset");
            if (fishCfg != null && fishCfg.fishList != null)
            {
                for (int i = 0; i < fishCfg.fishList.Count; i++)
                {
                    var f = fishCfg.fishList[i];
                    if (f == null) continue;
                    AddStringChars(chars, f.displayName);
                    AddStringChars(chars, f.title);
                    AddStringChars(chars, f.description);
                }
            }

            // ChapterMonetizationConfig display strings
            var chapCfg = AssetDatabase.LoadAssetAtPath<ChapterMonetizationConfig>("Assets/CarpFlow/Data/ChapterMonetizationConfig.asset");
            if (chapCfg != null && chapCfg.chapters != null)
            {
                for (int i = 0; i < chapCfg.chapters.Count; i++)
                {
                    var ch = chapCfg.chapters[i];
                    if (ch == null) continue;
                    AddStringChars(chars, ch.themeName);
                    AddStringChars(chars, ch.themeSubtitle);
                    AddStringChars(chars, ch.exclusiveSoundTitle);
                    AddStringChars(chars, ch.exclusiveSoundSubtitle);
                    AddStringChars(chars, ch.basicPriceLabel);
                    AddStringChars(chars, ch.bundlePriceLabel);
                    AddStringChars(chars, ch.shopPriceLabel);
                }
            }

            var sb = new StringBuilder(chars.Count);
            foreach (char c in chars)
            {
                if (!char.IsControl(c))
                    sb.Append(c);
            }
            return sb.ToString();
        }

        private static void AddStringChars(SortedSet<char> target, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (!char.IsControl(c) && !char.IsSurrogate(c))
                    target.Add(c);
            }
        }

        public static void OptimizeDynamicTmpFonts()
        {
            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { "Assets/CarpFlow" });
            int processed = 0;
            int cleared = 0;
            int skipped = 0;

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
                if (fontAsset == null) continue;
                processed++;

                if (fontAsset.atlasPopulationMode != AtlasPopulationMode.Dynamic)
                {
                    Debug.Log($"[BuildSizeOptimizer][Pass D2 - Font] SKIP (not Dynamic: {fontAsset.atlasPopulationMode}): {path}");
                    skipped++;
                    continue;
                }

                if (fontAsset.sourceFontFile == null)
                {
                    Debug.LogWarning($"[BuildSizeOptimizer][Pass D2 - Font] SKIP (sourceFontFile is null): {path}");
                    skipped++;
                    continue;
                }

                string srcPath = AssetDatabase.GetAssetPath(fontAsset.sourceFontFile);
                var ttfImporter = AssetImporter.GetAtPath(srcPath) as TrueTypeFontImporter;
                if (ttfImporter == null || !ttfImporter.includeFontData)
                {
                    Debug.LogWarning($"[BuildSizeOptimizer][Pass D2 - Font] SKIP (includeFontData=false or non-TTF): {path} -> {srcPath}");
                    skipped++;
                    continue;
                }

                long beforeBytes = File.Exists(path) ? new FileInfo(path).Length : 0L;
                string beforeAtlases = FormatAtlasList(fontAsset.atlasTextures);

                var so = new SerializedObject(fontAsset);
                var clearProp = so.FindProperty("m_ClearDynamicDataOnBuild");
                if (clearProp != null)
                {
                    clearProp.boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                fontAsset.ClearFontAssetData(setAtlasSizeToZero: true);
                EditorUtility.SetDirty(fontAsset);
                AssetDatabase.SaveAssetIfDirty(fontAsset);

                // Read back to verify persistence
                var verifySo = new SerializedObject(fontAsset);
                bool verifyClearFlag = verifySo.FindProperty("m_ClearDynamicDataOnBuild")?.boolValue ?? false;
                long afterBytes = File.Exists(path) ? new FileInfo(path).Length : 0L;
                string afterAtlases = FormatAtlasList(fontAsset.atlasTextures);

                Debug.Log(
                    $"[BuildSizeOptimizer][Pass D2 - Font] CLEARED {path} | " +
                    $"size: {beforeBytes / (1024f * 1024f):F2} MB -> {afterBytes / (1024f * 1024f):F2} MB | " +
                    $"atlases: [{beforeAtlases}] -> [{afterAtlases}] | " +
                    $"m_ClearDynamicDataOnBuild={verifyClearFlag}, mode={fontAsset.atlasPopulationMode}, " +
                    $"atlasCfg={fontAsset.atlasWidth}x{fontAsset.atlasHeight}, hasSourceFont={fontAsset.sourceFontFile != null}");
                cleared++;
            }

            Debug.Log($"[BuildSizeOptimizer][Pass D2 - Fonts] scanned={processed}, cleared={cleared}, skipped={skipped}");
        }

        public static void OptimizeModels()
        {
            if (!AssetDatabase.IsValidFolder("Assets/CarpFlow/Models")) return;

            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets/CarpFlow/Models" });
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var toReimport = new List<ModelImporter>(guids.Length);

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (string.IsNullOrEmpty(path)) continue;
                    string norm = path.Replace('\\', '/');
                    if (!seen.Add(norm)) continue;

                    var imp = AssetImporter.GetAtPath(norm) as ModelImporter;
                    if (imp == null) continue;

                    var targetMeshComp = norm.IndexOf("chinese-dragon", StringComparison.OrdinalIgnoreCase) >= 0
                        ? ModelImporterMeshCompression.High
                        : ModelImporterMeshCompression.Medium;

                    bool dirty = false;
                    if (imp.importCameras) { imp.importCameras = false; dirty = true; }
                    if (imp.importLights) { imp.importLights = false; dirty = true; }
                    if (imp.animationCompression != ModelImporterAnimationCompression.Optimal)
                    {
                        imp.animationCompression = ModelImporterAnimationCompression.Optimal;
                        dirty = true;
                    }
                    if (imp.meshCompression != targetMeshComp)
                    {
                        imp.meshCompression = targetMeshComp;
                        dirty = true;
                    }

                    if (dirty)
                        toReimport.Add(imp);
                }

                for (int i = 0; i < toReimport.Count; i++)
                {
                    toReimport[i].SaveAndReimport();
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            Debug.Log($"[BuildSizeOptimizer][Pass E - Models] scanned={seen.Count}, reimported={toReimport.Count}");
        }

        private static string FormatAtlasList(Texture2D[] textures)
        {
            if (textures == null || textures.Length == 0) return "none";
            var parts = new List<string>(textures.Length);
            for (int i = 0; i < textures.Length; i++)
            {
                var t = textures[i];
                parts.Add(t != null ? $"{t.width}x{t.height}" : "null");
            }
            return string.Join(",", parts);
        }

        private static void LogTopPackedAssets(BuildReport report, int topCount)
        {
            if (report == null || report.packedAssets == null) return;
            var all = new List<(ulong size, string path)>(512);
            foreach (var pa in report.packedAssets)
            {
                if (pa == null || pa.contents == null) continue;
                foreach (var entry in pa.contents)
                {
                    all.Add((entry.packedSize, entry.sourceAssetPath));
                }
            }
            all.Sort((a, b) => b.size.CompareTo(a.size));
            int n = Math.Min(topCount, all.Count);
            Debug.Log($"[BuildSizeOptimizer] Top {n} Packed Assets (BuildReport):");
            for (int i = 0; i < n; i++)
            {
                Debug.Log($"  {i + 1,2}. {all[i].size / (1024f * 1024f),6:F2} MB | {all[i].path}");
            }
        }
    }
}
