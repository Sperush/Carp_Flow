using CarpFlow.Analytics;
using UnityEditor;

namespace CarpFlow.EditorTools
{
    /// <summary>Menu shortcut: opens (or creates and wires) the AnalyticsConfig asset.</summary>
    public static class AnalyticsConfigMenu
    {
        private const string AssetPath = "Assets/CarpFlow/Data/AnalyticsConfig.asset";
        private const string GameConfigPath = "Assets/CarpFlow/Data/GameConfig.asset";

        [MenuItem("CarpFlow/Analytics Config")]
        public static void SelectOrCreate()
        {
            var asset = AssetDatabase.LoadAssetAtPath<AnalyticsConfig>(AssetPath);
            if (asset == null)
            {
                asset = UnityEngine.ScriptableObject.CreateInstance<AnalyticsConfig>();
                AssetDatabase.CreateAsset(asset, AssetPath);
                AssetDatabase.SaveAssets();
            }

            var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (cfg != null && cfg.analytics == null)
            {
                Undo.RecordObject(cfg, "Assign Analytics Config");
                cfg.analytics = asset;
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();
            }

            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }
    }
}

