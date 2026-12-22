using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarpFlow.RemoteConfig;
using CarpFlow.SecurityTools;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// LiveOps exporter converting all 120 Adventure levels into compact CF1 Level Codes
    /// for Firebase Remote Config (<c>level_code_overrides</c>), plus signed Android release APK builders.
    /// </summary>
    public static class AdventureCurveCf1Tool
    {
        private const string LevelDatabasePath = "Assets/CarpFlow/Data/LevelDatabase.asset";
        private const string RemoteTemplatePath = "remoteconfig.template.json";
        private const string StandaloneExportPath = "Build/LiveOps/adventure_curve_120_cf1.json";
        private const string Arm64ApkPath = "Build/ADR/KoiFlow_FishLoopPuzzle_ARM64.apk";
        private const string UniversalApkPath = "Build/ADR/KoiFlow_FishLoopPuzzle_Universal.apk";
        private const string Arm64ResultPath = "Build/ADR/build_result_arm64_v4.json";
        private const string UniversalResultPath = "Build/ADR/build_result_universal_v4.json";

        private const string OverridesDescription =
            "Full Adventure 120-level CF1 curve or partial overrides (JSON {\"1\":\"CF1...\",...} or key:CF1...). Empty = use built-in assets.";

        [Serializable]
        private class BuildSummaryDto
        {
            public string outputPath;
            public string result;
            public string architectures;
            public bool signedWithCustomKeystore;
            public float fileSizeMB;
            public float totalSeconds;
            public int errors;
            public int warnings;
        }

        [MenuItem("CarpFlow/LiveOps/Export Adventure 120 Levels (CF1) -> Firebase Template")]
        public static string ExportAdventureCurveToCf1()
        {
            var db = AssetDatabase.LoadAssetAtPath<LevelDatabase>(LevelDatabasePath);
            if (db == null)
                throw new InvalidOperationException($"LevelDatabase not found at '{LevelDatabasePath}'.");

            if (db.levels == null || db.levels.Count != 120)
                throw new InvalidOperationException($"Expected 120 levels in LevelDatabase, found {db.levels?.Count ?? 0}.");

            var orderedMap = new Dictionary<string, string>(db.levels.Count);
            int minLen = int.MaxValue;
            int maxLen = 0;
            long totalLen = 0;

            for (int i = 0; i < db.levels.Count; i++)
            {
                var def = db.levels[i];
                if (def == null)
                    throw new InvalidOperationException($"LevelDatabase slot index {i} is null.");

                int expectedLv = i + 1;
                if (def.levelNumber != expectedLv)
                    throw new InvalidOperationException($"LevelDatabase slot {expectedLv} has mismatched levelNumber={def.levelNumber} ({AssetDatabase.GetAssetPath(def)}).");

                string srcValidateErr = def.Validate();
                if (!string.IsNullOrEmpty(srcValidateErr))
                    throw new InvalidOperationException($"Source Lv.{expectedLv} failed Validate(): {srcValidateErr}");

                string code = LevelCodeCodec.Encode(def);
                if (string.IsNullOrEmpty(code) || !code.StartsWith(LevelCodeCodec.Prefix, StringComparison.Ordinal))
                    throw new InvalidOperationException($"Failed to encode Lv.{expectedLv} to CF1.");

                // Full round-trip decode & deep verification
                if (!LevelCodeCodec.TryDecodeToDefinition(code, out var decoded, out string decodeErr, levelNumberOverride: def.levelNumber))
                    throw new InvalidOperationException($"Round-trip decode failed for Lv.{expectedLv}: {decodeErr}");

                try
                {
                    string postValidateErr = decoded.Validate();
                    if (!string.IsNullOrEmpty(postValidateErr))
                        throw new InvalidOperationException($"Decoded Lv.{expectedLv} failed Validate(): {postValidateErr}");

                    AssertEqualLevel(def, decoded);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(decoded);
                }

                orderedMap[expectedLv.ToString()] = code;
                minLen = Math.Min(minLen, code.Length);
                maxLen = Math.Max(maxLen, code.Length);
                totalLen += code.Length;
            }

            string compactJson = JsonConvert.SerializeObject(orderedMap, Formatting.None);

            // Verify LevelCodeRemoteResolver parses all 120 entries identically
            var parsed = new Dictionary<int, string>(120);
            LevelCodeRemoteResolver.ParseEntries(compactJson, parsed, sequentialStartsAtOne: false);
            if (parsed.Count != 120)
                throw new InvalidOperationException($"LevelCodeRemoteResolver.ParseEntries expected 120 entries, got {parsed.Count}.");

            for (int lv = 1; lv <= 120; lv++)
            {
                if (!parsed.TryGetValue(lv, out string parsedCode) || !string.Equals(parsedCode, orderedMap[lv.ToString()], StringComparison.Ordinal))
                    throw new InvalidOperationException($"Parsed CF1 mismatch at Lv.{lv}.");
            }

            // Write standalone JSON outside Assets/
            string standaloneDir = Path.GetDirectoryName(StandaloneExportPath);
            if (!string.IsNullOrEmpty(standaloneDir) && !Directory.Exists(standaloneDir))
                Directory.CreateDirectory(standaloneDir);
            File.WriteAllText(StandaloneExportPath, compactJson);

            // Merge into remoteconfig.template.json preserving all other live parameters untouched
            if (!File.Exists(RemoteTemplatePath))
                throw new FileNotFoundException($"Remote Config template not found at '{RemoteTemplatePath}'.");

            var rootObj = JObject.Parse(File.ReadAllText(RemoteTemplatePath));
            var groups = rootObj["parameterGroups"] as JObject
                ?? throw new InvalidOperationException("remoteconfig.template.json missing 'parameterGroups'.");
            var gameplayGroup = groups["Gameplay & A/B"] as JObject
                ?? throw new InvalidOperationException("remoteconfig.template.json missing group 'Gameplay & A/B'.");
            var parameters = gameplayGroup["parameters"] as JObject
                ?? throw new InvalidOperationException("Group 'Gameplay & A/B' missing 'parameters'.");
            var overridesParam = parameters["level_code_overrides"] as JObject;
            if (overridesParam == null)
            {
                overridesParam = new JObject
                {
                    ["defaultValue"] = new JObject { ["value"] = compactJson },
                    ["description"] = OverridesDescription,
                    ["valueType"] = "STRING"
                };
                parameters["level_code_overrides"] = overridesParam;
            }
            else
            {
                if (overridesParam["defaultValue"] is JObject dv)
                    dv["value"] = compactJson;
                else
                    overridesParam["defaultValue"] = new JObject { ["value"] = compactJson };
                overridesParam["description"] = OverridesDescription;
                overridesParam["valueType"] = "STRING";
            }

            File.WriteAllText(RemoteTemplatePath, rootObj.ToString(Formatting.Indented));
            GUIUtility.systemCopyBuffer = compactJson;

            string summary =
                $"[AdventureCurveCf1Tool] Exported 120/120 Adventure levels (round-trip verified) | " +
                $"CF1 len min={minLen}, max={maxLen}, avg={totalLen / 120f:F1} | " +
                $"compactJson={compactJson.Length} chars ({compactJson.Length / 1024f:F2} KB) | " +
                $"wrote '{StandaloneExportPath}' & updated '{RemoteTemplatePath}'.";
            Debug.Log(summary);
            return summary;
        }

        private static void EnsureMainTemplateAllowsArmv7()
        {
            const string mainTemplatePath = "Assets/Plugins/Android/mainTemplate.gradle";
            if (!File.Exists(mainTemplatePath)) return;

            string[] lines = File.ReadAllLines(mainTemplatePath);
            var filtered = new List<string>(lines.Length);
            int removed = 0;
            foreach (string line in lines)
            {
                if (line.Contains("exclude ('/lib/armeabi-v7a/*' + '*')"))
                {
                    removed++;
                    continue;
                }
                filtered.Add(line);
            }

            if (removed > 0)
            {
                string content = File.ReadAllText(mainTemplatePath);
                string newline = content.Contains("\r\n") ? "\r\n" : "\n";
                File.WriteAllText(mainTemplatePath, string.Join(newline, filtered));
                Debug.Log($"[AdventureCurveCf1Tool] Removed {removed} armeabi-v7a exclusion line(s) from '{mainTemplatePath}' for Universal build.");
            }
        }

        private static void AssertEqualLevel(LevelDefinition a, LevelDefinition b)
        {
            int lv = a.levelNumber;
            if (a.levelNumber != b.levelNumber) throw new InvalidOperationException($"Lv.{lv}: levelNumber mismatch");
            if (a.difficulty != b.difficulty) throw new InvalidOperationException($"Lv.{lv}: difficulty mismatch");
            if (a.pondCapacity != b.pondCapacity) throw new InvalidOperationException($"Lv.{lv}: pondCapacity mismatch");
            if (a.slotCount != b.slotCount) throw new InvalidOperationException($"Lv.{lv}: slotCount mismatch");
            if (a.rewardGems != b.rewardGems) throw new InvalidOperationException($"Lv.{lv}: rewardGems mismatch");

            if ((a.tasks?.Count ?? 0) != (b.tasks?.Count ?? 0))
                throw new InvalidOperationException($"Lv.{lv}: task count mismatch");
            for (int t = 0; t < a.tasks.Count; t++)
            {
                if (a.tasks[t].color.Normalized() != b.tasks[t].color.Normalized() || a.tasks[t].count != b.tasks[t].count)
                    throw new InvalidOperationException($"Lv.{lv}: task[{t}] mismatch");
            }

            if ((a.lanes?.Count ?? 0) != (b.lanes?.Count ?? 0))
                throw new InvalidOperationException($"Lv.{lv}: lane count mismatch");
            for (int l = 0; l < a.lanes.Count; l++)
            {
                var la = a.lanes[l];
                var lb = b.lanes[l];
                if (la.caveCount != lb.caveCount) throw new InvalidOperationException($"Lv.{lv} lane {l}: caveCount mismatch");
                if (la.ResolvedCaveFrontCount != lb.ResolvedCaveFrontCount) throw new InvalidOperationException($"Lv.{lv} lane {l}: caveFront mismatch");
                if (la.bambooTask != lb.bambooTask) throw new InvalidOperationException($"Lv.{lv} lane {l}: bambooTask mismatch");
                if (la.jadeSluiceState != lb.jadeSluiceState) throw new InvalidOperationException($"Lv.{lv} lane {l}: jadeSluiceState mismatch");

                if ((la.fish?.Count ?? 0) != (lb.fish?.Count ?? 0))
                    throw new InvalidOperationException($"Lv.{lv} lane {l}: fish count mismatch");
                for (int f = 0; f < la.fish.Count; f++)
                {
                    var fa = la.fish[f];
                    var fb = lb.fish[f];
                    int ma = fa.magneticSchoolCount > 1 ? fa.magneticSchoolCount : 0;
                    int mb = fb.magneticSchoolCount > 1 ? fb.magneticSchoolCount : 0;
                    if (fa.color.Normalized() != fb.color.Normalized() ||
                        fa.cloud != fb.cloud ||
                        ma != mb ||
                        fa.resonanceBubble != fb.resonanceBubble)
                    {
                        throw new InvalidOperationException($"Lv.{lv} lane {l} fish[{f}] mismatch");
                    }
                }
            }
        }

        public static bool IsKeystoreUnlocked()
        {
            return !string.IsNullOrEmpty(PlayerSettings.Android.keystoreName)
                   && File.Exists(PlayerSettings.Android.keystoreName)
                   && !string.IsNullOrEmpty(PlayerSettings.Android.keystorePass)
                   && !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass);
        }

        [MenuItem("CarpFlow/Build/Build Release APK (ARM64)")]
        public static bool BuildArm64ReleaseApk()
        {
            return BuildReleaseApk(Arm64ApkPath, AndroidArchitecture.ARM64, Arm64ResultPath);
        }

        [MenuItem("CarpFlow/Build/Build Release APK (Universal)")]
        public static bool BuildUniversalReleaseApk()
        {
            return BuildReleaseApk(UniversalApkPath, AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7, UniversalResultPath);
        }

        [MenuItem("CarpFlow/Build/Build Both Release APKs (ARM64 + Universal)")]
        public static void BuildBothReleaseApks()
        {
            if (!BuildArm64ReleaseApk()) return;
            BuildUniversalReleaseApk();
        }

        public static bool BuildReleaseApk(string outputPath, AndroidArchitecture arch, string resultJsonPath)
        {
            if (string.IsNullOrEmpty(PlayerSettings.Android.keystoreName) || !File.Exists(PlayerSettings.Android.keystoreName))
            {
                Debug.LogError($"[AdventureCurveCf1Tool] KEYSTORE_MISSING: '{PlayerSettings.Android.keystoreName}'");
                return false;
            }
            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass) || string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
            {
                Debug.LogError("[AdventureCurveCf1Tool] KEYSTORE_LOCKED: Keystore or key alias password is empty. Enter password in Project Settings > Player > Publishing Settings.");
                return false;
            }

            var prevArch = PlayerSettings.Android.targetArchitectures;
            bool prevAab = EditorUserBuildSettings.buildAppBundle;
            var prevSubtarget = EditorUserBuildSettings.androidBuildSubtarget;
            bool prevUseCustomKeystore = PlayerSettings.Android.useCustomKeystore;
            BuildReport report = null;

            try
            {
                EditorUserBuildSettings.buildAppBundle = false;
                EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.targetArchitectures = arch;

                string[] scenes = EditorBuildSettings.scenes
                    .Where(s => s != null && s.enabled && !string.IsNullOrEmpty(s.path))
                    .Select(s => s.path)
                    .ToArray();

                string outDir = Path.GetDirectoryName(outputPath);
                if (!string.IsNullOrEmpty(outDir) && !Directory.Exists(outDir))
                    Directory.CreateDirectory(outDir);

                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = outputPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.None
                };

                if ((arch & AndroidArchitecture.ARMv7) != 0)
                    EnsureMainTemplateAllowsArmv7();

                string archLabel = arch == AndroidArchitecture.ARM64 ? "ARM64" : "ARM64+ARMv7";
                Debug.Log($"[AdventureCurveCf1Tool] Building signed release APK -> {outputPath} ({archLabel}, {scenes.Length} scenes)...");
                CarpFlowSecurityBuildProcessor.PreparePreBuild(options.target, options.options);
                report = BuildPipeline.BuildPlayer(options);

                bool succeeded = report != null && report.summary.result == BuildResult.Succeeded;
                long fileBytes = File.Exists(outputPath) ? new FileInfo(outputPath).Length : 0L;
                var dto = new BuildSummaryDto
                {
                    outputPath = outputPath.Replace('\\', '/'),
                    result = report != null ? report.summary.result.ToString() : "NullReport",
                    architectures = archLabel,
                    signedWithCustomKeystore = true,
                    fileSizeMB = (float)Math.Round(fileBytes / (1024.0 * 1024.0), 2),
                    totalSeconds = report != null ? (float)Math.Round(report.summary.totalTime.TotalSeconds, 1) : 0f,
                    errors = report != null ? report.summary.totalErrors : 1,
                    warnings = report != null ? report.summary.totalWarnings : 0
                };

                string json = JsonConvert.SerializeObject(dto, Formatting.None);
                string resDir = Path.GetDirectoryName(resultJsonPath);
                if (!string.IsNullOrEmpty(resDir) && !Directory.Exists(resDir))
                    Directory.CreateDirectory(resDir);
                File.WriteAllText(resultJsonPath, json);
                Debug.Log($"[AdventureCurveCf1Tool] Build summary saved -> {resultJsonPath}: {json}");
                return succeeded;
            }
            finally
            {
                CarpFlowSecurityBuildProcessor.CleanupPostBuild();
                PlayerSettings.Android.targetArchitectures = prevArch;
                EditorUserBuildSettings.buildAppBundle = prevAab;
                EditorUserBuildSettings.androidBuildSubtarget = prevSubtarget;
                PlayerSettings.Android.useCustomKeystore = prevUseCustomKeystore;
            }
        }
    }
}
