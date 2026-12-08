using System;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Custom Inspector for GameConfig exposing one-click V4 Seasonal Theme switcher buttons
    /// directly on the root Config asset (without placing any theme switcher UI inside the game).
    /// </summary>
    [CustomEditor(typeof(GameConfig))]
    public class GameConfigEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var cfg = (GameConfig)target;
            DrawV4ThemeSwitcherBox(cfg);
            EditorGUILayout.Space(6);
            DrawSoundPackSwitcherBox(cfg);
            EditorGUILayout.Space(6);
            DrawDefaultInspector();
        }

        private static void DrawSoundPackSwitcherBox(GameConfig cfg)
        {
            var soundCatalog = cfg != null ? cfg.soundPacks : null;
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Sound & Music Pack Switcher (Config / Future Shop)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                $"Chuyển đổi {soundCatalog?.packs?.Count ?? 18} bộ Sound & Music theo từng cung bậc cảm xúc & tính cách trực tiếp từ Config.\n" +
                "Sau này có thể mở khóa / bán các bộ này trong Shop thông qua SoundPackCatalog.",
                MessageType.Info);

            if (soundCatalog == null)
            {
                EditorGUILayout.HelpBox("GameConfig.soundPacks chưa được gắn SoundPackCatalog. Bấm nút dưới để khởi tạo.", MessageType.Warning);
                if (!Application.isPlaying && GUILayout.Button("Build & Wire All Sound Packs", GUILayout.Height(26f)))
                {
                    SoundPackBuilder.BuildAndSyncAllSoundPacks();
                }
                EditorGUILayout.EndVertical();
                return;
            }

            string activeId = soundCatalog.defaultPackId;
            if (Application.isPlaying)
            {
                var fb = Core.Services.Get<Core.FeedbackService>();
                if (fb != null && !string.IsNullOrEmpty(fb.ActiveSoundPackId))
                    activeId = fb.ActiveSoundPackId;
            }

            SoundPackDefinition activePack = soundCatalog.Get(activeId);
            if (soundCatalog.packs != null && soundCatalog.packs.Count > 0)
            {
                int cols = 2;
                for (int i = 0; i < soundCatalog.packs.Count; i += cols)
                {
                    EditorGUILayout.BeginHorizontal();
                    for (int c = 0; c < cols; c++)
                    {
                        int idx = i + c;
                        if (idx >= soundCatalog.packs.Count || soundCatalog.packs[idx] == null)
                        {
                            GUILayout.FlexibleSpace();
                            continue;
                        }

                        var p = soundCatalog.packs[idx];
                        bool isActive = string.Equals(p.packId, activeId, StringComparison.OrdinalIgnoreCase);

                        Color prevBg = GUI.backgroundColor;
                        if (isActive) GUI.backgroundColor = new Color(0.45f, 0.92f, 0.55f);

                        string tag = !string.IsNullOrEmpty(p.moodTag) ? $"[{p.moodTag}] " : "";
                        string btnText = isActive
                            ? $"✓ {tag}{p.fallbackDisplayName} ({p.bpmSummary})"
                            : $"{tag}{p.fallbackDisplayName} ({p.bpmSummary})";
                        if (GUILayout.Button(btnText, GUILayout.Height(30f)))
                        {
                            SoundPackBuilder.SwitchSoundPackById(p.packId, saveCatalog: !Application.isPlaying);
                            activePack = p;
                        }

                        GUI.backgroundColor = prevBg;
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }

            if (activePack != null)
            {
                EditorGUILayout.LabelField($"Mood: {activePack.moodDescription}", EditorStyles.wordWrappedMiniLabel);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select SoundPackCatalog", GUILayout.Height(22f)))
            {
                Selection.activeObject = soundCatalog;
                EditorGUIUtility.PingObject(soundCatalog);
            }
            if (!Application.isPlaying && activePack != null && GUILayout.Button("▶ Menu BGM", GUILayout.Height(22f)))
            {
                if (activePack.TryGetBgm(BgmStateId.BGM_MENU_ZEN, out var tr))
                    SoundPackBuilder.PlayEditorPreviewClip(tr.mainClip, true);
            }
            if (!Application.isPlaying && activePack != null && GUILayout.Button("▶ Game BGM", GUILayout.Height(22f)))
            {
                if (activePack.TryGetBgm(BgmStateId.BGM_GAME_FLOW, out var tr))
                    SoundPackBuilder.PlayEditorPreviewClip(tr.mainClip, true);
            }
            if (!Application.isPlaying && GUILayout.Button("■ Stop", GUILayout.Height(22f), GUILayout.Width(58f)))
            {
                SoundPackBuilder.StopEditorPreviewClips();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        private static void DrawV4ThemeSwitcherBox(GameConfig cfg)
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("V4 Seasonal Theme Switcher (Config Only)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Chuyển đổi theme V4 (Classic Zen / Tết / Christmas / Halloween) trực tiếp từ Config.\n" +
                "Không hiển thị nút chuyển theme trong game để dành phát triển tính năng tạo động lực sau này.",
                MessageType.Info);

            var v4Catalog = cfg != null ? cfg.v4Themes : null;
            if (v4Catalog == null)
            {
                EditorGUILayout.HelpBox("GameConfig.v4Themes chưa được gắn ThemeCatalog_V4. Bấm nút dưới để khởi tạo.", MessageType.Warning);
                if (!Application.isPlaying && GUILayout.Button("Build & Wire V4 Seasonal Themes", GUILayout.Height(26f)))
                {
                    CarpFlowV4ThemeBuilder.BuildAndSyncAllV4Themes();
                }
                EditorGUILayout.EndVertical();
                return;
            }

            string activeId = v4Catalog.defaultThemeId;
            if (Application.isPlaying)
            {
                var svc = Core.Services.Get<Core.ThemeService>();
                if (svc != null) activeId = svc.CurrentV4ThemeId;
            }

            if (v4Catalog.themes != null && v4Catalog.themes.Count > 0)
            {
                EditorGUILayout.BeginHorizontal();
                for (int i = 0; i < v4Catalog.themes.Count; i++)
                {
                    var t = v4Catalog.themes[i];
                    if (t == null) continue;
                    bool isActive = string.Equals(t.themeId, activeId, StringComparison.OrdinalIgnoreCase);

                    Color prevBg = GUI.backgroundColor;
                    if (isActive) GUI.backgroundColor = new Color(0.45f, 0.92f, 0.55f);

                    string btnText = isActive ? $"✓ {t.fallbackDisplayName}" : t.fallbackDisplayName;
                    if (GUILayout.Button(btnText, GUILayout.Height(32f)))
                    {
                        CarpFlowV4ThemeBuilder.SwitchV4ThemeById(t.themeId, saveScenes: !Application.isPlaying);
                    }

                    GUI.backgroundColor = prevBg;
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Select ThemeCatalog_V4", GUILayout.Height(22f)))
            {
                Selection.activeObject = v4Catalog;
                EditorGUIUtility.PingObject(v4Catalog);
            }
            if (GUILayout.Button("Sync Sound → Active Theme", GUILayout.Height(22f)))
            {
                SoundPackBuilder.SwitchSoundPackForTheme(activeId, saveCatalog: !Application.isPlaying);
            }
            if (!Application.isPlaying && GUILayout.Button("Rebuild V4 Theme Art", GUILayout.Height(22f)))
            {
                CarpFlowV4ThemeBuilder.BuildAndSyncAllV4Themes();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }
    }
}
