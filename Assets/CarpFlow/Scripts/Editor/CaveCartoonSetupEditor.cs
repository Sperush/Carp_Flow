#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Automatically configures the imported CaveCartoon 3D FBX, textures,
    /// URP cartoon material (CarpFlow/CaveCartoon3D), and standalone prefab
    /// at Assets/CarpFlow/Models/CaveCartoon/CaveCartoon.prefab.
    /// Does not modify Assets/CarpFlow/Prefabs/Mechanics/Cave.prefab.
    /// </summary>
    [InitializeOnLoad]
    public static class CaveCartoonSetupEditor
    {
        private const string Folder = "Assets/CarpFlow/Models/CaveCartoon";
        private const string FbxPath = Folder + "/CaveCartoon.fbx";
        private const string AlbedoPath = Folder + "/CaveCartoon_Albedo.png";
        private const string EmissionPath = Folder + "/CaveCartoon_Emission.png";
        private const string MatPath = Folder + "/CaveCartoon.mat";
        private const string PrefabPath = Folder + "/CaveCartoon.prefab";
        private const string ShaderName = "CarpFlow/CaveCartoon3D";
        private const string SetupPrefKey = "CarpFlow.CaveCartoonSetupV1Applied";

        static CaveCartoonSetupEditor()
        {
            EditorApplication.delayCall += AutoSetupIfNeeded;
        }

        private static void AutoSetupIfNeeded()
        {
            if (EditorPrefs.GetBool(SetupPrefKey, false)) return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) == null) return;
            Setup();
        }

        [MenuItem("Tools/CarpFlow/Setup CaveCartoon 3D")]
        public static void Setup()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) == null)
            {
                Debug.LogWarning($"[CaveCartoonSetup] FBX not found at {FbxPath}");
                return;
            }

            ConfigureTexture(AlbedoPath, isEmission: false);
            ConfigureTexture(EmissionPath, isEmission: true);

            var modelImporter = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (modelImporter != null)
            {
                modelImporter.globalScale = 1f;
                modelImporter.importAnimation = false;
                modelImporter.animationType = ModelImporterAnimationType.None;
                modelImporter.materialImportMode = ModelImporterMaterialImportMode.None;
                modelImporter.SaveAndReimport();
            }

            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(AlbedoPath);
            var emission = AssetDatabase.LoadAssetAtPath<Texture2D>(EmissionPath);
            var shader = Shader.Find(ShaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[CaveCartoonSetup] Shader not found: {ShaderName}");
                return;
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetTexture("_BaseMap", albedo);
            mat.SetTexture("_EmissionMap", emission);
            mat.SetFloat("_EmissionStrength", 1.15f);
            mat.SetFloat("_Alpha", 1f);
            EditorUtility.SetDirty(mat);

            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxAsset != null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                try
                {
                    instance.name = "CaveCartoon";
                    foreach (var ren in instance.GetComponentsInChildren<Renderer>(true))
                    {
                        ren.sharedMaterial = mat;
                    }
                    PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }

            AssetDatabase.SaveAssets();
            EditorPrefs.SetBool(SetupPrefKey, true);
            Debug.Log($"[CaveCartoonSetup] Ready: {PrefabPath}");
        }

        private static void ConfigureTexture(string path, bool isEmission)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.alphaIsTransparency = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = isEmission ? 512 : 1024;
            ti.SaveAndReimport();
        }
    }
}
#endif
