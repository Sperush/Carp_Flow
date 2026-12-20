#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using CarpFlow.Data;
using CarpFlow.Gameplay;
using CarpFlow.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Automatically configures the imported KoiCartoon FBX, albedo texture, custom URP cartoon shader
    /// material (CarpFlow/KoiCartoon3D), AnimatorController (idle / swim / jumb), KoiCartoon.prefab,
    /// and replaces the 2D sprite body inside Assets/CarpFlow/Prefabs/Fish.prefab with the 3D Koi.
    /// Can also be re-run manually from Tools -> CarpFlow.
    /// </summary>
    [InitializeOnLoad]
    public static class KoiCartoonSetupEditor
    {
        private const string Folder = "Assets/CarpFlow/Models/KoiCartoon";
        private const string FbxPath = Folder + "/KoiCartoon.fbx";
        private const string TexPath = Folder + "/KoiCartoon_Albedo.png";
        private const string MatPath = Folder + "/KoiCartoon.mat";
        private const string CtrlPath = Folder + "/KoiCartoon.controller";
        private const string PrefabPath = Folder + "/KoiCartoon.prefab";
        private const string FishPrefabPath = "Assets/CarpFlow/Prefabs/Fish.prefab";
        private const string CartoonShaderName = "CarpFlow/KoiCartoon3D";
        private const string SetupSessionKey = "CarpFlow.KoiCartoonSetupRan";
        private const string ReplaceSessionKey = "CarpFlow.Fish3DReplaceRan";
        private const string ReplaceUISessionKey = "CarpFlow.Replace2DUIRan";
        private const string AnimFixV2SessionKey = "CarpFlow.KoiCartoonAnimFixV2Ran";
        private const string ShardLayoutV3PrefKey = "CarpFlow.ShardKoiLayoutV3Applied";
        private const string HomePond3DScenePrefKey = "CarpFlow.HomePond3DSceneV1Applied";
        private const string FishUnlockIconPrefKey = "CarpFlow.FishUnlockIconV1Applied";
        private const string DarkPanelFishSortingPrefKey = "CarpFlow.DarkPanelFishSortingV2Applied";
        private const string RemoveExpLabelPillPrefKey = "CarpFlow.RemoveExpLabelPillV1Applied";
        private const int HomePondLayer = 14;

        private const string UiDir = "Assets/CarpFlow/Art/Gameplay/KoiCartoon3D_UI";
        private const string UiFramesDir = UiDir + "/Frames";
        private const string IconPngPath = UiDir + "/KoiCartoon_Icon.png";
        private const string ShardPngPath = UiDir + "/KoiCartoon_Shard.png";
        private const string RainbowPngPath = UiDir + "/KoiCartoon_Rainbow.png";
        private const string LockedSilPngPath = UiDir + "/KoiCartoon_LockedSilhouette.png";

        private const string FishCollectionConfigPath = "Assets/CarpFlow/Data/FishCollectionConfig.asset";
        private const string GameConfigPath = "Assets/CarpFlow/Data/GameConfig.asset";
        private const string LuckySpinConfigPath = "Assets/CarpFlow/Data/LuckySpinConfig.asset";
        private const string SlotPrefabPath = "Assets/CarpFlow/Prefabs/Slot.prefab";
        private const string KoiTintMatPath = "Assets/CarpFlow/Shaders/KoiTint.mat";
        private const string KoiTintUIMatPath = "Assets/CarpFlow/Shaders/CarpFlow_UI_KoiTintUI.mat";
        private const string KoiTintRainbowMatPath = "Assets/CarpFlow/Shaders/KoiTintUI_Rainbow.mat";
        private const string DragonTintMatPath = "Assets/CarpFlow/Shaders/DragonTint.mat";

        static KoiCartoonSetupEditor()
        {
            EditorApplication.delayCall += AutoSetupIfNeeded;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += AutoSetupIfNeeded;
        }

        private static void AutoSetupIfNeeded()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) == null)
                return;

            if (!SessionState.GetBool(SetupSessionKey, false))
            {
                SessionState.SetBool(SetupSessionKey, true);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
                    Setup();
            }

            if (!SessionState.GetBool(ReplaceSessionKey, false))
            {
                SessionState.SetBool(ReplaceSessionKey, true);
                if (NeedsFishReplacementOrShaderUpgrade())
                    Replace2DFishWith3DKoi();
            }

            if (!SessionState.GetBool(ReplaceUISessionKey, false))
            {
                SessionState.SetBool(ReplaceUISessionKey, true);
                if (Needs2DKoiUIReplacement())
                    ReplaceAll2DKoiUI();
            }

            if (!SessionState.GetBool(AnimFixV2SessionKey, false))
            {
                SessionState.SetBool(AnimFixV2SessionKey, true);
                if (NeedsAnimSetupUpgrade())
                {
                    Setup();
                    Replace2DFishWith3DKoi();
                }
            }

            if (!EditorPrefs.GetBool(ShardLayoutV3PrefKey, false)
                && !Application.isPlaying
                && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (ApplyShardKoiIconsInActiveScene())
                    EditorPrefs.SetBool(ShardLayoutV3PrefKey, true);
            }

            if (!EditorPrefs.GetBool(HomePond3DScenePrefKey, false)
                && !Application.isPlaying
                && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (SetupHomeZenPond3DStageInActiveScene())
                    EditorPrefs.SetBool(HomePond3DScenePrefKey, true);
            }

            if (!EditorPrefs.GetBool(FishUnlockIconPrefKey, false)
                && !Application.isPlaying
                && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if (FixFishUnlockPopupIconInActiveScene())
                    EditorPrefs.SetBool(FishUnlockIconPrefKey, true);
            }

            if (!EditorPrefs.GetBool(DarkPanelFishSortingPrefKey, false)
                && !Application.isPlaying
                && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                FixDarkPanelAndFishSorting();
            }

            if (!EditorPrefs.GetBool(RemoveExpLabelPillPrefKey, false)
                && !Application.isPlaying
                && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                RemoveMysteryPedestalExpLabelPillInActiveScene();
            }
        }

        private static void ApplyCenteredShardKoiLayout(Image img, Sprite iconSprite)
        {
            if (img == null || iconSprite == null) return;
            img.sprite = iconSprite;
            img.preserveAspect = true;

            var rt = img.rectTransform;
            bool isPedestal = img.transform.parent != null && img.transform.parent.parent != null
                && img.transform.parent.parent.name == "MysteryPedestal";
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition3D = new Vector3(-10f, -8f, 0f);
            rt.sizeDelta = isPedestal ? new Vector2(180f, 180f) : new Vector2(130f, 130f);
            rt.localRotation = Quaternion.Euler(0f, 0f, 70f);
            rt.localScale = Vector3.one;

            EditorUtility.SetDirty(img);
            EditorUtility.SetDirty(rt);
        }

        [MenuItem("Tools/CarpFlow/Center Shard Koi Icons")]
        public static void CenterShardKoiIconsInScene()
        {
            ApplyShardKoiIconsInActiveScene();
        }

        [MenuItem("Tools/CarpFlow/Setup HomeZenPond3DStage In Scene")]
        public static void SetupHomeZenPond3DStageMenu()
        {
            SetupHomeZenPond3DStageInActiveScene();
        }

        [MenuItem("Tools/CarpFlow/Fix FishUnlockPopup Icon")]
        public static void FixFishUnlockPopupIconMenu()
        {
            FixFishUnlockPopupIconInActiveScene();
        }

        private static bool FixFishUnlockPopupIconInActiveScene()
        {
            if (Application.isPlaying) return false;

            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return false;

            FishUnlockPopup popup = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                popup = root.GetComponentInChildren<FishUnlockPopup>(true);
                if (popup != null) break;
            }
            if (popup == null) return false;

            var popupSo = new SerializedObject(popup);
            var fishVisual = popupSo.FindProperty("fishVisual").objectReferenceValue as FishVisualUI;
            if (fishVisual == null)
                fishVisual = popup.GetComponentInChildren<FishVisualUI>(true);
            if (fishVisual == null) return false;

            var iconRotProp = popupSo.FindProperty("iconRotationZ");
            if (iconRotProp != null) iconRotProp.floatValue = 70f;
            popupSo.ApplyModifiedPropertiesWithoutUndo();

            var visSo = new SerializedObject(fishVisual);
            var rotAngleProp = visSo.FindProperty("rotationAngle");
            if (rotAngleProp != null) rotAngleProp.floatValue = 70f;
            visSo.ApplyModifiedPropertiesWithoutUndo();

            var rt = fishVisual.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition3D = new Vector3(-15f, -31.18f, 0f);
                rt.sizeDelta = new Vector2(335f, 335f);
                rt.localRotation = Quaternion.Euler(0f, 0f, 70f);
                rt.localScale = Vector3.one;
                EditorUtility.SetDirty(rt);
            }

            EditorUtility.SetDirty(fishVisual);
            EditorUtility.SetDirty(popup);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[KoiCartoonSetup] Updated FishUnlockPopup icon to Pos(-15, -31.18, 0), Size(335x335), RotZ=70.");
            return true;
        }

        private static bool SetupHomeZenPond3DStageInActiveScene()
        {
            if (Application.isPlaying) return false;

            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return false;

            RectTransform pondRt = null;
            Camera mainCam = null;
            GameObject existingStageRoot = null;

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "HomeZenPond3DStage_Root")
                    existingStageRoot = root;

                if (pondRt == null)
                {
                    foreach (var rt in root.GetComponentsInChildren<RectTransform>(true))
                    {
                        if (rt.gameObject.name == "InteractiveZenPond")
                        {
                            pondRt = rt;
                            break;
                        }
                    }
                }

                if (mainCam == null)
                {
                    foreach (var cam in root.GetComponentsInChildren<Camera>(true))
                    {
                        if (cam.CompareTag("MainCamera") || cam.gameObject.name == "Main Camera")
                        {
                            mainCam = cam;
                            break;
                        }
                    }
                }
            }

            if (pondRt == null)
            {
                Debug.LogWarning("[KoiCartoonSetup] Could not find InteractiveZenPond in active scene.");
                return false;
            }

            // 1. Root stage object (same root pattern as CameraRender)
            if (existingStageRoot == null)
            {
                existingStageRoot = new GameObject("HomeZenPond3DStage_Root");
                Undo.RegisterCreatedObjectUndo(existingStageRoot, "Create HomeZenPond3DStage_Root");
                existingStageRoot.transform.position = new Vector3(0f, -180f, 0f);
                existingStageRoot.layer = HomePondLayer;
            }
            else
            {
                existingStageRoot.layer = HomePondLayer;
                existingStageRoot.SetActive(true);
            }

            // 2. Child perspective camera
            Transform camTr = existingStageRoot.transform.Find("HomeZenPond3DCam");
            GameObject camGo;
            if (camTr == null)
            {
                camGo = new GameObject("HomeZenPond3DCam");
                Undo.RegisterCreatedObjectUndo(camGo, "Create HomeZenPond3DCam");
                camGo.transform.SetParent(existingStageRoot.transform, false);
                camGo.transform.localPosition = new Vector3(0f, 0f, -24f);
                camGo.transform.localRotation = Quaternion.identity;
            }
            else
            {
                camGo = camTr.gameObject;
            }
            camGo.layer = HomePondLayer;

            var stageCam = camGo.GetComponent<Camera>();
            bool isNewCam = stageCam == null;
            if (isNewCam)
            {
                stageCam = camGo.AddComponent<Camera>();
                stageCam.orthographic = false;
                stageCam.fieldOfView = 28f;
                stageCam.nearClipPlane = 1f;
                stageCam.farClipPlane = 60f;
                stageCam.depth = -20f;
            }
            stageCam.clearFlags = CameraClearFlags.SolidColor;
            stageCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            stageCam.cullingMask = 1 << HomePondLayer;
            stageCam.allowMSAA = false;
            stageCam.allowHDR = false;
            stageCam.useOcclusionCulling = false;
            stageCam.enabled = false;

            // 3. Strip HomePondLayer from Main Camera so it never renders the offscreen 3D koi
            if (mainCam != null)
            {
                int newMask = mainCam.cullingMask & ~(1 << HomePondLayer);
                if (mainCam.cullingMask != newMask)
                {
                    mainCam.cullingMask = newMask;
                    EditorUtility.SetDirty(mainCam);
                }
            }

            // 4. Stretched RawImage display inside InteractiveZenPond at sibling index 0
            Transform viewTr = pondRt.Find("ZenPond3DView");
            GameObject viewGo;
            if (viewTr == null)
            {
                viewGo = new GameObject("ZenPond3DView", typeof(RectTransform), typeof(RawImage));
                Undo.RegisterCreatedObjectUndo(viewGo, "Create ZenPond3DView");
                viewGo.layer = pondRt.gameObject.layer;
                viewGo.transform.SetParent(pondRt, false);
            }
            else
            {
                viewGo = viewTr.gameObject;
            }
            var viewRt = (RectTransform)viewGo.transform;
            viewRt.anchorMin = Vector2.zero;
            viewRt.anchorMax = Vector2.one;
            viewRt.pivot = new Vector2(0.5f, 0.5f);
            viewRt.offsetMin = Vector2.zero;
            viewRt.offsetMax = Vector2.zero;
            viewRt.localScale = Vector3.one;
            viewRt.SetSiblingIndex(0);

            var viewImg = viewGo.GetComponent<RawImage>();
            if (viewImg == null) viewImg = viewGo.AddComponent<RawImage>();
            viewImg.raycastTarget = false;
            viewImg.color = new Color(1f, 1f, 1f, 0.96f);

            // 5. Wire HomeZenPond3DStage component on InteractiveZenPond
            var stage = pondRt.GetComponent<HomeZenPond3DStage>();
            if (stage == null)
            {
                stage = Undo.AddComponent<HomeZenPond3DStage>(pondRt.gameObject);
            }

            var koiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var so = new SerializedObject(stage);
            so.FindProperty("stageRoot").objectReferenceValue = existingStageRoot;
            so.FindProperty("stageCamera").objectReferenceValue = stageCam;
            so.FindProperty("viewImage").objectReferenceValue = viewImg;
            if (koiPrefab != null)
                so.FindProperty("koiModelPrefab").objectReferenceValue = koiPrefab;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(existingStageRoot);
            EditorUtility.SetDirty(camGo);
            EditorUtility.SetDirty(stageCam);
            EditorUtility.SetDirty(viewGo);
            EditorUtility.SetDirty(viewImg);
            EditorUtility.SetDirty(stage);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[KoiCartoonSetup] Saved HomeZenPond3DStage_Root, HomeZenPond3DCam, and ZenPond3DView into scene.");
            return true;
        }

        private static bool ApplyShardKoiIconsInActiveScene()
        {
            if (Application.isPlaying) return false;
            var iconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(IconPngPath);
            if (iconSprite == null) return false;

            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return false;

            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var img in root.GetComponentsInChildren<Image>(true))
                {
                    if (img.gameObject.name == "ShardKoi")
                    {
                        ApplyCenteredShardKoiLayout(img, iconSprite);
                        count++;
                    }
                }
            }

            if (count > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"[KoiCartoonSetup] Centered {count} ShardKoi icon(s) with KoiCartoon_Icon.");
                return true;
            }
            return false;
        }

        private static bool NeedsAnimSetupUpgrade()
        {
            var mi = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (mi == null || mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
                return true;

            var koiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (koiPrefab != null)
            {
                var anim = koiPrefab.GetComponent<Animator>();
                if (anim == null || anim.avatar == null || !anim.avatar.isValid)
                    return true;
            }

            var clips = AssetDatabase.LoadAllAssetsAtPath(FbxPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToList();
            var swimClip = clips.FirstOrDefault(c => c.name == "swim");
            var jumbClip = clips.FirstOrDefault(c => c.name == "jumb");
            if (swimClip == null || swimClip.length > 0.75f)
                return true;
            if (jumbClip == null || jumbClip.length > 1.25f)
                return true;

            return false;
        }

        private static bool Needs2DKoiUIReplacement()
        {
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(IconPngPath) == null)
                return false;

            var fc = AssetDatabase.LoadAssetAtPath<FishCollectionConfig>(FishCollectionConfigPath);
            if (fc != null && (fc.swimFrames == null || fc.swimFrames.Length != 30))
                return true;

            var slot = AssetDatabase.LoadAssetAtPath<GameObject>(SlotPrefabPath);
            if (slot != null)
            {
                var iconTr = slot.transform.Find("Icon");
                var sr = iconTr != null ? iconTr.GetComponent<SpriteRenderer>() : null;
                if (sr != null && sr.sprite != null && AssetDatabase.GetAssetPath(sr.sprite) != IconPngPath)
                    return true;
            }
            return false;
        }

        private static bool NeedsFishReplacementOrShaderUpgrade()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null || mat.shader == null || mat.shader.name != CartoonShaderName)
                return true;

            var fishPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FishPrefabPath);
            if (fishPrefab == null)
                return false;

            var fish = fishPrefab.GetComponent<Fish>();
            if (fish == null)
                return false;

            var so = new SerializedObject(fish);
            var modelProp = so.FindProperty("model3D");
            return modelProp == null || modelProp.objectReferenceValue == null;
        }

        private static Material CreateOrUpdateCartoonMaterial(Texture2D tex)
        {
            Shader shader = Shader.Find(CartoonShaderName);
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Lit");
                Debug.LogWarning($"[KoiCartoonSetup] Shader '{CartoonShaderName}' not found; falling back to URP Lit.");
            }
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseMap"))
                mat.SetTexture("_BaseMap", tex);
            else if (mat.HasProperty("_MainTex"))
                mat.SetTexture("_MainTex", tex);

            var defaultRed = new Color(1f, 0.22f, 0.10f, 1f);
            if (mat.HasProperty("_ColorA")) mat.SetColor("_ColorA", defaultRed);
            if (mat.HasProperty("_ColorB")) mat.SetColor("_ColorB", defaultRed);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Gloss")) mat.SetFloat("_Gloss", 0.35f);
            if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", 0.28f);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", 1f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        [MenuItem("Tools/CarpFlow/Setup KoiCartoon Prefab")]
        public static void Setup()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. Configure Albedo TextureImporter
            var texImporter = AssetImporter.GetAtPath(TexPath) as TextureImporter;
            if (texImporter == null)
            {
                Debug.LogError($"[KoiCartoonSetup] Missing texture at {TexPath}");
                return;
            }
            texImporter.textureType = TextureImporterType.Default;
            texImporter.sRGBTexture = true;
            texImporter.mipmapEnabled = true;
            texImporter.maxTextureSize = 1024;
            texImporter.wrapMode = TextureWrapMode.Clamp;
            texImporter.SaveAndReimport();

            // 2. Configure FBX ModelImporter & clip names/loop flags
            var modelImporter = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (modelImporter == null)
            {
                Debug.LogError($"[KoiCartoonSetup] Missing FBX at {FbxPath}");
                return;
            }
            modelImporter.animationType = ModelImporterAnimationType.Generic;
            modelImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            modelImporter.removeConstantScaleCurves = false;
            modelImporter.importAnimation = true;
            modelImporter.materialImportMode = ModelImporterMaterialImportMode.None;
            modelImporter.SaveAndReimport();

            var defaultClips = modelImporter.defaultClipAnimations;
            var customClips = new List<ModelImporterClipAnimation>();
            foreach (var dc in defaultClips)
            {
                string rawName = dc.name;
                string lower = rawName.ToLowerInvariant();
                string cleanName = rawName;
                bool loop = false;

                if (lower.Contains("idle"))
                {
                    cleanName = "idle";
                    loop = true;
                }
                else if (lower.Contains("swim"))
                {
                    cleanName = "swim";
                    loop = true;
                }
                else if (lower.Contains("jumb") || lower.Contains("jump"))
                {
                    cleanName = "jumb";
                    loop = false;
                }

                dc.name = cleanName;
                dc.loopTime = loop;
                dc.loopPose = loop;
                customClips.Add(dc);
                Debug.Log($"[KoiCartoonSetup] Mapped clip '{rawName}' -> '{cleanName}' (loop={loop}, frames {dc.firstFrame}..{dc.lastFrame})");
            }

            if (customClips.Count > 0)
            {
                modelImporter.clipAnimations = customClips.ToArray();
                modelImporter.SaveAndReimport();
            }

            // 3. Create / update Cartoon URP Material
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            var mat = CreateOrUpdateCartoonMaterial(tex);

            // 4. Verify imported AnimationClips
            var subAssets = AssetDatabase.LoadAllAssetsAtPath(FbxPath);
            var clips = subAssets
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToList();

            var idleClip = clips.FirstOrDefault(c => c.name == "idle");
            var swimClip = clips.FirstOrDefault(c => c.name == "swim");
            var jumbClip = clips.FirstOrDefault(c => c.name == "jumb");

            foreach (var c in clips)
            {
                var bindings = AnimationUtility.GetCurveBindings(c);
                Debug.Log($"[KoiCartoonSetup] Clip '{c.name}': length={c.length:F3}s, loop={c.isLooping}, curves={bindings.Length}");
                foreach (var b in bindings)
                {
                    bool interesting =
                        ((b.path.EndsWith("Root") || b.path == "Root") &&
                         (b.propertyName.StartsWith("m_LocalPosition") ||
                          b.propertyName.StartsWith("m_LocalScale") ||
                          b.propertyName.StartsWith("m_LocalRotation"))) ||
                        (b.path.EndsWith("Tail_Tip") && b.propertyName.StartsWith("m_LocalRotation"));
                    if (!interesting) continue;
                    var curve = AnimationUtility.GetEditorCurve(c, b);
                    if (curve == null || curve.keys.Length == 0) continue;
                    float min = float.MaxValue, max = float.MinValue;
                    foreach (var k in curve.keys)
                    {
                        if (k.value < min) min = k.value;
                        if (k.value > max) max = k.value;
                    }
                    if (Mathf.Abs(max - min) > 0.005f)
                    {
                        Debug.Log($"[KoiCartoonSetup]   {c.name} | {b.path}.{b.propertyName}: min={min:F3}, max={max:F3} ({curve.keys.Length} keys)");
                    }
                }
            }

            if (idleClip == null || swimClip == null || jumbClip == null)
            {
                Debug.LogError($"[KoiCartoonSetup] Expected clips idle/swim/jumb missing! Found: {string.Join(", ", clips.Select(c => c.name))}");
                return;
            }

            // 5. Create AnimatorController (idle default, swim loop, jumb one-shot)
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath) != null)
            {
                AssetDatabase.DeleteAsset(CtrlPath);
            }
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
            ctrl.AddParameter("isSwimming", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("isJumb", AnimatorControllerParameterType.Trigger);

            var sm = ctrl.layers[0].stateMachine;
            var sIdle = sm.AddState("idle", new Vector3(260, 80, 0));
            sIdle.motion = idleClip;
            sm.defaultState = sIdle;

            var sSwim = sm.AddState("swim", new Vector3(260, 180, 0));
            sSwim.motion = swimClip;

            var sJumb = sm.AddState("jumb", new Vector3(520, 130, 0));
            sJumb.motion = jumbClip;

            var tIdleToSwim = sIdle.AddTransition(sSwim);
            tIdleToSwim.hasExitTime = false;
            tIdleToSwim.duration = 0.10f;
            tIdleToSwim.AddCondition(AnimatorConditionMode.If, 0, "isSwimming");

            var tSwimToIdle = sSwim.AddTransition(sIdle);
            tSwimToIdle.hasExitTime = false;
            tSwimToIdle.duration = 0.12f;
            tSwimToIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "isSwimming");

            var tAnyToJumb = sm.AddAnyStateTransition(sJumb);
            tAnyToJumb.hasExitTime = false;
            tAnyToJumb.duration = 0.04f;
            tAnyToJumb.canTransitionToSelf = true;
            tAnyToJumb.AddCondition(AnimatorConditionMode.If, 0, "isJumb");

            var tJumbToIdle = sJumb.AddTransition(sIdle);
            tJumbToIdle.hasExitTime = true;
            tJumbToIdle.exitTime = 0.96f;
            tJumbToIdle.duration = 0.10f;
            tJumbToIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "isSwimming");

            var tJumbToSwim = sJumb.AddTransition(sSwim);
            tJumbToSwim.hasExitTime = true;
            tJumbToSwim.exitTime = 0.96f;
            tJumbToSwim.duration = 0.08f;
            tJumbToSwim.AddCondition(AnimatorConditionMode.If, 0, "isSwimming");

            EditorUtility.SetDirty(ctrl);

            // 6. Create Ready-to-Use KoiCartoon.prefab
            var fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxRoot == null)
            {
                Debug.LogError($"[KoiCartoonSetup] Could not load FBX GameObject at {FbxPath}");
                return;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxRoot);
            instance.name = "KoiCartoon";

            var smr = instance.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null)
            {
                smr.sharedMaterial = mat;
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = ShadowCastingMode.Off;
                smr.receiveShadows = false;
                var b = smr.bounds;
                var mesh = smr.sharedMesh;
                Debug.Log($"[KoiCartoonSetup] Mesh '{mesh.name}': verts={mesh.vertexCount}, tris={mesh.triangles.Length / 3}, bones={smr.bones.Length}, boundsSize={b.size}, boundsCenter={b.center}");
            }
            else
            {
                Debug.LogWarning("[KoiCartoonSetup] No SkinnedMeshRenderer found on prefab.");
            }

            var fbxAvatar = subAssets.OfType<Avatar>().FirstOrDefault();
            var anim = instance.GetComponent<Animator>();
            if (anim == null) anim = instance.AddComponent<Animator>();
            anim.avatar = fbxAvatar;
            anim.runtimeAnimatorController = ctrl;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.applyRootMotion = false;
            Debug.Log($"[KoiCartoonSetup] Assigned Avatar '{(fbxAvatar != null ? fbxAvatar.name : "NULL")}' (valid={(fbxAvatar != null && fbxAvatar.isValid)}) to KoiCartoon.prefab.");

            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(prefab);
            Debug.Log($"[KoiCartoonSetup] Done! Created prefab '{PrefabPath}' with shader '{mat.shader.name}'.");
        }

        [MenuItem("Tools/CarpFlow/Replace 2D Fish With 3D Koi")]
        public static void Replace2DFishWith3DKoi()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null ||
                AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath) == null)
            {
                Setup();
            }

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            if (tex == null)
            {
                Debug.LogError($"[KoiCartoonSetup] Missing texture at {TexPath}");
                return;
            }
            var mat = CreateOrUpdateCartoonMaterial(tex);
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(CtrlPath);
            var koiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (koiPrefab == null || ctrl == null)
            {
                Debug.LogError("[KoiCartoonSetup] Missing KoiCartoon.prefab or KoiCartoon.controller.");
                return;
            }

            var prefabRoot = PrefabUtility.LoadPrefabContents(FishPrefabPath);
            if (prefabRoot == null)
            {
                Debug.LogError($"[KoiCartoonSetup] Could not load {FishPrefabPath}");
                return;
            }

            try
            {
                // Disable legacy 2D Body sprite (kept inactive for safe fallback / reference)
                var bodyTr = prefabRoot.transform.Find("Body");
                if (bodyTr != null)
                {
                    bodyTr.gameObject.SetActive(false);
                }

                // Remove any prior Model3D child for idempotent re-runs
                var existing = prefabRoot.transform.Find("Model3D");
                if (existing != null)
                {
                    Object.DestroyImmediate(existing.gameObject);
                }

                // Instantiate nested KoiCartoon prefab as Model3D
                var modelObj = (GameObject)PrefabUtility.InstantiatePrefab(koiPrefab, prefabRoot.transform);
                modelObj.name = "Model3D";
                SetLayerRecursively(modelObj, prefabRoot.layer);

                modelObj.transform.localPosition = new Vector3(0.06f, 0f, 0f);
                modelObj.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.back);
                modelObj.transform.localScale = Vector3.one * 0.82f;

                // Configure SkinnedMeshRenderer & Animator
                var smr = modelObj.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr != null)
                {
                    smr.sharedMaterial = mat;
                    smr.updateWhenOffscreen = true;
                    smr.shadowCastingMode = ShadowCastingMode.Off;
                    smr.receiveShadows = false;
                }

                var fbxAvatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
                var anim = modelObj.GetComponent<Animator>();
                if (anim == null) anim = modelObj.AddComponent<Animator>();
                anim.avatar = fbxAvatar;
                anim.runtimeAnimatorController = ctrl;
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                anim.applyRootMotion = false;
                Debug.Log($"[KoiCartoonSetup] Assigned Avatar '{(fbxAvatar != null ? fbxAvatar.name : "NULL")}' (valid={(fbxAvatar != null && fbxAvatar.isValid)}) to Fish.prefab Model3D.");

                // Verify bone orientation relative to Fish root (+X = nose, -Z = dorsal facing camera)
                var headBone = FindChildByName(modelObj.transform, "Spine_Head");
                var tailBone = FindChildByName(modelObj.transform, "Tail_Root");
                var dorsalBone = FindChildByName(modelObj.transform, "Fin_Dorsal");
                if (headBone != null && tailBone != null)
                {
                    Vector3 headLocal = prefabRoot.transform.InverseTransformPoint(headBone.position);
                    Vector3 tailLocal = prefabRoot.transform.InverseTransformPoint(tailBone.position);
                    Vector3 fwdDir = (headLocal - tailLocal).normalized;
                    Vector3 dorsalDir = dorsalBone != null
                        ? (prefabRoot.transform.InverseTransformPoint(dorsalBone.position) - headLocal).normalized
                        : Vector3.zero;
                    Debug.Log($"[KoiCartoonSetup] Fish.prefab Model3D orientation check: noseDir={fwdDir:F2} (expect +X), dorsalLocal={dorsalDir:F2} (expect -Z)");
                }

                // Wire serialized references on Fish component
                var fish = prefabRoot.GetComponent<Fish>();
                if (fish != null)
                {
                    var so = new SerializedObject(fish);
                    so.FindProperty("model3D").objectReferenceValue = modelObj;
                    so.FindProperty("animator3D").objectReferenceValue = anim;
                    so.FindProperty("meshRenderer3D").objectReferenceValue = smr;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                else
                {
                    Debug.LogWarning("[KoiCartoonSetup] No Fish component found on Fish.prefab root!");
                }

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, FishPrefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[KoiCartoonSetup] Replaced 2D Body with 3D KoiCartoon in '{FishPrefabPath}' (shader='{mat.shader.name}').");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }

            var savedFish = AssetDatabase.LoadAssetAtPath<GameObject>(FishPrefabPath);
            if (savedFish != null) EditorGUIUtility.PingObject(savedFish);
        }

        private static Sprite ConfigureAndLoadSprite(string path, float ppu, int maxSize)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null)
            {
                Debug.LogWarning($"[KoiCartoonSetup] Missing sprite texture at {path}");
                return null;
            }

            bool changed = false;
            if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
            if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (!Mathf.Approximately(ti.spritePixelsPerUnit, ppu)) { ti.spritePixelsPerUnit = ppu; changed = true; }
            if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
            if (ti.maxTextureSize != maxSize) { ti.maxTextureSize = maxSize; changed = true; }
            if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (changed) ti.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        [MenuItem("Tools/CarpFlow/Replace All 2D Koi UI With 3D Sprites")]
        public static void ReplaceAll2DKoiUI()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. Configure & load all 34 rendered 3D UI sprites
            var frames = new Sprite[30];
            for (int i = 0; i < 30; i++)
            {
                string fPath = $"{UiFramesDir}/frame_{(i + 1):000}.png";
                frames[i] = ConfigureAndLoadSprite(fPath, 100f, 512);
                if (frames[i] == null)
                {
                    Debug.LogError($"[KoiCartoonSetup] Failed to load UI frame: {fPath}");
                    return;
                }
            }

            var iconSprite = ConfigureAndLoadSprite(IconPngPath, 160f, 512);
            var shardSprite = ConfigureAndLoadSprite(ShardPngPath, 100f, 512);
            var rainbowSprite = ConfigureAndLoadSprite(RainbowPngPath, 100f, 512);
            var lockedSilSprite = ConfigureAndLoadSprite(LockedSilPngPath, 100f, 512);
            if (iconSprite == null || shardSprite == null || rainbowSprite == null || lockedSilSprite == null)
            {
                Debug.LogError("[KoiCartoonSetup] One or more hero 3D UI sprites are missing!");
                return;
            }

            // 2. Update Materials (_Cartoon3D = 1 for Koi materials, 0 for DragonTint)
            var uiMat = AssetDatabase.LoadAssetAtPath<Material>(KoiTintUIMatPath);
            if (uiMat != null && uiMat.HasProperty("_Cartoon3D"))
            {
                uiMat.SetFloat("_Cartoon3D", 1f);
                EditorUtility.SetDirty(uiMat);
            }

            var rbMat = AssetDatabase.LoadAssetAtPath<Material>(KoiTintRainbowMatPath);
            if (rbMat != null)
            {
                if (rbMat.HasProperty("_Cartoon3D")) rbMat.SetFloat("_Cartoon3D", 1f);
                if (rbMat.HasProperty("_Rainbow")) rbMat.SetFloat("_Rainbow", 1f);
                EditorUtility.SetDirty(rbMat);
            }

            var koiMat = AssetDatabase.LoadAssetAtPath<Material>(KoiTintMatPath);
            if (koiMat != null)
            {
                if (koiMat.HasProperty("_MainTex") && iconSprite.texture != null)
                    koiMat.SetTexture("_MainTex", iconSprite.texture);
                if (koiMat.HasProperty("_Cartoon3D")) koiMat.SetFloat("_Cartoon3D", 1f);
                EditorUtility.SetDirty(koiMat);
            }

            var dragonMat = AssetDatabase.LoadAssetAtPath<Material>(DragonTintMatPath);
            if (dragonMat != null && dragonMat.HasProperty("_Cartoon3D"))
            {
                dragonMat.SetFloat("_Cartoon3D", 0f);
                EditorUtility.SetDirty(dragonMat);
            }

            // 3. Update FishCollectionConfig.asset
            var fishCol = AssetDatabase.LoadAssetAtPath<FishCollectionConfig>(FishCollectionConfigPath);
            if (fishCol != null)
            {
                fishCol.swimFrames = frames;
                fishCol.defaultFishSprite = frames[0];
                if (fishCol.koiUIMaterial == null && uiMat != null)
                    fishCol.koiUIMaterial = uiMat;
                EditorUtility.SetDirty(fishCol);
            }

            // 4. Update GameConfig.asset
            var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (gameCfg != null)
            {
                gameCfg.koiSprite = iconSprite;
                EditorUtility.SetDirty(gameCfg);
            }

            // 5. Update LuckySpinConfig.asset
            var spinCfg = AssetDatabase.LoadAssetAtPath<LuckySpinConfig>(LuckySpinConfigPath);
            if (spinCfg != null)
            {
                spinCfg.rareFishIcon = shardSprite;
                EditorUtility.SetDirty(spinCfg);
            }

            // 6. Update Slot.prefab (TaskSlot Icon SpriteRenderer)
            var slotRoot = PrefabUtility.LoadPrefabContents(SlotPrefabPath);
            if (slotRoot != null)
            {
                try
                {
                    var iconTr = slotRoot.transform.Find("Icon");
                    var sr = iconTr != null ? iconTr.GetComponent<SpriteRenderer>() : null;
                    if (sr != null)
                    {
                        sr.sprite = iconSprite;
                        EditorUtility.SetDirty(sr);
                    }
                    PrefabUtility.SaveAsPrefabAsset(slotRoot, SlotPrefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(slotRoot);
                }
            }

            // 7. Update theme ScriptableObjects overriding v4_sanctuary_locked_koi
            int themeSwaps = 0;
            var soGuids = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/CarpFlow/Data" });
            foreach (var guid in soGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var obj = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                if (obj == null) continue;
                var so = new SerializedObject(obj);
                var prop = so.GetIterator();
                bool dirty = false;
                while (prop.NextVisible(true))
                {
                    if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue is Sprite sp)
                    {
                        string spPath = AssetDatabase.GetAssetPath(sp);
                        if (spPath.EndsWith("v4_sanctuary_locked_koi.png"))
                        {
                            prop.objectReferenceValue = lockedSilSprite;
                            dirty = true;
                            themeSwaps++;
                        }
                    }
                }
                if (dirty)
                {
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(obj);
                }
            }

            // 8. Update active scene (CarpFlow_Main_V4.unity) Image sprites & UI controller fields
            int sceneImgSwaps = 0;
            int sceneFieldSwaps = 0;
            if (!Application.isPlaying)
            {
                var scene = EditorSceneManager.GetActiveScene();
                if (scene.IsValid() && scene.isLoaded)
                {
                    foreach (var root in scene.GetRootGameObjects())
                    {
                        foreach (var img in root.GetComponentsInChildren<Image>(true))
                        {
                            if (img.sprite == null) continue;
                            string spPath = AssetDatabase.GetAssetPath(img.sprite);
                            if (spPath.Contains("Art/Gameplay/Koi_Frame/"))
                            {
                                img.sprite = frames[0];
                                EditorUtility.SetDirty(img);
                                sceneImgSwaps++;
                            }
                            else if (spPath.EndsWith("/koi_body.png"))
                            {
                                img.sprite = iconSprite;
                                EditorUtility.SetDirty(img);
                                sceneImgSwaps++;
                            }
                            else if (img.gameObject.name == "ShardKoi")
                            {
                                img.sprite = iconSprite;
                                img.preserveAspect = true;
                                EditorUtility.SetDirty(img);
                                sceneImgSwaps++;
                            }
                            else if (spPath.EndsWith("/v4_sanctuary_shard_koi.png") || spPath.EndsWith("/icon_fish.png"))
                            {
                                img.sprite = shardSprite;
                                EditorUtility.SetDirty(img);
                                sceneImgSwaps++;
                            }
                            else if (spPath.EndsWith("/v4_sanctuary_rainbow_koi.png"))
                            {
                                img.sprite = rainbowSprite;
                                EditorUtility.SetDirty(img);
                                sceneImgSwaps++;
                            }
                            else if (spPath.EndsWith("/v4_sanctuary_locked_koi.png"))
                            {
                                img.sprite = lockedSilSprite;
                                EditorUtility.SetDirty(img);
                                sceneImgSwaps++;
                            }
                        }

                        foreach (var sanctuary in root.GetComponentsInChildren<KoiSanctuaryTabView>(true))
                        {
                            var so = new SerializedObject(sanctuary);
                            var p = so.FindProperty("rainbowKoiSprite");
                            if (p != null && p.objectReferenceValue != rainbowSprite)
                            {
                                p.objectReferenceValue = rainbowSprite;
                                so.ApplyModifiedPropertiesWithoutUndo();
                                EditorUtility.SetDirty(sanctuary);
                                sceneFieldSwaps++;
                            }
                        }

                        foreach (var spinPopup in root.GetComponentsInChildren<LuckySpinPopup>(true))
                        {
                            var so = new SerializedObject(spinPopup);
                            var p = so.FindProperty("v4RareFishSprite");
                            if (p != null && p.objectReferenceValue != rainbowSprite)
                            {
                                p.objectReferenceValue = rainbowSprite;
                                so.ApplyModifiedPropertiesWithoutUndo();
                                EditorUtility.SetDirty(spinPopup);
                                sceneFieldSwaps++;
                            }
                        }
                    }

                    if (sceneImgSwaps > 0 || sceneFieldSwaps > 0)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[KoiCartoonSetup] Replaced all 2D Koi UI! Frames={frames.Length}, themeSwaps={themeSwaps}, sceneImgSwaps={sceneImgSwaps}, sceneFieldSwaps={sceneFieldSwaps}");
        }

        [MenuItem("Tools/CarpFlow/Fix DarkPanel & Fish 3D Sorting")]
        public static void FixDarkPanelAndFishSorting()
        {
            bool prefabUpdated = false;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FishPrefabPath) != null)
            {
                var root = PrefabUtility.LoadPrefabContents(FishPrefabPath);
                try
                {
                    if (root.TryGetComponent<SortingGroup>(out var rootSg))
                        Object.DestroyImmediate(rootSg, true);

                    var model3DTf = FindChildByName(root.transform, "Model3D");
                    if (model3DTf != null)
                    {
                        var sg = model3DTf.GetComponent<SortingGroup>();
                        if (sg == null) sg = model3DTf.gameObject.AddComponent<SortingGroup>();
                        sg.sortingOrder = SortOrder.LaneFish;
                    }

                    var bodyTf = FindChildByName(root.transform, "Body");
                    if (bodyTf != null && bodyTf.TryGetComponent<SpriteRenderer>(out var bodySr))
                        bodySr.sortingOrder = SortOrder.LaneFish;

                    var cloudTf = FindChildByName(root.transform, "Cloud");
                    if (cloudTf != null && cloudTf.TryGetComponent<SpriteRenderer>(out var cloudSr))
                        cloudSr.sortingOrder = SortOrder.LaneFish + 10;

                    var koiMeshTf = FindChildByName(root.transform, "Koi_Mesh");
                    if (koiMeshTf != null && koiMeshTf.TryGetComponent<Renderer>(out var koiRen))
                        koiRen.sortingOrder = 0;

                    PrefabUtility.SaveAsPrefabAsset(root, FishPrefabPath);
                    prefabUpdated = true;
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            int canvasesUpdated = 0;
            var scene = SceneManager.GetActiveScene();
            if (scene.IsValid() && scene.isLoaded)
            {
                foreach (var go in scene.GetRootGameObjects())
                {
                    foreach (var c in go.GetComponentsInChildren<Canvas>(true))
                    {
                        if (c.gameObject.name == "DarkPanel"
                            && c.renderMode == RenderMode.ScreenSpaceCamera
                            && c.planeDistance > 25f)
                        {
                            c.planeDistance = 20f;
                            EditorUtility.SetDirty(c);
                            canvasesUpdated++;
                        }
                    }
                }

                if (canvasesUpdated > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
            }

            EditorPrefs.SetBool(DarkPanelFishSortingPrefKey, true);
            AssetDatabase.SaveAssets();
            Debug.Log($"[KoiCartoonSetup] Fixed DarkPanel & Fish 3D Sorting: prefabUpdated={prefabUpdated}, darkPanelCanvasesUpdated={canvasesUpdated}");
        }

        [MenuItem("Tools/CarpFlow/Remove MysteryPedestal ExpLabelPill")]
        public static bool RemoveMysteryPedestalExpLabelPillInActiveScene()
        {
            if (Application.isPlaying) return false;

            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return false;

            int removed = 0;
            bool dirty = false;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var sanctuary in root.GetComponentsInChildren<KoiSanctuaryTabView>(true))
                {
                    var so = new SerializedObject(sanctuary);
                    var prop = so.FindProperty("selectedExpLabelPillRoot");
                    GameObject pillGo = prop != null ? prop.objectReferenceValue as GameObject : null;
                    if (pillGo == null)
                    {
                        var found = sanctuary.transform.Find("SelectedInfoPanel/MysteryPedestal/ExpLabelPill");
                        if (found != null) pillGo = found.gameObject;
                    }

                    if (pillGo != null)
                    {
                        Object.DestroyImmediate(pillGo);
                        removed++;
                        dirty = true;
                    }

                    if (prop != null && prop.objectReferenceValue != null)
                    {
                        prop.objectReferenceValue = null;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(sanctuary);
                        dirty = true;
                    }
                }
            }

            if (dirty)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            EditorPrefs.SetBool(RemoveExpLabelPillPrefKey, true);
            Debug.Log($"[KoiCartoonSetup] Removed MysteryPedestal ExpLabelPill: count={removed}");
            return dirty;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        private static Transform FindChildByName(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildByName(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
#endif
