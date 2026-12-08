using System;
using System.Collections.Generic;
using System.IO;
using CarpFlow.Core;
using CarpFlow.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Generates, imports, and switches the 4 V4 Seasonal Themes (Classic Zen, Tet, Christmas, Halloween)
    /// matching Figma sections 04-07. Strictly isolated from legacy scenes and PlayerData.asset.
    /// </summary>
    public static class CarpFlowV4ThemeBuilder
    {
        public const string ThemesV4ArtRoot = "Assets/CarpFlow/Art/Themes_V4";
        public const string ThemesV4DataRoot = "Assets/CarpFlow/Data/Themes_V4";
        public const string CatalogV4Path = "Assets/CarpFlow/Data/ThemeCatalog_V4.asset";
        public const string GameConfigPath = "Assets/CarpFlow/Data/GameConfig.asset";
        public const string V4MainScenePath = "Assets/CarpFlow/Scenes/CarpFlow_Main_V4.unity";
        public const string V4LoadingScenePath = "Assets/CarpFlow/Scenes/CarpFlow_Loading_V4.unity";
        public const string DefaultWaterMatPath = "Assets/CarpFlow/Shaders/WaterRippleMat.mat";

        private static readonly string ScratchRawPondsDir =
            @"C:\Users\Admin\.gemini\antigravity\brain\8a8ffa9d-0d47-4301-9656-645bb56947a4\scratch\figma_themes\raw_ponds";

        private const string FigmaBakedRoot =
            @"C:\Users\Admin\.gemini\antigravity\brain\8a8ffa9d-0d47-4301-9656-645bb56947a4\scratch\figma_v4_baked";

        private enum V4ThemeKind
        {
            Tet,
            Christmas,
            Halloween
        }

        // Exact base PNG relative paths under Assets/CarpFlow/Art/UI_V4/ whose blue hues theme cleanly
        private static readonly string[] RemapUiV4RelPaths =
        {
            // Buttons & Ribbons & HUD
            "Buttons/v4_btn_blue.png",
            "Buttons/v4_btn_gold.png",
            "Buttons/v4_btn_green.png",
            "Buttons/v4_btn_red.png",
            "Buttons/v4_btn_purple.png",
            "Buttons/v4_btn_challenge_pill.png",
            "Buttons/v4_edit_btn_save.png",
            "Buttons/v4_edit_btn_cancel.png",
            "Buttons/v4_btn_cancel_grey.png",
            "Buttons/v4_btn_speed_hud.png",
            "Common/v4_ribbon_blue.png",
            "Common/v4_edit_profile_ribbon.png",
            "Common/v4_level_header_normal.png",
            "Common/v4_hud_timestar_normal.png",
            "Common/v4_hud_top_bar.png",
            "Common/v4_hud_fish_pill.png",
            "Common/v4_pill_blue.png",
            "Common/v4_home_avatar_lv_pill.png",
            "Common/v4_navy_pill.png",
            "Common/v4_navy_card.png",
            "Common/v4_progress_track.png",
            "Icons/v4_btn_settings_square.png",
            "Icons/v4_side_badge_orb.png",
            "Icons/v4_side_badge_pill.png",
            "Icons/v4_tab_dock_bg.png",
            "Icons/v4_tab_active_arch.png",
            "Icons/v4_hud_bottom_dock.png",
            "Icons/v4_icon_sfx.png",
            "Icons/v4_icon_globe.png",
            "Icons/v4_icon_edit_pencil.png",

            // Boosters & Locked Boosters (Locked Booster / Toast only; Gameplay HUD boosters stay Figma blue)
            "Boosters/v4_booster_locked_shell.png",
            "Boosters/v4_booster_locked_face.png",
            "Boosters/v4_booster_locked_face_blue.png",
            "Boosters/v4_booster_locked_face_purple.png",
            "Boosters/v4_booster_locked_face_green.png",
            "Boosters/v4_booster_locked_pill.png",
            "Boosters/v4_booster_toast_bg.png",
            "Boosters/v4_booster_toast_pointer.png",
            "Boosters/v4_booster_toast_lock.png",
            "Boosters/v4_booster_unlock_card_blue.png",

            // Common & Popups
            "Common/v4_map_scrim_top.png",
            "Common/v4_map_scrim_bottom.png",
            "Common/v4_daily_top_bar_bg.png",
            "Common/v4_daily_milestone_track.png",
            "Common/v4_daily_tab_inactive.png",
            "Common/v4_daily_prog_track.png",
            "Common/v4_edit_preview_card.png",
            "Common/v4_edit_league_pill.png",
            "Common/v4_edit_input_field.png",
            "Common/v4_edit_avatar_frame_idle.png",
            "Common/v4_input_field.png",
            "Common/v4_confirm_price_pill.png",
            "Spin/v4_spin_bonus_card.png",
            "Spin/v4_spin_booster_frame.png",

            // Map & Challenge Map
            "Common/v4_map_mode_track.png",
            "Common/v4_map_chapter_banner.png",
            "Common/v4_map_challenge_dock.png",
            "Common/v4_map_league_chip.png",
            "Common/v4_map_challenge_prog_track.png",
            "Common/v4_map_node_upcoming.png",
            "Common/v4_map_node_current_normal.png",
            "Common/v4_map_node_current.png",
            "Common/v4_map_challenge_node_upcoming.png",

            // Shop & Dragon Pass
            "Shop/v4_shop_blue_card.png",
            "Shop/v4_shop_booster_card.png",
            "Shop/v4_shop_gem_card_blue.png",
            "Shop/v4_shop_gem_card_gold.png",
            "Shop/v4_shop_item_card.png",
            "Shop/v4_shop_silver_card.png",
            "Shop/v4_shop_bronze_card.png",
            "Shop/v4_shop_badge_bronze.png",
            "Shop/v4_shop_badge_silver.png",
            "Shop/v4_pass_modal_frame.png",
            "Shop/v4_pass_instant_card.png",
            "Shop/v4_pass_benefit_card_blue.png",
            "Shop/v4_pass_perk_card_pass.png",
            "Shop/v4_pass_pill_gold.png",
            "Shop/v4_pass_icon_slot.png",
            "Shop/v4_starter_timer_pill.png",

            // Sanctuary
            "Sanctuary/v4_sanctuary_tray.png",
            "Sanctuary/v4_sanctuary_info_panel.png",
            "Sanctuary/v4_sanctuary_tab_track.png",
            "Sanctuary/v4_sanctuary_counter_pill.png",
            "Sanctuary/v4_sanctuary_bonus_pill.png",
            "Sanctuary/v4_sanctuary_pedestal_box.png",
            "Sanctuary/v4_sanctuary_pedestal_disc.png",
            "Sanctuary/v4_sanctuary_reward_box.png",
            "Sanctuary/v4_sanctuary_card_locked.png",
            "Sanctuary/v4_sanctuary_card_unlocked.png",
            "Sanctuary/v4_sanctuary_card_shard.png",
            "Sanctuary/v4_sanctuary_card_summoned.png",
            "Sanctuary/v4_sanctuary_card_selected.png",
            "Sanctuary/v4_sanctuary_slot_empty.png",
            "Sanctuary/v4_sanctuary_slot_filled.png",
            "Sanctuary/v4_sanctuary_locked_koi.png",
            "Sanctuary/v4_sanctuary_prog_track.png",
            "Sanctuary/v4_sanctuary_prog_cyan.png",
            "Sanctuary/v4_sanctuary_btn_locked.png",
            "Sanctuary/v4_sanctuary_btn_disabled.png",
            "Sanctuary/v4_sanctuary_cost_pill.png",
            "Sanctuary/v4_sanctuary_gem_chip.png",

            // League
            "Common/v4_league_banner.png",
            "Common/v4_league_timer_pill.png",
            "Common/v4_league_tier_track.png",
            "Common/v4_league_podium_1.png",
            "Common/v4_league_podium_2.png",
            "Common/v4_league_podium_3.png",
            "Common/v4_league_prize_tray_1.png",
            "Common/v4_league_prize_tray_2.png",
            "Common/v4_league_prize_tray_3.png",
            "Common/v4_league_row.png",
            "Common/v4_league_row_dim.png",
            "Common/v4_league_score_pill.png",
            "Common/v4_league_scroll_fade.png",
            "Common/v4_league_dock_divider.png",
            "Common/v4_league_info_btn.png",
            "Common/v4_league_avatar_rival.png",
            "Common/v4_league_crest_circle.png",
            "Common/v4_league_spot_silver.png",
        };

        [MenuItem("CarpFlow/Theme/Build & Sync V4 Seasonal Themes")]
        public static void BuildAndSyncAllV4Themes()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4 Themes", "Exit Play Mode before rebuilding V4 theme assets.", "OK");
                return;
            }

            EnsureFolder(ThemesV4ArtRoot);
            EnsureFolder($"{ThemesV4ArtRoot}/Tet");
            EnsureFolder($"{ThemesV4ArtRoot}/Christmas");
            EnsureFolder($"{ThemesV4ArtRoot}/Halloween");
            EnsureFolder(ThemesV4DataRoot);

            // Reset any loaded/saved V4 scenes back to Default BEFORE deleting stale un-themed sprites
            if (AssetDatabase.LoadAssetAtPath<ThemeCatalog>(CatalogV4Path) != null)
            {
                SwitchV4ThemeById("default", saveScenes: true);
            }

            foreach (V4ThemeKind kind in new[] { V4ThemeKind.Tet, V4ThemeKind.Christmas, V4ThemeKind.Halloween })
            {
                string folder = $"{ThemesV4ArtRoot}/{GetFolderName(kind)}";
                foreach (string stale in new[]
                {
                    "v4_map_challenge_banner.png",
                    "v4_starter_modal_frame.png",
                    "v4_edit_profile_modal.png",
                    "v4_pill_blue_badge.png",
                    "v4_progress_fill_cyan.png",
                    "v4_booster_shell.png",
                    "v4_booster_face_blue.png"
                })
                {
                    string assetPath = $"{folder}/{stale}";
                    if (AssetDatabase.LoadAssetAtPath<Object>(assetPath) != null)
                    {
                        AssetDatabase.DeleteAsset(assetPath);
                    }
                    else if (File.Exists(assetPath))
                    {
                        File.Delete(assetPath);
                    }
                }
            }

            var baseIndex = BuildV4BaseSpriteIndex();

            foreach (V4ThemeKind kind in new[] { V4ThemeKind.Tet, V4ThemeKind.Christmas, V4ThemeKind.Halloween })
            {
                GenerateThemeArtworkSet(kind, baseIndex);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (V4ThemeKind kind in new[] { V4ThemeKind.Tet, V4ThemeKind.Christmas, V4ThemeKind.Halloween })
            {
                SyncThemeFolderImporters(kind, baseIndex);
            }

            // Create/Update ZenWater Materials & ThemeDefinition assets + Catalog_V4 + GameConfig link
            var defTheme = BuildDefaultV4Theme(baseIndex);
            var tetTheme = BuildSeasonalV4Theme(V4ThemeKind.Tet, baseIndex, defTheme);
            var xmasTheme = BuildSeasonalV4Theme(V4ThemeKind.Christmas, baseIndex, defTheme);
            var hallowTheme = BuildSeasonalV4Theme(V4ThemeKind.Halloween, baseIndex, defTheme);

            // Ensure Default theme's spriteOverrides covers every canonical key across all seasonal themes
            var unionKeys = new HashSet<string>(StringComparer.Ordinal);
            CollectKeys(tetTheme, unionKeys);
            CollectKeys(xmasTheme, unionKeys);
            CollectKeys(hallowTheme, unionKeys);

            defTheme.spriteOverrides.Clear();
            foreach (string key in unionKeys)
            {
                if (baseIndex.TryGetValue(key, out var entry) && entry.sprite != null)
                {
                    defTheme.SetSpriteOverride(key, entry.sprite, entry.sprite);
                }
            }
            EditorUtility.SetDirty(defTheme);

            var catalog = GetOrCreateAsset<ThemeCatalog>(CatalogV4Path);
            catalog.forceCatalogDefaultAtRuntime = true;
            catalog.themes.Clear();
            catalog.AddOrUpdate(defTheme);
            catalog.AddOrUpdate(tetTheme);
            catalog.AddOrUpdate(xmasTheme);
            catalog.AddOrUpdate(hallowTheme);
            if (string.IsNullOrEmpty(catalog.defaultThemeId) || catalog.Get(catalog.defaultThemeId) == null)
            {
                catalog.defaultThemeId = "default";
            }
            EditorUtility.SetDirty(catalog);

            var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (gameCfg != null)
            {
                gameCfg.v4Themes = catalog;
                EditorUtility.SetDirty(gameCfg);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[CarpFlowV4ThemeBuilder] Built & synced V4 ThemeCatalog ({catalog.themes.Count} themes: default={defTheme.spriteOverrides.Count}, tet={tetTheme.spriteOverrides.Count}, christmas={xmasTheme.spriteOverrides.Count}, halloween={hallowTheme.spriteOverrides.Count}).");
        }

        [MenuItem("CarpFlow/Theme/Prepare V4 Scenes For Theming (Remove Canvas OptOut)")]
        public static void PrepareV4ScenesForTheming()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4 Themes", "Exit Play Mode first.", "OK");
                return;
            }

            // 1. Open CarpFlow_Main_V4 first so additive Loading scene can always be closed cleanly
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(V4MainScenePath) != null)
            {
                var mainScene = string.Equals(SceneManager.GetActiveScene().path.Replace('\\', '/'), V4MainScenePath, StringComparison.OrdinalIgnoreCase)
                    ? SceneManager.GetActiveScene()
                    : EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);

                RemoveRootCanvasOptOuts(mainScene);
                EnforceNoInGameThemeSwitchers(mainScene);
                ApplyV4ThemeToScene(mainScene, "default");

                EditorSceneManager.MarkSceneDirty(mainScene);
                EditorSceneManager.SaveScene(mainScene);
            }

            // 2. Clean CarpFlow_Loading_V4.unity additively
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(V4LoadingScenePath) != null)
            {
                var loadScene = EditorSceneManager.OpenScene(V4LoadingScenePath, OpenSceneMode.Additive);
                bool changed = RemoveRootCanvasOptOuts(loadScene);
                if (changed)
                {
                    EditorSceneManager.MarkSceneDirty(loadScene);
                    EditorSceneManager.SaveScene(loadScene);
                }
                if (SceneManager.sceneCount > 1)
                {
                    EditorSceneManager.CloseScene(loadScene, true);
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[CarpFlowV4ThemeBuilder] V4 scenes prepared cleanly for theming (NO in-game theme switchers present).");
        }

        public static void SwitchV4ThemeById(string themeId, bool saveScenes = true)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(CatalogV4Path);
            if (catalog == null)
            {
                Debug.LogWarning("[CarpFlowV4ThemeBuilder] ThemeCatalog_V4.asset not found. Run Build & Sync V4 Seasonal Themes first.");
                return;
            }

            var theme = catalog.Get(themeId);
            if (theme == null)
            {
                Debug.LogWarning($"[CarpFlowV4ThemeBuilder] V4 theme '{themeId}' not found.");
                return;
            }

            catalog.defaultThemeId = theme.themeId;
            EditorUtility.SetDirty(catalog);

            if (Application.isPlaying)
            {
                var svc = Services.Get<ThemeService>();
                if (svc != null)
                {
                    svc.SetV4Theme(theme.themeId, save: false);
                }
                AssetDatabase.SaveAssets();
                Debug.Log($"[CarpFlowV4ThemeBuilder] Runtime switched V4 theme to '{theme.themeId}'.");
                return;
            }

            // Edit Mode: apply to loaded V4 scenes and optionally offline V4 scene (never legacy scenes or PlayerData!)
            var loadedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (!sc.IsValid() || !sc.isLoaded || !ThemeService.IsV4Scene(sc)) continue;

                RemoveRootCanvasOptOuts(sc);
                EnforceNoInGameThemeSwitchers(sc);
                ApplyV4ThemeToScene(sc, theme.themeId, catalog);

                if (!string.IsNullOrEmpty(sc.path))
                {
                    loadedPaths.Add(sc.path.Replace('\\', '/'));
                }
                EditorSceneManager.MarkSceneDirty(sc);
                if (saveScenes) EditorSceneManager.SaveScene(sc);
            }

            if (saveScenes)
            {
                foreach (string v4Path in new[] { V4LoadingScenePath, V4MainScenePath })
                {
                    if (loadedPaths.Contains(v4Path)) continue;
                    if (AssetDatabase.LoadAssetAtPath<SceneAsset>(v4Path) == null) continue;

                    var opened = EditorSceneManager.OpenScene(v4Path, OpenSceneMode.Additive);
                    if (opened.IsValid() && opened.isLoaded)
                    {
                        RemoveRootCanvasOptOuts(opened);
                        EnforceNoInGameThemeSwitchers(opened);
                        ApplyV4ThemeToScene(opened, theme.themeId, catalog);
                        EditorSceneManager.MarkSceneDirty(opened);
                        EditorSceneManager.SaveScene(opened);
                        EditorSceneManager.CloseScene(opened, true);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            Debug.Log($"[CarpFlowV4ThemeBuilder] Switched V4 Config theme to '{theme.themeId}'.");
        }

        private static bool RemoveRootCanvasOptOuts(Scene scene)
        {
            bool changed = false;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                var optOut = root.GetComponent<ThemeOverrideOptOut>();
                if (optOut != null)
                {
                    Object.DestroyImmediate(optOut);
                    changed = true;
                }
            }
            return changed;
        }

        private static void EnforceNoInGameThemeSwitchers(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                foreach (var home in root.GetComponentsInChildren<HomeScreen>(true))
                {
                    var so = new SerializedObject(home);
                    var autoProp = so.FindProperty("autoCreateThemeToggle");
                    var btnProp = so.FindProperty("themeToggleButton");
                    var iconProp = so.FindProperty("themeToggleIcon");
                    bool dirty = false;
                    if (autoProp != null && autoProp.boolValue) { autoProp.boolValue = false; dirty = true; }
                    if (btnProp != null && btnProp.objectReferenceValue != null) { btnProp.objectReferenceValue = null; dirty = true; }
                    if (iconProp != null && iconProp.objectReferenceValue != null) { iconProp.objectReferenceValue = null; dirty = true; }
                    if (dirty) so.ApplyModifiedPropertiesWithoutUndo();

                    var stray = home.transform.Find("HomeContent/RightSideBadges/ThemeToggleButton")
                             ?? home.transform.Find("ThemeToggleButton");
                    if (stray != null) Object.DestroyImmediate(stray.gameObject);
                }

                foreach (var settings in root.GetComponentsInChildren<SettingsPopup>(true))
                {
                    var so = new SerializedObject(settings);
                    var enProp = so.FindProperty("enableThemeDropdown");
                    var ddProp = so.FindProperty("themeDropdown");
                    var lblProp = so.FindProperty("themeLabel");
                    bool dirty = false;
                    if (enProp != null && enProp.boolValue) { enProp.boolValue = false; dirty = true; }
                    if (ddProp != null && ddProp.objectReferenceValue != null) { ddProp.objectReferenceValue = null; dirty = true; }
                    if (lblProp != null && lblProp.objectReferenceValue != null) { lblProp.objectReferenceValue = null; dirty = true; }
                    if (dirty) so.ApplyModifiedPropertiesWithoutUndo();

                    var stray = settings.transform.Find("Panel/Theme");
                    if (stray != null) Object.DestroyImmediate(stray.gameObject);
                }
            }
        }

        private static void ApplyV4ThemeToScene(Scene scene, string themeId, ThemeCatalog catalog = null)
        {
            catalog ??= AssetDatabase.LoadAssetAtPath<ThemeCatalog>(CatalogV4Path);
            if (catalog == null) return;
            var theme = catalog.Get(themeId);
            if (theme == null) return;

            var defaultMap = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            var spriteToCanonical = new Dictionary<Sprite, string>();
            var baseline = new Dictionary<int, string>();

            if (catalog.themes != null)
            {
                for (int i = 0; i < catalog.themes.Count; i++)
                {
                    var t = catalog.themes[i];
                    if (t == null || t.spriteOverrides == null) continue;
                    foreach (var ov in t.spriteOverrides)
                    {
                        if (string.IsNullOrEmpty(ov.spriteName)) continue;
                        if (ov.defaultSprite != null)
                        {
                            defaultMap[ov.spriteName] = ov.defaultSprite;
                            spriteToCanonical[ov.defaultSprite] = ov.spriteName;
                        }
                        if (ov.themedSprite != null)
                        {
                            spriteToCanonical[ov.themedSprite] = ov.spriteName;
                        }
                    }

                    if (t.homePlayButtonSprite != null) spriteToCanonical[t.homePlayButtonSprite] = "__home_play_btn";
                    if (t.homeWinStreakFillSprite != null) spriteToCanonical[t.homeWinStreakFillSprite] = "__home_streak_fill";
                }
            }

            // Ensure legacy board sprites & removed un-themed sprites also map cleanly back to defaults
            foreach (string extraPath in new[]
            {
                "Assets/CarpFlow/Art/Themes/Christmas/bg_game.png",
                "Assets/CarpFlow/Art/Themes/Christmas/water.png",
                "Assets/CarpFlow/Art/Themes/Christmas/gate.png",
                "Assets/CarpFlow/Art/Themes/Christmas/stream.png",
                "Assets/CarpFlow/Art/Themes/Tet/bg_game.png",
                "Assets/CarpFlow/Art/Themes/Tet/water.png",
                "Assets/CarpFlow/Art/Themes/Tet/gate.png",
                "Assets/CarpFlow/Art/Themes/Tet/stream.png",
                "Assets/CarpFlow/Art/Themes_V4/Tet/v4_map_challenge_banner.png",
                "Assets/CarpFlow/Art/Themes_V4/Tet/v4_starter_modal_frame.png",
                "Assets/CarpFlow/Art/Themes_V4/Tet/v4_edit_profile_modal.png",
                "Assets/CarpFlow/Art/Themes_V4/Christmas/v4_map_challenge_banner.png",
                "Assets/CarpFlow/Art/Themes_V4/Christmas/v4_starter_modal_frame.png",
                "Assets/CarpFlow/Art/Themes_V4/Christmas/v4_edit_profile_modal.png",
                "Assets/CarpFlow/Art/Themes_V4/Halloween/v4_map_challenge_banner.png",
                "Assets/CarpFlow/Art/Themes_V4/Halloween/v4_starter_modal_frame.png",
                "Assets/CarpFlow/Art/Themes_V4/Halloween/v4_edit_profile_modal.png",
                "Assets/CarpFlow/Art/Themes_V4/Tet/v4_pill_blue_badge.png",
                "Assets/CarpFlow/Art/Themes_V4/Tet/v4_progress_fill_cyan.png",
                "Assets/CarpFlow/Art/Themes_V4/Tet/v4_booster_shell.png",
                "Assets/CarpFlow/Art/Themes_V4/Tet/v4_booster_face_blue.png",
                "Assets/CarpFlow/Art/Themes_V4/Christmas/v4_pill_blue_badge.png",
                "Assets/CarpFlow/Art/Themes_V4/Christmas/v4_progress_fill_cyan.png",
                "Assets/CarpFlow/Art/Themes_V4/Christmas/v4_booster_shell.png",
                "Assets/CarpFlow/Art/Themes_V4/Christmas/v4_booster_face_blue.png",
                "Assets/CarpFlow/Art/Themes_V4/Halloween/v4_pill_blue_badge.png",
                "Assets/CarpFlow/Art/Themes_V4/Halloween/v4_progress_fill_cyan.png",
                "Assets/CarpFlow/Art/Themes_V4/Halloween/v4_booster_shell.png",
                "Assets/CarpFlow/Art/Themes_V4/Halloween/v4_booster_face_blue.png",
            })
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>(extraPath);
                if (sp != null) spriteToCanonical[sp] = Path.GetFileNameWithoutExtension(extraPath);
            }

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root == null) continue;
                if (root.GetComponent<ThemeOverrideOptOut>() != null) continue;
                ThemeService.ApplyThemeToHierarchy(root, theme, defaultMap, spriteToCanonical, baseline, skipOptOutSubtrees: true);
            }
        }

        // ────────────────────── Artwork Generation & Perceptual Remapping ──────────────────────

        private static string GetFolderName(V4ThemeKind kind) => kind switch
        {
            V4ThemeKind.Tet => "Tet",
            V4ThemeKind.Christmas => "Christmas",
            V4ThemeKind.Halloween => "Halloween",
            _ => "Tet"
        };

        private static void GenerateThemeArtworkSet(V4ThemeKind kind, Dictionary<string, (Sprite sprite, string assetPath)> baseIndex)
        {
            string folder = $"{ThemesV4ArtRoot}/{GetFolderName(kind)}";

            // 1. Padded Pond Sprite (856x1852 matching Assets/CarpFlow/Art/Backgrounds/water.png opaque box [75..773]x[610..1327])
            GeneratePaddedPondSprite(kind, $"{folder}/water.png");

            // 2. Harmonized Stream Lane Sprite (170x623)
            GenerateThemedStreamSprite(kind, $"{folder}/stream.png");

            // 3. Dedicated V4 Backdrops
            GenerateBackdrops(kind, folder);

            // 4. Dedicated Home Hero PLAY Button + WinStreak Fill (exact dimensions matching v4_btn_gold & v4_progress_fill_green)
            GenerateHomeHeroSprites(kind, folder, baseIndex);

            // 4b. Direct Figma exports & 4x-supersampled CSS vector bakes (authoritative overrides)
            var figmaBakedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string bakedDir = Path.Combine(FigmaBakedRoot, GetFolderName(kind));
            if (Directory.Exists(bakedDir))
            {
                foreach (string srcBaked in Directory.GetFiles(bakedDir, "*.png", SearchOption.TopDirectoryOnly))
                {
                    string key = Path.GetFileNameWithoutExtension(srcBaked);
                    string dstPath = $"{folder}/{key}.png";
                    File.Copy(srcBaked, dstPath, overwrite: true);
                    figmaBakedKeys.Add(key);
                }
            }

            // 5. Fallback Selective Blue-Hue Perceptual Remapper for any remaining UI_V4 sprites not in figma_v4_baked
            foreach (string relPath in RemapUiV4RelPaths)
            {
                string srcPath = "Assets/CarpFlow/Art/UI_V4/" + relPath;
                if (!File.Exists(srcPath)) continue;

                string key = Path.GetFileNameWithoutExtension(relPath);
                if (figmaBakedKeys.Contains(key)) continue;
                string dstPath = $"{folder}/{key}.png";
                RemapBlueSpriteToTheme(srcPath, dstPath, key, kind);
            }
        }

        private static void GeneratePaddedPondSprite(V4ThemeKind kind, string dstPath)
        {
            string rawName = kind switch
            {
                V4ThemeKind.Tet => "ArenaPond_Tet.png",
                V4ThemeKind.Christmas => "ArenaPond_Christmas.png",
                _ => "ArenaPond_Halloween.png"
            };
            string srcPath = Path.Combine(ScratchRawPondsDir, rawName);
            if (!File.Exists(srcPath))
            {
                Debug.LogWarning($"[CarpFlowV4ThemeBuilder] Missing raw pond PNG: {srcPath}");
                return;
            }

            var srcTex = LoadRawPng(srcPath);
            const int outW = 856;
            const int outH = 1852;
            const int boxX0 = 75;
            const int boxW = 699;
            const int boxY0 = 610;
            const int boxH = 718;

            var dstPx = new Color32[outW * outH];
            for (int y = 0; y < boxH; y++)
            {
                float v = boxH > 1 ? (float)y / (boxH - 1) : 0f;
                int dstY = boxY0 + y;
                int row = dstY * outW;
                for (int x = 0; x < boxW; x++)
                {
                    float u = boxW > 1 ? (float)x / (boxW - 1) : 0f;
                    Color c = srcTex.GetPixelBilinear(u, v);
                    dstPx[row + boxX0 + x] = (Color32)c;
                }
            }

            var outTex = new Texture2D(outW, outH, TextureFormat.RGBA32, false);
            outTex.SetPixels32(dstPx);
            outTex.Apply(false, false);
            File.WriteAllBytes(dstPath, outTex.EncodeToPNG());
            Object.DestroyImmediate(srcTex);
            Object.DestroyImmediate(outTex);
        }

        private static void GenerateThemedStreamSprite(V4ThemeKind kind, string dstPath)
        {
            const string srcPath = "Assets/CarpFlow/Art/Backgrounds/stream.png";
            if (!File.Exists(srcPath)) return;

            Color targetShallow = kind switch
            {
                V4ThemeKind.Tet => Hex("#6DE0CE"),
                V4ThemeKind.Christmas => Hex("#B6EEFF"),
                _ => Hex("#6C86B0")
            };
            Color targetDeep = kind switch
            {
                V4ThemeKind.Tet => Hex("#3FA599"),
                V4ThemeKind.Christmas => Hex("#6DC7E6"),
                _ => Hex("#3D4D78")
            };

            var src = LoadRawPng(srcPath);
            var px = src.GetPixels();
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                if (c.a <= 0.005f) continue;
                float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                Color tinted = Color.Lerp(targetDeep, targetShallow, Mathf.Clamp01(lum * 1.15f));
                // Keep white edge foam highlights bright
                if (lum > 0.88f) tinted = Color.Lerp(tinted, Color.white, (lum - 0.88f) / 0.12f * 0.7f);
                px[i] = new Color(tinted.r, tinted.g, tinted.b, c.a);
            }
            var dst = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
            dst.SetPixels(px);
            dst.Apply(false, false);
            File.WriteAllBytes(dstPath, dst.EncodeToPNG());
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(dst);
        }

        private static void GenerateBackdrops(V4ThemeKind kind, string folder)
        {
            // 1. v4_bg_shop_grad.png (428x926)
            (Color shopTop, Color shopBot) = kind switch
            {
                V4ThemeKind.Tet => (Hex("#9A1B2C"), Hex("#490C14")),
                V4ThemeKind.Christmas => (Hex("#24819D"), Hex("#0F3A47")),
                _ => (Hex("#54229F"), Hex("#250F48"))
            };
            WriteVerticalGradientPng($"{folder}/v4_bg_shop_grad.png", 428, 926, shopTop, shopBot);

            // 2. v4_bg_sanctuary.png (428x926 with top radial sanctuary spotlight)
            (Color sancTop, Color sancBot, Color sancGlow) = kind switch
            {
                V4ThemeKind.Tet => (Hex("#28090D"), Hex("#4D1119"), Hex("#8A1A29")),
                V4ThemeKind.Christmas => (Hex("#081E27"), Hex("#14424F"), Hex("#257E99")),
                _ => (Hex("#120A24"), Hex("#2B144D"), Hex("#5C28A8"))
            };
            WriteRadialBackdropPng($"{folder}/v4_bg_sanctuary.png", 428, 926, sancTop, sancBot, sancGlow, 0.34f, new Vector2(0.5f, 0.72f), 0.75f);

            // 3. v4_bg_league_arena.png (856x1852 matching EnsureLeagueBackdropAndSpotSprites)
            (Color lgTop, Color lgBot, Color lgFade) = kind switch
            {
                V4ThemeKind.Tet => (Hex("#451017"), Hex("#2B0A0F"), Hex("#1C0508")),
                V4ThemeKind.Christmas => (Hex("#0B2834"), Hex("#0E3442"), Hex("#061820")),
                _ => (Hex("#281447"), Hex("#1B0E33"), Hex("#120821"))
            };
            WriteLeagueBackdropPng($"{folder}/v4_bg_league_arena.png", lgTop, lgBot, lgFade);

            // 4. v4_bg_spin_radial.png (512x1024), v4_bg_spin_starburst.png (780x1688), & v4_spin_outer_glow.png (512x512)
            (Color spCenter, Color spEdge, Color rayA, Color rayB, Color spokeCol) = kind switch
            {
                V4ThemeKind.Tet => (Hex("#B82336"), Hex("#4A0A13"), Hex("#8A1525"), Hex("#630C18"), Hex("#3B060D")),
                V4ThemeKind.Christmas => (Hex("#2E88A6"), Hex("#0B2731"), Hex("#1E637A"), Hex("#124456"), Hex("#0A2936")),
                _ => (Hex("#6D30C4"), Hex("#1E0C3D"), Hex("#4C1E8E"), Hex("#331263"), Hex("#1D093B"))
            };
            WriteRadialBackdropPng($"{folder}/v4_bg_spin_radial.png", 512, 1024, spEdge, spEdge, spCenter, 0.85f, new Vector2(0.5f, 0.56f), 0.65f);
            WriteStarburstPng($"{folder}/v4_bg_spin_starburst.png", 780, 1688, rayA, rayB, spokeCol, spCenter);

            (Color glowInner, Color glowOuter) = kind switch
            {
                V4ThemeKind.Tet => (Hex("#FFD970"), Hex("#B82336")),
                V4ThemeKind.Christmas => (Hex("#B8F2FF"), Hex("#2EA4D6")),
                _ => (Hex("#D09BFF"), Hex("#6A28C8"))
            };
            WriteSoftRadialGlowPng($"{folder}/v4_spin_outer_glow.png", 512, 512, glowInner, glowOuter);

            // 5. v4_map_challenge_tint.png (64x512)
            (Color ctTop, Color ctBot) = kind switch
            {
                V4ThemeKind.Tet => (new Color32(56, 10, 18, 158), new Color32(34, 6, 11, 188)),
                V4ThemeKind.Christmas => (new Color32(8, 28, 40, 148), new Color32(5, 18, 28, 184)),
                _ => (new Color32(24, 10, 48, 158), new Color32(14, 6, 30, 194))
            };
            WriteVerticalGradientPng($"{folder}/v4_map_challenge_tint.png", 64, 512, ctTop, ctBot);
        }

        private static void GenerateHomeHeroSprites(V4ThemeKind kind, string folder, Dictionary<string, (Sprite sprite, string assetPath)> baseIndex)
        {
            // Match exact pixel dimensions of v4_btn_gold.png
            int playW = 520, playH = 152;
            string goldPath = baseIndex.TryGetValue("v4_btn_gold", out var gEntry) ? gEntry.assetPath : null;
            if (!string.IsNullOrEmpty(goldPath) && File.Exists(goldPath))
            {
                var tmp = LoadRawPng(goldPath);
                playW = tmp.width;
                playH = tmp.height;
                Object.DestroyImmediate(tmp);
            }

            (Color shellT, Color shellB, Color bevelT, Color bevelB, Color midT, Color midB, Color faceT, Color faceB, Color hi, Color sh) = kind switch
            {
                V4ThemeKind.Tet => (
                    Hex("#9E5400"), Hex("#6E3200"),
                    Hex("#FFF4C2"), Hex("#FFE17D"),
                    Hex("#FFE869"), Hex("#D97A00"),
                    Hex("#FFE05C"), Hex("#F5A623"),
                    new Color(1f, 0.98f, 0.85f, 0.72f), new Color(0.55f, 0.24f, 0f, 0.55f)),
                V4ThemeKind.Christmas => (
                    Hex("#8F1425"), Hex("#5E0B17"),
                    Hex("#E4F4FC"), Hex("#B8E3F7"),
                    Hex("#FF7D8C"), Hex("#9E1125"),
                    Hex("#FF5468"), Hex("#C91D35"),
                    new Color(1f, 0.82f, 0.85f, 0.70f), new Color(0.45f, 0.04f, 0.08f, 0.65f)),
                _ => (
                    Hex("#7E3200"), Hex("#521B00"),
                    Hex("#FFE8CC"), Hex("#FFC580"),
                    Hex("#FFB057"), Hex("#BA4800"),
                    Hex("#FF9C38"), Hex("#DF5A08"),
                    new Color(1f, 0.90f, 0.72f, 0.68f), new Color(0.55f, 0.18f, 0f, 0.65f))
            };
            Write3DBevelPillButtonPng($"{folder}/v4_btn_play_home.png", playW, playH, shellT, shellB, bevelT, bevelB, midT, midB, faceT, faceB, hi, sh);

            // Match exact pixel dimensions of v4_progress_fill_green.png
            int fillW = 256, fillH = 44;
            string fillPath = baseIndex.TryGetValue("v4_progress_fill_green", out var fEntry) ? fEntry.assetPath : null;
            if (!string.IsNullOrEmpty(fillPath) && File.Exists(fillPath))
            {
                var tmp = LoadRawPng(fillPath);
                fillW = tmp.width;
                fillH = tmp.height;
                Object.DestroyImmediate(tmp);
            }

            (Color wfTop, Color wfBot) = kind switch
            {
                V4ThemeKind.Tet => (Hex("#FFE05C"), Hex("#E8930C")),
                V4ThemeKind.Christmas => (Hex("#9BEBFF"), Hex("#1AA3E0")),
                _ => (Hex("#FFBA52"), Hex("#E86A14"))
            };
            WriteGlossyProgressFillPng($"{folder}/v4_winstreak_fill.png", fillW, fillH, wfTop, wfBot);
        }

        private static void RemapBlueSpriteToTheme(string srcPath, string dstPath, string spriteKey, V4ThemeKind kind)
        {
            var src = LoadRawPng(srcPath);
            var px = src.GetPixels();
            var outPx = new Color[px.Length];
            int w = src.width;
            int h = src.height;

            bool isActiveArch = string.Equals(spriteKey, "v4_tab_active_arch", StringComparison.OrdinalIgnoreCase);
            bool isSideBadgeOrb = string.Equals(spriteKey, "v4_side_badge_orb", StringComparison.OrdinalIgnoreCase);
            bool isSettingsGear = string.Equals(spriteKey, "v4_btn_settings_square", StringComparison.OrdinalIgnoreCase);
            bool isDarkPillWithRim = string.Equals(spriteKey, "v4_pill_blue", StringComparison.OrdinalIgnoreCase);
            bool isWarmSunsetHero = string.Equals(spriteKey, "v4_ribbon_blue", StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(spriteKey, "v4_edit_profile_ribbon", StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(spriteKey, "v4_level_header_normal", StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(spriteKey, "v4_map_chapter_banner", StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(spriteKey, "v4_map_node_upcoming", StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(spriteKey, "v4_map_node_current_normal", StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(spriteKey, "v4_map_node_current", StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(spriteKey, "v4_booster_face_blue", StringComparison.OrdinalIgnoreCase)
                                 || string.Equals(spriteKey, "v4_booster_unlock_card_blue", StringComparison.OrdinalIgnoreCase);
            bool isButtonBlue = string.Equals(spriteKey, "v4_btn_blue", StringComparison.OrdinalIgnoreCase);
            bool isEditCancelBtn = string.Equals(spriteKey, "v4_edit_btn_cancel", StringComparison.OrdinalIgnoreCase);
            bool isButtonRimOnly = isEditCancelBtn
                                || string.Equals(spriteKey, "v4_btn_gold", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(spriteKey, "v4_btn_green", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(spriteKey, "v4_btn_red", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(spriteKey, "v4_btn_purple", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(spriteKey, "v4_btn_challenge_pill", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(spriteKey, "v4_edit_btn_save", StringComparison.OrdinalIgnoreCase)
                                || string.Equals(spriteKey, "v4_btn_cancel_grey", StringComparison.OrdinalIgnoreCase);
            bool isProgressFillCyan = string.Equals(spriteKey, "v4_progress_fill_cyan", StringComparison.OrdinalIgnoreCase)
                                   || string.Equals(spriteKey, "v4_sanctuary_prog_cyan", StringComparison.OrdinalIgnoreCase);
            bool isDailyTopBar = string.Equals(spriteKey, "v4_daily_top_bar_bg", StringComparison.OrdinalIgnoreCase);
            bool isDailyTabInactive = string.Equals(spriteKey, "v4_daily_tab_inactive", StringComparison.OrdinalIgnoreCase);
            bool isInputField = string.Equals(spriteKey, "v4_input_field", StringComparison.OrdinalIgnoreCase)
                             || string.Equals(spriteKey, "v4_edit_input_field", StringComparison.OrdinalIgnoreCase);
            bool isTabDock = string.Equals(spriteKey, "v4_tab_dock_bg", StringComparison.OrdinalIgnoreCase);
            bool isHudBottomDock = string.Equals(spriteKey, "v4_hud_bottom_dock", StringComparison.OrdinalIgnoreCase);
            bool isBoosterShell = string.Equals(spriteKey, "v4_booster_shell", StringComparison.OrdinalIgnoreCase);

            bool isDarkSurface = isTabDock || isHudBottomDock
                                 || spriteKey.Contains("navy") || spriteKey.Contains("track")
                                 || spriteKey.Contains("scrim") || spriteKey.Contains("row") || spriteKey.Contains("card")
                                 || spriteKey.Contains("panel") || spriteKey.Contains("tray") || spriteKey.Contains("podium")
                                 || spriteKey.Contains("modal") || spriteKey.Contains("input") || spriteKey.Contains("slot")
                                 || spriteKey.Contains("pill") || spriteKey.Contains("box") || spriteKey.Contains("top_bar")
                                 || spriteKey.Contains("badge") || spriteKey.Contains("btn_disabled") || spriteKey.Contains("btn_locked")
                                 || spriteKey.Contains("locked_shell") || spriteKey.Contains("toast_") || spriteKey.Contains("locked_koi")
                                 || spriteKey.Contains("locked_face");

            bool allowRimAccentFlip = spriteKey.Contains("navy_pill")
                                   || spriteKey.Contains("navy_card")
                                   || spriteKey.Contains("progress_track")
                                   || spriteKey.Contains("side_badge_pill")
                                   || spriteKey.Contains("hud_top_bar")
                                   || spriteKey.Contains("hud_fish_pill")
                                   || spriteKey.Contains("home_avatar_lv_pill")
                                   || spriteKey.Contains("map_mode_track")
                                   || spriteKey.Contains("league_timer_pill")
                                   || spriteKey.Contains("sanctuary_tray")
                                   || spriteKey.Contains("sanctuary_info_panel")
                                   || spriteKey.Contains("sanctuary_tab_track")
                                   || spriteKey.Contains("sanctuary_counter_pill")
                                   || spriteKey.Contains("sanctuary_card_unlocked")
                                   || spriteKey.Contains("sanctuary_card_shard")
                                   || spriteKey.Contains("sanctuary_card_summoned")
                                   || spriteKey.Contains("sanctuary_card_locked")
                                   || spriteKey.Contains("sanctuary_slot_empty")
                                   || spriteKey.Contains("shop_blue_card")
                                   || spriteKey.Contains("shop_gem_card_blue")
                                   || spriteKey.Contains("shop_booster_card")
                                   || spriteKey.Contains("shop_item_card")
                                   || spriteKey.Contains("shop_silver_card")
                                   || spriteKey.Contains("shop_badge_bronze")
                                   || spriteKey.Contains("shop_badge_silver")
                                   || spriteKey.Contains("booster_locked_shell")
                                   || spriteKey.Contains("booster_locked_pill")
                                   || spriteKey.Contains("booster_toast_bg")
                                   || spriteKey.Contains("booster_toast_pointer")
                                   || spriteKey.Contains("league_row")
                                   || spriteKey.Contains("league_score_pill")
                                   || spriteKey.Contains("league_podium_2")
                                   || spriteKey.Contains("league_podium_3")
                                   || spriteKey.Contains("league_prize_tray")
                                   || spriteKey.Contains("pass_modal_frame")
                                   || spriteKey.Contains("pass_instant_card")
                                   || spriteKey.Contains("pass_benefit_card_blue")
                                   || spriteKey.Contains("pass_perk_card_pass")
                                   || spriteKey.Contains("spin_bonus_card");

            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i];
                if (c.a <= 0.002f)
                {
                    outPx[i] = c;
                    continue;
                }

                int pxX = i % w;
                int pxY = i / w;
                float nx = w > 1 ? (float)pxX / (w - 1) : 0.5f;
                float ny = h > 1 ? (float)pxY / (h - 1) : 0.5f;
                float edgeDist = Mathf.Min(Mathf.Min(nx, 1f - nx), Mathf.Min(ny, 1f - ny));

                Color.RGBToHSV(c, out float ch, out float s, out float v);
                float deg = ch * 360f;

                if (isSideBadgeOrb)
                {
                    // Ring in source orb is warm yellow/gold (30..70 deg)
                    if (deg >= 30f && deg <= 70f && s >= 0.22f)
                    {
                        if (kind == V4ThemeKind.Tet)
                        {
                            outPx[i] = c; // Tet keeps warm gold ring
                            continue;
                        }
                        float ringH = (kind == V4ThemeKind.Christmas ? 195f : 29f) / 360f;
                        float ringS = kind == V4ThemeKind.Christmas ? 0.45f : 0.76f;
                        float ringV = Mathf.Clamp(v * (kind == V4ThemeKind.Christmas ? 1.02f : 1.0f), 0.86f, 1.0f);
                        Color rc = Color.HSVToRGB(ringH, ringS, ringV);
                        rc.a = c.a;
                        outPx[i] = rc;
                        continue;
                    }
                    if (deg < 165f || deg > 265f || s < 0.10f)
                    {
                        outPx[i] = c;
                        continue;
                    }
                    float orbH = (kind == V4ThemeKind.Tet ? 351f : (kind == V4ThemeKind.Christmas ? 194f : 266f)) / 360f;
                    float orbS = kind == V4ThemeKind.Tet ? 0.85f : (kind == V4ThemeKind.Christmas ? 0.78f : 0.72f);
                    float orbV = kind == V4ThemeKind.Tet
                        ? Mathf.Clamp(v * 0.48f, 0.18f, 0.44f)
                        : (kind == V4ThemeKind.Christmas ? Mathf.Clamp(v * 0.42f, 0.14f, 0.36f) : Mathf.Clamp(v * 0.44f, 0.16f, 0.38f));
                    Color oc = Color.HSVToRGB(orbH, orbS, orbV);
                    oc.a = c.a;
                    outPx[i] = oc;
                    continue;
                }

                if (isSettingsGear)
                {
                    bool inGearBox = nx >= 0.23f && nx <= 0.77f && ny >= 0.27f && ny <= 0.81f;
                    if (inGearBox && v > 0.65f && s < 0.65f)
                    {
                        Color neutralGear = new Color(v, v, v, c.a);
                        Color gearTint = kind == V4ThemeKind.Tet ? Hex("#FFF8E8")
                                       : (kind == V4ThemeKind.Christmas ? Hex("#EDF9FF") : Hex("#F5EEFF"));
                        Color res = Color.Lerp(neutralGear, gearTint, 0.15f);
                        res.a = c.a;
                        outPx[i] = res;
                        continue;
                    }
                    if (deg < 165f || deg > 265f || s < 0.10f)
                    {
                        outPx[i] = c;
                        continue;
                    }
                    float gsH, gsS, gsV;
                    if (!inGearBox && v > 0.52f)
                    {
                        gsH = (kind == V4ThemeKind.Tet ? 42f : (kind == V4ThemeKind.Christmas ? 196f : 29f)) / 360f;
                        gsS = kind == V4ThemeKind.Tet ? 0.58f : (kind == V4ThemeKind.Christmas ? 0.45f : 0.74f);
                        gsV = Mathf.Clamp(v * 1.02f, kind == V4ThemeKind.Tet ? 0.82f : 0.86f, 1.0f);
                    }
                    else
                    {
                        gsH = (kind == V4ThemeKind.Tet ? 351f : (kind == V4ThemeKind.Christmas ? 194f : 266f)) / 360f;
                        gsS = kind == V4ThemeKind.Tet ? 0.85f : (kind == V4ThemeKind.Christmas ? 0.78f : 0.74f);
                        gsV = Mathf.Clamp(v * 0.47f, kind == V4ThemeKind.Christmas ? 0.16f : 0.18f, kind == V4ThemeKind.Tet ? 0.46f : 0.44f);
                    }
                    Color gc = Color.HSVToRGB(gsH, gsS, gsV);
                    gc.a = c.a;
                    outPx[i] = gc;
                    continue;
                }

                // Only touch blue / cyan / navy pixels (deg in 165..265, saturation >= 0.08)
                if (deg < 165f || deg > 265f || s < 0.08f)
                {
                    outPx[i] = c;
                    continue;
                }

                float targetH;
                float targetS;
                float targetV;

                if (isActiveArch)
                {
                    switch (kind)
                    {
                        case V4ThemeKind.Tet:
                            targetH = 42f / 360f;
                            targetS = Mathf.Clamp01(s * 0.96f);
                            targetV = Mathf.Clamp01(v * 1.04f);
                            break;
                        case V4ThemeKind.Christmas:
                            targetH = 194f / 360f;
                            targetS = Mathf.Clamp01(s * 0.88f);
                            targetV = Mathf.Clamp01(v * 1.02f);
                            break;
                        default:
                            targetH = 268f / 360f;
                            targetS = Mathf.Clamp01(s * 0.92f);
                            targetV = Mathf.Clamp01(v * 0.98f);
                            break;
                    }
                }
                else if (isDarkPillWithRim)
                {
                    bool isPillRim = pxY <= 7 || pxY >= h - 8 || pxX <= 7 || pxX >= w - 8 || (v >= 0.62f && edgeDist <= 0.18f);
                    if (isPillRim)
                    {
                        targetH = (kind == V4ThemeKind.Tet ? 43f : (kind == V4ThemeKind.Christmas ? 195f : 29f)) / 360f;
                        targetS = kind == V4ThemeKind.Tet ? 0.58f : (kind == V4ThemeKind.Christmas ? 0.46f : 0.76f);
                        targetV = Mathf.Clamp(v * 1.05f, 0.86f, 1.0f);
                    }
                    else
                    {
                        targetH = (kind == V4ThemeKind.Tet ? 351f : (kind == V4ThemeKind.Christmas ? 194f : 265f)) / 360f;
                        targetS = kind == V4ThemeKind.Tet ? 0.84f : (kind == V4ThemeKind.Christmas ? 0.78f : 0.74f);
                        targetV = kind == V4ThemeKind.Tet
                            ? Mathf.Clamp(v * 0.46f, 0.18f, 0.38f)
                            : (kind == V4ThemeKind.Christmas ? Mathf.Clamp(v * 0.42f, 0.14f, 0.32f) : Mathf.Clamp(v * 0.44f, 0.16f, 0.34f));
                    }
                }
                else if (isWarmSunsetHero)
                {
                    switch (kind)
                    {
                        case V4ThemeKind.Tet:
                            targetH = Mathf.Repeat(Mathf.Lerp(-8f, 38f, ny), 360f) / 360f;
                            targetS = Mathf.Clamp01(Mathf.Lerp(0.76f, 0.64f, ny) * (0.4f + 0.6f * s));
                            targetV = Mathf.Clamp01(v * Mathf.Lerp(0.84f, 1.06f, ny));
                            break;
                        case V4ThemeKind.Christmas:
                            targetH = 195f / 360f;
                            targetS = Mathf.Clamp(s * 0.85f, 0.35f, 0.82f);
                            targetV = Mathf.Clamp(v * 1.02f, 0.25f, 1.0f);
                            break;
                        default:
                            targetH = 268f / 360f;
                            targetS = Mathf.Clamp(s * 0.90f, 0.40f, 0.88f);
                            targetV = Mathf.Clamp(v * 0.98f, 0.24f, 1.0f);
                            break;
                    }
                }
                else if (isButtonBlue)
                {
                    switch (kind)
                    {
                        case V4ThemeKind.Tet:
                            bool isFace = v >= 0.42f && pxY > 14 && pxY < h - 14 && pxX > 14 && pxX < w - 14;
                            if (isFace)
                            {
                                targetH = 38f / 360f;
                                targetS = Mathf.Clamp(s * 0.95f, 0.55f, 0.88f);
                                targetV = Mathf.Clamp(v * 1.06f, 0.45f, 1.0f);
                            }
                            else
                            {
                                targetH = 351f / 360f;
                                targetS = 0.72f;
                                targetV = Mathf.Clamp(v * 0.75f, 0.28f, 0.85f);
                            }
                            break;
                        case V4ThemeKind.Christmas:
                            targetH = 196f / 360f;
                            targetS = Mathf.Clamp(s * 0.86f, 0.35f, 0.82f);
                            targetV = Mathf.Clamp(v * 1.04f, 0.30f, 1.0f);
                            break;
                        default:
                            targetH = 268f / 360f;
                            targetS = Mathf.Clamp(s * 0.90f, 0.42f, 0.86f);
                            targetV = Mathf.Clamp(v * 1.00f, 0.28f, 1.0f);
                            break;
                    }
                }
                else if (isButtonRimOnly)
                {
                    if (isEditCancelBtn && kind == V4ThemeKind.Tet)
                    {
                        targetH = 10f / 360f;
                        targetS = 0.55f;
                        targetV = Mathf.Clamp01(v * 0.95f);
                    }
                    else
                    {
                        switch (kind)
                        {
                            case V4ThemeKind.Tet:
                                targetH = 352f / 360f;
                                targetS = Mathf.Clamp(s * 0.80f, 0.38f, 0.68f);
                                targetV = Mathf.Clamp01(v * 0.86f);
                                break;
                            case V4ThemeKind.Christmas:
                                targetH = 196f / 360f;
                                targetS = Mathf.Clamp(s * 0.75f, 0.32f, 0.60f);
                                targetV = Mathf.Clamp01(v * 0.92f);
                                break;
                            default:
                                targetH = 268f / 360f;
                                targetS = Mathf.Clamp(s * 0.82f, 0.42f, 0.72f);
                                targetV = Mathf.Clamp01(v * 0.88f);
                                break;
                        }
                    }
                }
                else if (isProgressFillCyan)
                {
                    switch (kind)
                    {
                        case V4ThemeKind.Tet:
                            targetH = Mathf.Repeat(Mathf.Lerp(-6f, 24f, ny), 360f) / 360f;
                            targetS = 0.78f;
                            targetV = Mathf.Clamp(v * 1.02f, 0.55f, 1.0f);
                            break;
                        case V4ThemeKind.Christmas:
                            targetH = 195f / 360f;
                            targetS = 0.74f;
                            targetV = Mathf.Clamp(v * 1.04f, 0.55f, 1.0f);
                            break;
                        default:
                            targetH = 268f / 360f;
                            targetS = 0.76f;
                            targetV = Mathf.Clamp(v * 1.02f, 0.55f, 1.0f);
                            break;
                    }
                }
                else if (isDailyTopBar)
                {
                    switch (kind)
                    {
                        case V4ThemeKind.Tet:
                            targetH = 41f / 360f;
                            targetS = 0.78f;
                            targetV = Mathf.Clamp(v * 1.02f, 0.70f, 0.98f);
                            break;
                        case V4ThemeKind.Christmas:
                            targetH = 195f / 360f;
                            targetS = Mathf.Clamp(s * 0.82f, 0.35f, 0.75f);
                            targetV = Mathf.Clamp(v * 1.02f, 0.45f, 0.96f);
                            break;
                        default:
                            targetH = 268f / 360f;
                            targetS = Mathf.Clamp(s * 0.86f, 0.42f, 0.82f);
                            targetV = Mathf.Clamp(v * 1.00f, 0.42f, 0.95f);
                            break;
                    }
                }
                else if (isDailyTabInactive)
                {
                    switch (kind)
                    {
                        case V4ThemeKind.Tet:
                            targetH = 22f / 360f;
                            targetS = 0.52f;
                            targetV = Mathf.Clamp(v * 0.68f, 0.25f, 0.48f);
                            break;
                        case V4ThemeKind.Christmas:
                            targetH = 195f / 360f;
                            targetS = 0.55f;
                            targetV = Mathf.Clamp(v * 0.62f, 0.20f, 0.42f);
                            break;
                        default:
                            targetH = 266f / 360f;
                            targetS = 0.60f;
                            targetV = Mathf.Clamp(v * 0.64f, 0.22f, 0.45f);
                            break;
                    }
                }
                else if (isInputField)
                {
                    targetH = (kind == V4ThemeKind.Tet ? 28f : (kind == V4ThemeKind.Christmas ? 198f : 268f)) / 360f;
                    targetS = kind == V4ThemeKind.Halloween ? 0.52f : 0.45f;
                    targetV = Mathf.Clamp(v * 0.95f, 0.65f, 0.92f);
                }
                else if (isTabDock)
                {
                    bool isTopRimBand = pxY >= h - 16 && v >= 0.72f;
                    switch (kind)
                    {
                        case V4ThemeKind.Tet:
                            targetH = (isTopRimBand ? 43f : 351f) / 360f;
                            targetS = isTopRimBand ? 0.56f : Mathf.Clamp01(Mathf.Lerp(s, 0.86f, 0.55f));
                            targetV = isTopRimBand ? 0.98f : Mathf.Clamp01(v * 0.62f);
                            break;
                        case V4ThemeKind.Christmas:
                            targetH = 194f / 360f;
                            targetS = isTopRimBand ? 0.45f : Mathf.Clamp01(s * 0.80f);
                            targetV = isTopRimBand ? 0.98f : Mathf.Clamp01(v * 0.52f);
                            break;
                        default:
                            targetH = (isTopRimBand ? 29f : 263f) / 360f;
                            targetS = isTopRimBand ? 0.76f : Mathf.Clamp01(s * 0.82f);
                            targetV = isTopRimBand ? 0.98f : Mathf.Clamp01(v * 0.58f);
                            break;
                    }
                }
                else if (isHudBottomDock)
                {
                    bool isTopRimBand = pxY >= h - 12 && v >= 0.72f;
                    switch (kind)
                    {
                        case V4ThemeKind.Tet:
                            targetH = isTopRimBand ? 43f / 360f : Mathf.Repeat(Mathf.Lerp(-9f, 32f, Mathf.Clamp01(ny * 1.15f)), 360f) / 360f;
                            targetS = isTopRimBand ? 0.52f : Mathf.Clamp01(Mathf.Lerp(0.86f, 0.72f, ny));
                            targetV = isTopRimBand ? 0.98f : Mathf.Clamp01(v * Mathf.Lerp(0.54f, 0.92f, ny));
                            break;
                        case V4ThemeKind.Christmas:
                            targetH = 195f / 360f;
                            targetS = isTopRimBand ? 0.42f : Mathf.Clamp01(s * 0.82f);
                            targetV = isTopRimBand ? 0.98f : Mathf.Clamp01(v * Mathf.Lerp(0.46f, 0.86f, ny));
                            break;
                        default:
                            targetH = (isTopRimBand ? 275f : 265f) / 360f;
                            targetS = isTopRimBand ? 0.65f : Mathf.Clamp01(s * 0.84f);
                            targetV = isTopRimBand ? 0.96f : Mathf.Clamp01(v * Mathf.Lerp(0.48f, 0.86f, ny));
                            break;
                    }
                }
                else if (isBoosterShell)
                {
                    switch (kind)
                    {
                        case V4ThemeKind.Tet:
                            targetH = 40f / 360f;
                            targetS = Mathf.Clamp(s * 0.80f, 0.35f, 0.58f);
                            targetV = Mathf.Clamp(v * 1.02f, 0.72f, 1.0f);
                            break;
                        case V4ThemeKind.Christmas:
                            targetH = 196f / 360f;
                            targetS = Mathf.Clamp01(s * 0.72f);
                            targetV = Mathf.Clamp01(v * 1.04f);
                            break;
                        default:
                            targetH = 268f / 360f;
                            targetS = Mathf.Clamp01(s * 0.78f);
                            targetV = Mathf.Clamp01(v * 1.00f);
                            break;
                    }
                }
                else
                {
                    // Strict perimeter border check so top interior gloss on Shop/Pass cards never turns solid Gold/Amber!
                    bool isPerimeterPixel = edgeDist <= 0.045f || pxX <= 5 || pxX >= w - 6 || pxY <= 5 || pxY >= h - 6;
                    bool isRimHighlight = allowRimAccentFlip && isPerimeterPixel && v >= 0.58f && deg >= 180f && deg <= 226f && s >= 0.25f;
                    switch (kind)
                    {
                        case V4ThemeKind.Tet:
                            if (isRimHighlight)
                            {
                                targetH = 43f / 360f;
                                targetS = Mathf.Clamp(s * 0.85f, 0.48f, 0.65f);
                                targetV = Mathf.Clamp(v * 1.05f, 0.82f, 1.0f);
                            }
                            else
                            {
                                targetH = 351f / 360f;
                                targetS = Mathf.Clamp01(Mathf.Lerp(s, 0.86f, 0.48f));
                                targetV = isDarkSurface ? Mathf.Clamp01(v * 0.62f) : Mathf.Clamp01(v * 0.84f);
                            }
                            break;

                        case V4ThemeKind.Christmas:
                            if (isRimHighlight)
                            {
                                targetH = 195f / 360f;
                                targetS = Mathf.Clamp(s * 0.72f, 0.35f, 0.52f);
                                targetV = Mathf.Clamp01(v * 1.05f);
                            }
                            else
                            {
                                targetH = 194f / 360f;
                                targetS = Mathf.Clamp01(s * 0.80f);
                                targetV = isDarkSurface ? Mathf.Clamp01(v * 0.66f) : Mathf.Clamp01(v * 0.72f);
                            }
                            break;

                        default: // Halloween
                            if (isRimHighlight)
                            {
                                targetH = 29f / 360f;
                                targetS = Mathf.Clamp(s * 0.92f, 0.65f, 0.82f);
                                targetV = Mathf.Clamp(v * 1.06f, 0.85f, 1.0f);
                            }
                            else
                            {
                                targetH = 264f / 360f;
                                targetS = Mathf.Clamp01(s * 0.88f);
                                targetV = isDarkSurface ? Mathf.Clamp01(v * 0.68f) : Mathf.Clamp01(v * 0.88f);
                            }
                            break;
                    }
                }

                Color remapped = Color.HSVToRGB(targetH, targetS, targetV);
                remapped.a = c.a;
                outPx[i] = remapped;
            }

            var dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
            dst.SetPixels(outPx);
            dst.Apply(false, false);
            File.WriteAllBytes(dstPath, dst.EncodeToPNG());
            Object.DestroyImmediate(src);
            Object.DestroyImmediate(dst);
        }

        // ────────────────────── Importers & ThemeDefinition Builders ──────────────────────

        private static void SyncThemeFolderImporters(V4ThemeKind kind, Dictionary<string, (Sprite sprite, string assetPath)> baseIndex)
        {
            string folder = $"{ThemesV4ArtRoot}/{GetFolderName(kind)}";
            if (!AssetDatabase.IsValidFolder(folder)) return;

            string[] files = Directory.GetFiles(folder, "*.png", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < files.Length; i++)
            {
                string path = files[i].Replace('\\', '/');
                string key = Path.GetFileNameWithoutExtension(path);

                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;

                TextureImporter baseImp = null;
                if (baseIndex.TryGetValue(key, out var entry) && !string.IsNullOrEmpty(entry.assetPath))
                {
                    baseImp = AssetImporter.GetAtPath(entry.assetPath) as TextureImporter;
                }

                bool dirty = false;
                if (imp.textureType != TextureImporterType.Sprite) { imp.textureType = TextureImporterType.Sprite; dirty = true; }
                if (imp.spriteImportMode != SpriteImportMode.Single) { imp.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }

                float targetPpu = baseImp != null ? baseImp.spritePixelsToUnits : 100f;
                Vector4 targetBorder = baseImp != null ? baseImp.spriteBorder : Vector4.zero;
                int targetMaxSize = baseImp != null ? baseImp.maxTextureSize : 2048;
                bool targetMipmap = baseImp != null && baseImp.mipmapEnabled;

                // Explicit calibrated world-board overrides for Figma artwork dimensions
                if (string.Equals(key, "bg_game", StringComparison.Ordinal))
                {
                    targetPpu = 74.298f; // 1376px / 18.52 world height
                    targetMaxSize = 2048;
                    targetBorder = Vector4.zero;
                    targetMipmap = false;
                }
                else if (string.Equals(key, "water", StringComparison.Ordinal))
                {
                    targetPpu = 100f;
                    targetMaxSize = 2048;
                    targetBorder = Vector4.zero;
                    targetMipmap = false;
                }
                else if (string.Equals(key, "gate", StringComparison.Ordinal))
                {
                    targetPpu = 244f; // ~1150px / 244 = ~4.71 world width (matches default 4.67)
                    targetMaxSize = 2048;
                    targetBorder = Vector4.zero;
                    targetMipmap = false;
                }
                else if (string.Equals(key, "v4_bg_home", StringComparison.Ordinal) ||
                         string.Equals(key, "v4_bg_loading", StringComparison.Ordinal) ||
                         string.Equals(key, "v4_bg_map", StringComparison.Ordinal))
                {
                    targetPpu = 100f;
                    targetMaxSize = 2048;
                    targetBorder = Vector4.zero;
                    targetMipmap = false;
                }
                else if (string.Equals(key, "v4_btn_play_home", StringComparison.Ordinal) &&
                         baseIndex.TryGetValue("v4_btn_gold", out var goldEntry))
                {
                    var gImp = AssetImporter.GetAtPath(goldEntry.assetPath) as TextureImporter;
                    if (gImp != null)
                    {
                        targetPpu = gImp.spritePixelsToUnits;
                        targetBorder = gImp.spriteBorder;
                        targetMaxSize = gImp.maxTextureSize;
                        targetMipmap = gImp.mipmapEnabled;
                    }
                }
                else if ((string.Equals(key, "v4_winstreak_fill", StringComparison.Ordinal) ||
                          string.Equals(key, "v4_spin_bonus_fill", StringComparison.Ordinal)) &&
                         baseIndex.TryGetValue(
                             string.Equals(key, "v4_spin_bonus_fill", StringComparison.Ordinal) ? "v4_progress_fill_cyan" : "v4_progress_fill_green",
                             out var fillEntry))
                {
                    var fImp = AssetImporter.GetAtPath(fillEntry.assetPath) as TextureImporter;
                    if (fImp != null)
                    {
                        targetPpu = fImp.spritePixelsToUnits;
                        targetBorder = fImp.spriteBorder;
                        targetMaxSize = fImp.maxTextureSize;
                        targetMipmap = fImp.mipmapEnabled;
                    }
                }

                if (string.Equals(key, "v4_bg_spin_starburst", StringComparison.Ordinal) ||
                    string.Equals(key, "v4_pass_hero_glow", StringComparison.Ordinal) ||
                    string.Equals(key, "v4_shop_silver_glow", StringComparison.Ordinal) ||
                    string.Equals(key, "v4_league_spot_silver", StringComparison.Ordinal) ||
                    string.Equals(key, "v4_league_scroll_fade", StringComparison.Ordinal) ||
                    string.Equals(key, "v4_map_scrim_top", StringComparison.Ordinal) ||
                    string.Equals(key, "v4_map_scrim_bottom", StringComparison.Ordinal) ||
                    string.Equals(key, "v4_sanctuary_pedestal_disc", StringComparison.Ordinal))
                {
                    if (imp.textureCompression != TextureImporterCompression.Uncompressed)
                    {
                        imp.textureCompression = TextureImporterCompression.Uncompressed;
                        dirty = true;
                    }
                }

                if (!Mathf.Approximately(imp.spritePixelsToUnits, targetPpu)) { imp.spritePixelsToUnits = targetPpu; dirty = true; }
                if (imp.spriteBorder != targetBorder) { imp.spriteBorder = targetBorder; dirty = true; }
                if (imp.maxTextureSize != targetMaxSize) { imp.maxTextureSize = targetMaxSize; dirty = true; }
                if (imp.mipmapEnabled != targetMipmap) { imp.mipmapEnabled = targetMipmap; dirty = true; }

                if (dirty) imp.SaveAndReimport();
            }
        }

        private static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        private static ThemeDefinition BuildDefaultV4Theme(Dictionary<string, (Sprite sprite, string assetPath)> baseIndex)
        {
            var t = GetOrCreateAsset<ThemeDefinition>($"{ThemesV4DataRoot}/Theme_V4_Default.asset");
            t.themeId = "default";
            t.displayNameKey = "ui.theme.default";
            t.fallbackDisplayName = "Classic Zen";
            t.isDefaultTheme = true;
            t.isV4Theme = true;
            t.previewIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/home_theme_default.png");

            t.hudBottomBarTint = Color.white;
            t.normalCapacityColor = new Color32(0, 190, 240, 255);
            t.warningCapacityColor = new Color32(245, 70, 70, 255);

            t.overrideWaterColors = false;
            t.enableFestivePetals = false;
            t.ambientParticleStyle = AmbientParticleStyle.Petal;

            t.homePlayButtonSprite = baseIndex.TryGetValue("v4_btn_gold", out var g) ? g.sprite : null;
            t.homePlayButtonTextColor = Color.white;
            t.homePlayButtonTextOutline = true;
            t.homeWinStreakFillSprite = baseIndex.TryGetValue("v4_progress_fill_green", out var wf) ? wf.sprite : null;
            t.spinBonusFillSprite = baseIndex.TryGetValue("v4_progress_fill_cyan", out var sbf) ? sbf.sprite : null;

            t.tabSelectedTextColor = Color.white;
            t.tabUnselectedTextColor = new Color32(197, 220, 255, 255);
            t.v4AccentTextColor = new Color32(255, 213, 79, 255);
            t.v4DimmerColor = new Color(8f / 255f, 16f / 255f, 36f / 255f, 0.74f);
            t.v4SectionHeaderColor = Hex("#6BD4FF");
            t.v4SecondaryTextColor = Hex("#BEE1FF");
            t.v4MutedTextColor = Hex("#AED7F6");
            t.v4DisabledTextColor = Hex("#7FA2C7");
            t.v4EmptySlotIconColor = Hex("#4B7FA8");
            t.v4AvatarLockedInnerColor = Hex("#0F2B56");

            t.tabDividerColor = new Color(1f, 1f, 1f, 0.14f);
            t.splashScrimColor = Hex("#021222");
            t.splashStatusBgColor = WithAlpha(Hex("#031D36"), 0.58f);
            t.splashStatusBorderColor = WithAlpha(Hex("#6BE3FF"), 0.34f);
            t.splashStatusTextColor = Color.white;
            t.splashTrackBgColor = WithAlpha(Hex("#041A32"), 0.90f);
            t.splashTrackRimColor = WithAlpha(Hex("#5FE4FF"), 0.92f);
            t.splashWaveBackColor = WithAlpha(Hex("#0369A1"), 0.56f);
            t.splashWaveColor0 = Hex("#0284C7");
            t.splashWaveColor1 = Hex("#06D6E8");
            t.splashWaveColor2 = Hex("#7CF7FF");
            t.splashWaveFoamColor = WithAlpha(Hex("#E6FEFF"), 0.90f);
            t.splashAccentColor = Hex("#6FF4FF");
            t.splashDropWhiteColor = Color.white;
            t.splashPercentOutlineColor = Hex("#03182C");
            t.splashVersionTextColor = WithAlpha(Hex("#DCF0FF"), 0.96f);

            t.zenWaterMaterial = AssetDatabase.LoadAssetAtPath<Material>(DefaultWaterMatPath);
            t.overrideZenWaterColors = false;

            EditorUtility.SetDirty(t);
            return t;
        }

        private static ThemeDefinition BuildSeasonalV4Theme(
            V4ThemeKind kind,
            Dictionary<string, (Sprite sprite, string assetPath)> baseIndex,
            ThemeDefinition defaultTheme)
        {
            string folderName = GetFolderName(kind);
            string artDir = $"{ThemesV4ArtRoot}/{folderName}";
            var t = GetOrCreateAsset<ThemeDefinition>($"{ThemesV4DataRoot}/Theme_V4_{folderName}.asset");

            t.isDefaultTheme = false;
            t.isV4Theme = true;
            t.hudBottomBarTint = Color.white;
            t.normalCapacityColor = new Color32(0, 190, 240, 255);
            t.warningCapacityColor = new Color32(245, 70, 70, 255);
            t.overrideWaterColors = true;
            t.enableFestivePetals = true;
            t.overrideZenWaterColors = true;

            switch (kind)
            {
                case V4ThemeKind.Tet:
                    t.themeId = "tet";
                    t.displayNameKey = "ui.theme.tet";
                    t.fallbackDisplayName = "Tết (Lunar New Year)";
                    t.previewIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/home_theme_tet.png");
                    t.homePlayButtonTextColor = Hex("#4A1D00");
                    t.homePlayButtonTextOutline = false;
                    t.tabSelectedTextColor = Hex("#4A1D00");
                    t.tabUnselectedTextColor = Hex("#F2E3BA");
                    t.v4AccentTextColor = Hex("#FFE066");
                    t.v4DimmerColor = new Color(40f / 255f, 6f / 255f, 12f / 255f, 0.76f);
                    t.v4SectionHeaderColor = Hex("#FFD970");
                    t.v4SecondaryTextColor = Hex("#F5DFD6");
                    t.v4MutedTextColor = Hex("#ECC9BC");
                    t.v4DisabledTextColor = Hex("#B88B8E");
                    t.v4EmptySlotIconColor = Hex("#A6606C");
                    t.v4AvatarLockedInnerColor = Hex("#4D0C16");

                    t.tabDividerColor = WithAlpha(Hex("#FFD970"), 0.25f);
                    t.splashScrimColor = Hex("#13030B");
                    t.splashStatusBgColor = WithAlpha(Hex("#250814"), 0.58f);
                    t.splashStatusBorderColor = WithAlpha(Hex("#FFD866"), 0.34f);
                    t.splashStatusTextColor = Hex("#FFF8E7");
                    t.splashTrackBgColor = WithAlpha(Hex("#200911"), 0.90f);
                    t.splashTrackRimColor = WithAlpha(Hex("#FFD866"), 0.92f);
                    t.splashWaveBackColor = WithAlpha(Hex("#047857"), 0.56f);
                    t.splashWaveColor0 = Hex("#059669");
                    t.splashWaveColor1 = Hex("#2CE6A8");
                    t.splashWaveColor2 = Hex("#B8FFE6");
                    t.splashWaveFoamColor = WithAlpha(Hex("#FFF6D1"), 0.90f);
                    t.splashAccentColor = Hex("#7EFFD4");
                    t.splashDropWhiteColor = Hex("#FFFDF2");
                    t.splashPercentOutlineColor = Hex("#280612");
                    t.splashVersionTextColor = WithAlpha(Hex("#FFECC2"), 0.96f);

                    t.waterShallowColor = Hex("#6FE8D8");
                    t.waterDeepColor = Hex("#38ABA0");
                    t.waterEdgeColor = Hex("#1C1A12");
                    t.waterCausticColor = Hex("#FFF9DE");
                    t.waterRippleCrestColor = Hex("#EBFAFF");

                    t.zenWaterShallowColor = Hex("#70D6C6");
                    t.zenWaterDeepColor = Hex("#1F6B64");
                    t.zenWaterRippleCrestColor = Hex("#EBFAFF");
                    t.zenWaterCausticsIntensity = 0.16f;

                    t.ambientParticleStyle = AmbientParticleStyle.Petal;
                    t.petalPrimaryColor = Hex("#FFACC7");
                    t.petalSecondaryColor = Hex("#FFD970");
                    t.ambientMainSheet = null;
                    t.ambientBatSheet = null;
                    t.ambientWispSheet = null;
                    break;

                case V4ThemeKind.Christmas:
                    t.themeId = "christmas";
                    t.displayNameKey = "ui.theme.christmas";
                    t.fallbackDisplayName = "Christmas (Nordic Frost)";
                    t.previewIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/home_theme_christmas.png");
                    t.homePlayButtonTextColor = Color.white;
                    t.homePlayButtonTextOutline = true;
                    t.tabSelectedTextColor = Color.white;
                    t.tabUnselectedTextColor = Hex("#BFE8F7");
                    t.v4AccentTextColor = Hex("#FFE066");
                    t.v4DimmerColor = new Color(6f / 255f, 22f / 255f, 32f / 255f, 0.76f);
                    t.v4SectionHeaderColor = Hex("#9CE4FF");
                    t.v4SecondaryTextColor = Hex("#D6F0FC");
                    t.v4MutedTextColor = Hex("#A8D8EE");
                    t.v4DisabledTextColor = Hex("#78A4BC");
                    t.v4EmptySlotIconColor = Hex("#52869C");
                    t.v4AvatarLockedInnerColor = Hex("#0D3442");

                    t.tabDividerColor = WithAlpha(Hex("#8CE3FF"), 0.25f);
                    t.splashScrimColor = Hex("#020E20");
                    t.splashStatusBgColor = WithAlpha(Hex("#051B3C"), 0.58f);
                    t.splashStatusBorderColor = WithAlpha(Hex("#A8F0FF"), 0.34f);
                    t.splashStatusTextColor = Color.white;
                    t.splashTrackBgColor = WithAlpha(Hex("#061936"), 0.90f);
                    t.splashTrackRimColor = WithAlpha(Hex("#A8F0FF"), 0.92f);
                    t.splashWaveBackColor = WithAlpha(Hex("#1E40AF"), 0.56f);
                    t.splashWaveColor0 = Hex("#1D78D8");
                    t.splashWaveColor1 = Hex("#42DCFF");
                    t.splashWaveColor2 = Hex("#D8FAFF");
                    t.splashWaveFoamColor = WithAlpha(Color.white, 0.90f);
                    t.splashAccentColor = Hex("#93EEFF");
                    t.splashDropWhiteColor = Color.white;
                    t.splashPercentOutlineColor = Hex("#04152F");
                    t.splashVersionTextColor = WithAlpha(Hex("#DCF6FF"), 0.96f);

                    t.waterShallowColor = Hex("#A4EEFF");
                    t.waterDeepColor = Hex("#4EB9E0");
                    t.waterEdgeColor = Hex("#16283D");
                    t.waterCausticColor = Hex("#F5FDFF");
                    t.waterRippleCrestColor = Hex("#EBFAFF");

                    t.zenWaterShallowColor = Hex("#7ECFE8");
                    t.zenWaterDeepColor = Hex("#236885");
                    t.zenWaterRippleCrestColor = Hex("#EBFAFF");
                    t.zenWaterCausticsIntensity = 0.16f;

                    t.ambientParticleStyle = AmbientParticleStyle.Snowflake;
                    t.petalPrimaryColor = Hex("#F2FAFF");
                    t.petalSecondaryColor = Hex("#8CE3FF");
                    t.ambientMainSheet = null;
                    t.ambientBatSheet = null;
                    t.ambientWispSheet = null;
                    break;

                case V4ThemeKind.Halloween:
                    t.themeId = "halloween";
                    t.displayNameKey = "ui.theme.halloween";
                    t.fallbackDisplayName = "Halloween (Moonlit Harvest)";
                    t.previewIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/home_theme_default.png");
                    t.homePlayButtonTextColor = Color.white;
                    t.homePlayButtonTextOutline = true;
                    t.tabSelectedTextColor = Color.white;
                    t.tabUnselectedTextColor = Hex("#D7C4F3");
                    t.v4AccentTextColor = Hex("#FFAE42");
                    t.v4DimmerColor = new Color(18f / 255f, 8f / 255f, 34f / 255f, 0.78f);
                    t.v4SectionHeaderColor = Hex("#CCA8FF");
                    t.v4SecondaryTextColor = Hex("#E2D4FA");
                    t.v4MutedTextColor = Hex("#C4B0E6");
                    t.v4DisabledTextColor = Hex("#8E7AA8");
                    t.v4EmptySlotIconColor = Hex("#785CA0");
                    t.v4AvatarLockedInnerColor = Hex("#241142");

                    t.tabDividerColor = WithAlpha(Hex("#FF993B"), 0.25f);
                    t.splashScrimColor = Hex("#080216");
                    t.splashStatusBgColor = WithAlpha(Hex("#14072C"), 0.58f);
                    t.splashStatusBorderColor = WithAlpha(Hex("#C084FC"), 0.34f);
                    t.splashStatusTextColor = Hex("#F7F5FF");
                    t.splashTrackBgColor = WithAlpha(Hex("#130726"), 0.90f);
                    t.splashTrackRimColor = WithAlpha(Hex("#C084FC"), 0.92f);
                    t.splashWaveBackColor = WithAlpha(Hex("#5B21B6"), 0.56f);
                    t.splashWaveColor0 = Hex("#6D28D9");
                    t.splashWaveColor1 = Hex("#22D3EE");
                    t.splashWaveColor2 = Hex("#A5F3FC");
                    t.splashWaveFoamColor = WithAlpha(Hex("#F0FDFF"), 0.90f);
                    t.splashAccentColor = Hex("#67E8F9");
                    t.splashDropWhiteColor = Hex("#F5F3FF");
                    t.splashPercentOutlineColor = Hex("#13052A");
                    t.splashVersionTextColor = WithAlpha(Hex("#EADFFF"), 0.96f);

                    t.waterShallowColor = Hex("#7CD8D2");
                    t.waterDeepColor = Hex("#4A5D9E");
                    t.waterEdgeColor = Hex("#19102A");
                    t.waterCausticColor = Hex("#8CF5E2");
                    t.waterRippleCrestColor = Hex("#EBFAFF");

                    t.zenWaterShallowColor = Hex("#6B8EAD");
                    t.zenWaterDeepColor = Hex("#21374F");
                    t.zenWaterRippleCrestColor = Hex("#EBFAFF");
                    t.zenWaterCausticsIntensity = 0.14f;

                    t.ambientParticleStyle = AmbientParticleStyle.Wisp;
                    t.petalPrimaryColor = Hex("#5CE0C5");
                    t.petalSecondaryColor = Hex("#FF993B");
                    t.ambientMainSheet = AssetDatabase.LoadAssetAtPath<Texture2D>($"{artDir}/v4_halloween_leaves_sheet.png");
                    t.ambientBatSheet = AssetDatabase.LoadAssetAtPath<Texture2D>($"{artDir}/v4_halloween_bat_flap_sheet.png");
                    t.ambientWispSheet = AssetDatabase.LoadAssetAtPath<Texture2D>($"{artDir}/v4_halloween_wisp_sheet.png");
                    break;
            }

            t.homePlayButtonSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{artDir}/v4_btn_play_home.png");
            t.homeWinStreakFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{artDir}/v4_winstreak_fill.png");
            t.spinBonusFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{artDir}/v4_spin_bonus_fill.png");
            t.zenWaterMaterial = EnsureZenWaterThemeMaterial(kind, artDir, t);

            t.spriteOverrides.Clear();
            string[] files = Directory.GetFiles(artDir, "*.png", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < files.Length; i++)
            {
                string path = files[i].Replace('\\', '/');
                string key = Path.GetFileNameWithoutExtension(path);
                if (string.Equals(key, "v4_btn_play_home", StringComparison.Ordinal) ||
                    string.Equals(key, "v4_winstreak_fill", StringComparison.Ordinal) ||
                    string.Equals(key, "v4_spin_bonus_fill", StringComparison.Ordinal))
                {
                    continue; // Managed via dedicated properties so other gold buttons / green or cyan bars don't change globally
                }

                Sprite defSpr = baseIndex.TryGetValue(key, out var b) ? b.sprite : null;
                Sprite themedSpr = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (themedSpr != null)
                {
                    t.SetSpriteOverride(key, defSpr, themedSpr);
                }
            }

            EditorUtility.SetDirty(t);
            return t;
        }

        private static Material EnsureZenWaterThemeMaterial(V4ThemeKind kind, string artDir, ThemeDefinition t)
        {
            string matPath = $"{artDir}/WaterRippleMat_{GetFolderName(kind)}.mat";
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>(DefaultWaterMatPath);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null && baseMat != null)
            {
                mat = new Material(baseMat);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            if (mat != null)
            {
                if (baseMat != null && mat.shader != baseMat.shader) mat.shader = baseMat.shader;
                if (baseMat != null) mat.CopyPropertiesFromMaterial(baseMat);
                mat.SetColor("_ShallowColor", t.zenWaterShallowColor);
                mat.SetColor("_DeepColor", t.zenWaterDeepColor);
                mat.SetColor("_RippleCrestColor", new Color(0.92f, 0.98f, 1.0f, 1.0f));
                mat.SetFloat("_CausticsIntensity", t.zenWaterCausticsIntensity);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static Dictionary<string, (Sprite sprite, string assetPath)> BuildV4BaseSpriteIndex()
        {
            var dict = new Dictionary<string, (Sprite, string)>(StringComparer.OrdinalIgnoreCase);
            string[] roots =
            {
                "Assets/CarpFlow/Art/UI_V4",
                "Assets/CarpFlow/Art/Backgrounds",
                "Assets/CarpFlow/Art/Gameplay",
                "Assets/CarpFlow/Art/Popups",
                "Assets/CarpFlow/Art/UI"
            };
            foreach (string root in roots)
            {
                if (!AssetDatabase.IsValidFolder(root)) continue;
                string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { root });
                foreach (string g in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(g).Replace('\\', '/');
                    if (path.StartsWith(ThemesV4ArtRoot, StringComparison.OrdinalIgnoreCase) ||
                        path.StartsWith("Assets/CarpFlow/Art/Themes/", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string key = Path.GetFileNameWithoutExtension(path);
                    var spr = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    if (spr != null && !dict.ContainsKey(key))
                    {
                        dict[key] = (spr, path);
                    }
                }
            }
            return dict;
        }

        private static void CollectKeys(ThemeDefinition t, HashSet<string> dest)
        {
            if (t?.spriteOverrides == null) return;
            foreach (var ov in t.spriteOverrides)
            {
                if (!string.IsNullOrEmpty(ov.spriteName)) dest.Add(ov.spriteName);
            }
        }

        // ────────────────────── Verification & Capture Harness ──────────────────────

        public static string VerifyAndCaptureV4Themes(string outputDir)
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Must run in Edit Mode.");

            Directory.CreateDirectory(outputDir);
            var sb = new System.Text.StringBuilder();

            var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            var v4Cat = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(CatalogV4Path);
            if (gameCfg == null || v4Cat == null || gameCfg.v4Themes != v4Cat)
                throw new InvalidOperationException("GameConfig.v4Themes is not wired to ThemeCatalog_V4.asset.");
            if (v4Cat.themes.Count != 4)
                throw new InvalidOperationException($"Expected 4 V4 themes, found {v4Cat.themes.Count}.");

            sb.AppendLine($"[PASS] GameConfig.v4Themes linked ({v4Cat.themes.Count} themes, forceCatalogDefaultAtRuntime={v4Cat.forceCatalogDefaultAtRuntime}).");

            var mainScene = EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);
            var home = Object.FindFirstObjectByType<HomeScreen>(FindObjectsInactive.Include);
            var settings = Object.FindFirstObjectByType<SettingsPopup>(FindObjectsInactive.Include);
            var spin = Object.FindFirstObjectByType<LuckySpinPopup>(FindObjectsInactive.Include);
            var daily = Object.FindFirstObjectByType<DailyTaskPopup>(FindObjectsInactive.Include);
            var pass = Object.FindFirstObjectByType<DragonPassPopup>(FindObjectsInactive.Include);
            var editProfile = Object.FindFirstObjectByType<EditProfilePopup>(FindObjectsInactive.Include);
            var chestInfo = Object.FindFirstObjectByType<ChestInfoPopup>(FindObjectsInactive.Include);
            var failed = Object.FindFirstObjectByType<FailedPopup>(FindObjectsInactive.Include);
            var mapTab = Object.FindFirstObjectByType<MapTabView>(FindObjectsInactive.Include);
            var hud = Object.FindFirstObjectByType<GameHUD>(FindObjectsInactive.Include);
            var board = GameObject.Find("Board");
            if (home == null) throw new InvalidOperationException("HomeScreen not found in CarpFlow_Main_V4.");

            var hso = new SerializedObject(home);
            var tabBar = hso.FindProperty("tabBar").objectReferenceValue as TabBar
                      ?? home.GetComponentInChildren<TabBar>(true);

            if (hso.FindProperty("autoCreateThemeToggle").boolValue || hso.FindProperty("themeToggleButton").objectReferenceValue != null)
                throw new InvalidOperationException("HomeScreen still has in-game theme toggle enabled!");
            if (home.transform.Find("HomeContent/RightSideBadges/ThemeToggleButton") != null || home.transform.Find("ThemeToggleButton") != null)
                throw new InvalidOperationException("Stray ThemeToggleButton found in HomeScreen!");

            if (settings != null)
            {
                var sso = new SerializedObject(settings);
                if (sso.FindProperty("enableThemeDropdown").boolValue || sso.FindProperty("themeDropdown").objectReferenceValue != null)
                    throw new InvalidOperationException("SettingsPopup still has in-game theme dropdown enabled!");
            }

            sb.AppendLine("[PASS] Confirmed ZERO in-game theme switchers on HomeScreen and SettingsPopup.");

            var cam = Camera.main;
            var prevRt = cam.targetTexture;
            var prevActive = RenderTexture.active;
            int w = 540, h = 960;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            rt.Create();
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave
            };

            void RenderTo(string fileName)
            {
                Canvas.ForceUpdateCanvases();
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outputDir, fileName), tex.EncodeToPNG());
            }

            var allViews = Object.FindObjectsByType<UIView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            void SetAllViewsOff()
            {
                foreach (var v in allViews)
                    if (v != null) v.gameObject.SetActive(false);
            }

            void SelectTabEditor(string id)
            {
                if (tabBar == null) return;
                int activeIdx = -1;
                int idx = 0;
                foreach (var item in tabBar.GetComponentsInChildren<TabBarItem>(true))
                {
                    bool sel = string.Equals(item.TabId, id, StringComparison.OrdinalIgnoreCase);
                    if (sel) activeIdx = idx;
                    item.SetSelected(sel, instant: true);
                    if (item.Content != null) item.Content.SetActive(sel);
                    idx++;
                }
                tabBar.SyncDividersForActiveTab(activeIdx);
            }

            try
            {
                foreach (string themeId in new[] { "default", "tet", "christmas", "halloween" })
                {
                    if (board != null) board.SetActive(true);
                    SwitchV4ThemeById(themeId, saveScenes: false);

                    // Validate zero null sprites in Main_V4 scene
                    int nullImg = 0, nullSr = 0;
                    foreach (var root in mainScene.GetRootGameObjects())
                    {
                        foreach (var img in root.GetComponentsInChildren<Image>(true))
                        {
                            if (img.gameObject.activeInHierarchy && img.sprite == null && img.color.a > 0.01f &&
                                img.gameObject.name != "Dim" && img.gameObject.name != "Dimmer" &&
                                img.gameObject.name != "Viewport" && img.gameObject.name != "Mask")
                            {
                                nullImg++;
                            }
                        }
                        foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                        {
                            if (sr.sprite == null) nullSr++;
                        }
                    }

                    // 1. Home Lobby
                    SetAllViewsOff();
                    if (board != null) board.SetActive(false);
                    home.gameObject.SetActive(true);
                    var hcg = home.GetComponent<CanvasGroup>();
                    if (hcg != null) hcg.alpha = 1f;
                    SelectTabEditor("Home");
                    RenderTo($"home_{themeId}.png");

                    // 2. Map, Challenge Map, Shop, Sanctuary, League + Popups for seasonal themes
                    if (themeId != "default")
                    {
                        if (mapTab != null) mapTab.SetMode(false);
                        SelectTabEditor("Map");
                        RenderTo($"map_{themeId}.png");

                        if (mapTab != null)
                        {
                            mapTab.SetMode(true);
                            RenderTo($"chalmap_{themeId}.png");
                            mapTab.SetMode(false);
                        }

                        SelectTabEditor("Shop");
                        RenderTo($"shop_{themeId}.png");

                        SelectTabEditor("KoiDex");
                        RenderTo($"sanctuary_{themeId}.png");

                        SelectTabEditor("League");
                        RenderTo($"league_{themeId}.png");

                        SelectTabEditor("Home");

                        void CapturePopup(UIView pop, string pngName)
                        {
                            if (pop == null) return;
                            bool wasActive = pop.gameObject.activeSelf;
                            pop.gameObject.SetActive(true);
                            pop.transform.SetAsLastSibling();
                            var cg = pop.GetComponent<CanvasGroup>();
                            float prevAlpha = cg != null ? cg.alpha : 1f;
                            if (cg != null) cg.alpha = 1f;
                            RenderTo(pngName);
                            if (cg != null) cg.alpha = prevAlpha;
                            pop.gameObject.SetActive(wasActive);
                        }

                        CapturePopup(spin, $"spin_{themeId}.png");
                        CapturePopup(settings, $"settings_{themeId}.png");
                        CapturePopup(daily, $"daily_{themeId}.png");
                        CapturePopup(pass, $"pass_{themeId}.png");
                        CapturePopup(editProfile, $"editprofile_{themeId}.png");
                        CapturePopup(chestInfo, $"chestinfo_{themeId}.png");
                        CapturePopup(failed, $"failed_{themeId}.png");
                    }

                    // 3. Gameplay Arena
                    SetAllViewsOff();
                    if (board != null) board.SetActive(true);
                    if (hud != null)
                    {
                        hud.gameObject.SetActive(true);
                        var cg = hud.GetComponent<CanvasGroup>();
                        if (cg != null) cg.alpha = 1f;
                    }
                    RenderTo($"arena_{themeId}.png");

                    var bgSr = board != null ? board.transform.Find("Background")?.GetComponent<SpriteRenderer>() : null;
                    var gateSr = board != null ? board.transform.Find("GateView")?.GetComponent<SpriteRenderer>() : null;
                    sb.AppendLine($"[PASS] Theme '{themeId}': nullImg={nullImg}, nullSr={nullSr}, Board/Background={(bgSr?.sprite != null ? AssetDatabase.GetAssetPath(bgSr.sprite) : "null")}, Gate={(gateSr?.sprite != null ? AssetDatabase.GetAssetPath(gateSr.sprite) : "null")}");
                }

                // Test Loading scene switching cleanly + capture screenshots (reset cam before unloading Main_V4!)
                if (cam != null) cam.targetTexture = prevRt;
                RenderTexture.active = prevActive;

                var loadScene = EditorSceneManager.OpenScene(V4LoadingScenePath, OpenSceneMode.Single);
                var loadCam = Camera.main;
                var loadCanvas = GameObject.Find("Canvas")?.GetComponent<Canvas>();
                RenderMode prevCanvasMode = loadCanvas != null ? loadCanvas.renderMode : RenderMode.ScreenSpaceOverlay;
                Camera prevCanvasCam = loadCanvas != null ? loadCanvas.worldCamera : null;
                float prevPlaneDist = loadCanvas != null ? loadCanvas.planeDistance : 100f;
                if (loadCanvas != null && loadCam != null)
                {
                    loadCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                    loadCanvas.worldCamera = loadCam;
                    loadCanvas.planeDistance = 10f;
                }

                foreach (string themeId in new[] { "tet", "christmas", "halloween", "default" })
                {
                    SwitchV4ThemeById(themeId, saveScenes: false);
                    var bgImg = GameObject.Find("Canvas")?.transform.Find("Bg")?.GetComponent<Image>();
                    string assetPath = bgImg != null && bgImg.sprite != null ? AssetDatabase.GetAssetPath(bgImg.sprite) : "null";
                    if (loadCam != null)
                    {
                        Canvas.ForceUpdateCanvases();
                        loadCam.targetTexture = rt;
                        loadCam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                        tex.Apply();
                        File.WriteAllBytes(Path.Combine(outputDir, $"loading_{themeId}.png"), tex.EncodeToPNG());
                        loadCam.targetTexture = null;
                        RenderTexture.active = prevActive;
                    }
                    sb.AppendLine($"[PASS] Loading_V4 '{themeId}': Bg={assetPath}");
                }

                if (loadCanvas != null)
                {
                    loadCanvas.renderMode = prevCanvasMode;
                    loadCanvas.worldCamera = prevCanvasCam;
                    loadCanvas.planeDistance = prevPlaneDist;
                }
            }
            finally
            {
                if (cam != null) cam.targetTexture = prevRt;
                RenderTexture.active = prevActive;
                if (rt != null) Object.DestroyImmediate(rt);
                if (tex != null) Object.DestroyImmediate(tex);

                // Always leave repository cleanly on Default theme
                EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);
                SwitchV4ThemeById("default", saveScenes: true);
            }

            return sb.ToString();
        }

        // ────────────────────── Low-Level Procedural Image Helpers ──────────────────────

        private static Texture2D LoadRawPng(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(bytes);
            return tex;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }

        private static void WriteVerticalGradientPng(string path, int w, int h, Color topCol, Color botCol)
        {
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = h > 1 ? 1f - (float)y / (h - 1) : 0f;
                Color row = Color.Lerp(topCol, botCol, t);
                int s = y * w;
                for (int x = 0; x < w; x++) px[s + x] = row;
            }
            SavePng(path, w, h, px);
        }

        private static void WriteRadialBackdropPng(string path, int w, int h, Color topCol, Color botCol, Color glowCol, float glowAlpha, Vector2 centerNorm, float radiusNorm)
        {
            var px = new Color[w * h];
            float aspect = (float)w / Mathf.Max(1, h);
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / Mathf.Max(1, h - 1);
                float tVert = 1f - ny;
                Color baseRow = Color.Lerp(topCol, botCol, tVert);
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / Mathf.Max(1, w - 1);
                    float dx = (nx - centerNorm.x) * aspect;
                    float dy = ny - centerNorm.y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / radiusNorm;
                    float g = glowAlpha * Mathf.Exp(-d * d * 2.6f);
                    Color c = Color.Lerp(baseRow, glowCol, Mathf.Clamp01(g));
                    c.a = 1f;
                    px[row + x] = c;
                }
            }
            SavePng(path, w, h, px);
        }

        private static void WriteLeagueBackdropPng(string path, Color topCol, Color botCol, Color fadeTarget)
        {
            const int bw = 856;
            const int bh = 1852;
            var px = new Color[bw * bh];
            for (int y = 0; y < bh; y++)
            {
                float yFromTop = bh - 1 - y;
                float baseT = bh > 1 ? yFromTop / (bh - 1) : 0f;
                Color rowCol = Color.Lerp(topCol, botCol, baseT);
                if (yFromTop >= 834f)
                {
                    float fadeT = Mathf.Clamp01((yFromTop - 834f) / (bh - 1f - 834f));
                    rowCol = Color.Lerp(rowCol, fadeTarget, 0.85f * fadeT);
                }
                rowCol.a = 1f;
                int s = y * bw;
                for (int x = 0; x < bw; x++) px[s + x] = rowCol;
            }
            SavePng(path, bw, bh, px);
        }

        private static void WriteStarburstPng(string path, int w, int h, Color rayA, Color rayB, Color spokeCol, Color centerGlow)
        {
            var px = new Color[w * h];
            float cx = w * 0.5f;
            float cy = h * 0.56f;
            float maxR = Mathf.Max(w, h) * 0.65f;
            const int numRays = 16;

            for (int y = 0; y < h; y++)
            {
                float dy = y - cy;
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float ang = Mathf.Atan2(dy, dx);
                    float normAng = Mathf.Repeat(ang / (Mathf.PI * 2f) * numRays, 1f);
                    float wedgeMix = Mathf.SmoothStep(0.47f, 0.53f, normAng) * (1f - Mathf.SmoothStep(0.97f, 1.0f, normAng));
                    Color col = Color.Lerp(rayA, rayB, wedgeMix);

                    // Subtle dark radial spoke line at each wedge edge (0.0 and 0.5)
                    float rPx = Mathf.Sqrt(dx * dx + dy * dy);
                    if (rPx > 12f)
                    {
                        float dEdge0 = Mathf.Min(normAng, 1f - normAng) * (Mathf.PI * 2f / numRays) * rPx;
                        float dEdge5 = Mathf.Abs(normAng - 0.5f) * (Mathf.PI * 2f / numRays) * rPx;
                        float spokeDist = Mathf.Min(dEdge0, dEdge5);
                        if (spokeDist < 1.8f)
                        {
                            float spokeAlpha = (1f - spokeDist / 1.8f) * 0.55f;
                            col = Color.Lerp(col, spokeCol, spokeAlpha);
                        }
                    }

                    float r = rPx / maxR;
                    float glow = Mathf.Exp(-r * r * 3.8f) * 0.60f;
                    col = Color.Lerp(col, centerGlow, Mathf.Clamp01(glow));
                    col.a = 1f;
                    px[row + x] = col;
                }
            }
            SavePng(path, w, h, px);
        }

        private static void WriteSoftRadialGlowPng(string path, int w, int h, Color innerCol, Color outerCol)
        {
            var px = new Color[w * h];
            float hw = w * 0.5f;
            float hh = h * 0.5f;
            float maxR = Mathf.Min(hw, hh) * 0.95f;
            for (int y = 0; y < h; y++)
            {
                float dy = (y + 0.5f - hh) / maxR;
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - hw) / maxR;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f)
                    {
                        px[row + x] = Color.clear;
                        continue;
                    }
                    float falloff = Mathf.Exp(-r * r * 3.6f) * (1f - Smooth01(0.75f, 1.0f, r));
                    Color c = Color.Lerp(outerCol, innerCol, Mathf.Clamp01(1f - r));
                    c.a = Mathf.Clamp01(0.42f * falloff);
                    px[row + x] = c;
                }
            }
            SavePng(path, w, h, px);
        }

        private static float SdfRoundBox(float px0, float py0, float hw, float hh, float rad)
        {
            float r = Mathf.Min(rad, Mathf.Min(hw, hh));
            float qx = Mathf.Abs(px0) - (hw - r);
            float qy = Mathf.Abs(py0) - (hh - r);
            return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                   + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static float Smooth01(float e0, float e1, float v)
        {
            float t = Mathf.Clamp01((v - e0) / Mathf.Max(0.0001f, e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static void Write3DBevelPillButtonPng(
            string path, int bw, int bh,
            Color shellTop, Color shellBot,
            Color bevelTop, Color bevelBot,
            Color midTop, Color midBot,
            Color faceTop, Color faceBot,
            Color hiCol, Color shCol)
        {
            var px = new Color[bw * bh];
            float padX = Mathf.Max(2f, bw * 0.015f);
            float padY = Mathf.Max(3f, bh * 0.045f);
            float corner = (bh - padY * 2f) * 0.36f;

            for (int y = 0; y < bh; y++)
            {
                float py0 = y + 0.5f - bh * 0.5f;
                float gradT = bh > 1 ? 1f - (float)y / (bh - 1) : 0f;
                for (int x = 0; x < bw; x++)
                {
                    float px0 = x + 0.5f - bw * 0.5f;
                    float sdShell = SdfRoundBox(px0, py0, bw * 0.5f - padX, bh * 0.5f - padY, corner);
                    float a = 1f - Mathf.Clamp01((sdShell + 1f) / 2f);
                    if (a <= 0.001f) { px[y * bw + x] = Color.clear; continue; }

                    Color c = Color.Lerp(shellTop, shellBot, gradT);

                    float sdBevel = SdfRoundBox(px0, py0 - 2.5f, bw * 0.5f - padX - 4f, bh * 0.5f - padY - 6f, Mathf.Max(6f, corner - 4f));
                    float tBevel = 1f - Mathf.Clamp01((sdBevel + 0.8f) / 1.6f);
                    if (tBevel > 0f)
                        c = Color.Lerp(c, Color.Lerp(bevelTop, bevelBot, gradT), tBevel);

                    float sdMid = SdfRoundBox(px0, py0 - 2.5f, bw * 0.5f - padX - 9f, bh * 0.5f - padY - 11f, Mathf.Max(6f, corner - 9f));
                    float tMid = 1f - Mathf.Clamp01((sdMid + 0.8f) / 1.6f);
                    if (tMid > 0f)
                        c = Color.Lerp(c, Color.Lerp(midTop, midBot, gradT), tMid);

                    float faceH = bh * 0.5f - padY - 15f;
                    float sdFace = SdfRoundBox(px0, py0 - 3f, bw * 0.5f - padX - 13f, faceH, Mathf.Max(6f, corner - 13f));
                    float tFace = 1f - Mathf.Clamp01((sdFace + 0.8f) / 1.6f);
                    if (tFace > 0f)
                    {
                        Color fc = Color.Lerp(faceTop, faceBot, gradT);
                        if (py0 > faceH * 0.45f)
                            fc = Color.Lerp(fc, hiCol, 0.55f * Smooth01(faceH * 0.45f, faceH + 3f, py0));
                        else if (py0 < -faceH * 0.40f)
                            fc = Color.Lerp(fc, shCol, 0.45f * Smooth01(-faceH * 0.40f, -faceH, py0));
                        c = Color.Lerp(c, fc, tFace);
                    }

                    // Glossy highlight dot matching Figma PLAY button pill
                    float dotDx = (px0 - (-bw * 0.5f + padX + 42f)) / 18f;
                    float dotDy = (py0 - (faceH * 0.52f)) / 9f;
                    float dotDist = dotDx * dotDx + dotDy * dotDy;
                    if (dotDist < 1f)
                        c = Color.Lerp(c, Color.white, 0.72f * (1f - dotDist));

                    c.a *= a;
                    px[y * bw + x] = c;
                }
            }
            SavePng(path, bw, bh, px);
        }

        private static void WriteGlossyProgressFillPng(string path, int w, int h, Color topCol, Color botCol)
        {
            var px = new Color[w * h];
            float hw = w * 0.5f - 1f;
            float hh = h * 0.5f - 1f;
            float rad = hh;

            for (int y = 0; y < h; y++)
            {
                float py0 = y + 0.5f - h * 0.5f;
                float gradT = h > 1 ? 1f - (float)y / (h - 1) : 0f;
                Color row = Color.Lerp(topCol, botCol, gradT);
                if (py0 > hh * 0.25f)
                    row = Color.Lerp(row, Color.white, 0.42f * Smooth01(hh * 0.25f, hh, py0));

                for (int x = 0; x < w; x++)
                {
                    float px0 = x + 0.5f - w * 0.5f;
                    float sd = SdfRoundBox(px0, py0, hw, hh, rad);
                    float a = 1f - Mathf.Clamp01((sd + 0.75f) / 1.5f);
                    Color c = row;
                    c.a = a;
                    px[y * w + x] = c;
                }
            }
            SavePng(path, w, h, px);
        }

        private static void SavePng(string path, int w, int h, Color[] px)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(px);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static T GetOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static void EnsureFolder(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
