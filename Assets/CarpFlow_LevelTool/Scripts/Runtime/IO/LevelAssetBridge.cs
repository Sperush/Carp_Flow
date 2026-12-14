using System;
using System.Collections.Generic;

namespace CarpFlow.LevelTool
{
    public struct LevelEntryInfo
    {
        public int Index;
        public int LevelNumber;
        public LevelDifficulty Difficulty;
        public int TotalFish;
        public string Name;
        public string AssetPath;
        public LevelDefinition AssetRef;
    }

    /// <summary>
    /// Runtime-safe delegate bridge populated by Editor scripts when running inside Unity Editor.
    /// Allows Runtime UI code to save/load ScriptableObject .asset files cleanly without depending on UnityEditor.
    /// </summary>
    public static class LevelAssetBridge
    {
        public static Func<string, string, string[], string> OpenFileDialogFunc;
        public static Func<string, string, string, string, string> SaveFileDialogFunc;
        public static Func<string, LevelDefinition> LoadAssetAtPathFunc;
        public static Func<LevelDefinition, LevelDocument, bool> SaveToExistingAssetFunc;
        public static Func<string, LevelDocument, bool> SaveAssetAtAbsolutePathFunc;
        public static Func<LevelDocument, LevelDatabase, string> CreateNewAssetFunc;
        public static Func<LevelDatabase, List<LevelEntryInfo>> ListDatabaseLevelsFunc;

        public static bool IsEditorBridgeAvailable => SaveToExistingAssetFunc != null;
    }
}
