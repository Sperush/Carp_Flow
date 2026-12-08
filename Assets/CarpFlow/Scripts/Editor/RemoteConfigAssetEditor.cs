using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using CarpFlow.RemoteConfig;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Table-style Inspector for <see cref="RemoteConfigAsset"/>. Rows come from <see cref="RemoteKeys"/> automatically,
    /// so adding a key in code is enough for it to show up here. Edits apply live in Play Mode.
    /// </summary>
    [CustomEditor(typeof(RemoteConfigAsset))]
    public class RemoteConfigAssetEditor : Editor
    {
        private const string AssetPath = "Assets/CarpFlow/Data/RemoteConfig.asset";
        private const string GameConfigPath = "Assets/CarpFlow/Data/GameConfig.asset";

        private static readonly Color OverrideColor = new(1f, 0.75f, 0.35f);
        private static readonly Color LocalColor = new(0.55f, 0.85f, 1f);
        private string _search = "";

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            var asset = (RemoteConfigAsset)target;
            RemoteKeys.EnsureRegistered();

            EditorGUILayout.HelpBox(
                "Thứ tự ưu tiên: Override → Server (Firebase) → Local → Mặc định (code / ScriptableObject).\n" +
                "- Local: giá trị dùng khi server không có key.\n" +
                "- Override: ép giá trị để test (chỉ Editor & Development build, trừ khi bật tuỳ chọn bên dưới).\n" +
                "Sửa trong Play Mode có hiệu lực ngay.", MessageType.Info);

            EditorGUI.BeginChangeCheck();
            bool allowRelease = EditorGUILayout.ToggleLeft("Cho phép Override trên bản Release (KHÔNG khuyến nghị)", asset.overridesInReleaseBuilds);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(asset, "Remote Config");
                asset.overridesInReleaseBuilds = allowRelease;
                Commit(asset);
            }
            if (asset.overridesInReleaseBuilds && asset.entries.Any(e => e.useOverride))
                EditorGUILayout.HelpBox("Đang có Override và sẽ chạy cả trên bản Release!", MessageType.Warning);

            EditorGUILayout.Space(4);
            _search = EditorGUILayout.TextField("Tìm key", _search);
            EditorGUILayout.Space(4);

            DrawHeader();
            foreach (var v in Remote.All)
            {
                if (!string.IsNullOrEmpty(_search) && v.Key.IndexOf(_search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                DrawRow(asset, v);
            }

            DrawOrphans(asset);
            EditorGUILayout.Space(8);
            DrawTools(asset);
        }

        // ------------------------------------------------------------------ table
        private static new void DrawHeader()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Key", EditorStyles.miniBoldLabel, GUILayout.Width(170));
                GUILayout.Label("Mặc định", EditorStyles.miniBoldLabel, GUILayout.Width(70));
                GUILayout.Label("Local", EditorStyles.miniBoldLabel, GUILayout.Width(110));
                GUILayout.Label("Override", EditorStyles.miniBoldLabel, GUILayout.Width(110));
                GUILayout.Label(Application.isPlaying ? "Đang dùng" : "", EditorStyles.miniBoldLabel);
            }
        }

        private void DrawRow(RemoteConfigAsset asset, RemoteValueBase v)
        {
            var entry = asset.Find(v.Key);
            using (new EditorGUILayout.HorizontalScope())
            {
                var label = new GUIContent(v.Key, $"{v.Tip}\nKiểu: {TypeName(v.ValueType)}");
                EditorGUILayout.LabelField(label, EditorStyles.boldLabel, GUILayout.Width(170));
                EditorGUILayout.LabelField(v.FallbackString, EditorStyles.miniLabel, GUILayout.Width(70));

                DrawCell(asset, v, entry, isOverride: false, LocalColor);
                DrawCell(asset, v, entry, isOverride: true, OverrideColor);

                if (Application.isPlaying)
                    EditorGUILayout.LabelField($"{v.ValueString}  ({v.Source})", EditorStyles.miniLabel);
                else
                    GUILayout.FlexibleSpace();
            }
        }

        private void DrawCell(RemoteConfigAsset asset, RemoteValueBase v, RemoteConfigAsset.Entry entry, bool isOverride, Color color)
        {
            bool on = entry != null && (isOverride ? entry.useOverride : entry.useLocal);
            string raw = entry == null ? null : (isOverride ? entry.overrideValue : entry.localValue);
            if (string.IsNullOrEmpty(raw) || !v.IsValid(raw)) raw = v.FallbackString;

            using (new EditorGUILayout.HorizontalScope(GUILayout.Width(110)))
            {
                EditorGUI.BeginChangeCheck();
                bool newOn = EditorGUILayout.Toggle(on, GUILayout.Width(16));

                var prev = GUI.backgroundColor;
                if (newOn) GUI.backgroundColor = color;
                using (new EditorGUI.DisabledScope(!newOn))
                {
                    raw = DrawTypedField(v.ValueType, raw, v.Options);
                }
                GUI.backgroundColor = prev;

                if (!EditorGUI.EndChangeCheck()) return;

                Undo.RecordObject(asset, "Remote Config");
                entry ??= GetOrAdd(asset, v.Key);
                if (isOverride) { entry.useOverride = newOn; entry.overrideValue = raw; }
                else { entry.useLocal = newOn; entry.localValue = raw; }
                Commit(asset);
            }
        }

        private static string DrawTypedField(Type t, string raw, string[] options)
        {
            if (options != null && options.Length > 0)
            {
                int idx = Array.IndexOf(options, raw);
                if (idx < 0) idx = 0;
                return options[EditorGUILayout.Popup(idx, options, GUILayout.Width(88))];
            }
            if (t == typeof(int))
            {
                int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i);
                return EditorGUILayout.IntField(i, GUILayout.Width(88)).ToString(CultureInfo.InvariantCulture);
            }
            if (t == typeof(float))
            {
                float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out float f);
                return EditorGUILayout.FloatField(f, GUILayout.Width(88)).ToString(CultureInfo.InvariantCulture);
            }
            if (t == typeof(bool))
            {
                bool b = raw == "true" || raw == "1";
                return EditorGUILayout.Toggle(b, GUILayout.Width(88)) ? "true" : "false";
            }
            return EditorGUILayout.TextField(raw ?? "", GUILayout.Width(88));
        }

        private static void DrawOrphans(RemoteConfigAsset asset)
        {
            var known = new HashSet<string>(Remote.All.Select(v => v.Key));
            var orphans = asset.entries.Where(e => e != null && !known.Contains(e.key)).ToList();
            if (orphans.Count == 0) return;

            EditorGUILayout.Space(6);
            EditorGUILayout.HelpBox("Các key dưới đây không còn trong RemoteKeys (đã bị xoá khỏi code).", MessageType.Warning);
            foreach (var e in orphans)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(e.key ?? "(trống)");
                    if (GUILayout.Button("Xoá", GUILayout.Width(60)))
                    {
                        Undo.RecordObject(asset, "Remote Config");
                        asset.entries.Remove(e);
                        Commit(asset);
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        // ------------------------------------------------------------------ tools
        private static void DrawTools(RemoteConfigAsset asset)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Tắt tất cả Override"))
                {
                    Undo.RecordObject(asset, "Remote Config");
                    foreach (var e in asset.entries) e.useOverride = false;
                    Commit(asset);
                }

                if (GUILayout.Button("Copy JSON (key: giá trị hiện tại)"))
                {
                    EditorGUIUtility.systemCopyBuffer = BuildJson();
                    Debug.Log("[RemoteConfig] Đã copy JSON vào clipboard.");
                }
            }
        }

        private static string BuildJson()
        {
            var sb = new StringBuilder("{\n");
            var all = Remote.All;
            for (int i = 0; i < all.Count; i++)
            {
                var v = all[i];
                bool quote = v.ValueType == typeof(string);
                string val = quote ? $"\"{v.ValueString.Replace("\"", "\\\"")}\"" : v.ValueString;
                sb.Append("  \"").Append(v.Key).Append("\": ").Append(val).Append(i < all.Count - 1 ? ",\n" : "\n");
            }
            return sb.Append('}').ToString();
        }

        private static RemoteConfigAsset.Entry GetOrAdd(RemoteConfigAsset asset, string key)
        {
            var e = asset.Find(key);
            if (e != null) return e;
            e = new RemoteConfigAsset.Entry { key = key };
            asset.entries.Add(e);
            asset.MarkChanged();
            return e;
        }

        private static void Commit(RemoteConfigAsset asset)
        {
            asset.MarkChanged();
            EditorUtility.SetDirty(asset);
        }

        private static string TypeName(Type t) =>
            t == typeof(int) ? "int" : t == typeof(float) ? "float" : t == typeof(bool) ? "bool" : "string";

        // ------------------------------------------------------------------ menu
        [MenuItem("CarpFlow/Remote Config")]
        public static void SelectOrCreate()
        {
            var asset = AssetDatabase.LoadAssetAtPath<RemoteConfigAsset>(AssetPath);
            if (asset == null)
            {
                asset = CreateInstance<RemoteConfigAsset>();
                AssetDatabase.CreateAsset(asset, AssetPath);
                AssetDatabase.SaveAssets();
            }

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (cfg != null && cfg.remoteConfig == null)
            {
                Undo.RecordObject(cfg, "Assign Remote Config");
                cfg.remoteConfig = asset;
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();
            }

            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }
    }
}

