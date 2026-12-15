using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool.Editor
{
    /// <summary>
    /// Runs automated logic/IO/solver/simulator tests and renders multi-resolution UI screenshots for visual QA.
    /// </summary>
    public static class LevelToolVerificationRunner
    {
        [MenuItem("CarpFlow/Level Tool/Run Automated Logic Tests")]
        public static void RunTestsMenuItem()
        {
            string report = RunAutomatedLogicTests();
            Debug.Log("[LevelTool QA]\n" + report);
        }

        [MenuItem("CarpFlow/Level Tool/Capture QA Screenshots")]
        public static void CaptureScreenshotsMenuItem()
        {
            string outDir = EditorPrefs.GetString("CarpFlow_LevelTool_QA_OutDir", Path.Combine(Application.temporaryCachePath, "CarpFlow_LevelTool_QA"));
            var files = CaptureVisualQAScreenshots(outDir);
            Debug.Log($"[LevelTool QA] Captured {files.Count} screenshots in {outDir}:\n" + string.Join("\n", files));
        }

        public static string RunAutomatedLogicTests()
        {
            var sb = new StringBuilder();
            var db = AssetDatabase.LoadAssetAtPath<LevelDatabase>("Assets/CarpFlow/Data/LevelDatabase.asset");
            if (db == null || db.levels.Count == 0)
                throw new InvalidOperationException("LevelDatabase.asset missing or empty.");

            int[] testIndices = { 0, 9, 29, 49, Mathf.Min(119, db.levels.Count - 1) };
            foreach (int idx in testIndices)
            {
                var def = db.levels[idx];
                string path = AssetDatabase.GetAssetPath(def);
                var doc = LevelDocument.FromLevelDefinition(def, path);

                // 1. JSON round-trip test
                string json = LevelJsonSerializer.ToJson(doc, prettyPrint: true);
                var parsedJson = LevelJsonSerializer.FromJson(json, doc.displayName);
                AssertEqualDocs(doc, parsedJson, $"JSON Roundtrip Lv.{doc.levelNumber}");

                // 2. YAML .asset parser test
                string yaml = File.ReadAllText(path);
                var parsedYaml = LevelJsonSerializer.FromUnityAssetYaml(yaml, def.name);
                AssertEqualDocs(doc, parsedYaml, $"YAML Parser Lv.{doc.levelNumber}");

                // 3. Validator test
                var val = LevelValidator.Validate(doc);
                if (!val.IsValid)
                    throw new Exception($"Level {doc.levelNumber} failed validation unexpectedly: {val.Issues[0].Message}");
            }
            sb.AppendLine("[PASS] JSON & YAML .asset round-trip parity verified across Lv.1, 10, 30, 50, 120.");

            // 3b. Native Unity .asset YAML export -> real AssetDatabase.LoadAssetAtPath<LevelDefinition> test
            var lv50Def = db.levels[49];
            var lv50Doc = LevelDocument.FromLevelDefinition(lv50Def, AssetDatabase.GetAssetPath(lv50Def));
            const string tempAssetRel = "Assets/CarpFlow_LevelTool/QA_Temp_Level_050.asset";
            string tempAssetFull = Path.GetFullPath(tempAssetRel);
            try
            {
                string exportedYaml = LevelJsonSerializer.ToUnityAssetYaml(lv50Doc, "QA_Temp_Level_050");
                File.WriteAllText(tempAssetFull, exportedYaml);
                AssetDatabase.ImportAsset(tempAssetRel, ImportAssetOptions.ForceUpdate);
                var reimportedDef = AssetDatabase.LoadAssetAtPath<LevelDefinition>(tempAssetRel);
                if (reimportedDef == null)
                    throw new Exception("Unity failed to load exported YAML .asset as LevelDefinition!");

                string validateErr = reimportedDef.Validate();
                if (!string.IsNullOrEmpty(validateErr))
                    throw new Exception($"Reimported LevelDefinition failed Validate(): {validateErr}");

                var reimportedDoc = LevelDocument.FromLevelDefinition(reimportedDef, tempAssetRel);
                AssertEqualDocs(lv50Doc, reimportedDoc, "Unity Real .asset Export/Reimport Lv.50");
                if (reimportedDef.designNote != lv50Def.designNote || reimportedDef.rewardGems != lv50Def.rewardGems)
                    throw new Exception("Reimported LevelDefinition metadata mismatch (designNote/rewardGems).");
                sb.AppendLine("[PASS] Exported Unity YAML .asset loaded natively by Unity AssetDatabase as valid LevelDefinition (Lv.50).");
            }
            finally
            {
                if (File.Exists(tempAssetFull))
                    AssetDatabase.DeleteAsset(tempAssetRel);
            }

            // 4. Undo / Redo + AutoSync + AutoFill test
            var state = new LevelEditorState();
            state.LoadDocument(LevelDocument.FromLevelDefinition(db.levels[0]), false);
            int origFish = state.Document.TotalFish;

            state.ExecuteCommand("Add fish", d => d.AddFish(0, KoiColor.Mono(0)));
            if (state.Document.TotalFish != origFish + 1)
                throw new Exception("AddFish failed.");
            if (state.Validation.IsValid)
                throw new Exception("Expected mismatch error after adding 1 un-tasked fish.");

            state.ExecuteCommand("AutoSync", LevelValidator.AutoSyncTasksFromLanes);
            if (!state.Validation.IsValid)
                throw new Exception("AutoSyncTasksFromLanes did not restore valid state.");

            state.Undo(); // undo AutoSync
            state.Undo(); // undo AddFish
            if (state.Document.TotalFish != origFish || !state.Validation.IsValid)
                throw new Exception("Undo stack did not restore original state.");

            state.Redo();
            if (state.Document.TotalFish != origFish + 1)
                throw new Exception("Redo failed.");

            // AutoFillMissingFishToLanes test
            state.ExecuteCommand("AutoFill", LevelValidator.AutoFillMissingFishToLanes);
            if (!state.Validation.IsValid || state.Document.TotalFish != origFish)
                throw new Exception("AutoFillMissingFishToLanes failed to trim extra fish back to task count.");

            sb.AppendLine("[PASS] Undo/Redo, Validator, AutoSyncTasksFromLanes, and AutoFillMissingFishToLanes verified.");

            // 5. Solver + PlaytestSimulator full replay to Win
            int[] solveIndices = { 0, 9, 24, 29 };
            foreach (int idx in solveIndices)
            {
                var doc = LevelDocument.FromLevelDefinition(db.levels[idx]);
                var sol = LevelSolver.Solve(doc);
                if (!sol.Solvable || sol.Steps.Count == 0)
                    throw new Exception($"Solver failed on Level {doc.levelNumber}: {sol.Summary}");

                var sim = new LevelPlaytestSimulator();
                sim.Initialize(doc);
                for (int s = 0; s < sol.Steps.Count; s++)
                {
                    int laneIdx = sol.Steps[s].LaneIndex;
                    if (!sim.TapLane(laneIdx, out string err))
                        throw new Exception($"PlaytestSimulator rejected solver step {s + 1} (Lane {laneIdx + 1}) on Level {doc.levelNumber}: {err}");
                }

                if (sim.Status != PlaytestStatus.Won)
                    throw new Exception($"PlaytestSimulator did not reach Won state on Level {doc.levelNumber} (status={sim.Status}, pond={sim.Pond.Count}).");

                // Test Simulator UndoStep
                if (!sim.UndoStep() || sim.Status != PlaytestStatus.Playing)
                    throw new Exception($"PlaytestSimulator UndoStep failed on Level {doc.levelNumber}.");

                sb.AppendLine($"[PASS] Solver + Simulator Win Replay Lv.{doc.levelNumber}: {sol.TotalSteps} steps, PeakPond={sol.PeakPond}/{sol.PondCapacity}, Diff={sol.DifficultyScore:0} ({sol.DifficultyLabel})");
            }

            // 6. Test LevelCodeCodec (CF1 Full Snapshot) & LevelCodeRemoteResolver
            int[] codeIndices = { 0, 9, 19, 29, 59, Mathf.Min(119, db.levels.Count - 1) };
            foreach (int idx in codeIndices)
            {
                var doc = LevelDocument.FromLevelDefinition(db.levels[idx]);
                string code = doc.ExportLevelCode();
                if (!code.StartsWith(LevelCodeCodec.Prefix, StringComparison.Ordinal))
                    throw new Exception($"Lv.{doc.levelNumber} code missing prefix CF1: {code}");
                if (!LevelDocument.TryImportLevelCode(code, out var decoded, out string err))
                    throw new Exception($"Failed decoding CF1 for Lv.{doc.levelNumber}: {err}");
                AssertEqualDocs(doc, decoded, $"CF1 Roundtrip Lv.{doc.levelNumber}");
            }

            // Test corrupt/CRC rejection
            if (LevelCodeCodec.TryDecode("CF1_bad_corrupted_payload", out _, out _))
                throw new Exception("Corrupted CF1 code should fail CRC/decode.");

            // Test Remote Config resolver parsing + fallback
            var lv10Code = LevelDocument.FromLevelDefinition(db.levels[9]).ExportLevelCode();
            var resolverMap = new Dictionary<int, string>();
            CarpFlow.RemoteConfig.LevelCodeRemoteResolver.ParseEntries($"{{\"10\":\"{lv10Code}\"}}", resolverMap, sequentialStartsAtOne: false);
            if (!resolverMap.TryGetValue(10, out string parsedLv10) || parsedLv10 != lv10Code)
                throw new Exception("LevelCodeRemoteResolver JSON map parsing failed.");

            // 7. Test Mid-Lane Cave positioning, slide-up, emit order, Solver & PlaytestSimulator
            var midCaveDoc = new LevelDocument
            {
                levelNumber = 999,
                difficulty = LevelDifficulty.Hard,
                pondCapacity = 12,
                slotCount = 3,
                rewardGems = 20
            };
            // Tasks: Red x3, Yellow x3, Green x1
            midCaveDoc.tasks.Add(new TaskSpec { color = KoiColor.Mono(0), count = 3 });
            midCaveDoc.tasks.Add(new TaskSpec { color = KoiColor.Mono(1), count = 3 });
            midCaveDoc.tasks.Add(new TaskSpec { color = KoiColor.Mono(3), count = 1 });

            // Visible: F0(Red), F1(Yellow), F2(Green), B0(Red), B1(Yellow) | Cave(hidden): H0(Red), H1(Yellow)
            var midLane = new LaneSpec
            {
                caveCount = 2,
                caveFrontCount = 3
            };
            midLane.fish.Add(new FishSpec { color = KoiColor.Mono(0) }); // F0
            midLane.fish.Add(new FishSpec { color = KoiColor.Mono(1) }); // F1
            midLane.fish.Add(new FishSpec { color = KoiColor.Mono(3) }); // F2
            midLane.fish.Add(new FishSpec { color = KoiColor.Mono(0) }); // B0
            midLane.fish.Add(new FishSpec { color = KoiColor.Mono(1) }); // B1
            midLane.fish.Add(new FishSpec { color = KoiColor.Mono(0) }); // H0 (Cave)
            midLane.fish.Add(new FishSpec { color = KoiColor.Mono(1) }); // H1 (Cave)
            midCaveDoc.lanes.Add(midLane);
            midCaveDoc.ClampMechanics();

            string midCaveCode = midCaveDoc.ExportLevelCode();
            if (!LevelDocument.TryImportLevelCode(midCaveCode, out var midDecoded, out string midErr))
                throw new Exception($"Mid-lane Cave CF1 decode failed: {midErr}");
            AssertEqualDocs(midCaveDoc, midDecoded, "Mid-Lane Cave CF1 Roundtrip");

            var midSol = LevelSolver.Solve(midDecoded);
            if (!midSol.Solvable || midSol.TotalSteps != 7)
                throw new Exception($"Mid-lane Cave Solver failed (solvable={midSol.Solvable}, steps={midSol.TotalSteps}).");

            var midSim = new LevelPlaytestSimulator();
            midSim.Initialize(midDecoded);
            if (midSim.GetCaveFrontRemaining(0) != 3 || midSim.GetCaveCount(0) != 2)
                throw new Exception("Mid-lane Cave initial state mismatch.");

            // Tap 1 (F0 Red): Cave slides 3 -> 2
            midSim.TapLane(0, out _);
            if (midSim.GetCaveFrontRemaining(0) != 2 || midSim.GetCaveCount(0) != 2)
                throw new Exception("Cave did not slide up to 2 after F0.");

            // Tap 2 (F1 Yellow): Cave slides 2 -> 1
            midSim.TapLane(0, out _);
            if (midSim.GetCaveFrontRemaining(0) != 1 || midSim.GetCaveCount(0) != 2)
                throw new Exception("Cave did not slide up to 1 after F1.");

            // Tap 3 (F2 Green): front empty -> emits H0 (Red) at #1, Cave stays at frontRemaining=1 with 1 left
            midSim.TapLane(0, out _);
            if (midSim.GetCaveFrontRemaining(0) != 1 || midSim.GetCaveCount(0) != 1 || midSim.Lanes[0][0].color != KoiColor.Mono(0))
                throw new Exception("Cave did not emit H0 cleanly after F2.");

            // Tap 4 (H0 Red): emits H1 (Yellow) and closes Cave (HiddenCaves==0)
            midSim.TapLane(0, out _);
            if (midSim.GetCaveCount(0) != 0 || midSim.GetCaveFrontRemaining(0) != 0 || midSim.Lanes[0][0].color != KoiColor.Mono(1))
                throw new Exception("Cave did not emit H1 and close cleanly.");

            // Tap 5..7 (H1, B0, B1) -> Won
            midSim.TapLane(0, out _);
            midSim.TapLane(0, out _);
            midSim.TapLane(0, out _);
            if (midSim.Status != PlaytestStatus.Won)
                throw new Exception($"Mid-lane Cave playtest did not finish Won (status={midSim.Status}).");

            sb.AppendLine($"[PASS] CF1 LevelCodeCodec (Lv.1..120 + CRC + Resolver) and Mid-Lane Slide-Up Cave (code={midCaveCode.Length} chars) verified.");

            return sb.ToString();
        }

        public static List<string> CaptureVisualQAScreenshots(string outputDir)
        {
            if (!Directory.Exists(outputDir))
                Directory.CreateDirectory(outputDir);

            EditorSceneManager.OpenScene(LevelToolSceneBuilder.ScenePath, OpenSceneMode.Single);
            var app = UnityEngine.Object.FindFirstObjectByType<LevelToolApp>();
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            var cam = Camera.main;

            if (app == null || canvas == null || cam == null)
                throw new InvalidOperationException("CarpFlow_LevelTool scene missing LevelToolApp, Canvas, or Main Camera.");

            var files = new List<string>();

            // 0. Edit-Mode pre-initialization capture (proves UI hierarchy lives directly inside the .unity scene)
            files.Add(RenderToPng(cam, canvas, 1920, 1080, Path.Combine(outputDir, "00_editmode_scene_before_play.png")));

            app.InitializeIfNeeded();

            // 1. Landscape 1920x1080 - Brush Tab with Level 010
            app.SetViewportOverride(1920, 1080);
            app.LoadDatabaseEntry(9); // Level_010
            app.State.SetInspectorTab(InspectorTab.Brush);
            app.Modals.HideToast();
            files.Add(RenderToPng(cam, canvas, 1920, 1080, Path.Combine(outputDir, "01_landscape_brush_lv10.png")));

            // 2. Landscape 1920x1080 - Bi-Color Level 030
            app.LoadDatabaseEntry(29); // Level_030
            app.State.SetInspectorTab(InspectorTab.Brush);
            app.Modals.HideToast();
            files.Add(RenderToPng(cam, canvas, 1920, 1080, Path.Combine(outputDir, "02_landscape_bicolor_lv30.png")));

            // 3. Landscape 1920x1080 - Settings Tab
            app.State.SetInspectorTab(InspectorTab.Settings);
            app.Modals.HideToast();
            files.Add(RenderToPng(cam, canvas, 1920, 1080, Path.Combine(outputDir, "03_landscape_settings.png")));

            // 4. Landscape 1920x1080 - Diagnostics Tab with Solver Result
            app.State.LastSolverReport = LevelSolver.Solve(app.State.Document);
            app.State.SetInspectorTab(InspectorTab.Diagnostics);
            app.Modals.HideToast();
            files.Add(RenderToPng(cam, canvas, 1920, 1080, Path.Combine(outputDir, "04_landscape_diagnostics.png")));

            // 5. Landscape 1920x1080 - Playtest Mode mid-game (5 steps played)
            app.State.SetPlaytestMode(true);
            var sol = app.State.LastSolverReport ?? LevelSolver.Solve(app.State.Document);
            for (int i = 0; i < 5 && i < sol.Steps.Count; i++)
                app.Simulator.TapLane(sol.Steps[i].LaneIndex, out _);
            app.Modals.HideToast();
            files.Add(RenderToPng(cam, canvas, 1920, 1080, Path.Combine(outputDir, "05_landscape_playtest.png")));
            app.State.SetPlaytestMode(false);

            // 5b. Landscape 1920x1080 - Mid-lane Cave Edit Mode (Lv.20 shifted down twice) + CF1 Code Modal
            app.LoadDatabaseEntry(19); // Level_020 (has Cave)
            app.State.ExecuteCommand("Shift Cave Down", d => { d.ShiftLaneCavePosition(0, +1); d.ShiftLaneCavePosition(0, +1); });
            app.Modals.HideToast();
            files.Add(RenderToPng(cam, canvas, 1920, 1080, Path.Combine(outputDir, "05b_landscape_midlane_cave.png")));

            app.OpenLevelCodeModal();
            app.Modals.HideToast();
            files.Add(RenderToPng(cam, canvas, 1920, 1080, Path.Combine(outputDir, "05c_landscape_code_modal.png")));
            app.Modals.CloseModals();
            app.State.Undo();

            // 6. Landscape 1920x1080 - Level Picker Modal + Unbalanced Warning state
            app.State.ExecuteCommand("Force Mismatch", d => d.AddFish(0, KoiColor.Mono(0)));
            app.OpenLevelPicker();
            app.Modals.HideToast();
            files.Add(RenderToPng(cam, canvas, 1920, 1080, Path.Combine(outputDir, "06_landscape_picker_modal.png")));
            app.Modals.CloseModals();
            app.State.Undo();

            // 7. Portrait 1080x1920 - Responsive Layout (Drawer Closed)
            app.SetViewportOverride(1080, 1920);
            app.SetPortraitDrawerOpen(false);
            app.Modals.HideToast();
            files.Add(RenderToPng(cam, canvas, 1080, 1920, Path.Combine(outputDir, "07_portrait_main.png")));

            // 8. Portrait 1080x1920 - Inspector Drawer Open
            app.State.SetInspectorTab(InspectorTab.Brush);
            app.SetPortraitDrawerOpen(true);
            app.Modals.HideToast();
            files.Add(RenderToPng(cam, canvas, 1080, 1920, Path.Combine(outputDir, "08_portrait_drawer.png")));

            // Re-open clean saved scene so Editor scene remains unpolluted
            EditorSceneManager.OpenScene(LevelToolSceneBuilder.ScenePath, OpenSceneMode.Single);
            return files;
        }

        private static string RenderToPng(Camera cam, Canvas canvas, int width, int height, string filePath)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;

            try
            {
                cam.targetTexture = rt;
                RenderTexture.active = rt;

                // Force CanvasScaler & LayoutGroups to recompute for the target RenderTexture dimensions
                Canvas.ForceUpdateCanvases();
                var canvasRt = canvas.GetComponent<RectTransform>();
                LayoutRebuilder.ForceRebuildLayoutImmediate(canvasRt);
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(canvasRt);

                cam.Render();

                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                File.WriteAllBytes(filePath, png);
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }

            return filePath;
        }

        private static void AssertEqualDocs(LevelDocument a, LevelDocument b, string ctx)
        {
            if (a.levelNumber != b.levelNumber) throw new Exception($"{ctx}: levelNumber {a.levelNumber} != {b.levelNumber}");
            if (a.difficulty != b.difficulty) throw new Exception($"{ctx}: difficulty {a.difficulty} != {b.difficulty}");
            if (a.pondCapacity != b.pondCapacity) throw new Exception($"{ctx}: pondCapacity {a.pondCapacity} != {b.pondCapacity}");
            if (a.slotCount != b.slotCount) throw new Exception($"{ctx}: slotCount {a.slotCount} != {b.slotCount}");
            if (a.tasks.Count != b.tasks.Count) throw new Exception($"{ctx}: tasks.Count {a.tasks.Count} != {b.tasks.Count}");
            if (a.lanes.Count != b.lanes.Count) throw new Exception($"{ctx}: lanes.Count {a.lanes.Count} != {b.lanes.Count}");

            for (int i = 0; i < a.tasks.Count; i++)
            {
                if (a.tasks[i].color != b.tasks[i].color || a.tasks[i].count != b.tasks[i].count)
                    throw new Exception($"{ctx}: task[{i}] mismatch.");
            }

            for (int l = 0; l < a.lanes.Count; l++)
            {
                var la = a.lanes[l];
                var lb = b.lanes[l];
                if (la.caveCount != lb.caveCount || la.ResolvedCaveFrontCount != lb.ResolvedCaveFrontCount || la.bambooTask != lb.bambooTask || la.fish.Count != lb.fish.Count)
                    throw new Exception($"{ctx}: lane[{l}] metadata mismatch.");
                for (int f = 0; f < la.fish.Count; f++)
                {
                    if (la.fish[f].color != lb.fish[f].color ||
                        la.fish[f].cloud != lb.fish[f].cloud ||
                        la.fish[f].magneticSchoolCount != lb.fish[f].magneticSchoolCount)
                    {
                        throw new Exception($"{ctx}: lane[{l}].fish[{f}] mismatch.");
                    }
                }
            }
        }
    }
}
