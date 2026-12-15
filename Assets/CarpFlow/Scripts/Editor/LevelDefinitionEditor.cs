using System;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Custom Inspector for <see cref="LevelDefinition"/> adding one-click CF1 Level Code export &amp; import
    /// for Firebase Remote Config and LiveOps.
    /// </summary>
    [CustomEditor(typeof(LevelDefinition))]
    public sealed class LevelDefinitionEditor : Editor
    {
        private string _importInput = string.Empty;
        private string _statusMessage = string.Empty;
        private MessageType _statusType = MessageType.None;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var def = (LevelDefinition)target;
            if (def == null) return;

            EditorGUILayout.Space(12);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("LiveOps Level Code (CF1 Full Snapshot)", EditorStyles.boldLabel);

            string validateErr = def.Validate();
            string code = string.Empty;
            string encodeErr = string.Empty;
            try
            {
                code = LevelCodeCodec.Encode(def);
            }
            catch (Exception ex)
            {
                encodeErr = ex.Message;
            }

            if (!string.IsNullOrEmpty(validateErr))
                EditorGUILayout.HelpBox($"Cảnh báo Validate: {validateErr}", MessageType.Warning);
            else if (!string.IsNullOrEmpty(encodeErr))
                EditorGUILayout.HelpBox($"Lỗi mã hóa CF1: {encodeErr}", MessageType.Error);

            if (!string.IsNullOrEmpty(code))
            {
                EditorGUILayout.LabelField($"Độ dài: {code.Length} ký tự (chứa đủ bản gốc/gen/sửa tay + CRC16)", EditorStyles.miniLabel);
                EditorGUILayout.SelectableLabel(code, EditorStyles.textArea, GUILayout.Height(46));

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Copy Level Code", GUILayout.Height(26)))
                    {
                        GUIUtility.systemCopyBuffer = code;
                        _statusMessage = $"Đã copy mã CF1 ({code.Length} ký tự) vào clipboard.";
                        _statusType = MessageType.Info;
                    }

                    if (GUILayout.Button("Copy Remote Map Entry", GUILayout.Height(26)))
                    {
                        GUIUtility.systemCopyBuffer = $"\"{def.levelNumber}\":\"{code}\"";
                        _statusMessage = $"Đã copy cặp JSON \"{def.levelNumber}\":\"CF1...\" cho Firebase Remote Config.";
                        _statusType = MessageType.Info;
                    }
                }
            }

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Import Level Code (áp đè vào asset này)", EditorStyles.miniBoldLabel);
            _importInput = EditorGUILayout.TextArea(_importInput, GUILayout.Height(38));

            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_importInput)))
            {
                if (GUILayout.Button("Import Level Code", GUILayout.Height(24)))
                {
                    if (LevelCodeCodec.TryDecode(_importInput, out var decoded, out string err))
                    {
                        Undo.RecordObject(def, "Import CF1 Level Code");
                        decoded.ApplyTo(def, levelNumberOverride: def.levelNumber);
                        EditorUtility.SetDirty(def);
                        AssetDatabase.SaveAssets();
                        string postErr = def.Validate();
                        _statusMessage = string.IsNullOrEmpty(postErr)
                            ? $"Đã nhập thành công từ mã CF1 ({def.TotalFish} cá, {def.tasks.Count} task)."
                            : $"Đã nhập nhưng Validate báo: {postErr}";
                        _statusType = string.IsNullOrEmpty(postErr) ? MessageType.Info : MessageType.Warning;
                    }
                    else
                    {
                        _statusMessage = $"Mã CF1 không hợp lệ: {err}";
                        _statusType = MessageType.Error;
                    }
                }
            }

            if (!string.IsNullOrEmpty(_statusMessage))
                EditorGUILayout.HelpBox(_statusMessage, _statusType);

            EditorGUILayout.EndVertical();
        }
    }
}
