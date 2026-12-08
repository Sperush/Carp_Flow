using System.Collections.Generic;
using CarpFlow.Data;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    [CustomEditor(typeof(FishCollectionConfig))]
    public class FishCollectionConfigEditor : Editor
    {
        private string _searchFilter = "";
        private bool _showDefaultInspector = false;
        private KoiPalette _cachedPalette;

        private void OnEnable()
        {
            LoadPalette();
        }

        private void LoadPalette()
        {
            if (_cachedPalette == null)
            {
                var guids = AssetDatabase.FindAssets("t:KoiPalette");
                if (guids.Length > 0)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[0]);
                    _cachedPalette = AssetDatabase.LoadAssetAtPath<KoiPalette>(path);
                }
            }
        }

        public override void OnInspectorGUI()
        {
            var config = (FishCollectionConfig)target;
            if (config == null) return;

            serializedObject.Update();

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("🐟 CarpFlow Fish Collection Manager", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Quản lý danh sách các loài cá Koi trong Sổ sưu tầm. Có thể dễ dàng Thêm / Sửa / Xóa / Nhân bản / Sắp xếp theo Level.", MessageType.Info);

            EditorGUILayout.Space(4);

            // ── Art Defaults ──
            EditorGUILayout.LabelField("Asset Mặc Định", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("defaultFishSprite"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("lockIconSprite"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("koiUIMaterial"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("swimFrames"));

            EditorGUILayout.Space(8);

            // ── Statistics Toolbar ──
            int total = config.Count;
            int monoCount = 0;
            int biCount = 0;
            int maxLevel = 0;

            if (config.fishList != null)
            {
                foreach (var f in config.fishList)
                {
                    if (f == null) continue;
                    if (f.IsMono) monoCount++;
                    else biCount++;
                    if (f.unlockLevel > maxLevel) maxLevel = f.unlockLevel;
                }
            }

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField($"📊 Thống kê: {total} Loài Cá | {monoCount} Đơn sắc | {biCount} Nhị sắc | Level max: {maxLevel}", EditorStyles.miniBoldLabel);
            EditorGUILayout.EndVertical();

            // ── Validation Warnings ──
            var warnings = config.ValidateList();
            if (warnings != null && warnings.Count > 0)
            {
                EditorGUILayout.Space(4);
                EditorGUILayout.HelpBox("⚠️ Cảnh báo cấu hình:\n- " + string.Join("\n- ", warnings), MessageType.Warning);
            }

            EditorGUILayout.Space(4);

            // ── Quick Action Buttons ──
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("➕ Thêm Cá Mới", GUILayout.Height(28)))
            {
                Undo.RecordObject(config, "Add Fish");
                config.AddFish(new FishDefinition
                {
                    id = config.Count,
                    code = $"Đơn sắc {config.Count + 1}",
                    displayName = "New Koi Fish",
                    rainbowPalette = "Đỏ (Red)",
                    unlockLevel = maxLevel + 2,
                    description = "Mô tả loài cá mới...",
                    rewardGems = 20
                });
                EditorUtility.SetDirty(config);
            }

            if (GUILayout.Button("⚡ Sắp Xếp Theo Level", GUILayout.Height(28)))
            {
                Undo.RecordObject(config, "Sort Fish");
                config.SortByUnlockLevel();
                EditorUtility.SetDirty(config);
            }

            if (GUILayout.Button("🔄 Reset 28 Cá GDD", GUILayout.Height(28)))
            {
                if (EditorUtility.DisplayDialog("Xác nhận Reset", "Bạn có chắc muốn nạp lại danh sách 28 loài cá mặc định từ GDD? Dữ liệu hiện tại sẽ được ghi đè.", "Đồng ý", "Hủy"))
                {
                    Undo.RecordObject(config, "Reset Default 28 Fish");
                    config.PopulateDefaultTable();
                    EditorUtility.SetDirty(config);
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(8);

            // ── Search & Filter ──
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PrefixLabel("🔍 Tìm kiếm cá:");
            _searchFilter = EditorGUILayout.TextField(_searchFilter);
            if (GUILayout.Button("X", GUILayout.Width(24))) _searchFilter = "";
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6);

            // ── Fish List Display ──
            var listProp = serializedObject.FindProperty("fishList");

            _showDefaultInspector = EditorGUILayout.Foldout(_showDefaultInspector, "Chế độ xem Serialized (Advanced)", true);
            if (_showDefaultInspector)
            {
                EditorGUILayout.PropertyField(listProp, true);
            }
            else
            {
                EditorGUILayout.LabelField($"Danh Sách ({listProp.arraySize} loài cá):", EditorStyles.boldLabel);

                for (int i = 0; i < listProp.arraySize; i++)
                {
                    var elem = listProp.GetArrayElementAtIndex(i);
                    var nameProp = elem.FindPropertyRelative("displayName");
                    var titleProp = elem.FindPropertyRelative("title");
                    var codeProp = elem.FindPropertyRelative("code");
                    var levelProp = elem.FindPropertyRelative("unlockLevel");
                    var rainbowProp = elem.FindPropertyRelative("rainbowPalette");
                    var colorProp = elem.FindPropertyRelative("koiColor");
                    var colorAProp = colorProp.FindPropertyRelative("a");
                    var colorBProp = colorProp.FindPropertyRelative("b");

                    string title = $"#{i + 1} [Lv.{levelProp.intValue}] {nameProp.stringValue} - {titleProp.stringValue}";

                    // Filter matching
                    if (!string.IsNullOrEmpty(_searchFilter))
                    {
                        string fullSearch = $"{title} {rainbowProp.stringValue} {codeProp.stringValue}".ToLower();
                        if (!fullSearch.Contains(_searchFilter.ToLower()))
                            continue;
                    }

                    EditorGUILayout.BeginVertical("box");
                    EditorGUILayout.BeginHorizontal();

                    // Foldout header
                    elem.isExpanded = EditorGUILayout.Foldout(elem.isExpanded, title, true, EditorStyles.foldoutHeader);

                    // Palette Color Swatch Preview
                    if (_cachedPalette != null)
                    {
                        DrawColorSwatch(_cachedPalette, colorAProp.intValue, colorBProp.intValue);
                    }

                    // Move Up button
                    GUI.enabled = (i > 0);
                    if (GUILayout.Button("▲", GUILayout.Width(24), GUILayout.Height(18)))
                    {
                        Undo.RecordObject(config, "Move Fish Up");
                        config.MoveFish(i, i - 1);
                        EditorUtility.SetDirty(config);
                        GUIUtility.ExitGUI();
                        break;
                    }

                    // Move Down button
                    GUI.enabled = (i < listProp.arraySize - 1);
                    if (GUILayout.Button("▼", GUILayout.Width(24), GUILayout.Height(18)))
                    {
                        Undo.RecordObject(config, "Move Fish Down");
                        config.MoveFish(i, i + 1);
                        EditorUtility.SetDirty(config);
                        GUIUtility.ExitGUI();
                        break;
                    }
                    GUI.enabled = true;

                    // Duplicate button
                    if (GUILayout.Button("📋", GUILayout.Width(26), GUILayout.Height(18)))
                    {
                        Undo.RecordObject(config, "Duplicate Fish");
                        config.DuplicateFish(i);
                        EditorUtility.SetDirty(config);
                        GUIUtility.ExitGUI();
                        break;
                    }

                    // Delete button
                    GUI.backgroundColor = new Color(1f, 0.5f, 0.5f);
                    if (GUILayout.Button("🗑", GUILayout.Width(26), GUILayout.Height(18)))
                    {
                        if (EditorUtility.DisplayDialog("Xóa cá", $"Bạn có chắc muốn xóa '{nameProp.stringValue}'?", "Xóa", "Hủy"))
                        {
                            Undo.RecordObject(config, "Delete Fish");
                            config.RemoveFish(elem.FindPropertyRelative("id").intValue);
                            EditorUtility.SetDirty(config);
                            GUIUtility.ExitGUI();
                            break;
                        }
                    }
                    GUI.backgroundColor = Color.white;

                    EditorGUILayout.EndHorizontal();

                    if (elem.isExpanded)
                    {
                        EditorGUI.indentLevel++;
                        EditorGUILayout.PropertyField(elem.FindPropertyRelative("id"));
                        EditorGUILayout.PropertyField(elem.FindPropertyRelative("code"));
                        EditorGUILayout.PropertyField(elem.FindPropertyRelative("combo"));
                        EditorGUILayout.PropertyField(elem.FindPropertyRelative("rainbowPalette"));
                        EditorGUILayout.PropertyField(elem.FindPropertyRelative("displayName"));
                        EditorGUILayout.PropertyField(elem.FindPropertyRelative("title"));
                        EditorGUILayout.PropertyField(elem.FindPropertyRelative("koiColor"));
                        EditorGUILayout.PropertyField(elem.FindPropertyRelative("unlockLevel"));
                        EditorGUILayout.PropertyField(elem.FindPropertyRelative("description"));
                        EditorGUILayout.PropertyField(elem.FindPropertyRelative("customSprite"));
                        EditorGUILayout.PropertyField(elem.FindPropertyRelative("rewardGems"));
                        EditorGUI.indentLevel--;
                    }

                    EditorGUILayout.EndVertical();
                }

                EditorGUILayout.Space(4);
                if (GUILayout.Button("➕ Thêm Cá Vào Cuối Danh Sách", GUILayout.Height(26)))
                {
                    Undo.RecordObject(config, "Add Fish");
                    config.AddFish(new FishDefinition
                    {
                        id = config.Count,
                        code = $"Đơn sắc {config.Count + 1}",
                        displayName = "New Koi Fish",
                        rainbowPalette = "Đỏ (Red)",
                        unlockLevel = maxLevel + 2,
                        description = "Mô tả loài cá mới...",
                        rewardGems = 20
                    });
                    EditorUtility.SetDirty(config);
                }
            }

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawColorSwatch(KoiPalette palette, int colA, int colB)
        {
            var rectA = GUILayoutUtility.GetRect(14, 14, GUILayout.Width(14), GUILayout.Height(14));
            var col1 = palette.Get(colA);
            EditorGUI.DrawRect(rectA, col1);

            if (colA != colB)
            {
                var rectB = GUILayoutUtility.GetRect(14, 14, GUILayout.Width(14), GUILayout.Height(14));
                var col2 = palette.Get(colB);
                EditorGUI.DrawRect(rectB, col2);
            }
        }
    }
}
