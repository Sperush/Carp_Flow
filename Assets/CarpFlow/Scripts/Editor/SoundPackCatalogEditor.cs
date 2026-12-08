using System;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Custom Inspector for <see cref="SoundPackCatalog"/> with one-click Config Sound Pack switching
    /// and live in-Inspector audition controls (BGM states, stems, SFX cues).
    /// </summary>
    [CustomEditor(typeof(SoundPackCatalog))]
    public class SoundPackCatalogEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var catalog = (SoundPackCatalog)target;

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("CarpFlow Sound & Music Pack Switcher (Config Only)", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Chuyển đổi bộ Sound & Music toàn cục trực tiếp từ Config (dùng cho thử nghiệm hoặc chuẩn bị mở bán Shop / Reward sau này).\n" +
                "Hỗ trợ nghe thử nhanh BGM & SFX ngay trong Inspector.",
                MessageType.Info);

            string activeId = catalog.defaultPackId;
            if (Application.isPlaying)
            {
                var fb = Core.Services.Get<Core.FeedbackService>();
                if (fb != null && !string.IsNullOrEmpty(fb.ActiveSoundPackId))
                    activeId = fb.ActiveSoundPackId;
            }

            SoundPackDefinition activePack = catalog.Get(activeId);
            if (activePack != null)
            {
                EditorGUILayout.LabelField($"Active Pack: {activePack.fallbackDisplayName} ({activePack.musicalKey} - {activePack.bpmSummary})", EditorStyles.miniBoldLabel);
                if (!string.IsNullOrEmpty(activePack.moodDescription))
                {
                    EditorGUILayout.LabelField(activePack.moodDescription, EditorStyles.wordWrappedMiniLabel);
                }
            }

            if (catalog.packs != null && catalog.packs.Count > 0)
            {
                EditorGUILayout.Space(4);
                int cols = 2;
                for (int i = 0; i < catalog.packs.Count; i += cols)
                {
                    EditorGUILayout.BeginHorizontal();
                    for (int c = 0; c < cols; c++)
                    {
                        int idx = i + c;
                        if (idx >= catalog.packs.Count || catalog.packs[idx] == null)
                        {
                            GUILayout.FlexibleSpace();
                            continue;
                        }

                        var p = catalog.packs[idx];
                        bool isActive = string.Equals(p.packId, activeId, StringComparison.OrdinalIgnoreCase);

                        Color prevBg = GUI.backgroundColor;
                        GUI.backgroundColor = isActive
                            ? new Color(0.45f, 0.92f, 0.55f)
                            : Color.Lerp(Color.white, p.accentColor, 0.25f);

                        string tag = !string.IsNullOrEmpty(p.moodTag) ? $"[{p.moodTag}] " : "";
                        string priceTag = p.availableInShop && p.gemPrice > 0 ? $" - {p.gemPrice} Gems" : " - Free";
                        string label = isActive
                            ? $"✓ {tag}{p.fallbackDisplayName}\n{p.musicalKey}"
                            : $"{tag}{p.fallbackDisplayName}{priceTag}\n{p.musicalKey}";

                        if (GUILayout.Button(label, GUILayout.Height(38f)))
                        {
                            SoundPackBuilder.SwitchSoundPackById(p.packId, saveCatalog: !Application.isPlaying);
                            activePack = p;
                        }

                        GUI.backgroundColor = prevBg;
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }

            if (activePack != null && !Application.isPlaying)
            {
                EditorGUILayout.Space(6);
                EditorGUILayout.LabelField("In-Inspector Audio Audition", EditorStyles.miniBoldLabel);
                EditorGUILayout.BeginHorizontal();
                DrawPreviewBtn("▶ Menu BGM", activePack, BgmStateId.BGM_MENU_ZEN, loop: true);
                DrawPreviewBtn("▶ Game BGM", activePack, BgmStateId.BGM_GAME_FLOW, loop: true);
                DrawPreviewBtn("▶ Climax Stem", activePack, BgmStateId.BGM_GAME_CLIMAX, loop: true, useClimaxStem: true);
                DrawPreviewBtn("▶ Win Loop", activePack, BgmStateId.BGM_RESULT_WIN, loop: true);
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                DrawSfxPreviewBtn("▶ Fish Tap", activePack, FeedbackId.SFX_CORE_FISH_TAP);
                DrawSfxPreviewBtn("▶ Ascend", activePack, FeedbackId.SFX_CORE_DRAGON_ASCEND);
                DrawSfxPreviewBtn("▶ Fever!", activePack, FeedbackId.SFX_COMBO_FEVER_IGNITE);
                if (GUILayout.Button("■ Stop", GUILayout.Height(22f), GUILayout.Width(64f)))
                {
                    SoundPackBuilder.StopEditorPreviewClips();
                }
                EditorGUILayout.EndHorizontal();
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.Space(6);
                if (GUILayout.Button("Rebuild & Sync All Sound Packs", GUILayout.Height(24f)))
                {
                    SoundPackBuilder.BuildAndSyncAllSoundPacks();
                }
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);
            DrawDefaultInspector();
        }

        private static void DrawPreviewBtn(string label, SoundPackDefinition pack, BgmStateId state, bool loop, bool useClimaxStem = false)
        {
            if (GUILayout.Button(label, GUILayout.Height(22f)))
            {
                if (pack.TryGetBgm(state, out var tr) && tr != null)
                {
                    AudioClip clip = useClimaxStem && tr.climaxStemClip != null ? tr.climaxStemClip : tr.mainClip;
                    SoundPackBuilder.PlayEditorPreviewClip(clip, loop);
                }
            }
        }

        private static void DrawSfxPreviewBtn(string label, SoundPackDefinition pack, FeedbackId id)
        {
            if (GUILayout.Button(label, GUILayout.Height(22f)))
            {
                if (pack.TryGetSfx(id, out var cue) && cue != null && cue.clips != null && cue.clips.Length > 0)
                {
                    SoundPackBuilder.PlayEditorPreviewClip(cue.clips[0], loop: false);
                }
            }
        }
    }
}
