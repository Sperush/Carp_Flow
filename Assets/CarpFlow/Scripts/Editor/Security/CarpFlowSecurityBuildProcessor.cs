using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using CarpFlow.Data;
using CarpFlow.Internal;
using CarpFlow.Localization;
using CarpFlow.Security;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CarpFlow.SecurityTools
{
    /// <summary>
    /// Automates pre-build encryption of data vaults, AI-honeypot decoy asset substitution,
    /// optional LZ4 GPU sprite vaulting + PNG block scrambling, and crash-safe asset restoration.
    /// </summary>
    [InitializeOnLoad]
    public sealed class CarpFlowSecurityBuildProcessor : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        private const string BackupRootDir = "Library/CarpFlowSecurityBackup";
        private const string JournalFileName = "journal.json";
        private const string ResourcesDataDir = "Assets/CarpFlow/Resources/Data";
        private const string DataVaultAssetPath = ResourcesDataDir + "/lib_icu_brk_v4.bytes";
        private const string SpriteVaultAssetPath = ResourcesDataDir + "/lib_icu_cmap_v4.bytes";
        private const string GameConfigAssetPath = "Assets/CarpFlow/Data/GameConfig.asset";
        private const string LocalizationAssetPath = "Assets/CarpFlow/Resources/Localization/LocalizationDatabase.asset";
        private const string TempBundleBuildDir = "Temp/CarpFlowSpriteVaultBuild";

        private static bool _isPrepared;

        [Serializable]
        private class BackupEntry
        {
            public string originalAssetPath;
            public string backupFileName;
            public long originalByteLength;
            public uint originalFnv1a;
        }

        [Serializable]
        private class BackupJournal
        {
            public List<BackupEntry> entries = new List<BackupEntry>();
            public List<string> createdArtifacts = new List<string>();
        }

        internal sealed class SpriteVaultPlan
        {
            public readonly List<string> Included = new List<string>(256);
            public readonly HashSet<string> Excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public readonly List<string> ExcludedByCollision = new List<string>(32);
        }

        internal static bool HasPendingBackup() => File.Exists(GetJournalPath());

        internal static bool HasStaleVaultArtifacts() => File.Exists(DataVaultAssetPath) || File.Exists(SpriteVaultAssetPath);

        internal static bool IsThemeArtPath(string normPath)
        {
            if (string.IsNullOrEmpty(normPath)) return false;
            string norm = normPath.Replace('\\', '/');
            return norm.StartsWith("Assets/CarpFlow/Art/Themes/", StringComparison.OrdinalIgnoreCase)
                || norm.StartsWith("Assets/CarpFlow/Art/Themes_V4/", StringComparison.OrdinalIgnoreCase);
        }

        static CarpFlowSecurityBuildProcessor()
        {
            BuildPlayerWindow.RegisterBuildPlayerHandler(OnBuildPlayerWindow);

            if (!BuildPipeline.isBuildingPlayer && File.Exists(GetJournalPath()))
            {
                EditorApplication.delayCall += () =>
                {
                    if (!BuildPipeline.isBuildingPlayer && File.Exists(GetJournalPath()))
                    {
                        Debug.LogWarning("[CarpFlow Security] Recovering un-restored build backup after interrupted session...");
                        CleanupPostBuild();
                    }
                };
            }
        }

        public int callbackOrder => _isPrepared ? 1000 : -100;

        public void OnPreprocessBuild(BuildReport report)
        {
            if (!_isPrepared)
            {
                PrepareBuildInternal(report.summary.platform, report.summary.options, allowAssetBundleBuild: false);
            }
        }

        public void OnPostprocessBuild(BuildReport report)
        {
            CleanupPostBuild();
        }

        private static void OnBuildPlayerWindow(BuildPlayerOptions options)
        {
            try
            {
                PreparePreBuild(options.target, options.options);
                BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
            }
            finally
            {
                CleanupPostBuild();
            }
        }

        public static void PreparePreBuild(BuildTarget target, BuildOptions options)
        {
            PrepareBuildInternal(target, options, allowAssetBundleBuild: true);
        }

        private static void PrepareBuildInternal(BuildTarget target, BuildOptions options, bool allowAssetBundleBuild)
        {
            if (_isPrepared) return;

            if ((options & BuildOptions.Development) != 0)
            {
                Debug.Log("[CarpFlow Security] Development build detected — skipping release vault poisoning/scrambling.");
                return;
            }

            SecurityVaultConfig loadedConfig = AssetDatabase.LoadAssetAtPath<SecurityVaultConfig>(SecurityVaultConfig.DefaultAssetPath);
            SecurityVaultConfig tempConfig = null;
            SecurityVaultConfig config = loadedConfig;
            if (config == null)
            {
                tempConfig = ScriptableObject.CreateInstance<SecurityVaultConfig>();
                config = tempConfig;
            }

            try
            {
                if (config.disableSrDebuggerInRelease && SRDebugger.Editor.SRDebugEditor.IsEnabled)
                {
                    Debug.LogWarning("[CarpFlow Security] SRDebugger is currently enabled! Disable it via 'CarpFlow > Security & Anti-Crack Center' before shipping a Release build.");
                }

                if (!config.enableDataVaultInBuild && !config.enableSpriteVaultInBuild)
                {
                    return;
                }

                if (File.Exists(GetJournalPath()))
                {
                    Debug.LogWarning("[CarpFlow Security] Stale build backup journal detected before build. Recovering before continuing...");
                    CleanupPostBuild();
                    if (File.Exists(GetJournalPath()))
                    {
                        throw new BuildFailedException(
                            "[CarpFlow Security] Un-restored build backup detected and could not be cleanly recovered. " +
                            "Run 'Emergency Restore Build Backup' in Security Center before building to prevent baking scrambled PNGs.");
                    }
                }

                _isPrepared = true;
                Directory.CreateDirectory(BackupRootDir);

                var journal = new BackupJournal();
                var backedUpPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                SaveJournal(journal);

                if (config.enableDataVaultInBuild)
                {
                    BuildDataVaultAndPoisonDecoys(config, journal, backedUpPaths);
                }

                if (config.enableSpriteVaultInBuild)
                {
                    if (allowAssetBundleBuild)
                    {
                        BuildSpriteVaultAndScramblePngs(target, config, journal, backedUpPaths);
                    }
                    else
                    {
                        Debug.LogWarning("[CarpFlow Security] GPU Sprite Vault skipped because AssetBundle compilation cannot run inside OnPreprocessBuild; use BuildPlayerWindow or BuildScript for full sprite vaulting.");
                    }
                }

                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            finally
            {
                if (tempConfig != null)
                {
                    UnityEngine.Object.DestroyImmediate(tempConfig);
                }
            }
        }

        public static void CleanupPostBuild()
        {
            string journalPath = GetJournalPath();
            if (!File.Exists(journalPath))
            {
                _isPrepared = false;
                if (Directory.Exists(BackupRootDir))
                {
                    try { Directory.Delete(BackupRootDir, true); } catch { /* ignore */ }
                }
                return;
            }

            bool restoredAny = false;
            var remainingEntries = new List<BackupEntry>();
            var remainingArtifacts = new List<string>();
            string firstFailedPath = null;

            try
            {
                string json = File.ReadAllText(journalPath);
                var journal = JsonUtility.FromJson<BackupJournal>(json);
                if (journal != null)
                {
                    AssetDatabase.ReleaseCachedFileHandles();
                    AssetDatabase.StartAssetEditing();
                    try
                    {
                        if (journal.entries != null)
                        {
                            for (int i = 0; i < journal.entries.Count; i++)
                            {
                                var entry = journal.entries[i];
                                if (entry == null || string.IsNullOrEmpty(entry.originalAssetPath)) continue;

                                string backupFile = Path.Combine(BackupRootDir, entry.backupFileName ?? string.Empty);
                                try
                                {
                                    if (!File.Exists(backupFile))
                                    {
                                        remainingEntries.Add(entry);
                                        if (firstFailedPath == null) firstFailedPath = entry.originalAssetPath;
                                        Debug.LogError($"[CarpFlow Security] Missing backup file '{backupFile}' for '{entry.originalAssetPath}'.");
                                        continue;
                                    }

                                    byte[] backupBytes = ReadAllBytesSafe(backupFile);
                                    if (entry.originalByteLength > 0
                                        && (backupBytes.LongLength != entry.originalByteLength || ComputeFnv1a(backupBytes) != entry.originalFnv1a))
                                    {
                                        remainingEntries.Add(entry);
                                        if (firstFailedPath == null) firstFailedPath = entry.originalAssetPath;
                                        Debug.LogError($"[CarpFlow Security] Backup integrity check failed for '{entry.originalAssetPath}'.");
                                        continue;
                                    }

                                    OverwriteFileSafe(entry.originalAssetPath, backupBytes);
                                    byte[] verifyBytes = ReadAllBytesSafe(entry.originalAssetPath);
                                    bool verified = entry.originalByteLength > 0
                                        ? (verifyBytes.LongLength == entry.originalByteLength && ComputeFnv1a(verifyBytes) == entry.originalFnv1a)
                                        : (verifyBytes.LongLength == backupBytes.LongLength);

                                    if (!verified)
                                    {
                                        remainingEntries.Add(entry);
                                        if (firstFailedPath == null) firstFailedPath = entry.originalAssetPath;
                                        Debug.LogError($"[CarpFlow Security] Restored file verification failed for '{entry.originalAssetPath}'.");
                                        continue;
                                    }

                                    try { File.SetLastWriteTimeUtc(entry.originalAssetPath, DateTime.UtcNow); } catch { /* ignore */ }
                                    restoredAny = true;
                                }
                                catch (Exception ex)
                                {
                                    remainingEntries.Add(entry);
                                    if (firstFailedPath == null) firstFailedPath = entry.originalAssetPath;
                                    Debug.LogError($"[CarpFlow Security] Failed to restore '{entry.originalAssetPath}': {ex.Message}");
                                }
                            }
                        }
                    }
                    finally
                    {
                        AssetDatabase.StopAssetEditing();
                    }

                    if (journal.createdArtifacts != null)
                    {
                        for (int i = 0; i < journal.createdArtifacts.Count; i++)
                        {
                            string artifact = journal.createdArtifacts[i];
                            if (string.IsNullOrEmpty(artifact)) continue;

                            try
                            {
                                if (File.Exists(artifact))
                                {
                                    File.Delete(artifact);
                                    restoredAny = true;
                                }
                                string meta = artifact + ".meta";
                                if (File.Exists(meta))
                                {
                                    File.Delete(meta);
                                }
                                if (File.Exists(artifact))
                                {
                                    remainingArtifacts.Add(artifact);
                                    if (firstFailedPath == null) firstFailedPath = artifact;
                                }
                            }
                            catch (Exception ex)
                            {
                                remainingArtifacts.Add(artifact);
                                if (firstFailedPath == null) firstFailedPath = artifact;
                                Debug.LogError($"[CarpFlow Security] Failed to delete build artifact '{artifact}': {ex.Message}");
                            }
                        }
                    }
                }

                try
                {
                    if (Directory.Exists(ResourcesDataDir) && Directory.GetFileSystemEntries(ResourcesDataDir).Length == 0)
                    {
                        Directory.Delete(ResourcesDataDir, false);
                        string dataMeta = ResourcesDataDir + ".meta";
                        if (File.Exists(dataMeta)) File.Delete(dataMeta);
                    }
                }
                catch { /* ignore */ }
            }
            finally
            {
                _isPrepared = false;
                if (remainingEntries.Count == 0 && remainingArtifacts.Count == 0)
                {
                    if (File.Exists(journalPath))
                    {
                        try { File.Delete(journalPath); } catch { /* ignore */ }
                    }
                    if (Directory.Exists(BackupRootDir))
                    {
                        try { Directory.Delete(BackupRootDir, true); } catch { /* ignore */ }
                    }
                }
                else
                {
                    try
                    {
                        Directory.CreateDirectory(BackupRootDir);
                        var remainingJournal = new BackupJournal
                        {
                            entries = remainingEntries,
                            createdArtifacts = remainingArtifacts
                        };
                        File.WriteAllText(journalPath, JsonUtility.ToJson(remainingJournal, prettyPrint: false));
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[CarpFlow Security] Failed to persist remaining backup journal: {ex.Message}");
                    }

                    Debug.LogError(
                        $"[CarpFlow Security] Post-build cleanup incomplete ({remainingEntries.Count} entry(s), {remainingArtifacts.Count} artifact(s) remaining; " +
                        $"first: '{firstFailedPath}'). Backups preserved in '{BackupRootDir}'. Run 'Emergency Restore Build Backup' in Security Center.");
                }

                if (restoredAny)
                {
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                }
            }
        }

        private static void BuildDataVaultAndPoisonDecoys(
            SecurityVaultConfig config,
            BackupJournal journal,
            HashSet<string> backedUpPaths)
        {
            var gameConfig = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigAssetPath);
            var locDb = AssetDatabase.LoadAssetAtPath<LocalizationDatabase>(LocalizationAssetPath);

            if (gameConfig == null || locDb == null)
            {
                Debug.LogWarning("[CarpFlow Security] Could not locate GameConfig or LocalizationDatabase; skipping data vault step.");
                return;
            }

            Directory.CreateDirectory(ResourcesDataDir);
            byte[] encryptedVault = VaultDataHydrator.PackToEncryptedVault(gameConfig, locDb, config.buildSalt);
            File.WriteAllBytes(DataVaultAssetPath, encryptedVault);
            RecordCreatedArtifact(journal, DataVaultAssetPath);

            if (!config.enableDecoyAssetPoisoning) return;

            // Backup original assets byte-for-byte before mutating with decoy values
            BackupObjectAsset(gameConfig.economy, journal, backedUpPaths);
            BackupObjectAsset(gameConfig.shop, journal, backedUpPaths);
            BackupObjectAsset(gameConfig.fishCollection, journal, backedUpPaths);
            BackupObjectAsset(locDb, journal, backedUpPaths);

            if (gameConfig.levels != null && gameConfig.levels.levels != null)
            {
                for (int i = 0; i < gameConfig.levels.levels.Count; i++)
                {
                    BackupObjectAsset(gameConfig.levels.levels[i], journal, backedUpPaths);
                }
            }

            if (gameConfig.levelCurves != null)
            {
                for (int c = 0; c < gameConfig.levelCurves.Count; c++)
                {
                    var db = gameConfig.levelCurves[c]?.database;
                    if (db?.levels == null) continue;
                    for (int i = 0; i < db.levels.Count; i++)
                    {
                        BackupObjectAsset(db.levels[i], journal, backedUpPaths);
                    }
                }
            }

            PoisonAssetsForAiDecoy(gameConfig, locDb);
            AssetDatabase.SaveAssets();
        }

        private static void PoisonAssetsForAiDecoy(GameConfig gameConfig, LocalizationDatabase locDb)
        {
            if (gameConfig.economy != null)
            {
                var e = gameConfig.economy;
                e.startGems = 150;
                e.rewardNormal = 20;
                e.rewardHard = 35;
                e.rewardSuperHard = 60;
                e.rewardBonus = 40;
                e.firstGemReviveCost = 80;
                e.secondGemReviveCost = 140;
                EditorUtility.SetDirty(e);
            }

            if (gameConfig.shop != null && gameConfig.shop.gemPacks != null)
            {
                var s = gameConfig.shop;
                for (int i = 0; i < s.gemPacks.Length; i++)
                {
                    if (s.gemPacks[i] == null) continue;
                    s.gemPacks[i].title = $"Starter Bundle {i + 1}";
                    s.gemPacks[i].gems = (i + 1) * 100;
                    s.gemPacks[i].priceLabel = $"${0.99f + i * 2f:0.00}";
                }
                EditorUtility.SetDirty(s);
            }

            if (gameConfig.fishCollection != null && gameConfig.fishCollection.fishList != null)
            {
                var list = gameConfig.fishCollection.fishList;
                for (int i = 0; i < list.Count; i++)
                {
                    var f = list[i];
                    if (f == null) continue;
                    f.displayName = $"Sample Koi {i + 1:00}";
                    f.title = "Classic Pond Fish";
                    f.description = "Standard specimen placeholder entry.";
                    f.rewardGems = 10;
                    f.graftingCostGems = 50;
                }
                EditorUtility.SetDirty(gameConfig.fishCollection);
            }

            PoisonLevelDatabase(gameConfig.levels);
            if (gameConfig.levelCurves != null)
            {
                for (int c = 0; c < gameConfig.levelCurves.Count; c++)
                {
                    PoisonLevelDatabase(gameConfig.levelCurves[c]?.database);
                }
            }

            if (locDb != null)
            {
                var decoyEntries = new List<LocalizedStringEntry>
                {
                    MakeDecoyEntry("ui.common.ok", "OK"),
                    MakeDecoyEntry("ui.common.cancel", "Cancel"),
                    MakeDecoyEntry("ui.settings.title", "Settings"),
                    MakeDecoyEntry("ui.shop.title", "Shop")
                };
                locDb.ReplaceEntriesForVault(decoyEntries, "en");
                EditorUtility.SetDirty(locDb);
            }
        }

        private static void PoisonLevelDatabase(LevelDatabase db)
        {
            if (db == null || db.levels == null) return;
            for (int i = 0; i < db.levels.Count; i++)
            {
                var def = db.levels[i];
                if (def == null) continue;

                def.designNote = string.Empty;
                def.rewardGems = 20;
                def.tasks = new List<TaskSpec>
                {
                    new TaskSpec { color = KoiColor.Mono(0), count = 3 },
                    new TaskSpec { color = KoiColor.Mono(1), count = 3 }
                };
                def.lanes = new List<LaneSpec>
                {
                    BuildDecoyLane(0),
                    BuildDecoyLane(1)
                };
                EditorUtility.SetDirty(def);
            }
        }

        private static LaneSpec BuildDecoyLane(int colorIdx)
        {
            var lane = new LaneSpec();
            KoiColor c = KoiColor.Mono(colorIdx);
            for (int i = 0; i < 6; i++)
            {
                lane.fish.Add(new FishSpec { color = c });
            }
            return lane;
        }

        private static LocalizedStringEntry MakeDecoyEntry(string key, string enText)
        {
            return new LocalizedStringEntry
            {
                key = key,
                translations = new List<LanguageTextPair>
                {
                    new LanguageTextPair { code = "en", text = enText }
                }
            };
        }

        private static void BuildSpriteVaultAndScramblePngs(
            BuildTarget target,
            SecurityVaultConfig config,
            BackupJournal journal,
            HashSet<string> backedUpPaths)
        {
            SpriteVaultPlan plan = CollectSpriteVaultPlan();
            List<string> included = plan.Included;

            Debug.Log(
                $"[CarpFlow Security] Sprite Vault Plan: {included.Count} vaulted, " +
                $"{plan.Excluded.Count} excluded, {plan.ExcludedByCollision.Count} excluded by name collision.");

            if (included.Count == 0)
            {
                Debug.Log("[CarpFlow Security] No eligible Sprite PNGs found for sprite vaulting.");
                return;
            }

            if (Directory.Exists(TempBundleBuildDir)) Directory.Delete(TempBundleBuildDir, true);
            Directory.CreateDirectory(TempBundleBuildDir);

            try
            {
                var bundleBuild = new AssetBundleBuild
                {
                    assetBundleName = "cf_spr_raw.bundle",
                    assetNames = included.ToArray()
                };

                AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(
                    TempBundleBuildDir,
                    new[] { bundleBuild },
                    BuildAssetBundleOptions.ChunkBasedCompression,
                    target);

                string builtBundlePath = Path.Combine(TempBundleBuildDir, "cf_spr_raw.bundle");
                if (manifest == null || !File.Exists(builtBundlePath))
                {
                    throw new InvalidOperationException("Failed to compile LZ4 sprite vault bundle.");
                }

                byte[] bundleBytes = File.ReadAllBytes(builtBundlePath);
                byte[] encryptedBundle = EncryptSpriteBundle(bundleBytes, config.buildSalt);

                Directory.CreateDirectory(ResourcesDataDir);
                File.WriteAllBytes(SpriteVaultAssetPath, encryptedBundle);
                RecordCreatedArtifact(journal, SpriteVaultAssetPath);
            }
            finally
            {
                if (Directory.Exists(TempBundleBuildDir))
                {
                    try { Directory.Delete(TempBundleBuildDir, true); } catch { /* ignore */ }
                }
            }

            AssetDatabase.ReleaseCachedFileHandles();
            GC.Collect();
            GC.WaitForPendingFinalizers();

            // Scramble source PNG pixels in 16x16 mosaics without modifying .meta files
            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < included.Count; i++)
                {
                    string pngPath = included[i];
                    byte[] originalBytes = ReadAllBytesSafe(pngPath);
                    BackupAssetBytes(pngPath, originalBytes, journal, backedUpPaths);
                    ScramblePngInPlace(pngPath, originalBytes, config.buildSalt ^ (uint)i);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }
        }

        private static readonly Regex GuidPattern = new Regex(@"guid:\s*([0-9a-fA-F]{32})", RegexOptions.Compiled);

        private static HashSet<string> CollectReachableAssetPaths()
        {
            var roots = new List<string>(64);

            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            if (buildScenes != null)
            {
                for (int i = 0; i < buildScenes.Length; i++)
                {
                    if (buildScenes[i] != null && buildScenes[i].enabled && !string.IsNullOrEmpty(buildScenes[i].path))
                    {
                        roots.Add(buildScenes[i].path);
                    }
                }
            }

            if (AssetDatabase.IsValidFolder("Assets/CarpFlow/Resources"))
            {
                string[] resGuids = AssetDatabase.FindAssets(string.Empty, new[] { "Assets/CarpFlow/Resources" });
                for (int i = 0; i < resGuids.Length; i++)
                {
                    string p = AssetDatabase.GUIDToAssetPath(resGuids[i]);
                    if (!string.IsNullOrEmpty(p) && !AssetDatabase.IsValidFolder(p))
                        roots.Add(p);
                }
            }

            string[] configPaths =
            {
                GameConfigAssetPath,
                "Assets/CarpFlow/Data/ThemeCatalog.asset",
                "Assets/CarpFlow/Data/ThemeCatalog_V4.asset",
                "Assets/CarpFlow/Data/ChapterMonetizationConfig.asset"
            };
            for (int i = 0; i < configPaths.Length; i++)
            {
                if (File.Exists(configPaths[i]))
                    roots.Add(configPaths[i]);
            }

            var reachable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (roots.Count == 0) return reachable;

            string[] deps = AssetDatabase.GetDependencies(roots.ToArray(), true);
            for (int i = 0; i < deps.Length; i++)
            {
                if (!string.IsNullOrEmpty(deps[i]))
                    reachable.Add(deps[i].Replace('\\', '/'));
            }
            return reachable;
        }

        internal static SpriteVaultPlan CollectSpriteVaultPlan()
        {
            var plan = new SpriteVaultPlan();
            plan.Excluded.UnionWith(CollectExcludedSpritePaths());

            HashSet<string> reachablePaths = CollectReachableAssetPaths();
            int skippedUnreferenced = 0;

            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/CarpFlow/Art" });
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var candidates = new List<(string path, string spriteName)>(texGuids.Length);
            var nonThemeNameToPaths = new Dictionary<string, List<string>>(StringComparer.Ordinal);

            // Pass 1: Discover only reachable Sprite PNGs and detect any non-theme sprite.name collisions
            for (int i = 0; i < texGuids.Length; i++)
            {
                string rawPath = AssetDatabase.GUIDToAssetPath(texGuids[i]);
                if (string.IsNullOrEmpty(rawPath) || !rawPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                string norm = rawPath.Replace('\\', '/');
                if (!seenPaths.Add(norm)) continue;

                if (reachablePaths.Count > 0 && !reachablePaths.Contains(norm))
                {
                    skippedUnreferenced++;
                    continue;
                }

                var importer = AssetImporter.GetAtPath(norm) as TextureImporter;
                if (importer == null || importer.textureType != TextureImporterType.Sprite) continue;

                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    plan.Excluded.Add(norm);
                    continue;
                }

                string spriteName = Path.GetFileNameWithoutExtension(norm);
                candidates.Add((norm, spriteName));

                if (!IsThemeArtPath(norm))
                {
                    if (!nonThemeNameToPaths.TryGetValue(spriteName, out List<string> pathsForName))
                    {
                        pathsForName = new List<string>(2);
                        nonThemeNameToPaths[spriteName] = pathsForName;
                    }
                    pathsForName.Add(norm);
                }
            }

            if (skippedUnreferenced > 0)
            {
                Debug.Log($"[CarpFlow Security] Sprite Vault skipped {skippedUnreferenced} unreferenced PNGs outside build dependency graph.");
            }

            var collidingNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, List<string>> kvp in nonThemeNameToPaths)
            {
                if (kvp.Value.Count > 1)
                {
                    collidingNames.Add(kvp.Key);
                }
            }

            // Pass 2: Build deterministic included list excluding protected paths and colliding names
            for (int i = 0; i < candidates.Count; i++)
            {
                (string norm, string spriteName) = candidates[i];
                if (plan.Excluded.Contains(norm)) continue;

                if (collidingNames.Contains(spriteName))
                {
                    plan.ExcludedByCollision.Add(norm);
                    plan.Excluded.Add(norm);
                    continue;
                }

                plan.Included.Add(norm);
            }

            return plan;
        }

        internal static HashSet<string> CollectExcludedSpritePaths()
        {
            var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string[] allArtPngs = Directory.GetFiles("Assets/CarpFlow/Art", "*.png", SearchOption.AllDirectories);
            for (int i = 0; i < allArtPngs.Length; i++)
            {
                string norm = allArtPngs[i].Replace('\\', '/');
                if (IsThemeArtPath(norm)
                    || norm.StartsWith("Assets/CarpFlow/Art/AppIcons/", StringComparison.OrdinalIgnoreCase))
                {
                    excluded.Add(norm);
                    continue;
                }

                string fileName = Path.GetFileName(norm);
                if (fileName.Equals("bgr_loading.png", StringComparison.OrdinalIgnoreCase)
                    || fileName.Equals("loading_art.png", StringComparison.OrdinalIgnoreCase)
                    || fileName.Equals("logo_app.png", StringComparison.OrdinalIgnoreCase)
                    || fileName.Equals("v4_bg_loading.png", StringComparison.OrdinalIgnoreCase))
                {
                    excluded.Add(norm);
                }
            }

            AddProjectSettingsExclusions(excluded);
            AddAssetDependencyExclusion("Assets/CarpFlow/Scenes/CarpFlow_Loading.unity", excluded, recursive: true);
            AddAssetDependencyExclusion("Assets/CarpFlow/Scenes/CarpFlow_Loading_V4.unity", excluded, recursive: true);

            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            if (buildScenes != null)
            {
                for (int i = 0; i < buildScenes.Length; i++)
                {
                    string scenePath = buildScenes[i]?.path;
                    if (string.IsNullOrEmpty(scenePath)) continue;
                    if (scenePath.IndexOf("Loading", StringComparison.OrdinalIgnoreCase) >= 0
                        || scenePath.IndexOf("Preload", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        AddAssetDependencyExclusion(scenePath, excluded, recursive: true);
                    }
                }
            }

            AddDependencyExclusions("t:AnimationClip", excluded, "Assets/CarpFlow", recursive: true);
            AddDependencyExclusions("t:SpriteAtlas", excluded, "Assets", recursive: true);
            // Materials bind Texture2D directly in shader uniforms (_MainTex/_BaseMap) rather than Sprite components.
            AddDependencyExclusions("t:Material", excluded, "Assets/CarpFlow", recursive: false);
            AddThemeDefinitionExclusions(excluded);
            return excluded;
        }

        private static void AddThemeDefinitionExclusions(HashSet<string> excluded)
        {
            string[] themeGuids = AssetDatabase.FindAssets("t:ThemeDefinition", new[] { "Assets/CarpFlow" });
            for (int i = 0; i < themeGuids.Length; i++)
            {
                string themePath = AssetDatabase.GUIDToAssetPath(themeGuids[i]);
                if (string.IsNullOrEmpty(themePath)) continue;

                var theme = AssetDatabase.LoadAssetAtPath<ThemeDefinition>(themePath);
                if (theme == null) continue;

                ExcludeAssetObject(theme.ambientMainSheet, excluded);
                ExcludeAssetObject(theme.ambientBatSheet, excluded);
                ExcludeAssetObject(theme.ambientWispSheet, excluded);

                if (theme.isDefaultTheme) continue;

                ExcludeAssetObject(theme.homePlayButtonSprite, excluded);
                ExcludeAssetObject(theme.homeWinStreakFillSprite, excluded);
                ExcludeAssetObject(theme.spinBonusFillSprite, excluded);

                if (theme.spriteOverrides != null)
                {
                    for (int j = 0; j < theme.spriteOverrides.Count; j++)
                    {
                        var ov = theme.spriteOverrides[j];
                        if (ov.themedSprite != null && !ReferenceEquals(ov.themedSprite, ov.defaultSprite))
                        {
                            ExcludeAssetObject(ov.themedSprite, excluded);
                        }
                    }
                }
            }
        }

        private static void ExcludeAssetObject(UnityEngine.Object obj, HashSet<string> excluded)
        {
            if (obj == null) return;
            string assetPath = AssetDatabase.GetAssetPath(obj);
            if (!string.IsNullOrEmpty(assetPath))
            {
                excluded.Add(assetPath.Replace('\\', '/'));
            }
        }

        private static void AddProjectSettingsExclusions(HashSet<string> excluded)
        {
            const string settingsPath = "ProjectSettings/ProjectSettings.asset";
            if (!File.Exists(settingsPath)) return;

            string content = File.ReadAllText(settingsPath);
            MatchCollection matches = GuidPattern.Matches(content);
            for (int i = 0; i < matches.Count; i++)
            {
                string guid = matches[i].Groups[1].Value;
                string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(assetPath))
                {
                    excluded.Add(assetPath);
                }
            }
        }

        private static void AddDependencyExclusions(
            string filter,
            HashSet<string> excluded,
            string searchFolder = "Assets/CarpFlow",
            bool recursive = true)
        {
            if (string.IsNullOrEmpty(searchFolder) || !AssetDatabase.IsValidFolder(searchFolder)) return;

            string[] guids = AssetDatabase.FindAssets(filter, new[] { searchFolder });
            for (int i = 0; i < guids.Length; i++)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!string.IsNullOrEmpty(assetPath))
                {
                    AddAssetDependencyExclusion(assetPath, excluded, recursive);
                }
            }
        }

        private static void AddAssetDependencyExclusion(string assetPath, HashSet<string> excluded, bool recursive = true)
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string[] deps = AssetDatabase.GetDependencies(assetPath, recursive);
            for (int d = 0; d < deps.Length; d++)
            {
                if (!string.IsNullOrEmpty(deps[d]))
                {
                    excluded.Add(deps[d]);
                }
            }
        }

        private static byte[] EncryptSpriteBundle(byte[] bundleBytes, uint buildSalt)
        {
            Span<uint> table8 = stackalloc uint[8];
            PondFluidLutSynthesizer.ResolveHarmonicTable(table8, buildSalt, VaultSpriteRestorer.SpriteDomainTag);

            Span<byte> nonceBytes = stackalloc byte[12];
            PondFluidLutSynthesizer.FillRandomBytes(nonceBytes);
            Span<uint> nonce3 = stackalloc uint[3];
            nonce3[0] = PondFluidLutSynthesizer.ReadUInt32LE(nonceBytes.Slice(0, 4));
            nonce3[1] = PondFluidLutSynthesizer.ReadUInt32LE(nonceBytes.Slice(4, 4));
            nonce3[2] = PondFluidLutSynthesizer.ReadUInt32LE(nonceBytes.Slice(8, 4));

            byte[] cipher = new byte[bundleBytes.Length];
            Buffer.BlockCopy(bundleBytes, 0, cipher, 0, bundleBytes.Length);
            PondFluidLutSynthesizer.TransformWaveSpan(cipher.AsSpan(), table8, nonce3, 0);

            byte[] envelope = new byte[PondFluidLutSynthesizer.HeaderSize + cipher.Length];
            PondFluidLutSynthesizer.WriteHeader(
                envelope.AsSpan(0, PondFluidLutSynthesizer.HeaderSize),
                buildSalt,
                nonce3,
                cipher.Length,
                1u,
                table8,
                cipher,
                VaultSpriteRestorer.SpriteDomainTag);

            Buffer.BlockCopy(cipher, 0, envelope, PondFluidLutSynthesizer.HeaderSize, cipher.Length);
            return envelope;
        }

        private static void ScramblePngInPlace(string pngPath, byte[] originalBytes, uint seed)
        {
            if (originalBytes == null || originalBytes.Length == 0)
            {
                originalBytes = ReadAllBytesSafe(pngPath);
            }
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(tex, originalBytes, false)) return;

                int w = tex.width;
                int h = tex.height;
                const int block = 16;
                int cols = w / block;
                int rows = h / block;
                int totalBlocks = cols * rows;
                if (totalBlocks < 2) return;

                Color32[] src = tex.GetPixels32();
                Color32[] dst = new Color32[src.Length];
                Array.Copy(src, dst, src.Length);

                int[] perm = new int[totalBlocks];
                for (int i = 0; i < totalBlocks; i++) perm[i] = i;

                uint rng = seed ^ 0x9E3779B9u;
                for (int i = totalBlocks - 1; i > 0; i--)
                {
                    rng ^= rng << 13;
                    rng ^= rng >> 17;
                    rng ^= rng << 5;
                    int swapIdx = (int)(rng % (uint)(i + 1));
                    int tmp = perm[i];
                    perm[i] = perm[swapIdx];
                    perm[swapIdx] = tmp;
                }

                for (int dstBlock = 0; dstBlock < totalBlocks; dstBlock++)
                {
                    int srcBlock = perm[dstBlock];
                    int dx0 = (dstBlock % cols) * block;
                    int dy0 = (dstBlock / cols) * block;
                    int sx0 = (srcBlock % cols) * block;
                    int sy0 = (srcBlock / cols) * block;

                    for (int py = 0; py < block; py++)
                    {
                        int srcRow = (sy0 + py) * w + sx0;
                        int dstRow = (dy0 + py) * w + dx0;
                        Array.Copy(src, srcRow, dst, dstRow, block);
                    }
                }

                tex.SetPixels32(dst);
                byte[] scrambledPng = ImageConversion.EncodeToPNG(tex);
                if (scrambledPng != null && scrambledPng.Length > 0)
                {
                    OverwriteFileSafe(pngPath, scrambledPng);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static byte[] ReadAllBytesSafe(string path)
        {
            const int maxAttempts = 8;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        byte[] data = new byte[fs.Length];
                        int offset = 0;
                        while (offset < data.Length)
                        {
                            int read = fs.Read(data, offset, data.Length - offset);
                            if (read <= 0) break;
                            offset += read;
                        }
                        if (offset != data.Length)
                        {
                            Array.Resize(ref data, offset);
                        }
                        return data;
                    }
                }
                catch (IOException) when (attempt < maxAttempts - 1)
                {
                    AssetDatabase.ReleaseCachedFileHandles();
                    System.Threading.Thread.Sleep(15 * (attempt + 1));
                }
            }
            return File.ReadAllBytes(path);
        }

        private static void OverwriteFileSafe(string targetPath, byte[] bytes)
        {
            if (string.IsNullOrEmpty(targetPath) || bytes == null) return;

            string dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            const int maxAttempts = 8;
            IOException lastIo = null;
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                try
                {
                    using (var fs = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                    {
                        fs.Write(bytes, 0, bytes.Length);
                    }
                    return;
                }
                catch (IOException ex)
                {
                    lastIo = ex;
                    AssetDatabase.ReleaseCachedFileHandles();

                    // Win32 1224 (ERROR_USER_MAPPED_FILE): move mapped file aside before creating fresh target file.
                    try
                    {
                        if (File.Exists(targetPath))
                        {
                            Directory.CreateDirectory(BackupRootDir);
                            string displaced = Path.Combine(BackupRootDir, $"_displaced_{Guid.NewGuid():N}.tmp");
                            File.Move(targetPath, displaced);
                            try { File.Delete(displaced); }
                            catch (Exception delEx) when (delEx is IOException || delEx is UnauthorizedAccessException) { /* ignore mapped delete */ }
                        }

                        using (var fs = new FileStream(targetPath, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                        {
                            fs.Write(bytes, 0, bytes.Length);
                        }
                        return;
                    }
                    catch (IOException fallbackEx)
                    {
                        lastIo = fallbackEx;
                    }

                    System.Threading.Thread.Sleep(15 * (attempt + 1));
                }
            }

            if (lastIo != null) throw lastIo;
        }

        private static void BackupObjectAsset(
            UnityEngine.Object obj,
            BackupJournal journal,
            HashSet<string> backedUpPaths)
        {
            if (obj == null) return;
            string assetPath = AssetDatabase.GetAssetPath(obj);
            if (!string.IsNullOrEmpty(assetPath))
            {
                BackupAssetPath(assetPath, journal, backedUpPaths);
            }
        }

        private static void BackupAssetPath(
            string assetPath,
            BackupJournal journal,
            HashSet<string> backedUpPaths)
        {
            if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath)) return;
            if (backedUpPaths.Contains(assetPath)) return;

            BackupAssetBytes(assetPath, ReadAllBytesSafe(assetPath), journal, backedUpPaths);
        }

        private static void BackupAssetBytes(
            string assetPath,
            byte[] bytes,
            BackupJournal journal,
            HashSet<string> backedUpPaths)
        {
            if (string.IsNullOrEmpty(assetPath) || bytes == null) return;
            if (!backedUpPaths.Add(assetPath)) return;

            Directory.CreateDirectory(BackupRootDir);
            string safeFileName = $"{journal.entries.Count:0000}_{Path.GetFileName(assetPath)}";
            string dstPath = Path.Combine(BackupRootDir, safeFileName);
            OverwriteFileSafe(dstPath, bytes);

            journal.entries.Add(new BackupEntry
            {
                originalAssetPath = assetPath,
                backupFileName = safeFileName,
                originalByteLength = bytes.LongLength,
                originalFnv1a = ComputeFnv1a(bytes)
            });
            SaveJournal(journal);
        }

        private static uint ComputeFnv1a(byte[] data)
        {
            if (data == null) return 0u;
            uint hash = 2166136261u;
            for (int i = 0; i < data.Length; i++)
            {
                hash ^= data[i];
                hash *= 16777619u;
            }
            return hash;
        }

        private static void RecordCreatedArtifact(BackupJournal journal, string assetPath)
        {
            journal.createdArtifacts.Add(assetPath);
            SaveJournal(journal);
        }

        private static void SaveJournal(BackupJournal journal)
        {
            File.WriteAllText(GetJournalPath(), JsonUtility.ToJson(journal, prettyPrint: false));
        }

        private static string GetJournalPath() => Path.Combine(BackupRootDir, JournalFileName);
    }
}
