using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Custom Inspector for <see cref="SoundPackDefinition"/> allowing instant auditioning,
    /// activation in Config, and auto-wiring from folder.
    /// </summary>
    [CustomEditor(typeof(SoundPackDefinition))]
    public class SoundPackDefinitionEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var pack = (SoundPackDefinition)target;

            EditorGUILayout.BeginVertical("box");
            string tag = !string.IsNullOrEmpty(pack.moodTag) ? $"[{pack.moodTag}] " : "";
            EditorGUILayout.LabelField($"Sound Pack: {tag}{pack.fallbackDisplayName} ({pack.packId})", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"{pack.musicalKey} - {pack.bpmSummary} - BGM: {pack.bgmTracks?.Count ?? 0} states - SFX: {pack.sfxCues?.Count ?? 0} cues", EditorStyles.miniLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Set As Active Sound Pack", GUILayout.Height(26f)))
            {
                SoundPackBuilder.SwitchSoundPackById(pack.packId, saveCatalog: !Application.isPlaying);
            }
            if (!Application.isPlaying && GUILayout.Button("Auto-Wire From Folder", GUILayout.Height(26f)))
            {
                string folder = pack.packId == "zen_classic"
                    ? SoundPackBuilder.SynthAudioRoot
                    : $"{SoundPackBuilder.PacksAudioRoot}/{pack.packId}";
                SoundPackBuilder.AutoWirePackFromFolder(pack, folder);
                EditorUtility.SetDirty(pack);
                AssetDatabase.SaveAssets();
            }
            EditorGUILayout.EndHorizontal();

            if (!Application.isPlaying)
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("▶ Menu BGM", GUILayout.Height(22f)) && pack.TryGetBgm(BgmStateId.BGM_MENU_ZEN, out var mTr))
                    SoundPackBuilder.PlayEditorPreviewClip(mTr.mainClip, true);
                if (GUILayout.Button("▶ Game BGM", GUILayout.Height(22f)) && pack.TryGetBgm(BgmStateId.BGM_GAME_FLOW, out var gTr))
                    SoundPackBuilder.PlayEditorPreviewClip(gTr.mainClip, true);
                if (GUILayout.Button("▶ Win Fanfare", GUILayout.Height(22f)) && pack.TryGetSfx(FeedbackId.SFX_RESULT_WIN_FANFARE, out var wCue) && wCue.clips?.Length > 0)
                    SoundPackBuilder.PlayEditorPreviewClip(wCue.clips[0], false);
                if (GUILayout.Button("■ Stop", GUILayout.Height(22f), GUILayout.Width(60f)))
                    SoundPackBuilder.StopEditorPreviewClips();
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(6);
            DrawDefaultInspector();
        }
    }
}
