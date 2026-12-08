using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Editor utility menu to inspect, create, wire, or bake JSON parameters and synthesized
    /// Adaptive BGM / SFX clips into <see cref="FeedbackConfig"/> and <see cref="AudioCatalog"/>.
    /// </summary>
    public static class FeedbackConfigMenu
    {
        private const string AssetPath = "Assets/CarpFlow/Data/FeedbackConfig.asset";
        private const string JsonPath = "Assets/CarpFlow/Data/FeedbackDefaultConfig.json";
        private const string CatalogPath = "Assets/CarpFlow/Data/AudioCatalog.asset";
        private const string GameConfigPath = "Assets/CarpFlow/Data/GameConfig.asset";
        private const string SynthAudioDir = "Assets/CarpFlow/Audio/Synthesized";

        [MenuItem("CarpFlow/Audio & Haptics Config")]
        public static void SelectOrCreate()
        {
            var asset = AssetDatabase.LoadAssetAtPath<FeedbackConfig>(AssetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<FeedbackConfig>();
                AssetDatabase.CreateAsset(asset, AssetPath);
            }

            bool dirtyAsset = false;
            if (asset.jsonSource == null)
            {
                asset.jsonSource = AssetDatabase.LoadAssetAtPath<TextAsset>(JsonPath);
                dirtyAsset = true;
            }
            if (asset.fallbackCatalog == null)
            {
                asset.fallbackCatalog = AssetDatabase.LoadAssetAtPath<AudioCatalog>(CatalogPath);
                dirtyAsset = true;
            }
            if (dirtyAsset)
            {
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();
            }

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (cfg != null && cfg.feedback == null)
            {
                Undo.RecordObject(cfg, "Assign Feedback Config");
                cfg.feedback = asset;
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();
            }

            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }

        [MenuItem("CarpFlow/Bake Feedback JSON Into Inspector Lists")]
        public static void BakeJsonIntoAsset()
        {
            SelectOrCreate();
            var asset = AssetDatabase.LoadAssetAtPath<FeedbackConfig>(AssetPath);
            if (asset == null || asset.jsonSource == null) return;

            var doc = JsonUtility.FromJson<FeedbackConfigJsonDocument>(asset.jsonSource.text);
            if (doc == null) return;

            Undo.RecordObject(asset, "Bake Feedback JSON");
            asset.mixer = doc.mixer;
            asset.haptics = doc.haptics;
            asset.duckingTiers = doc.duckingTiers;
            asset.staggerRules = doc.staggerRules;
            asset.legacySfxMappings = doc.legacySfxMappings;
            asset.legacyMusicMappings = doc.legacyMusicMappings;
            asset.legacyHapticPresets = doc.legacyHapticPresets;
            asset.bgmStates = doc.bgmStates;
            asset.events = doc.events;

            int bgmClipsAssigned = AssignSynthesizedBgmClips(asset.bgmStates);
            int sfxClipsAssigned = AssignSynthesizedSfxClips(asset.events);
            UpdateFallbackAudioCatalog();

            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log(
                $"[FeedbackConfig] Baked {asset.events?.Length ?? 0} events ({sfxClipsAssigned} SFX clips wired) " +
                $"and {asset.bgmStates?.Length ?? 0} BGM states ({bgmClipsAssigned} BGM/Stem clips wired) from '{asset.jsonSource.name}'.");
        }

        private static int AssignSynthesizedBgmClips(BgmStateEntry[] states)
        {
            if (states == null) return 0;

            var menuZen = LoadClip("BGM_MENU_ZEN.wav");
            var codexSanctuary = LoadClip("BGM_CODEX_SANCTUARY.wav");
            var gameFlow = LoadClip("BGM_GAME_FLOW.wav");
            var climaxStem = LoadClip("BGM_STEM_CLIMAX.wav");
            var dangerStem = LoadClip("BGM_STEM_DANGER.wav");
            var winLoop = LoadClip("BGM_RESULT_WIN_LOOP.wav");
            var loseAmbience = LoadClip("BGM_RESULT_LOSE_AMBIENCE.wav");

            int wiredCount = 0;
            for (int i = 0; i < states.Length; i++)
            {
                var entry = states[i];
                if (entry == null) continue;
                entry.Normalize();

                switch (entry.state)
                {
                    case BgmStateId.BGM_MENU_ZEN:
                        if (menuZen != null) { entry.mainClip = menuZen; wiredCount++; }
                        break;

                    case BgmStateId.BGM_CODEX_SANCTUARY:
                        if (codexSanctuary != null) { entry.mainClip = codexSanctuary; wiredCount++; }
                        break;

                    case BgmStateId.BGM_GAME_FLOW:
                    case BgmStateId.BGM_GAME_CLIMAX:
                    case BgmStateId.BGM_GAME_DANGER:
                    case BgmStateId.BGM_GAME_FOCUS:
                        if (gameFlow != null) { entry.mainClip = gameFlow; wiredCount++; }
                        if (climaxStem != null) { entry.climaxStemClip = climaxStem; wiredCount++; }
                        if (dangerStem != null) { entry.dangerStemClip = dangerStem; wiredCount++; }
                        break;

                    case BgmStateId.BGM_RESULT_WIN:
                        if (winLoop != null) { entry.mainClip = winLoop; wiredCount++; }
                        break;

                    case BgmStateId.BGM_RESULT_LOSE:
                        if (loseAmbience != null) { entry.mainClip = loseAmbience; wiredCount++; }
                        break;
                }
            }

            return wiredCount;
        }

        private static int AssignSynthesizedSfxClips(FeedbackEntry[] events)
        {
            if (events == null) return 0;

            int wiredCount = 0;
            var variantList = new List<AudioClip>(4);

            for (int i = 0; i < events.Length; i++)
            {
                var entry = events[i];
                if (entry == null) continue;
                entry.Normalize();
                if (entry.id == FeedbackId.None) continue;

                string idName = entry.id.ToString();
                if (entry.id == FeedbackId.SFX_CORE_POND_SPLASH)
                {
                    variantList.Clear();
                    for (int v = 1; v <= 3; v++)
                    {
                        var vClip = LoadClip($"{idName}_{v}.wav");
                        if (vClip != null) variantList.Add(vClip);
                    }
                    if (variantList.Count == 0)
                    {
                        var single = LoadClip($"{idName}.wav");
                        if (single != null) variantList.Add(single);
                    }
                    if (variantList.Count > 0)
                    {
                        entry.clips = variantList.ToArray();
                        wiredCount += entry.clips.Length;
                    }
                    continue;
                }

                var clip = LoadClip($"{idName}.wav");
                if (clip != null)
                {
                    entry.clips = new[] { clip };
                    wiredCount++;
                }
            }

            return wiredCount;
        }

        private static void UpdateFallbackAudioCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<AudioCatalog>(CatalogPath);
            if (catalog == null || catalog.music == null) return;

            var menuZen = LoadClip("BGM_MENU_ZEN.wav");
            var gameFlow = LoadClip("BGM_GAME_FLOW.wav");
            bool changed = false;

            for (int i = 0; i < catalog.music.Length; i++)
            {
                var m = catalog.music[i];
                if (m == null) continue;
                if (m.id == MusicId.Menu && menuZen != null && m.clip != menuZen)
                {
                    m.clip = menuZen;
                    changed = true;
                }
                else if (m.id == MusicId.Game && gameFlow != null && m.clip != gameFlow)
                {
                    m.clip = gameFlow;
                    changed = true;
                }
            }

            if (changed)
            {
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
            }
        }

        private static AudioClip LoadClip(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<AudioClip>($"{SynthAudioDir}/{fileName}");
        }
    }
}
