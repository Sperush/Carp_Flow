using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>Configures and switches between the 3 Figma-sourced App Icon concepts in PlayerSettings.</summary>
    public static class CarpFlowAppIconMenu
    {
        public const string ConceptAPath = "Assets/CarpFlow/Art/AppIcons/logo_app_a_hero_koi.png";
        public const string ConceptBPath = "Assets/CarpFlow/Art/AppIcons/logo_app_b_dragon_koi.png";
        public const string ConceptCPath = "Assets/CarpFlow/Art/AppIcons/logo_app_c_trio_swirl.png";

        private static readonly string[] AllConceptPaths =
        {
            ConceptAPath,
            ConceptBPath,
            ConceptCPath,
        };

        [MenuItem("CarpFlow/App Icons/Apply Concept A — Hero Koi 3D (Recommended)", priority = 10)]
        public static void ApplyConceptA() => ApplyAppIcon(ConceptAPath, "Concept A (Hero Koi 3D)");

        [MenuItem("CarpFlow/App Icons/Apply Concept B — Dragon & Koi", priority = 11)]
        public static void ApplyConceptB() => ApplyAppIcon(ConceptBPath, "Concept B (Dragon & Koi)");

        [MenuItem("CarpFlow/App Icons/Apply Concept C — Trio Koi Swirl", priority = 12)]
        public static void ApplyConceptC() => ApplyAppIcon(ConceptCPath, "Concept C (Trio Koi Swirl)");

        public static void ConfigureAllAppIconImporters()
        {
            for (int i = 0; i < AllConceptPaths.Length; i++)
            {
                ConfigureImporter(AllConceptPaths[i]);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void ConfigureImporter(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath)) return;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(assetPath) is not TextureImporter importer) return;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }
            if (!importer.sRGBTexture)
            {
                importer.sRGBTexture = true;
                dirty = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }
            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                dirty = true;
            }
            if (importer.maxTextureSize != 2048)
            {
                importer.maxTextureSize = 2048;
                dirty = true;
            }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                dirty = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }
            if (importer.wrapMode != TextureWrapMode.Clamp)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                dirty = true;
            }

            if (dirty) importer.SaveAndReimport();
        }

        private static void ApplyAppIcon(string assetPath, string label)
        {
            ConfigureImporter(assetPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (tex == null)
            {
                Debug.LogError($"[AppIcons] Could not load Texture2D at '{assetPath}'.");
                return;
            }

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { tex }, IconKind.Application);
            ApplyPlatformIcons(NamedBuildTarget.Android, BuildTargetGroup.Android, tex);
            ApplyPlatformIcons(NamedBuildTarget.iOS, BuildTargetGroup.iOS, tex);

            AssetDatabase.SaveAssets();
            Debug.Log($"[AppIcons] Applied {label} ({tex.width}x{tex.height}) to PlayerSettings ({assetPath}).");
        }

        private static void ApplyPlatformIcons(NamedBuildTarget target, BuildTargetGroup group, Texture2D tex)
        {
            PlatformIconKind[] kinds;
            try
            {
                kinds = PlayerSettings.GetSupportedIconKindsForPlatform(group);
            }
            catch
            {
                return;
            }
            if (kinds == null || kinds.Length == 0) return;

            for (int k = 0; k < kinds.Length; k++)
            {
                PlatformIconKind kind = kinds[k];
                PlatformIcon[] slots = PlayerSettings.GetPlatformIcons(target, kind);
                if (slots == null || slots.Length == 0) continue;

                string kindLabel = kind.ToString();
                bool isAdaptive = kindLabel.IndexOf("Adaptive", StringComparison.OrdinalIgnoreCase) >= 0;

                if (isAdaptive)
                {
                    for (int s = 0; s < slots.Length; s++)
                    {
                        slots[s].SetTextures(tex, tex);
                    }
                }
                else
                {
                    slots[0].SetTexture(tex);
                    for (int s = 1; s < slots.Length; s++)
                    {
                        slots[s].SetTextures(Array.Empty<Texture2D>());
                    }
                }

                PlayerSettings.SetPlatformIcons(target, kind, slots);
            }
        }
    }
}
