using System;
using System.Collections.Generic;
using System.IO;
using SFB;
using UnityEngine;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Cross-platform (Editor + Standalone) file import/export for Unity .asset (primary) and .json level files.
    /// </summary>
    public static class LevelFileIO
    {
        public static LevelDocument ImportWithDialog(out string statusMessage)
        {
            statusMessage = string.Empty;
            string path = OpenLevelFileDialog();
            if (string.IsNullOrEmpty(path)) return null;

            return ImportFromPath(path, out statusMessage);
        }

        public static LevelDocument ImportFromPath(string path, out string statusMessage)
        {
            statusMessage = string.Empty;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                statusMessage = "Không tìm thấy file đã chọn.";
                return null;
            }

            try
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                string fileName = Path.GetFileNameWithoutExtension(path);

                if (ext == ".asset")
                {
                    if (LevelAssetBridge.LoadAssetAtPathFunc != null)
                    {
                        var assetDef = LevelAssetBridge.LoadAssetAtPathFunc(path);
                        if (assetDef != null)
                        {
                            statusMessage = $"Đã nhập {fileName}.asset";
                            return LevelDocument.FromLevelDefinition(assetDef, path);
                        }
                    }

                    string yaml = File.ReadAllText(path);
                    var parsed = LevelJsonSerializer.FromUnityAssetYaml(yaml, fileName);
                    statusMessage = $"Đã nhập {fileName}.asset";
                    return parsed;
                }

                string json = File.ReadAllText(path);
                var doc = LevelJsonSerializer.FromJson(json, fileName);
                statusMessage = $"Đã nhập {fileName}.json";
                return doc;
            }
            catch (Exception ex)
            {
                statusMessage = $"Lỗi nhập file: {ex.Message}";
                Debug.LogWarning($"[LevelFileIO] Import error: {ex}");
                return null;
            }
        }

        public static bool ExportAssetWithDialog(LevelDocument doc, out string savedPath, out string statusMessage)
        {
            savedPath = null;
            statusMessage = string.Empty;
            if (doc == null)
            {
                statusMessage = "Không có dữ liệu để xuất.";
                return false;
            }

            string defaultBaseName = string.IsNullOrEmpty(doc.displayName)
                ? $"Level_{doc.levelNumber:000}"
                : Path.GetFileNameWithoutExtension(doc.displayName);

            string path = SaveAssetFileDialog(defaultBaseName);
            if (string.IsNullOrEmpty(path))
                return false;

            return ExportToPath(doc, path, out savedPath, out statusMessage);
        }

        public static bool ExportToPath(LevelDocument doc, string path, out string savedPath, out string statusMessage)
        {
            savedPath = path;
            statusMessage = string.Empty;
            try
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".json")
                {
                    string dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                        Directory.CreateDirectory(dir);

                    File.WriteAllText(path, LevelJsonSerializer.ToJson(doc, prettyPrint: true));
                    savedPath = path;
                    statusMessage = $"Đã xuất {Path.GetFileName(path)}";
                    return true;
                }

                if (ext != ".asset")
                    path += ".asset";

                if (LevelAssetBridge.SaveAssetAtAbsolutePathFunc != null &&
                    LevelAssetBridge.SaveAssetAtAbsolutePathFunc(path, doc))
                {
                    savedPath = path;
                    statusMessage = $"Đã xuất {Path.GetFileName(path)}";
                    return true;
                }

                string targetDir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                    Directory.CreateDirectory(targetDir);

                string assetName = Path.GetFileNameWithoutExtension(path);
                string yaml = LevelJsonSerializer.ToUnityAssetYaml(doc, assetName);
                File.WriteAllText(path, yaml);
                savedPath = path;
                statusMessage = $"Đã xuất {Path.GetFileName(path)}";
                return true;
            }
            catch (Exception ex)
            {
                statusMessage = $"Lỗi xuất file: {ex.Message}";
                Debug.LogWarning($"[LevelFileIO] Export error: {ex}");
                return false;
            }
        }

        public static bool ExportJsonWithDialog(LevelDocument doc, out string savedPath, out string statusMessage)
        {
            savedPath = null;
            statusMessage = string.Empty;
            if (doc == null)
            {
                statusMessage = "Không có dữ liệu để xuất.";
                return false;
            }

            string defaultBaseName = string.IsNullOrEmpty(doc.displayName)
                ? $"Level_{doc.levelNumber:000}"
                : Path.GetFileNameWithoutExtension(doc.displayName);

            string path = SaveJsonFileDialog(defaultBaseName);
            if (string.IsNullOrEmpty(path))
                return false;

            return ExportJsonToPath(doc, path, out savedPath, out statusMessage);
        }

        public static bool ExportJsonToPath(LevelDocument doc, string path, out string savedPath, out string statusMessage)
        {
            if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                path += ".json";
            return ExportToPath(doc, path, out savedPath, out statusMessage);
        }

        public static List<LevelEntryInfo> GetDatabaseEntries(LevelDatabase db)
        {
            if (LevelAssetBridge.ListDatabaseLevelsFunc != null)
                return LevelAssetBridge.ListDatabaseLevelsFunc(db);

            var list = new List<LevelEntryInfo>();
            if (db == null || db.levels == null) return list;

            for (int i = 0; i < db.levels.Count; i++)
            {
                var lvl = db.levels[i];
                if (lvl == null) continue;
                list.Add(new LevelEntryInfo
                {
                    Index = i,
                    LevelNumber = lvl.levelNumber,
                    Difficulty = lvl.difficulty,
                    TotalFish = lvl.TotalFish,
                    Name = lvl.name,
                    AssetPath = null,
                    AssetRef = lvl
                });
            }
            return list;
        }

        private static string GetDefaultLevelDirectory()
        {
            string levelsDir = Path.Combine(Application.dataPath, "CarpFlow/Data/Levels");
            return Directory.Exists(levelsDir) ? levelsDir : Application.dataPath;
        }

        private static string OpenLevelFileDialog()
        {
            if (LevelAssetBridge.OpenFileDialogFunc != null)
            {
                return LevelAssetBridge.OpenFileDialogFunc(
                    "Nhập Level (.asset / .json)",
                    GetDefaultLevelDirectory(),
                    new[] { "Level Asset & JSON", "asset,json", "Unity Level Asset", "asset", "JSON Level", "json", "All Files", "*" });
            }

            try
            {
                var filters = new[]
                {
                    new ExtensionFilter("Unity Level Asset", "asset"),
                    new ExtensionFilter("Level Asset & JSON", "asset", "json"),
                    new ExtensionFilter("JSON Level", "json"),
                    new ExtensionFilter("All Files", "*")
                };
                var paths = StandaloneFileBrowser.OpenFilePanel("Nhập Level", "", filters, false);
                return (paths != null && paths.Length > 0) ? paths[0] : string.Empty;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LevelFileIO] File browser unavailable: {ex.Message}");
                return string.Empty;
            }
        }

        private static string SaveAssetFileDialog(string defaultBaseName)
        {
            if (LevelAssetBridge.SaveFileDialogFunc != null)
            {
                return LevelAssetBridge.SaveFileDialogFunc(
                    "Xuất Level Asset (.asset)",
                    GetDefaultLevelDirectory(),
                    defaultBaseName,
                    "asset");
            }

            try
            {
                var filters = new[]
                {
                    new ExtensionFilter("Unity Level Asset", "asset"),
                    new ExtensionFilter("JSON Level", "json")
                };
                string chosen = StandaloneFileBrowser.SaveFilePanel("Xuất Level (.asset)", "", defaultBaseName, filters);
                if (!string.IsNullOrEmpty(chosen)) return chosen;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LevelFileIO] Save browser unavailable, falling back to persistentDataPath: {ex.Message}");
            }

            string fallbackDir = Path.Combine(Application.persistentDataPath, "LevelExports");
            return Path.Combine(fallbackDir, defaultBaseName + ".asset");
        }

        private static string SaveJsonFileDialog(string defaultBaseName)
        {
            if (LevelAssetBridge.SaveFileDialogFunc != null)
            {
                return LevelAssetBridge.SaveFileDialogFunc(
                    "Xuất Level JSON",
                    GetDefaultLevelDirectory(),
                    defaultBaseName,
                    "json");
            }

            try
            {
                var filters = new[] { new ExtensionFilter("JSON Level", "json") };
                string chosen = StandaloneFileBrowser.SaveFilePanel("Xuất Level JSON", "", defaultBaseName, filters);
                if (!string.IsNullOrEmpty(chosen)) return chosen;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LevelFileIO] Save browser unavailable, falling back to persistentDataPath: {ex.Message}");
            }

            string fallbackDir = Path.Combine(Application.persistentDataPath, "LevelExports");
            return Path.Combine(fallbackDir, defaultBaseName + ".json");
        }
    }
}
