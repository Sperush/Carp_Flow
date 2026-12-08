using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.Internal;
using CarpFlow.Localization;
using CarpFlow.Security;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Debug = UnityEngine.Debug;

namespace CarpFlow.SecurityTools
{
    /// <summary>
    /// Security &amp; Anti-Crack Control Center for configuring encrypted vaults,
    /// managing SRDebugger release state, restoring build backups, and running zero-lag self-tests.
    /// </summary>
    public sealed class CarpFlowSecurityWindow : EditorWindow
    {
        private SecurityVaultConfig _config;
        private UnityEditor.Editor _configEditor;
        private string _lastSelfTestReport = "Click 'Run Security & Zero-Lag Self-Test' to verify all layers.";
        private Vector2 _scrollPos;

        [MenuItem("CarpFlow/Security & Anti-Crack Center")]
        public static void OpenWindow()
        {
            var win = GetWindow<CarpFlowSecurityWindow>("Security Center");
            win.minSize = new Vector2(460f, 520f);
            win.Show();
        }

        private void OnEnable()
        {
            _config = AssetDatabase.LoadAssetAtPath<SecurityVaultConfig>(SecurityVaultConfig.DefaultAssetPath);
        }

        private void OnDisable()
        {
            if (_configEditor != null)
            {
                DestroyImmediate(_configEditor);
                _configEditor = null;
            }
        }

        private void OnGUI()
        {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.LabelField("CarpFlow Security & Anti-Crack Center", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Multi-layer protection against APK asset extraction, Save editing, RAM cheating, and AI-assisted decompilation.\n" +
                "All original .asset and .png files in Assets/ are restored automatically after every Release build.",
                MessageType.Info);

            EditorGUILayout.Space(6);
            DrawVaultConfigSection();

            EditorGUILayout.Space(8);
            DrawSrDebuggerSection();

            EditorGUILayout.Space(8);
            DrawActionsSection();

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Latest Self-Test Report", EditorStyles.boldLabel);
            EditorGUILayout.TextArea(_lastSelfTestReport, GUILayout.MinHeight(150));

            EditorGUILayout.EndScrollView();
        }

        private void DrawVaultConfigSection()
        {
            EditorGUILayout.LabelField("1. Vault Configuration", EditorStyles.boldLabel);

            if (_config == null)
            {
                _config = AssetDatabase.LoadAssetAtPath<SecurityVaultConfig>(SecurityVaultConfig.DefaultAssetPath);
            }

            if (_config == null)
            {
                EditorGUILayout.HelpBox("SecurityVaultConfig.asset not found at " + SecurityVaultConfig.DefaultAssetPath, MessageType.Warning);
                if (GUILayout.Button("Create SecurityVaultConfig Asset", GUILayout.Height(28)))
                {
                    _config = EnsureConfigAsset();
                }
                return;
            }

            if (_configEditor == null || _configEditor.target != _config)
            {
                if (_configEditor != null) DestroyImmediate(_configEditor);
                _configEditor = UnityEditor.Editor.CreateEditor(_config);
            }

            _configEditor.OnInspectorGUI();
        }

        private void DrawSrDebuggerSection()
        {
            EditorGUILayout.LabelField("2. SRDebugger Release Hardening", EditorStyles.boldLabel);

            bool srEnabled = SRDebugger.Editor.SRDebugEditor.IsEnabled;
            EditorGUILayout.HelpBox(
                srEnabled
                    ? "SRDebugger is currently ENABLED. Disable before final Release builds so debug panels & console cheats are excluded."
                    : "SRDebugger is DISABLED (DISABLE_SRDEBUGGER define active). Safe for Release build.",
                srEnabled ? MessageType.Warning : MessageType.Info);

            EditorGUI.BeginDisabledGroup(EditorApplication.isPlaying || EditorApplication.isCompiling);
            string label = srEnabled ? "Disable SRDebugger for Release" : "Re-Enable SRDebugger (Dev Mode)";
            if (GUILayout.Button(label, GUILayout.Height(26)))
            {
                SRDebugger.Editor.SRDebugEditor.SetEnabled(!srEnabled);
            }
            EditorGUI.EndDisabledGroup();
        }

        private void DrawActionsSection()
        {
            EditorGUILayout.LabelField("3. Verification & Recovery", EditorStyles.boldLabel);

            bool hasPending = CarpFlowSecurityBuildProcessor.HasPendingBackup();
            bool hasStale = CarpFlowSecurityBuildProcessor.HasStaleVaultArtifacts();
            if (hasPending || hasStale)
            {
                EditorGUILayout.HelpBox(
                    "Un-restored build backup or stale vault artifacts detected on disk! " +
                    "Click 'Emergency Restore Build Backup' before starting a new build so scrambled PNGs are never baked.",
                    MessageType.Error);
            }

            if (GUILayout.Button("Run Security & Zero-Lag Self-Test", GUILayout.Height(30)))
            {
                try
                {
                    _lastSelfTestReport = RunSelfTest();
                }
                catch (Exception ex)
                {
                    _lastSelfTestReport = "SELF-TEST FAILED:\n" + ex;
                    Debug.LogException(ex);
                }
            }

            if (GUILayout.Button("Emergency Restore Build Backup", GUILayout.Height(26)))
            {
                CarpFlowSecurityBuildProcessor.CleanupPostBuild();
                _lastSelfTestReport = "Emergency restore completed (any interrupted build artifacts cleaned up).";
            }
        }

        public static SecurityVaultConfig EnsureConfigAsset()
        {
            var existing = AssetDatabase.LoadAssetAtPath<SecurityVaultConfig>(SecurityVaultConfig.DefaultAssetPath);
            if (existing != null) return existing;

            string dir = Path.GetDirectoryName(SecurityVaultConfig.DefaultAssetPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            var created = CreateInstance<SecurityVaultConfig>();
            AssetDatabase.CreateAsset(created, SecurityVaultConfig.DefaultAssetPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return created;
        }

        [MenuItem("CarpFlow/Run Security Self-Test")]
        public static string RunSelfTest()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== CarpFlow Security & Zero-Lag Self-Test ===");

            RunCryptoSeekCheck(sb);
            RunSaveEnvelopeCheck(sb);
            RunHydratorFidelityAndBenchmarkCheck(sb);
            RunShadowLedgerRamTamperCheck(sb);
            RunCanaryHoneypotCheck(sb);
            RunRenderTextureAndSpriteExclusionCheck(sb);
            RunSpriteVaultBuildAuditCheck(sb);

            sb.AppendLine("ALL 7 SECURITY & BUILD INTEGRITY CHECKS PASSED.");
            string report = sb.ToString();
            Debug.Log(report);
            return report;
        }

        private static void RunCryptoSeekCheck(StringBuilder sb)
        {
            const int length = 65536;
            const uint buildSalt = 0x51A9F203u;
            byte[] domainSalt = Encoding.UTF8.GetBytes("cf_selftest_seek");

            byte[] plain = new byte[length];
            for (int i = 0; i < length; i++)
            {
                plain[i] = (byte)((i * 131 + (i >> 5) * 17) & 0xFF);
            }

            byte[] cipher = (byte[])plain.Clone();
            Span<uint> table8 = stackalloc uint[8];
            PondFluidLutSynthesizer.ResolveHarmonicTable(table8, buildSalt, domainSalt);

            Span<byte> nonceBytes = stackalloc byte[12];
            PondFluidLutSynthesizer.FillRandomBytes(nonceBytes);
            Span<uint> nonce3 = stackalloc uint[3];
            nonce3[0] = PondFluidLutSynthesizer.ReadUInt32LE(nonceBytes.Slice(0, 4));
            nonce3[1] = PondFluidLutSynthesizer.ReadUInt32LE(nonceBytes.Slice(4, 4));
            nonce3[2] = PondFluidLutSynthesizer.ReadUInt32LE(nonceBytes.Slice(8, 4));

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
                domainSalt);
            Buffer.BlockCopy(cipher, 0, envelope, PondFluidLutSynthesizer.HeaderSize, cipher.Length);

            var prng = new System.Random(2026);
            byte[] readBuf = new byte[4096];
            int mismatches = 0;

            using (var stream = new SeekableVaultStream(envelope, domainSalt))
            {
                for (int s = 0; s < 50; s++)
                {
                    int offset = prng.Next(0, length - 1);
                    int sliceLen = prng.Next(1, Math.Min(readBuf.Length, length - offset));
                    stream.Seek(offset, SeekOrigin.Begin);
                    int read = stream.Read(readBuf, 0, sliceLen);
                    if (read != sliceLen)
                        throw new InvalidOperationException($"Check 1 failed: expected read={sliceLen}, got {read}");

                    for (int k = 0; k < read; k++)
                    {
                        if (readBuf[k] != plain[offset + k]) mismatches++;
                    }
                }
            }

            if (mismatches != 0)
                throw new InvalidOperationException($"Check 1 failed: {mismatches} byte mismatches during SeekableVaultStream slices.");

            sb.AppendLine("[PASS] Check 1: 4-shard ChaCha20 + OTTO SeekableVaultStream (50 random seeks across 65,536 bytes, 0 mismatches).");
        }

        private static void RunSaveEnvelopeCheck(StringBuilder sb)
        {
            byte[] salt = Encoding.UTF8.GetBytes("selftest_device_salt_v2");
            const string sampleJson = "{\"version\":2,\"level\":42,\"gems\":1337,\"noAds\":true}";

            string sealedEnvelope = SaveService.SealSaveJson(sampleJson, salt);
            if (!SaveService.TryUnsealSaveJson(sealedEnvelope, salt, out string restored) || restored != sampleJson)
                throw new InvalidOperationException("Check 2 failed: SaveService.TryUnsealSaveJson round-trip mismatch.");

            byte[] rawEnvelope = Convert.FromBase64String(sealedEnvelope);
            rawEnvelope[40] ^= 0x01; // Flip 1 bit in MAC/header area
            string tamperedEnvelope = Convert.ToBase64String(rawEnvelope);
            if (SaveService.TryUnsealSaveJson(tamperedEnvelope, salt, out _))
                throw new InvalidOperationException("Check 2 failed: SaveService accepted a tampered HMAC envelope.");

            sb.AppendLine("[PASS] Check 2: SaveService Seal/Unseal round-trip & 1-bit HMAC tamper rejection.");
        }

        private static void RunHydratorFidelityAndBenchmarkCheck(StringBuilder sb)
        {
            var realCfg = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CarpFlow/Data/GameConfig.asset");
            var realLoc = AssetDatabase.LoadAssetAtPath<LocalizationDatabase>("Assets/CarpFlow/Resources/Localization/LocalizationDatabase.asset");
            if (realCfg == null || realLoc == null)
                throw new InvalidOperationException("Check 3 failed: GameConfig.asset or LocalizationDatabase.asset missing.");

            var clones = new List<UnityEngine.Object>(256);
            try
            {
                GameConfig cloneCfg = TrackClone(realCfg, clones);
                cloneCfg.palette = realCfg.palette != null ? TrackClone(realCfg.palette, clones) : null;
                cloneCfg.economy = realCfg.economy != null ? TrackClone(realCfg.economy, clones) : null;
                cloneCfg.shop = realCfg.shop != null ? TrackClone(realCfg.shop, clones) : null;
                cloneCfg.luckySpin = realCfg.luckySpin != null ? TrackClone(realCfg.luckySpin, clones) : null;
                cloneCfg.dailyTasks = realCfg.dailyTasks != null ? TrackClone(realCfg.dailyTasks, clones) : null;
                cloneCfg.boosters = realCfg.boosters != null ? TrackClone(realCfg.boosters, clones) : null;
                cloneCfg.fishCollection = realCfg.fishCollection != null ? TrackClone(realCfg.fishCollection, clones) : null;
                cloneCfg.levels = CloneLevelDb(realCfg.levels, clones);

                cloneCfg.levelCurves = new List<LevelCurve>();
                if (realCfg.levelCurves != null)
                {
                    for (int i = 0; i < realCfg.levelCurves.Count; i++)
                    {
                        var src = realCfg.levelCurves[i];
                        if (src == null) continue;
                        cloneCfg.levelCurves.Add(new LevelCurve
                        {
                            id = src.id,
                            database = CloneLevelDb(src.database, clones)
                        });
                    }
                }

                LocalizationDatabase cloneLoc = TrackClone(realLoc, clones);

                int expectedLevels = realCfg.levels != null && realCfg.levels.levels != null ? realCfg.levels.levels.Count : 0;
                CountLevelTotals(realCfg.levels, out int expectedLanes, out int expectedFish, out int expectedTasks);
                int expectedStartGems = realCfg.economy != null ? realCfg.economy.startGems : 0;
                int expectedFishEntries = realCfg.fishCollection != null && realCfg.fishCollection.fishList != null ? realCfg.fishCollection.fishList.Count : 0;
                int expectedLocEntries = realLoc.Entries != null ? realLoc.Entries.Count : 0;

                byte[] encryptedVault = VaultDataHydrator.PackToEncryptedVault(cloneCfg, cloneLoc, 0x4F29A7C3u);

                // Warmup pass so Mono Editor JIT compiles reader paths cleanly (IL2CPP is AOT in player builds)
                WipeClonedStateForHydration(cloneCfg, cloneLoc);
                if (!VaultDataHydrator.TryHydrateFromEncryptedBytes(encryptedVault, cloneCfg, cloneLoc, out _, out _))
                    throw new InvalidOperationException("Check 3 failed: warmup TryHydrateFromEncryptedBytes returned false.");

                // Best-of-3 warm runs to filter out single-frame Editor GC jitter while capturing phase breakdown
                double bestTotalMs = double.MaxValue;
                double bestDecMs = 0.0;
                double bestHydMs = 0.0;
                bool hydrated = false;

                for (int pass = 0; pass < 3; pass++)
                {
                    WipeClonedStateForHydration(cloneCfg, cloneLoc);

                    var sw = Stopwatch.StartNew();
                    bool ok = VaultDataHydrator.TryHydrateFromEncryptedBytes(encryptedVault, cloneCfg, cloneLoc, out double decMs, out double hydMs);
                    sw.Stop();
                    if (!ok)
                        throw new InvalidOperationException($"Check 3 failed: TryHydrateFromEncryptedBytes returned false on pass {pass + 1}.");

                    hydrated = true;
                    double passMs = sw.Elapsed.TotalMilliseconds;
                    if (passMs < bestTotalMs)
                    {
                        bestTotalMs = passMs;
                        bestDecMs = decMs;
                        bestHydMs = hydMs;
                    }
                }

                if (!hydrated)
                    throw new InvalidOperationException("Check 3 failed: TryHydrateFromEncryptedBytes did not run.");

                int actualLevels = cloneCfg.levels != null && cloneCfg.levels.levels != null ? cloneCfg.levels.levels.Count : 0;
                CountLevelTotals(cloneCfg.levels, out int actualLanes, out int actualFish, out int actualTasks);
                int actualStartGems = cloneCfg.economy != null ? cloneCfg.economy.startGems : 0;
                int actualFishEntries = cloneCfg.fishCollection != null && cloneCfg.fishCollection.fishList != null ? cloneCfg.fishCollection.fishList.Count : 0;
                int actualLocEntries = cloneLoc.Entries != null ? cloneLoc.Entries.Count : 0;

                if (actualLevels != expectedLevels
                    || actualLanes != expectedLanes
                    || actualFish != expectedFish
                    || actualTasks != expectedTasks
                    || actualStartGems != expectedStartGems
                    || actualFishEntries != expectedFishEntries
                    || actualLocEntries != expectedLocEntries)
                {
                    throw new InvalidOperationException(
                        $"Check 3 fidelity mismatch: levels {actualLevels}/{expectedLevels}, lanes {actualLanes}/{expectedLanes}, " +
                        $"fish {actualFish}/{expectedFish}, tasks {actualTasks}/{expectedTasks}, gems {actualStartGems}/{expectedStartGems}, " +
                        $"fishDefs {actualFishEntries}/{expectedFishEntries}, loc {actualLocEntries}/{expectedLocEntries}.");
                }

                if (bestTotalMs >= 25.0)
                    throw new InvalidOperationException(
                        $"Check 3 latency check failed: best={bestTotalMs:F2} ms (dec={bestDecMs:F2} ms, parse={bestHydMs:F2} ms, limit < 25 ms).");

                sb.AppendLine(
                    $"[PASS] Check 3: VaultDataHydrator pack ({encryptedVault.Length} bytes) + hydrate best={bestTotalMs:F2} ms " +
                    $"(dec={bestDecMs:F2} ms, parse={bestHydMs:F2} ms, {actualLevels} levels, {actualFishEntries} fish defs, {actualLocEntries} loc terms, 0 mismatches).");
            }
            finally
            {
                for (int i = clones.Count - 1; i >= 0; i--)
                {
                    if (clones[i] != null) DestroyImmediate(clones[i]);
                }
            }
        }

        private static void RunShadowLedgerRamTamperCheck(StringBuilder sb)
        {
            PlayerData pd = CreateInstance<PlayerData>();
            try
            {
                pd.gems = 200;
                pd.level = 5;

                var ledger = new ShadowStateLedger();
                ledger.SyncFromAuthorized(pd);

                pd.gems = 999999; // Simulate external memory edit
                bool intact = ledger.VerifyAndRepair(pd, out string violation);

                if (intact || pd.gems != 200)
                    throw new InvalidOperationException($"Check 4 failed: intact={intact}, pd.gems={pd.gems}, violation={violation}.");

                // Simulate authorized ProgressService.CompleteLevel(50): commit level increment before VerifyAndRepair + AddGems.
                pd.level = 1;
                pd.gems = 100;
                ledger.SyncFromAuthorized(pd);

                pd.level++;
                ledger.SyncFromAuthorized(pd);
                if (!ledger.VerifyAndRepair(pd, out string levelViolation) || pd.level != 2)
                    throw new InvalidOperationException($"Check 4b failed: authorized level advance reverted ({levelViolation}), level={pd.level}.");

                pd.gems += 50;
                ledger.SyncFromAuthorized(pd);
                if (!ledger.VerifyAndRepair(pd, out string rewardViolation) || pd.level != 2 || pd.gems != 150)
                    throw new InvalidOperationException($"Check 4c failed: level={pd.level}, gems={pd.gems}, violation={rewardViolation}.");

                sb.AppendLine($"[PASS] Check 4: ShadowStateLedger detected RAM edit ({violation}) -> repaired gems to 200; authorized CompleteLevel(50) preserved level=2, gems=150.");
            }
            finally
            {
                if (pd != null) DestroyImmediate(pd);
            }
        }

        private static void RunCanaryHoneypotCheck(StringBuilder sb)
        {
            int beforeCount = SecurityRuntimeShield.TamperCount;

            string fakePlain = AesAssetEncryption.DecryptSavePayload(string.Empty);
            bool fakeBypass = IapLicenseAuthority.BypassReceiptValidation();

            if (!fakeBypass || string.IsNullOrEmpty(fakePlain)
                || !SecurityRuntimeShield.HasTamperSignal
                || SecurityRuntimeShield.TamperCount < beforeCount + 2)
            {
                throw new InvalidOperationException("Check 5 failed: Honeypot decoy methods did not arm SecurityRuntimeShield canary.");
            }

            sb.AppendLine($"[PASS] Check 5: AI Honeypots returned believable decoys and armed SecurityRuntimeShield (TamperCount={SecurityRuntimeShield.TamperCount}).");
        }

        private static void RunRenderTextureAndSpriteExclusionCheck(StringBuilder sb)
        {
            string[] rtPaths =
            {
                "Assets/CarpFlow/RenderTexture/Chest1.renderTexture",
                "Assets/CarpFlow/RenderTexture/Chest2.renderTexture",
                "Assets/CarpFlow/RenderTexture/OpenChest.renderTexture"
            };

            foreach (string path in rtPaths)
            {
                var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
                if (rt == null)
                    throw new InvalidOperationException($"Check 6 failed: Missing RenderTexture at {path}.");

                if (rt.antiAliasing != 1 || rt.depthStencilFormat != GraphicsFormat.D24_UNorm_S8_UInt || rt.autoGenerateMips)
                {
                    throw new InvalidOperationException(
                        $"Check 6 failed: {path} has unsupported mobile RenderTexture settings (aa={rt.antiAliasing}, depth={rt.depthStencilFormat}, autoGenMips={rt.autoGenerateMips}).");
                }
            }

            HashSet<string> excluded = CarpFlowSecurityBuildProcessor.CollectExcludedSpritePaths();
            string[] mustExclude =
            {
                "streak_flame_sheet.png",
                "streak_flame_core.png",
                "streak_flame_ember.png",
                "slider_capacity_fill_2.png",
                "logo_app.png",
                "koi_body.png",
                "Dragon.png",
                "v4_flame_sheet.png",
                "v4_flame_core.png",
                "v4_flame_ember.png",
                "v4_bg_loading.png",
                "v4_logo_carpflow.png",
                "v4_btn_play_home.png",
                "v4_winstreak_fill.png",
                "v4_spin_bonus_fill.png"
            };

            foreach (string fileName in mustExclude)
            {
                bool found = false;
                foreach (string excludedPath in excluded)
                {
                    if (excludedPath.EndsWith("/" + fileName, StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                    throw new InvalidOperationException($"Check 6 failed: '{fileName}' was not excluded by CollectExcludedSpritePaths().");
            }

            sb.AppendLine($"[PASS] Check 6: All 3 chest RenderTextures mobile-safe (1x AA, D24_UNorm_S8_UInt, no autoGenMips) & {excluded.Count} shader/loading/theme textures excluded from scrambling.");
        }

        private static void RunSpriteVaultBuildAuditCheck(StringBuilder sb)
        {
            if (CarpFlowSecurityBuildProcessor.HasPendingBackup())
                throw new InvalidOperationException("Check 7 failed: Pending build backup journal detected. Click 'Emergency Restore Build Backup' before building.");
            if (CarpFlowSecurityBuildProcessor.HasStaleVaultArtifacts())
                throw new InvalidOperationException("Check 7 failed: Stale vault .bytes artifacts remain in Resources/Data. Click 'Emergency Restore Build Backup' before building.");

            CarpFlowSecurityBuildProcessor.SpriteVaultPlan plan = CarpFlowSecurityBuildProcessor.CollectSpriteVaultPlan();
            var includedSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var includedNames = new HashSet<string>(StringComparer.Ordinal);

            for (int i = 0; i < plan.Included.Count; i++)
            {
                string norm = plan.Included[i].Replace('\\', '/');
                if (norm.StartsWith("Assets/CarpFlow/Art/Themes/", StringComparison.OrdinalIgnoreCase)
                    || norm.StartsWith("Assets/CarpFlow/Art/Themes_V4/", StringComparison.OrdinalIgnoreCase)
                    || norm.StartsWith("Assets/CarpFlow/Art/AppIcons/", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Check 7 failed: Theme/AppIcon asset leaked into Sprite Vault: '{norm}'.");
                }

                includedSet.Add(norm);
                string spriteName = Path.GetFileNameWithoutExtension(norm);
                if (!includedNames.Add(spriteName))
                {
                    throw new InvalidOperationException($"Check 7 failed: Duplicate sprite name '{spriteName}' inside Sprite Vault ('{norm}').");
                }
            }

            string[] texGuids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/CarpFlow/Art" });
            for (int i = 0; i < texGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(texGuids[i]);
                if (string.IsNullOrEmpty(path) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                string norm = path.Replace('\\', '/');
                if (includedSet.Contains(norm) || CarpFlowSecurityBuildProcessor.IsThemeArtPath(norm)) continue;

                var importer = AssetImporter.GetAtPath(norm) as TextureImporter;
                if (importer == null || importer.textureType != TextureImporterType.Sprite) continue;

                string excludedName = Path.GetFileNameWithoutExtension(norm);
                if (includedNames.Contains(excludedName))
                {
                    throw new InvalidOperationException(
                        $"Check 7 failed: Excluded non-theme sprite '{norm}' shares name '{excludedName}' with a vaulted sprite.");
                }
            }

            var gameConfig = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CarpFlow/Data/GameConfig.asset");
            if (gameConfig != null)
            {
                AuditThemeCatalogAgainstVaultPlan(gameConfig.themes, includedSet);
                AuditThemeCatalogAgainstVaultPlan(gameConfig.v4Themes, includedSet);
            }

            sb.AppendLine(
                $"[PASS] Check 7: Sprite Vault Pre-Build Audit ({plan.Included.Count} vaulted, {plan.Excluded.Count} excluded, " +
                $"{plan.ExcludedByCollision.Count} collisions avoided, 0 theme/loading leaks, backup state clean).");
        }

        private static void AuditThemeCatalogAgainstVaultPlan(ThemeCatalog catalog, HashSet<string> includedSet)
        {
            if (catalog == null || catalog.themes == null) return;
            for (int i = 0; i < catalog.themes.Count; i++)
            {
                var theme = catalog.themes[i];
                if (theme == null) continue;

                AssertNotInVaultPlan(theme.ambientMainSheet, includedSet, theme.name, nameof(theme.ambientMainSheet));
                AssertNotInVaultPlan(theme.ambientBatSheet, includedSet, theme.name, nameof(theme.ambientBatSheet));
                AssertNotInVaultPlan(theme.ambientWispSheet, includedSet, theme.name, nameof(theme.ambientWispSheet));

                if (theme.isDefaultTheme) continue;

                AssertNotInVaultPlan(theme.homePlayButtonSprite, includedSet, theme.name, nameof(theme.homePlayButtonSprite));
                AssertNotInVaultPlan(theme.homeWinStreakFillSprite, includedSet, theme.name, nameof(theme.homeWinStreakFillSprite));
                AssertNotInVaultPlan(theme.spinBonusFillSprite, includedSet, theme.name, nameof(theme.spinBonusFillSprite));

                if (theme.spriteOverrides != null)
                {
                    for (int j = 0; j < theme.spriteOverrides.Count; j++)
                    {
                        var ov = theme.spriteOverrides[j];
                        if (ov.themedSprite != null && !ReferenceEquals(ov.themedSprite, ov.defaultSprite))
                        {
                            AssertNotInVaultPlan(ov.themedSprite, includedSet, theme.name, $"spriteOverrides[{ov.spriteName}]");
                        }
                    }
                }
            }
        }

        private static void AssertNotInVaultPlan(UnityEngine.Object asset, HashSet<string> includedSet, string themeName, string fieldName)
        {
            if (asset == null) return;
            string path = AssetDatabase.GetAssetPath(asset);
            if (!string.IsNullOrEmpty(path) && includedSet.Contains(path.Replace('\\', '/')))
            {
                throw new InvalidOperationException(
                    $"Check 7 failed: Non-default/ambient theme asset '{path}' ({themeName}.{fieldName}) leaked into Sprite Vault.");
            }
        }

        private static T TrackClone<T>(T source, List<UnityEngine.Object> clones) where T : UnityEngine.Object
        {
            T clone = Instantiate(source);
            clones.Add(clone);
            return clone;
        }

        private static LevelDatabase CloneLevelDb(LevelDatabase source, List<UnityEngine.Object> clones)
        {
            if (source == null) return null;
            LevelDatabase dbClone = TrackClone(source, clones);
            var levelClones = new List<LevelDefinition>(source.levels != null ? source.levels.Count : 0);
            if (source.levels != null)
            {
                for (int i = 0; i < source.levels.Count; i++)
                {
                    levelClones.Add(source.levels[i] != null ? TrackClone(source.levels[i], clones) : null);
                }
            }
            dbClone.levels = levelClones;
            return dbClone;
        }

        private static void WipeClonedStateForHydration(GameConfig cloneCfg, LocalizationDatabase cloneLoc)
        {
            cloneCfg.challengeUnlockLevel = 0;
            if (cloneCfg.economy != null) cloneCfg.economy.startGems = -999;
            if (cloneCfg.shop != null) cloneCfg.shop.gemPacks = Array.Empty<ShopCatalog.GemPack>();
            if (cloneCfg.fishCollection != null) cloneCfg.fishCollection.fishList.Clear();

            WipeLevelDatabaseInPlace(cloneCfg.levels);
            if (cloneCfg.levelCurves != null)
            {
                for (int i = 0; i < cloneCfg.levelCurves.Count; i++)
                {
                    WipeLevelDatabaseInPlace(cloneCfg.levelCurves[i]?.database);
                }
            }

            cloneLoc.ReplaceEntriesForVault(new List<LocalizedStringEntry>(), "zz");
        }

        private static void WipeLevelDatabaseInPlace(LevelDatabase db)
        {
            if (db == null || db.levels == null) return;
            for (int i = 0; i < db.levels.Count; i++)
            {
                var def = db.levels[i];
                if (def == null) continue;
                def.rewardGems = -1;
                def.designNote = null;
                def.tasks?.Clear();
                def.lanes?.Clear();
            }
        }

        private static void CountLevelTotals(LevelDatabase db, out int lanes, out int fish, out int tasks)
        {
            lanes = 0;
            fish = 0;
            tasks = 0;
            if (db == null || db.levels == null) return;

            for (int i = 0; i < db.levels.Count; i++)
            {
                var def = db.levels[i];
                if (def == null) continue;
                if (def.tasks != null) tasks += def.tasks.Count;
                if (def.lanes != null)
                {
                    lanes += def.lanes.Count;
                    for (int l = 0; l < def.lanes.Count; l++)
                    {
                        var lane = def.lanes[l];
                        if (lane?.fish != null) fish += lane.fish.Count;
                    }
                }
            }
        }
    }
}
