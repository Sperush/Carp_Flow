using UnityEngine;
using UnityEditor;
using CarpFlow;
internal class CommandScript : IRunCommand
{
    public void Execute(ExecutionResult result)
    {
        var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CarpFlow/Data/GameConfig.asset");
        result.Log("SNAPSHOT|editor|" + Application.dataPath + "|play=" + EditorApplication.isPlaying);
        result.Log("SNAPSHOT|economy|" + EditorJsonUtility.ToJson(cfg.economy));
        result.Log("SNAPSHOT|shop|" + EditorJsonUtility.ToJson(cfg.shop));
        result.Log("SNAPSHOT|boosters|" + EditorJsonUtility.ToJson(cfg.boosters));
        result.Log("SNAPSHOT|daily|" + EditorJsonUtility.ToJson(cfg.dailyTasks));
        result.Log("SNAPSHOT|spin|" + EditorJsonUtility.ToJson(cfg.luckySpin));
        result.Log("SNAPSHOT|fish|" + EditorJsonUtility.ToJson(cfg.fishCollection));
        result.Log("SNAPSHOT|tutorial|" + EditorJsonUtility.ToJson(cfg.tutorials));
        result.Log("SNAPSHOT|linkedCount|" + cfg.levels.levels.Count);
        foreach (var guid in AssetDatabase.FindAssets("t:LevelDefinition", new[]{"Assets/CarpFlow/Data/Levels"}))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var l = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
            result.Log("SNAPSHOT|level|" + JsonUtility.ToJson(l));
        }
        result.Log("SNAPSHOT|endless|" + cfg.levels.endlessTemplateRange.x + "," + cfg.levels.endlessTemplateRange.y);
    }
}
