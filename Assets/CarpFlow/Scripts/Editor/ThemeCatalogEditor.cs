using System;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Custom Inspector for ThemeCatalog adding one-click Config-level theme switcher buttons.
    /// Keeps in-game UI free of theme toggles while allowing instant Editor & Play Mode switching.
    /// </summary>
    [CustomEditor(typeof(ThemeCatalog))]
    public class ThemeCatalogEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var catalog = (ThemeCatalog)target;
            string assetPath = AssetDatabase.GetAssetPath(catalog);
            bool isV4Catalog = assetPath.IndexOf("ThemeCatalog_V4", StringComparison.OrdinalIgnoreCase) >= 0;

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField(
                isV4Catalog ? "CarpFlow V4 Theme Switcher (Config Only)" : "CarpFlow Legacy Theme Switcher",
                EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                isV4Catalog
                    ? "Bấm nút bên dưới để chuyển đổi Theme cho toàn bộ giao diện V4 (không thêm nút đổi theme vào trong game)."
                    : "Catalog dành cho scene Legacy. V4 sử dụng ThemeCatalog_V4.",
                MessageType.Info);

            string activeId = catalog.defaultThemeId;
            if (Application.isPlaying)
            {
                var svc = Core.Services.Get<Core.ThemeService>();
                if (svc != null)
                {
                    activeId = isV4Catalog ? svc.CurrentV4ThemeId : svc.CurrentThemeId;
                }
            }

            if (catalog.themes != null && catalog.themes.Count > 0)
            {
                EditorGUILayout.LabelField($"Active Theme: {activeId}", EditorStyles.miniBoldLabel);
                EditorGUILayout.BeginHorizontal();
                for (int i = 0; i < catalog.themes.Count; i++)
                {
                    var t = catalog.themes[i];
                    if (t == null) continue;
                    bool isActive = string.Equals(t.themeId, activeId, StringComparison.OrdinalIgnoreCase);

                    Color prevBg = GUI.backgroundColor;
                    if (isActive) GUI.backgroundColor = new Color(0.45f, 0.92f, 0.55f);

                    string label = isActive ? $"✓ {t.fallbackDisplayName}" : t.fallbackDisplayName;
                    if (GUILayout.Button(label, GUILayout.Height(30f)))
                    {
                        if (isV4Catalog)
                        {
                            CarpFlowV4ThemeBuilder.SwitchV4ThemeById(t.themeId, saveScenes: !Application.isPlaying);
                        }
                        else
                        {
                            ThemeManagerWindow.SwitchThemeById(t.themeId);
                        }
                    }

                    GUI.backgroundColor = prevBg;
                }
                EditorGUILayout.EndHorizontal();
            }

            if (isV4Catalog && !Application.isPlaying)
            {
                EditorGUILayout.Space(4);
                if (GUILayout.Button("Rebuild & Sync V4 Seasonal Themes", GUILayout.Height(24f)))
                {
                    CarpFlowV4ThemeBuilder.BuildAndSyncAllV4Themes();
                }
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);
            DrawDefaultInspector();
        }
    }
}
