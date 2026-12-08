#if UNITY_EDITOR
using CarpFlow.Localization;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    [CustomEditor(typeof(LocalizedText))]
    [CanEditMultipleObjects]
    public class LocalizedTextEditor : Editor
    {
        private SerializedProperty _keyProp;
        private SerializedProperty _changeFontProp;
        private SerializedProperty _useOutlineProp;
        private SerializedProperty _toUpperProp;
        private SerializedProperty _defaultFontProp;

        private void OnEnable()
        {
            _changeFontProp = serializedObject.FindProperty("changeFont");
            _useOutlineProp = serializedObject.FindProperty("useOutline");
            _keyProp = serializedObject.FindProperty("key");
            _toUpperProp = serializedObject.FindProperty("toUpper");
            _defaultFontProp = serializedObject.FindProperty("defaultFont");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            var loc = (LocalizedText)target;

            // Box 1: Font & Material Settings with prominent Outline toggle
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Font & Material (Localization)", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_changeFontProp, new GUIContent("Change Font & Material", "Tự động đổi font chữ và material theo ngôn ngữ đang chọn"));

            if (_changeFontProp.boolValue)
            {
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(_useOutlineProp, new GUIContent("Use Outline Material", "Tích chọn để sử dụng Material viền (Outline). Bỏ chọn để sử dụng Material chữ thường (Normal)."));
                EditorGUI.indentLevel--;
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(2);

            // Box 2: Localization Key & Translation Content
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Text Content (Optional Key)", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(_keyProp, new GUIContent("Localization Key", "Khóa dịch từ LocalizationDatabase. Bỏ trống nếu chỉ muốn quản lý font và outline."));
            EditorGUILayout.PropertyField(_toUpperProp, new GUIContent("Uppercase"));
            EditorGUILayout.PropertyField(_defaultFontProp, new GUIContent("Fallback Font"));
            EditorGUILayout.EndVertical();

            if (serializedObject.ApplyModifiedProperties())
            {
                foreach (var t in targets)
                {
                    if (t is LocalizedText lt)
                    {
                        lt.Refresh();
                        EditorUtility.SetDirty(lt);
                    }
                }
            }

            EditorGUILayout.Space(4);
            if (GUILayout.Button("Preview / Refresh Now", GUILayout.Height(24)))
            {
                foreach (var t in targets)
                {
                    if (t is LocalizedText lt)
                    {
                        lt.Refresh();
                        EditorUtility.SetDirty(lt);
                    }
                }
            }
        }
    }
}
#endif

