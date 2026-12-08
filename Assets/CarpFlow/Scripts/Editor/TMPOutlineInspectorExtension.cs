#if UNITY_EDITOR
using CarpFlow.Localization;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Hiển thị trực tiếp checkbox chọn loại material (Outline vs Normal)
    /// ngay trên thanh tiêu đề inspector của bất kỳ TextMeshPro / TextMeshProUGUI nào trong Unity.
    /// </summary>
    [InitializeOnLoad]
    public static class TMPOutlineInspectorExtension
    {
        static TMPOutlineInspectorExtension()
        {
            Editor.finishedDefaultHeaderGUI += OnFinishedHeaderGUI;
        }

        private static void OnFinishedHeaderGUI(Editor editor)
        {
            if (editor == null || editor.target == null) return;

            // Kiểm tra xem component đang inspect có phải là TMP_Text (TextMeshProUGUI hoặc TextMeshPro) không
            if (editor.target is TMP_Text tmp)
            {
                DrawOutlineCheckbox(tmp);
            }
        }

        private static void DrawOutlineCheckbox(TMP_Text tmp)
        {
            if (tmp == null || tmp.gameObject == null) return;

            var loc = tmp.GetComponent<LocalizedText>();
            bool hasLoc = loc != null;
            bool currentUseOutline = false;

            if (hasLoc)
            {
                currentUseOutline = loc.UseOutline;
            }
            else
            {
                var mat = tmp.fontSharedMaterial;
                if (mat != null && mat.name.IndexOf("outline", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    currentUseOutline = true;
                }
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginChangeCheck();
            bool newUseOutline = EditorGUILayout.ToggleLeft(
                new GUIContent(" [Localization] Use Outline Material",
                    "Tích chọn: Áp dụng Outline Material từ LocalizationDatabase cho ngôn ngữ hiện tại.\nBỏ chọn: Áp dụng Normal Material."),
                currentUseOutline,
                EditorStyles.boldLabel,
                GUILayout.ExpandWidth(true));

            if (EditorGUI.EndChangeCheck())
            {
                if (!hasLoc)
                {
                    loc = Undo.AddComponent<LocalizedText>(tmp.gameObject);
                }

                Undo.RecordObject(loc, "Toggle Outline Material");
                loc.UseOutline = newUseOutline;
                EditorUtility.SetDirty(loc);

                Undo.RecordObject(tmp, "Apply Material from Database");
                var manager = LocalizationManager.Instance;
                var lang = manager?.CurrentLanguage;
                if (lang != null)
                {
                    var targetMat = lang.GetMaterial(newUseOutline);
                    if (targetMat != null)
                    {
                        tmp.fontSharedMaterial = targetMat;
                    }
                }
                EditorUtility.SetDirty(tmp);
            }

            if (!hasLoc)
            {
                GUILayout.Label("(Tự động thêm LocalizedText)", EditorStyles.miniLabel);
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        [MenuItem("CONTEXT/TMP_Text/Localization: Use Outline Material", priority = 200)]
        private static void SetOutlineOn(MenuCommand command)
        {
            if (command.context is TMP_Text tmp)
            {
                var loc = tmp.GetComponent<LocalizedText>() ?? Undo.AddComponent<LocalizedText>(tmp.gameObject);
                Undo.RecordObject(loc, "Set Outline On");
                loc.UseOutline = true;
                EditorUtility.SetDirty(loc);

                var lang = LocalizationManager.Instance?.CurrentLanguage;
                if (lang != null)
                {
                    Undo.RecordObject(tmp, "Set Outline Material");
                    var mat = lang.GetMaterial(true);
                    if (mat != null) tmp.fontSharedMaterial = mat;
                    EditorUtility.SetDirty(tmp);
                }
            }
        }

        [MenuItem("CONTEXT/TMP_Text/Localization: Use Normal Material", priority = 201)]
        private static void SetOutlineOff(MenuCommand command)
        {
            if (command.context is TMP_Text tmp)
            {
                var loc = tmp.GetComponent<LocalizedText>() ?? Undo.AddComponent<LocalizedText>(tmp.gameObject);
                Undo.RecordObject(loc, "Set Outline Off");
                loc.UseOutline = false;
                EditorUtility.SetDirty(loc);

                var lang = LocalizationManager.Instance?.CurrentLanguage;
                if (lang != null)
                {
                    Undo.RecordObject(tmp, "Set Normal Material");
                    var mat = lang.GetMaterial(false);
                    if (mat != null) tmp.fontSharedMaterial = mat;
                    EditorUtility.SetDirty(tmp);
                }
            }
        }
    }
}
#endif

