using System.IO;
using CarpFlow.Data;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Creates, repairs, and selects <see cref="ChallengeEventConfig"/> and the 4 modular
    /// <see cref="ChallengeEventDefinitionSO"/> assets wired into <see cref="GameConfig"/>.
    /// Menu: <c>CarpFlow &gt; Challenge Events Config</c>.
    /// </summary>
    public static class ChallengeEventConfigMenu
    {
        private const string MasterAssetPath = "Assets/CarpFlow/Data/ChallengeEventConfig.asset";
        private const string EventFolder = "Assets/CarpFlow/Data/ChallengeEvents";
        private const string GameConfigPath = "Assets/CarpFlow/Data/GameConfig.asset";

        [MenuItem("CarpFlow/Challenge Events Config")]
        public static void SelectOrCreate()
        {
            if (!Directory.Exists(EventFolder))
            {
                Directory.CreateDirectory(EventFolder);
            }

            var reverse = EnsureEventAsset<ReverseGateEventConfig>(
                $"{EventFolder}/Evt_ReverseGate.asset", c => c.ApplyDefaults());
            var frost = EnsureEventAsset<FrostCurrentEventConfig>(
                $"{EventFolder}/Evt_FrostCurrent.asset", c => c.ApplyDefaults());
            var whirlpool = EnsureEventAsset<WhirlpoolSealEventConfig>(
                $"{EventFolder}/Evt_WhirlpoolSeal.asset", c => c.ApplyDefaults());
            var storm = EnsureEventAsset<StormTailwindEventConfig>(
                $"{EventFolder}/Evt_StormTailwind.asset", c => c.ApplyDefaults());

            bool dirtyTut = false;
            ChallengeEventDefinitionSO[] defaults = { reverse, frost, whirlpool, storm };
            dirtyTut |= EnsureTutorialBackfilled(reverse, () => ReverseGateEventConfig.CreateRuntimeDefault().tutorial);
            dirtyTut |= EnsureTutorialBackfilled(frost, () => FrostCurrentEventConfig.CreateRuntimeDefault().tutorial);
            dirtyTut |= EnsureTutorialBackfilled(whirlpool, () => WhirlpoolSealEventConfig.CreateRuntimeDefault().tutorial);
            dirtyTut |= EnsureTutorialBackfilled(storm, () => StormTailwindEventConfig.CreateRuntimeDefault().tutorial);

            var master = AssetDatabase.LoadAssetAtPath<ChallengeEventConfig>(MasterAssetPath);
            bool createdMaster = master == null;
            if (createdMaster)
            {
                master = ScriptableObject.CreateInstance<ChallengeEventConfig>();
                master.ApplyDefaults(populateFallbackList: false);
                AssetDatabase.CreateAsset(master, MasterAssetPath);
            }

            bool dirtyMaster = createdMaster;
            if (master.events == null)
            {
                master.events = new System.Collections.Generic.List<ChallengeEventDefinitionSO>();
                dirtyMaster = true;
            }

            for (int i = 0; i < defaults.Length; i++)
            {
                if (defaults[i] != null && !master.events.Contains(defaults[i]))
                {
                    master.events.Add(defaults[i]);
                    dirtyMaster = true;
                }
            }

            if (dirtyMaster) EditorUtility.SetDirty(master);

            var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (gameCfg != null && gameCfg.challengeEvents != master)
            {
                gameCfg.challengeEvents = master;
                EditorUtility.SetDirty(gameCfg);
                AssetDatabase.SaveAssetIfDirty(gameCfg);
            }

            for (int i = 0; i < defaults.Length; i++)
            {
                if (defaults[i] != null) AssetDatabase.SaveAssetIfDirty(defaults[i]);
            }
            if (dirtyMaster) AssetDatabase.SaveAssetIfDirty(master);
            if (dirtyTut) AssetDatabase.Refresh();

            Selection.activeObject = master;
            EditorGUIUtility.PingObject(master);
        }

        private static bool EnsureTutorialBackfilled(ChallengeEventDefinitionSO def, System.Func<ChallengeEventTutorialMeta> createDefault)
        {
            if (def == null || !string.IsNullOrEmpty(def.tutorial.tutorialId)) return false;
            var meta = createDefault();
            def.tutorial = meta;
            EditorUtility.SetDirty(def);
            return true;
        }

        private static T EnsureEventAsset<T>(string path, System.Action<T> initDefaults)
            where T : ChallengeEventDefinitionSO
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            initDefaults?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            return asset;
        }
    }
}
