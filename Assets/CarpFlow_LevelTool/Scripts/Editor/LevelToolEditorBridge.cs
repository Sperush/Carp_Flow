using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace CarpFlow.LevelTool.Editor
{
    /// <summary>
    /// Registers UnityEditor AssetDatabase and native file dialog hooks onto LevelAssetBridge.
    /// Keeps all UnityEditor dependencies strictly inside the Editor assembly.
    /// </summary>
    [InitializeOnLoad]
    public static class LevelToolEditorBridge
    {
        static LevelToolEditorBridge()
        {
            LevelAssetBridge.OpenFileDialogFunc = OpenFileDialog;
            LevelAssetBridge.SaveFileDialogFunc = SaveFileDialog;
            LevelAssetBridge.LoadAssetAtPathFunc = LoadAssetAtPath;
            LevelAssetBridge.SaveToExistingAssetFunc = SaveToExistingAsset;
            LevelAssetBridge.SaveAssetAtAbsolutePathFunc = SaveAssetAtAbsolutePath;
            LevelAssetBridge.CreateNewAssetFunc = CreateNewAsset;
            LevelAssetBridge.ListDatabaseLevelsFunc = ListDatabaseLevels;
        }

        private static string OpenFileDialog(string title, string directory, string[] filters)
        {
            if (filters != null && filters.Length >= 2)
                return EditorUtility.OpenFilePanelWithFilters(title, directory, filters);
            return EditorUtility.OpenFilePanel(title, directory, "");
        }

        private static string SaveFileDialog(string title, string directory, string defaultName, string extension)
        {
            return EditorUtility.SaveFilePanel(title, directory, defaultName, extension);
        }

        private static LevelDefinition LoadAssetAtPath(string absoluteOrRelativePath)
        {
            string rel = ToProjectRelativePath(absoluteOrRelativePath);
            if (string.IsNullOrEmpty(rel)) return null;
            return AssetDatabase.LoadAssetAtPath<LevelDefinition>(rel);
        }

        private static bool SaveToExistingAsset(LevelDefinition target, LevelDocument doc)
        {
            if (target == null || doc == null) return false;
            Undo.RecordObject(target, "Save Level Tool Changes");
            doc.ApplyToLevelDefinition(target);
            EditorUtility.SetDirty(target);
            AssetDatabase.SaveAssets();
            return true;
        }

        private static bool SaveAssetAtAbsolutePath(string absoluteOrRelativePath, LevelDocument doc)
        {
            string rel = ToProjectRelativePath(absoluteOrRelativePath);
            if (string.IsNullOrEmpty(rel) || doc == null) return false;

            string dir = Path.GetDirectoryName(rel);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var existing = AssetDatabase.LoadAssetAtPath<LevelDefinition>(rel);
            if (existing != null)
            {
                Undo.RecordObject(existing, "Export Level Asset");
                doc.ApplyToLevelDefinition(existing);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssets();
                return true;
            }

            var created = ScriptableObject.CreateInstance<LevelDefinition>();
            doc.ApplyToLevelDefinition(created);
            created.name = Path.GetFileNameWithoutExtension(rel);
            AssetDatabase.CreateAsset(created, rel);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return true;
        }

        private static string CreateNewAsset(LevelDocument doc, LevelDatabase database)
        {
            if (doc == null) return null;

            const string defaultDir = "Assets/CarpFlow/Data/Levels";
            string targetDir = Directory.Exists(defaultDir) ? defaultDir : "Assets";
            string defaultFile = $"Level_{doc.levelNumber:000}";

            string savePath = EditorUtility.SaveFilePanelInProject(
                "Lưu Level Asset Mới",
                defaultFile,
                "asset",
                "Chọn vị trí lưu ScriptableObject LevelDefinition",
                targetDir);

            if (string.IsNullOrEmpty(savePath)) return null;

            var asset = ScriptableObject.CreateInstance<LevelDefinition>();
            doc.ApplyToLevelDefinition(asset);
            asset.name = Path.GetFileNameWithoutExtension(savePath);

            AssetDatabase.CreateAsset(asset, savePath);

            if (database != null && !database.levels.Contains(asset))
            {
                Undo.RecordObject(database, "Add Level To Database");
                database.levels.Add(asset);
                EditorUtility.SetDirty(database);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return savePath;
        }

        private static List<LevelEntryInfo> ListDatabaseLevels(LevelDatabase db)
        {
            var result = new List<LevelEntryInfo>();
            if (db == null || db.levels == null) return result;

            for (int i = 0; i < db.levels.Count; i++)
            {
                var lvl = db.levels[i];
                if (lvl == null) continue;
                result.Add(new LevelEntryInfo
                {
                    Index = i,
                    LevelNumber = lvl.levelNumber,
                    Difficulty = lvl.difficulty,
                    TotalFish = lvl.TotalFish,
                    Name = lvl.name,
                    AssetPath = AssetDatabase.GetAssetPath(lvl),
                    AssetRef = lvl
                });
            }
            return result;
        }

        private static string ToProjectRelativePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string normPath = path.Replace('\\', '/');
            string normData = Application.dataPath.Replace('\\', '/');
            if (normPath.StartsWith(normData, StringComparison.OrdinalIgnoreCase))
                return "Assets" + normPath.Substring(normData.Length);
            if (normPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                return normPath;
            return null;
        }
    }
}
