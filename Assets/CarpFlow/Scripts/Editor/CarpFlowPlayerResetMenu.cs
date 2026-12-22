using CarpFlow.Core;
using CarpFlow.Meta;
using CarpFlow.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Editor shortcuts to wipe test progress and restore PlayerData / PlayerPrefs to a fresh new-player state.
    /// </summary>
    public static class CarpFlowPlayerResetMenu
    {
        private const string PlayerDataAssetPath = "Assets/CarpFlow/Resources/PlayerData.asset";
        private const string GameConfigAssetPath = "Assets/CarpFlow/Data/GameConfig.asset";
        private const string EconomyConfigAssetPath = "Assets/CarpFlow/Data/EconomyConfig.asset";

        [MenuItem("CarpFlow/Reset Về Người Mới (New Player)", false, 1)]
        public static void ResetToNewPlayerMenu()
        {
            if (!EditorUtility.DisplayDialog(
                "Reset Về Người Mới",
                "Đưa toàn bộ dữ liệu người chơi về trạng thái ban đầu (Level 1, 100 Gems, xóa Tutorial, Daily Task, Sổ sưu tầm, Spin, Boosters, Vé)?",
                "Reset ngay",
                "Hủy"))
            {
                return;
            }

            ExecuteReset();
        }

        public static void ExecuteReset()
        {
            int startGems = ResolveStartGems();
            var asset = AssetDatabase.LoadAssetAtPath<PlayerData>(PlayerDataAssetPath) ?? PlayerData.Instance;

            FirestoreCloudService.MarkPendingCloudReset();
            DragonLeagueTabView.ClearCloudCache();

            if (Application.isPlaying)
            {
                var save = Services.Get<SaveService>();
                if (save != null)
                {
                    save.ResetAll(startGems);
                }
                else if (asset != null)
                {
                    ResetAssetDirect(asset, startGems);
                }

                Services.Get<IFeedbackService>()?.ResetToDefaultSoundPack();
                Services.Get<ChapterCosmeticService>()?.ResetRuntimeState();
                Services.Get<DailyTaskService>()?.Refresh();
                _ = Services.Get<FirestoreCloudService>()?.ResetCloudPlayerDataAndRotateAccountAsync();
                EventBus<GemsChangedEvent>.Raise(new GemsChangedEvent { value = startGems, delta = 0, placement = "editor_reset" });
                EventBus<DailyTasksChangedEvent>.Raise(default);
                EventBus<NoAdsChangedEvent>.Raise(default);
                EventBus<FishCollectionChangedEvent>.Raise(new FishCollectionChangedEvent(-1));
                Object.FindFirstObjectByType<DragonLeagueTabView>(FindObjectsInactive.Include)?.OnCloudResetTriggered();
                Object.FindFirstObjectByType<HomeScreen>()?.Refresh();
            }
            else
            {
                ResetAssetDirect(asset, startGems);
            }

            Debug.Log($"[CarpFlow] Đã reset dữ liệu người chơi về trạng thái mới (Level 1, {startGems} Gems).");
        }

        private static int ResolveStartGems()
        {
            var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigAssetPath);
            if (gameCfg != null && gameCfg.economy != null) return gameCfg.economy.startGems;

            var ecoCfg = AssetDatabase.LoadAssetAtPath<EconomyConfig>(EconomyConfigAssetPath);
            if (ecoCfg != null) return ecoCfg.startGems;

            return 100;
        }

        private static void ResetAssetDirect(PlayerData asset, int startGems)
        {
            if (asset == null)
            {
                Debug.LogWarning("[CarpFlow] Không tìm thấy PlayerData asset tại " + PlayerDataAssetPath);
                return;
            }

            Undo.RecordObject(asset, "Reset PlayerData To New Player");
            var originalSaveType = asset.saveType;

            var helper = new SaveService();
            helper.Load(startGems);
            helper.ResetAll(startGems);

            // When SaveType is PlayerPrefs, SaveService.Load creates a temporary instance; mirror its clean state onto the asset too.
            if (originalSaveType == CarpFlow.Core.SaveType.PlayerPrefs && helper.Data != null && helper.Data != asset)
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(helper.Data), asset);
                asset.saveType = originalSaveType;
            }

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
        }
    }

    [CustomEditor(typeof(PlayerData))]
    public class PlayerDataEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.HelpBox("Đưa PlayerData và PlayerPrefs về trạng thái người chơi mới hoàn toàn (Level 1, startGems, xóa Tutorial / Spin / Sổ sưu tầm).", MessageType.Info);
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(1f, 0.45f, 0.4f);
            if (GUILayout.Button("Reset Về Người Mới (New Player)", GUILayout.Height(32)))
            {
                if (EditorUtility.DisplayDialog(
                    "Reset Về Người Mới",
                    "Đưa toàn bộ dữ liệu người chơi về trạng thái ban đầu (Level 1)?",
                    "Reset ngay",
                    "Hủy"))
                {
                    CarpFlowPlayerResetMenu.ExecuteReset();
                }
            }
            GUI.backgroundColor = prevBg;
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);

            DrawDefaultInspector();
        }
    }

    /// <summary>
    /// Ensures RainbowExpiryText, TotalBonusText, and compacted VerticalLayoutGroup spacing are applied
    /// to an already-open CarpFlow_Main scene in the Unity Editor without requiring a manual scene reload.
    /// </summary>
    [InitializeOnLoad]
    public static class FishCollectionSceneAutoSync
    {
        static FishCollectionSceneAutoSync()
        {
            EditorApplication.delayCall += () => EnsureSceneUI(saveIfModified: true);
        }

        [MenuItem("CarpFlow/Cập Nhật UI Sổ Sưu Tầm Vào Scene", false, 2)]
        public static void SyncMenu()
        {
            EnsureSceneUI(saveIfModified: true, forceLog: true);
        }

        public static void EnsureSceneUI(bool saveIfModified, bool forceLog = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            var panel = Object.FindFirstObjectByType<FishCollectionPanel>(FindObjectsInactive.Include);
            if (panel == null || !panel.gameObject.scene.IsValid()) return;

            var so = new SerializedObject(panel);
            var descBoxRt = (so.FindProperty("descBoxRt")?.objectReferenceValue as RectTransform)
                            ?? FindChildByName<RectTransform>(panel.transform, "DescBox");
            var layoutRt = (so.FindProperty("layoutRt")?.objectReferenceValue as RectTransform)
                           ?? panel.transform.Find("Layout") as RectTransform
                           ?? FindChildByName<RectTransform>(panel.transform, "Layout");
            var templateTmp = (so.FindProperty("descriptionLabel")?.objectReferenceValue as TMP_Text)
                              ?? (descBoxRt != null ? descBoxRt.Find("Description")?.GetComponent<TMP_Text>() : null);

            bool changed = false;

            if (layoutRt != null)
            {
                var vlg = layoutRt.GetComponent<VerticalLayoutGroup>();
                if (vlg != null && (vlg.padding.top != 10 || !Mathf.Approximately(vlg.spacing, 18f)))
                {
                    Undo.RecordObject(vlg, "Adjust FishCollection Layout Spacing");
                    vlg.padding.top = 10;
                    vlg.spacing = 18f;
                    EditorUtility.SetDirty(vlg);
                    changed = true;
                }
            }

            if (descBoxRt != null)
            {
                var existingRainbowText = descBoxRt.Find("RainbowExpiryText");
                if (existingRainbowText != null)
                {
                    Undo.DestroyObjectImmediate(existingRainbowText.gameObject);
                    changed = true;
                }
            }

            TMP_Text totalBonusTmp = null;
            if (layoutRt != null)
            {
                totalBonusTmp = layoutRt.Find("TotalBonusText")?.GetComponent<TMP_Text>();
                if (totalBonusTmp == null)
                {
                    totalBonusTmp = CreateLabel(
                        parent: layoutRt,
                        name: "TotalBonusText",
                        template: templateTmp,
                        color: new Color(0.65f, 1f, 0.88f, 1f),
                        sizeDelta: new Vector2(680f, 42f),
                        anchoredPos: Vector2.zero,
                        centerAnchors: false);
                    totalBonusTmp.rectTransform.SetAsLastSibling();
                    changed = true;
                }
            }

            so.Update();
            var rainbowProp = so.FindProperty("rainbowExpiryLabel");
            if (rainbowProp != null && rainbowProp.objectReferenceValue != null)
            {
                rainbowProp.objectReferenceValue = null;
                changed = true;
            }
            var totalProp = so.FindProperty("totalBonusLabel");
            if (totalProp != null && totalBonusTmp != null && totalProp.objectReferenceValue != totalBonusTmp)
            {
                totalProp.objectReferenceValue = totalBonusTmp;
                changed = true;
            }
            if (so.ApplyModifiedPropertiesWithoutUndo())
            {
                EditorUtility.SetDirty(panel);
                changed = true;
            }

            if (changed)
            {
                var scene = panel.gameObject.scene;
                EditorSceneManager.MarkSceneDirty(scene);
                if (saveIfModified && !string.IsNullOrEmpty(scene.path))
                {
                    EditorSceneManager.SaveScene(scene);
                }
                Debug.Log("[CarpFlow] Đã tự động cập nhật UI Sổ Sưu Tầm vào Scene.");
            }
            else if (forceLog)
            {
                Debug.Log("[CarpFlow] UI Sổ Sưu Tầm trong Scene đã đồng bộ sẵn.");
            }
        }

        private static TMP_Text CreateLabel(
            RectTransform parent,
            string name,
            TMP_Text template,
            Color color,
            Vector2 sizeDelta,
            Vector2 anchoredPos,
            bool centerAnchors)
        {
            TMP_Text tmp;
            if (template != null)
            {
                tmp = Object.Instantiate(template, parent);
                tmp.name = name;
            }
            else
            {
                var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                go.transform.SetParent(parent, false);
                tmp = go.GetComponent<TextMeshProUGUI>();
            }

            tmp.gameObject.layer = parent.gameObject.layer;
            var rt = tmp.rectTransform;
            rt.anchorMin = centerAnchors ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 1f);
            rt.anchorMax = rt.anchorMin;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            rt.localScale = Vector3.one;

            tmp.text = string.Empty;
            tmp.color = color;
            tmp.fontStyle = FontStyles.Bold;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 18f;
            tmp.fontSizeMax = 30f;
            tmp.fontSize = 30f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            tmp.gameObject.SetActive(false);

            EditorUtility.SetDirty(tmp.gameObject);
            return tmp;
        }

        private static T FindChildByName<T>(Transform root, string targetName) where T : Component
        {
            if (root == null) return null;
            var all = root.GetComponentsInChildren<T>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == targetName) return all[i];
            }
            return null;
        }
    }
}
