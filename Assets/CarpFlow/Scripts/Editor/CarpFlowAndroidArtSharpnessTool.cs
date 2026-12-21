using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Optimizes Android texture compression (ASTC), build subtarget, and max texture sizes
    /// so UI and 2D art stay crisp while keeping Android APK/AAB size compact.
    /// </summary>
    public static class CarpFlowAndroidArtSharpnessTool
    {
        private static readonly (string path, int maxSize)[] DownscaledKeyTextures =
        {
            ("Assets/CarpFlow/Art/Backgrounds/water.png", 1024),
            ("Assets/CarpFlow/Art/Backgrounds/bar_bottom_game.png", 1024),
            ("Assets/CarpFlow/Art/Gameplay/Dragon.png", 1024),
            ("Assets/CarpFlow/Art/Themes/Christmas/water.png", 1024),
            ("Assets/CarpFlow/Art/Themes/Christmas/bar_bottom_game.png", 1024),
            ("Assets/CarpFlow/Art/Themes/Tet/water.png", 1024),
            ("Assets/CarpFlow/Art/Themes/Tet/bar_bottom_game.png", 1024),
            ("Assets/CarpFlow/Art/UI/level_node_current.png", 512),
            ("Assets/CarpFlow/Art/UI/level_node_done.png", 512),
        };

        [MenuItem("CarpFlow/Tools/Optimize Android Art Sharpness")]
        public static void OptimizeAll()
        {
            int fixedSizes = PrepareAndroidSubtargetAndMaxSizes();
            int updated = 0;
            updated += ApplyAndroidAstc6x6ToFolder("Assets/CarpFlow/Art/Backgrounds");
            updated += ApplyAndroidAstc6x6ToFolder("Assets/CarpFlow/Art/Gameplay");
            updated += ApplyAndroidAstc6x6ToFolder("Assets/CarpFlow/Art/UI");
            updated += ApplyAndroidAstc6x6ToFolder("Assets/CarpFlow/Art/Themes");
            updated += ApplyAndroidAstc6x6ToFolder("Assets/CarpFlow/Art/UI_V4");
            updated += ApplyAndroidAstc6x6ToFolder("Assets/CarpFlow/Art/Themes_V4");
            AssetDatabase.SaveAssets();
            Debug.Log($"[AndroidArtSharpness] Complete: subtarget={EditorUserBuildSettings.androidBuildSubtarget}, maxSizeUpdated={fixedSizes}, astcUpdated={updated}");
        }

        public static int PrepareAndroidSubtargetAndMaxSizes()
        {
            if (EditorUserBuildSettings.androidBuildSubtarget != MobileTextureSubtarget.ASTC)
                EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

            int changed = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var (path, targetMaxSize) in DownscaledKeyTextures)
                {
                    var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp == null) continue;
                    if (imp.maxTextureSize > targetMaxSize)
                    {
                        imp.maxTextureSize = targetMaxSize;
                        imp.SaveAndReimport();
                        changed++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
            return changed;
        }

        public static int ApplyAndroidAstc4x4ToFolder(string folderPath)
        {
            return ApplyAndroidAstc6x6ToFolder(folderPath);
        }

        public static int ApplyAndroidAstc6x6ToFolder(string folderPath)
        {
            if (!AssetDatabase.IsValidFolder(folderPath)) return 0;

            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { folderPath });
            var toReimport = new List<TextureImporter>();

            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (string guid in guids)
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                    if (string.IsNullOrEmpty(assetPath)) continue;

                    var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (imp == null) continue;

                    bool dirty = false;
                    if (imp.textureCompression == TextureImporterCompression.Uncompressed)
                    {
                        imp.textureCompression = TextureImporterCompression.Compressed;
                        imp.crunchedCompression = false;
                        dirty = true;
                    }

                    if (imp.textureType == TextureImporterType.Sprite && imp.mipmapEnabled)
                    {
                        imp.mipmapEnabled = false;
                        dirty = true;
                    }

                    bool isV4Folder =
                        assetPath.IndexOf("/UI_V4/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        assetPath.IndexOf("/Themes_V4/", StringComparison.OrdinalIgnoreCase) >= 0;
                    var (targetFmt, targetMax) = CarpFlowBuildSizeOptimizer.ClassifyTextureForAndroid(assetPath, imp);
                    if (!isV4Folder && targetFmt == TextureImporterFormat.ASTC_8x8)
                    {
                        // Keep key consistency across all folders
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

            return toReimport.Count;
        }
    }
}
