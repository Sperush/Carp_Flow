using UnityEditor;
using UnityEngine;
using CarpFlow;

public static class UpdateLevelsFromSheet
{
    public static readonly int[] LevelSlots = new int[] { 4, 4, 4, 4, 3, 4, 3, 3, 4, 3, 4, 3, 3, 4, 3, 4, 4, 4, 3, 3, 4, 3, 3, 4, 3, 4, 3, 3, 3, 2, 4, 3, 3, 3, 2, 4, 3, 3, 3, 2, 4, 3, 3, 3, 2, 4, 3, 3, 4, 2 };
    public static readonly int[] LevelLanes = new int[] { 2, 3, 3, 4, 4, 3, 4, 4, 3, 4, 4, 4, 4, 3, 4, 3, 3, 4, 4, 4, 3, 4, 4, 4, 4, 3, 4, 4, 4, 4, 3, 4, 4, 4, 4, 3, 4, 4, 4, 4, 3, 4, 4, 4, 4, 3, 4, 4, 4, 4 };
    public static readonly int[] LevelFish = new int[] { 12, 16, 20, 24, 28, 24, 32, 36, 28, 40, 32, 36, 44, 30, 48, 32, 36, 40, 42, 48, 32, 44, 50, 46, 52, 36, 48, 52, 50, 56, 36, 52, 58, 54, 60, 40, 56, 60, 58, 64, 42, 60, 64, 62, 68, 45, 60, 70, 65, 75 };

    [MenuItem("CarpFlow/Update Levels From Sheet")]
    public static void RunUpdate()
    {
        int count = 0;
        for (int i = 0; i < 50; i++)
        {
            int levelNum = i + 1;
            string path = $"Assets/CarpFlow/Data/Levels/Level_{levelNum:D3}.asset";
            var levelDef = AssetDatabase.LoadAssetAtPath<LevelDefinition>(path);
            
            if (levelDef != null)
            {
                Undo.RecordObject(levelDef, "Update Level Data");
                levelDef.gen.slots = LevelSlots[i];
                levelDef.gen.lanes = LevelLanes[i];
                levelDef.gen.fishCount = LevelFish[i];
                
                var r = LevelGenerator.Generate(levelDef.gen);
                levelDef.Apply(r);
                
                EditorUtility.SetDirty(levelDef);
                count++;
            }
            else
            {
                Debug.LogWarning($"Could not find level at path: {path}");
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Successfully updated {count} levels.");
    }
}
