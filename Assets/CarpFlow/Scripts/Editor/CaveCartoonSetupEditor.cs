#if UNITY_EDITOR
using CarpFlow.Gameplay;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Automatically configures the imported CaveCartoon 3D FBX, textures,
    /// URP cartoon material (CarpFlow/CaveCartoon3D), standalone prefab
    /// at Assets/CarpFlow/Models/CaveCartoon/CaveCartoon.prefab, and swaps it
    /// into Assets/CarpFlow/Prefabs/Mechanics/Cave.prefab for gameplay.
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
        private const string CaveGameplayPrefabPath = "Assets/CarpFlow/Prefabs/Mechanics/Cave.prefab";
        private const string ShaderName = "CarpFlow/CaveCartoon3D";
        private const string SetupPrefKey = "CarpFlow.CaveCartoonGameplaySwapV1Applied";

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
            Replace2DCaveWith3D();
            EditorPrefs.SetBool(SetupPrefKey, true);
            Debug.Log($"[CaveCartoonSetup] Ready & swapped into gameplay: {CaveGameplayPrefabPath}");
        }

        [MenuItem("Tools/CarpFlow/Replace 2D Cave With 3D Cave")]
        public static void Replace2DCaveWith3D()
        {
            var caveModelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (caveModelPrefab == null || mat == null)
            {
                Debug.LogWarning("[CaveCartoonSetup] Run 'Setup CaveCartoon 3D' first (missing prefab or material).");
                return;
            }

            var root = PrefabUtility.LoadPrefabContents(CaveGameplayPrefabPath);
            if (root == null)
            {
                Debug.LogWarning($"[CaveCartoonSetup] Could not load prefab: {CaveGameplayPrefabPath}");
                return;
            }

            try
            {
                // 1) Disable legacy 2D Body sprite
                var body = root.transform.Find("Body");
                if (body != null) body.gameObject.SetActive(false);

                // 2) Replace or add Model3D child oriented for top-down lane gameplay:
                //    Blender -Y (mouth) -> Unity +Y (up toward pond), tilted 12 deg toward camera (-Z)
                var oldModel = root.transform.Find("Model3D");
                if (oldModel != null) Object.DestroyImmediate(oldModel.gameObject);

                var modelObj = (GameObject)PrefabUtility.InstantiatePrefab(caveModelPrefab, root.transform);
                modelObj.name = "Model3D";
                modelObj.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                modelObj.transform.localRotation = Quaternion.Euler(0f, 180f, 180f);
                modelObj.transform.localScale = new Vector3(0.58f, 0.76f, 0.76f);

                var sg = modelObj.GetComponent<SortingGroup>();
                if (sg == null) sg = modelObj.AddComponent<SortingGroup>();
                sg.sortingOrder = -3;

                var mr = modelObj.GetComponentInChildren<MeshRenderer>(true);
                if (mr != null)
                {
                    mr.sharedMaterial = mat;
                    mr.sortingOrder = 0;
                }

                // 3) Wire CaveView.meshRenderer3D
                var view = root.GetComponent<CaveView>();
                if (view != null && mr != null)
                {
                    var so = new SerializedObject(view);
                    var prop = so.FindProperty("meshRenderer3D");
                    if (prop != null)
                    {
                        prop.objectReferenceValue = mr;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                // 4) Keep Count label cleanly in front of the 3D mossy rear dome
                var count = root.transform.Find("Count");
                if (count != null)
                {
                    if (count is RectTransform countRt)
                    {
                        countRt.anchoredPosition = new Vector2(0f, -0.34f);
                        var lp = countRt.localPosition;
                        lp.z = -1.2f;
                        countRt.localPosition = lp;
                    }
                    else
                    {
                        count.localPosition = new Vector3(0f, -0.34f, -1.2f);
                    }
                    var countTmp = count.GetComponent<TextMeshPro>();
                    if (countTmp != null) countTmp.sortingOrder = -2;
                }

                // 5) Move SpawnPoint to the upward-facing glowing cave mouth
                var spawn = root.transform.Find("SpawnPoint");
                if (spawn != null) spawn.localPosition = new Vector3(0f, 0.34f, 0f);

                PrefabUtility.SaveAsPrefabAsset(root, CaveGameplayPrefabPath);
                Debug.Log($"[CaveCartoonSetup] Swapped 3D Cave into {CaveGameplayPrefabPath}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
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
