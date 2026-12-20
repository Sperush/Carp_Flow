#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Automatically configures the imported KoiCartoon FBX, albedo texture, URP Lit material,
    /// AnimatorController (idle / swim / jumb), and ready-to-use Prefab.
    /// Can also be re-run manually via Tools -> CarpFlow -> Setup KoiCartoon Prefab.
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
        private const string SessionKey = "CarpFlow.KoiCartoonSetupRan";

        static KoiCartoonSetupEditor()
        {
            EditorApplication.delayCall += AutoSetupIfNeeded;
        }

        private static void AutoSetupIfNeeded()
        {
            if (SessionState.GetBool(SessionKey, false))
                return;
            SessionState.SetBool(SessionKey, true);

            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
                return;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) == null)
                return;

            Setup();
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

            // 3. Create / update URP Lit Material
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
                Debug.LogWarning("[KoiCartoonSetup] URP Lit shader not found; falling back to Standard.");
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

            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", Color.white);
            else if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", Color.white);

            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", 0.35f);
            if (mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);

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
                int bindings = AnimationUtility.GetCurveBindings(c).Length;
                Debug.Log($"[KoiCartoonSetup] Clip '{c.name}': length={c.length:F3}s, loop={c.isLooping}, curves={bindings}");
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
            tIdleToSwim.duration = 0.15f;
            tIdleToSwim.AddCondition(AnimatorConditionMode.If, 0, "isSwimming");

            var tSwimToIdle = sSwim.AddTransition(sIdle);
            tSwimToIdle.hasExitTime = false;
            tSwimToIdle.duration = 0.15f;
            tSwimToIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "isSwimming");

            var tAnyToJumb = sm.AddAnyStateTransition(sJumb);
            tAnyToJumb.hasExitTime = false;
            tAnyToJumb.duration = 0.08f;
            tAnyToJumb.canTransitionToSelf = false;
            tAnyToJumb.AddCondition(AnimatorConditionMode.If, 0, "isJumb");

            var tJumbToIdle = sJumb.AddTransition(sIdle);
            tJumbToIdle.hasExitTime = true;
            tJumbToIdle.exitTime = 0.92f;
            tJumbToIdle.duration = 0.15f;
            tJumbToIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "isSwimming");

            var tJumbToSwim = sJumb.AddTransition(sSwim);
            tJumbToSwim.hasExitTime = true;
            tJumbToSwim.exitTime = 0.92f;
            tJumbToSwim.duration = 0.15f;
            tJumbToSwim.AddCondition(AnimatorConditionMode.If, 0, "isSwimming");

            EditorUtility.SetDirty(ctrl);

            // 6. Create Ready-to-Use Prefab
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
                var b = smr.bounds;
                var mesh = smr.sharedMesh;
                Debug.Log($"[KoiCartoonSetup] Mesh '{mesh.name}': verts={mesh.vertexCount}, tris={mesh.triangles.Length / 3}, bones={smr.bones.Length}, boundsSize={b.size}, boundsCenter={b.center}");
            }
            else
            {
                Debug.LogWarning("[KoiCartoonSetup] No SkinnedMeshRenderer found on prefab.");
            }

            var anim = instance.GetComponent<Animator>();
            if (anim == null) anim = instance.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;

            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);

            AssetDatabase.SaveAssets();
            EditorGUIUtility.PingObject(prefab);
            Debug.Log($"[KoiCartoonSetup] Done! Created prefab '{PrefabPath}' with shader '{mat.shader.name}'.");
        }
    }
}
#endif
