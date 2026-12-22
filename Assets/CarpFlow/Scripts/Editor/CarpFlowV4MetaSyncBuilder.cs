using System;
using System.Collections.Generic;
using System.IO;
using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Idempotent, non-destructive Editor builder that imports Figma v4 PNG assets,
    /// creates/populates separate ScriptableObject configs (KoiFoodConfig, ChapterMonetizationConfig, SoundPacks),
    /// and constructs/wires all responsive V4 Meta UI panels inside CarpFlow_Main_V4.unity.
    /// Never modifies legacy scenes.
    /// </summary>
    public static class CarpFlowV4MetaSyncBuilder
    {
        private const string V4MainScenePath = "Assets/CarpFlow/Scenes/CarpFlow_Main_V4.unity";
        private const string ArtRoot = "Assets/CarpFlow/Art/UI_V4/";
        private const string FontPath = "Assets/CarpFlow/Fonts/LilitaOne-Regular  SDF.asset";
        private const string FontOutlinePath = "Assets/CarpFlow/Fonts/LilitaOne-Regular Outline Atlas Material.mat";
        private const string GameConfigPath = "Assets/CarpFlow/Data/GameConfig.asset";
        private const string KoiFoodConfigPath = "Assets/CarpFlow/Data/KoiFoodConfig.asset";
        private const string ChapterConfigPath = "Assets/CarpFlow/Data/ChapterMonetizationConfig.asset";
        private const string SoundPackCatalogPath = "Assets/CarpFlow/Data/SoundPackCatalog.asset";
        private const string ThemeCatalogV4Path = "Assets/CarpFlow/Data/ThemeCatalog_V4.asset";
        private const string MetaProgressionConfigPath = "Assets/CarpFlow/Data/MetaProgressionConfig.asset";

        private static TMP_FontAsset _font;
        private static Material _outline;

        [MenuItem("CarpFlow/V4/Build & Sync New Meta UI")]
        public static void BuildAndSyncMetaUI()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("CarpFlow V4", "Exit Play Mode before running Build & Sync New Meta UI.", "OK");
                return;
            }

            GenerateChapterLevelGridSprites();
            ConfigureImportedSprites();
            LoadFonts();
            SyncConfigAssets();

            if (!File.Exists(V4MainScenePath))
            {
                Debug.LogError($"[MetaSyncBuilder] Scene not found: {V4MainScenePath}");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, V4MainScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);
            }

            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[MetaSyncBuilder] UIRouter not found in CarpFlow_Main_V4.");
                return;
            }

            var home = router.GetComponentInChildren<HomeScreen>(true);
            var shop = router.GetComponentInChildren<ShopView>(true);
            var sanctuary = router.GetComponentInChildren<KoiSanctuaryTabView>(true);

            HomeFeedModeController feedCtrl = null;
            HomeLimitedPackWidget limitedWidget = null;
            HomeLimitedPackWidget[] limitedWidgets = null;
            ShopTabController shopTabCtrl = null;
            CollectionTabController colTabCtrl = null;

            if (home != null)
            {
                BuildHomeFeedAndLimitedPack(home, out feedCtrl, out limitedWidget, out limitedWidgets);
            }
            if (shop != null)
            {
                shopTabCtrl = BuildShopSubTabs(shop);
            }
            if (sanctuary != null)
            {
                colTabCtrl = BuildCollectionSubTabs(sanctuary);
            }

            BuildChapterClearPopup(router.transform as RectTransform);
            BuildThemeUnlockedPopup(router.transform as RectTransform);
            BuildChapterRoadmapPopup(router.transform as RectTransform);
            WireMapChapterBannerRoadmap(home != null ? home.GetComponentInChildren<MapTabView>(true) : null);
            ExtendCheatPanelMetaButtons(router.GetComponentInChildren<CheatPanelPopup>(true));

            if (home != null)
            {
                var hSo = new SerializedObject(home);
                SetProp(hSo, "feedModeController", feedCtrl);
                SetProp(hSo, "shopTabController", shopTabCtrl);
                SetProp(hSo, "collectionTabController", colTabCtrl);
                SetProp(hSo, "limitedPackWidget", limitedWidget);
                SetObjectArray(hSo, "limitedPackWidgets", limitedWidgets);
                EditorUtility.SetDirty(home);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MetaSyncBuilder] Successfully synced all Figma v4 Food, Feed Koi, Theme/SFX Shop, Collection & Chapter Offer UI!");
        }

        [MenuItem("CarpFlow/V4/Build Chapter Roadmap Popup")]
        public static void BuildChapterRoadmapPopupOnly()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[MetaSyncBuilder] Exit Play Mode before building Chapter Roadmap Popup.");
                return;
            }

            GenerateChapterLevelGridSprites();
            ConfigureRoadmapSpritesOnly();
            LoadFonts();
            var metaCfg = AssetDatabase.LoadAssetAtPath<MetaProgressionConfig>(MetaProgressionConfigPath);
            if (metaCfg != null && (metaCfg.chapterNames == null || metaCfg.chapterNames.Length < 8))
            {
                metaCfg.chapterNames = new[]
                {
                    "Jade Waterfall",
                    "Lotus Valley",
                    "Cloud Summit",
                    "Golden Gate",
                    "Celestial Pond",
                    "Dragon Spire",
                    "Starlight Reef",
                    "Eternal Sanctuary"
                };
                EditorUtility.SetDirty(metaCfg);
            }
            var themeCatV4 = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(ThemeCatalogV4Path);
            if (themeCatV4 != null)
            {
                SyncMetaThemeOverrides(themeCatV4);
                EditorUtility.SetDirty(themeCatV4);
            }

            if (!File.Exists(V4MainScenePath))
            {
                Debug.LogError($"[MetaSyncBuilder] Scene not found: {V4MainScenePath}");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, V4MainScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);
            }

            var router = FindMainRouter(scene);
            if (router == null)
            {
                Debug.LogError("[MetaSyncBuilder] UIRouter not found in CarpFlow_Main_V4.");
                return;
            }

            BuildChapterRoadmapPopup(router.transform as RectTransform);
            WireMapChapterBannerRoadmap(router.GetComponentInChildren<MapTabView>(true));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MetaSyncBuilder] Successfully built ChapterRoadmapPopup and wired Map ChapterBanner!");
        }

        [MenuItem("CarpFlow/V4/Sync Collection Themes Tab Only")]
        public static void SyncCollectionThemesTabOnly()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[MetaSyncBuilder] Exit Play Mode before syncing Collection Themes Tab.");
                return;
            }

            ConfigureCollectionThemesSpritesOnly();
            LoadFonts();

            // Update ChapterMonetizationConfig heroPreviewSprite & subtitles
            var chCfg = AssetDatabase.LoadAssetAtPath<ChapterMonetizationConfig>(ChapterConfigPath);
            if (chCfg != null && chCfg.chapters != null)
            {
                foreach (var ch in chCfg.chapters)
                {
                    if (ch == null) continue;
                    ch.previewSprite = ch.themeId switch
                    {
                        "default" => Spr("Themes/v4_theme_preview_default.png"),
                        "halloween" => Spr("Themes/v4_theme_preview_halloween.png"),
                        "christmas" => Spr("Themes/v4_theme_preview_christmas.png"),
                        "tet" => Spr("Themes/v4_theme_preview_tet.png"),
                        _ => ch.previewSprite
                    };
                    ch.heroPreviewSprite = ch.themeId switch
                    {
                        "default" => Spr("Themes/v4_theme_hero_default.png"),
                        "halloween" => Spr("Themes/v4_theme_hero_halloween.png"),
                        "christmas" => Spr("Themes/v4_theme_hero_christmas.png"),
                        "tet" => Spr("Themes/v4_theme_hero_tet.png"),
                        _ => ch.heroPreviewSprite
                    };
                    if (ch.themeId == "christmas") ch.themeSubtitle = "Snowy pines, frost & glacier pond";
                    else if (ch.themeId == "tet") ch.themeSubtitle = "Blossoms, lanterns & golden pond";
                }
                EditorUtility.SetDirty(chCfg);
            }

            var themeCatV4 = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(ThemeCatalogV4Path);
            if (themeCatV4 != null)
            {
                SyncMetaThemeOverrides(themeCatV4);
                EditorUtility.SetDirty(themeCatV4);
            }

            var scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, V4MainScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);
            }

            var router = FindMainRouter(scene);
            var sanctuary = router != null ? router.GetComponentInChildren<KoiSanctuaryTabView>(true) : null;
            if (sanctuary != null)
            {
                var root = sanctuary.transform as RectTransform;
                DestroyImmediateIfExists(root.Find("ThemesTabRoot"));
                var themesTab = BuildCollectionThemesPanel(root);
                var sfxTr = root.Find("SfxTabRoot");
                if (sfxTr != null) themesTab.transform.SetSiblingIndex(sfxTr.GetSiblingIndex());

                var ctrl = root.GetComponent<CollectionTabController>();
                if (ctrl != null)
                {
                    var ctrlSo = new SerializedObject(ctrl);
                    SetProp(ctrlSo, "themesTabView", themesTab);
                    SetProp(ctrlSo, "collectionCounterPillSprite", MetaSpr("v4_col_theme_counter_pill"));
                    var panelsProp = ctrlSo.FindProperty("tabPanels");
                    if (panelsProp != null && panelsProp.arraySize >= 3)
                    {
                        panelsProp.GetArrayElementAtIndex(1).objectReferenceValue = themesTab.gameObject;
                        ctrlSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                    EditorUtility.SetDirty(ctrl);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MetaSyncBuilder] Synced 09f Collection Themes Tab cleanly!");
        }

        [MenuItem("CarpFlow/V4/Sync Shop & Collection Themes Only")]
        public static void SyncShopAndCollectionThemesOnly()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[MetaSyncBuilder] Exit Play Mode before syncing Shop & Collection Themes.");
                return;
            }

            ConfigureCollectionThemesSpritesOnly();
            LoadFonts();

            var chCfg = AssetDatabase.LoadAssetAtPath<ChapterMonetizationConfig>(ChapterConfigPath);
            if (chCfg != null && chCfg.chapters != null)
            {
                foreach (var ch in chCfg.chapters)
                {
                    if (ch == null) continue;
                    ch.previewSprite = ch.themeId switch
                    {
                        "default" => Spr("Themes/v4_theme_preview_default.png"),
                        "halloween" => Spr("Themes/v4_theme_preview_halloween.png"),
                        "christmas" => Spr("Themes/v4_theme_preview_christmas.png"),
                        "tet" => Spr("Themes/v4_theme_preview_tet.png"),
                        _ => ch.previewSprite
                    };
                    ch.heroPreviewSprite = ch.themeId switch
                    {
                        "default" => Spr("Themes/v4_theme_hero_default.png"),
                        "halloween" => Spr("Themes/v4_theme_hero_halloween.png"),
                        "christmas" => Spr("Themes/v4_theme_hero_christmas.png"),
                        "tet" => Spr("Themes/v4_theme_hero_tet.png"),
                        _ => ch.heroPreviewSprite
                    };
                    if (ch.themeId == "christmas") ch.themeSubtitle = "Snowy pines, frost & glacier pond";
                    else if (ch.themeId == "tet") ch.themeSubtitle = "Blossoms, lanterns & golden pond";
                }
                EditorUtility.SetDirty(chCfg);
            }

            var themeCatV4 = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(ThemeCatalogV4Path);
            if (themeCatV4 != null)
            {
                SyncMetaThemeOverrides(themeCatV4);
                EditorUtility.SetDirty(themeCatV4);
            }

            var scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, V4MainScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);
            }

            var router = FindMainRouter(scene);
            var shopView = router != null ? router.GetComponentInChildren<ShopView>(true) : null;
            if (shopView != null)
            {
                var shopRoot = shopView.transform as RectTransform;
                DestroyImmediateIfExists(shopRoot.Find("ThemeTabPanel"));
                var themeTab = BuildShopThemePanel(shopRoot);
                var sfxPanel = shopRoot.Find("SfxTabPanel");
                if (sfxPanel != null) themeTab.transform.SetSiblingIndex(sfxPanel.GetSiblingIndex());

                var shopCtrl = shopRoot.GetComponent<ShopTabController>();
                if (shopCtrl != null)
                {
                    var sSo = new SerializedObject(shopCtrl);
                    SetProp(sSo, "themeTabView", themeTab);
                    var sPanels = sSo.FindProperty("tabPanels");
                    if (sPanels != null && sPanels.arraySize >= 4)
                    {
                        sPanels.GetArrayElementAtIndex(2).objectReferenceValue = themeTab.gameObject;
                        sSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                    EditorUtility.SetDirty(shopCtrl);
                }
            }

            var sanctuary = router != null ? router.GetComponentInChildren<KoiSanctuaryTabView>(true) : null;
            if (sanctuary != null)
            {
                var colRoot = sanctuary.transform as RectTransform;
                DestroyImmediateIfExists(colRoot.Find("ThemesTabRoot"));
                var themesTab = BuildCollectionThemesPanel(colRoot);
                var sfxTr = colRoot.Find("SfxTabRoot");
                if (sfxTr != null) themesTab.transform.SetSiblingIndex(sfxTr.GetSiblingIndex());

                var colCtrl = colRoot.GetComponent<CollectionTabController>();
                if (colCtrl != null)
                {
                    var ctrlSo = new SerializedObject(colCtrl);
                    SetProp(ctrlSo, "themesTabView", themesTab);
                    SetProp(ctrlSo, "collectionCounterPillSprite", MetaSpr("v4_col_theme_counter_pill"));
                    var panelsProp = ctrlSo.FindProperty("tabPanels");
                    if (panelsProp != null && panelsProp.arraySize >= 3)
                    {
                        panelsProp.GetArrayElementAtIndex(1).objectReferenceValue = themesTab.gameObject;
                        ctrlSo.ApplyModifiedPropertiesWithoutUndo();
                    }
                    EditorUtility.SetDirty(colCtrl);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MetaSyncBuilder] Synced 09e Shop Theme & 09f Collection Themes Tabs cleanly!");
        }

        [MenuItem("CarpFlow/V4/Sync Theme Unlocked Popup Only")]
        public static void SyncThemeUnlockedPopupOnly()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[MetaSyncBuilder] Exit Play Mode before syncing Theme Unlocked Popup.");
                return;
            }

            ConfigureThemeUnlockedSpritesOnly();
            LoadFonts();

            var chCfg = AssetDatabase.LoadAssetAtPath<ChapterMonetizationConfig>(ChapterConfigPath);
            if (chCfg != null && chCfg.chapters != null)
            {
                foreach (var ch in chCfg.chapters)
                {
                    if (ch == null) continue;
                    ch.unlockShowcaseSprite = ch.themeId switch
                    {
                        "default" => Spr("Themes/v4_theme_unlock_art_default.png"),
                        "halloween" => Spr("Themes/v4_theme_unlock_art_halloween.png"),
                        "christmas" => Spr("Themes/v4_theme_unlock_art_christmas.png"),
                        "tet" => Spr("Themes/v4_theme_unlock_art_tet.png"),
                        _ => ch.unlockShowcaseSprite
                    };
                }
                EditorUtility.SetDirty(chCfg);
            }

            var themeCatV4 = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(ThemeCatalogV4Path);
            if (themeCatV4 != null)
            {
                SyncMetaThemeOverrides(themeCatV4);
                EditorUtility.SetDirty(themeCatV4);
            }

            var scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, V4MainScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);
            }

            var router = FindMainRouter(scene);
            if (router != null)
            {
                BuildThemeUnlockedPopup(router.transform as RectTransform);
                ExtendCheatPanelMetaButtons(router.GetComponentInChildren<CheatPanelPopup>(true));
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MetaSyncBuilder] Synced 09i Theme Unlocked Popup cleanly!");
        }

        [MenuItem("CarpFlow/V4/Sync Shop Food & SFX Button Alignment")]
        public static void SyncShopFoodAndSfxButtonAlignmentOnly()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[MetaSyncBuilder] Exit Play Mode before syncing Shop Food & SFX Button Alignment.");
                return;
            }

            LoadFonts();

            if (!File.Exists(V4MainScenePath))
            {
                Debug.LogError($"[MetaSyncBuilder] Scene not found: {V4MainScenePath}");
                return;
            }

            var scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, V4MainScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);
            }

            var router = FindMainRouter(scene);
            var shop = router != null ? router.GetComponentInChildren<ShopView>(true) : null;
            if (shop == null)
            {
                Debug.LogError("[MetaSyncBuilder] ShopView not found in CarpFlow_Main_V4.");
                return;
            }

            var foodView = shop.GetComponentInChildren<ShopFoodTabView>(true);
            if (foodView != null)
            {
                var foodRoot = foodView.transform;
                ConfigureSimplePillButtonLabel(foodRoot.Find("Scroll/Viewport/Content/BagStrip/FeedBtn") as RectTransform, 10f, 11f, 2f);

                var foodWatchRt = foodRoot.Find("Scroll/Viewport/Content/DailyFreeCard/WatchAdBtn") as RectTransform;
                if (foodWatchRt != null)
                {
                    BuildFoodWatchAdButtonContent(foodWatchRt, out var watchRowRt, out var watchIconImg, out var watchLblTmp);
                    var fSo = new SerializedObject(foodView);
                    SetProp(fSo, "dailyWatchAdContentRow", watchRowRt);
                    SetProp(fSo, "dailyWatchAdIcon", watchIconImg);
                    SetProp(fSo, "dailyWatchAdLabel", watchLblTmp);
                    EditorUtility.SetDirty(foodWatchRt.gameObject);
                }

                ConfigureSimplePillButtonLabel(foodRoot.Find("Scroll/Viewport/Content/FoodGrid/FoodCardTemplate/BuyBtn") as RectTransform, 12f, 13f, 2f);
                EditorUtility.SetDirty(foodView);
            }

            var sfxView = shop.GetComponentInChildren<ShopSfxTabView>(true);
            if (sfxView != null)
            {
                var sfxRoot = sfxView.transform;
                ConfigureSimplePillButtonLabel(sfxRoot.Find("Scroll/Viewport/Content/TrialCard/WatchAdBtn") as RectTransform, 10f, 12f, 2f);

                var actBtnRt = sfxRoot.Find("Scroll/Viewport/Content/SfxGrid/SfxCardTemplate/ActionBtn") as RectTransform;
                if (actBtnRt != null)
                {
                    BuildSfxActionButtonContent(actBtnRt, out _, out _, out _);
                    EditorUtility.SetDirty(actBtnRt.gameObject);
                }

                EditorUtility.SetDirty(sfxView);
            }

            Canvas.ForceUpdateCanvases();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MetaSyncBuilder] Synced Shop Food & SFX Button Alignment cleanly!");
        }

        private static void ConfigureThemeUnlockedSpritesOnly()
        {
            if (Directory.Exists("Assets/CarpFlow/Art/UI_V4/Themes"))
            {
                foreach (string file in Directory.GetFiles("Assets/CarpFlow/Art/UI_V4/Themes", "v4_theme_unlock_art_*.png", SearchOption.TopDirectoryOnly))
                {
                    ConfigureSingleSprite(file.Replace('\\', '/'), Vector4.zero, uncompressed: true);
                }
            }

            string[] folders =
            {
                "Assets/CarpFlow/Art/UI_V4/Meta",
                "Assets/CarpFlow/Art/Themes_V4/Tet",
                "Assets/CarpFlow/Art/Themes_V4/Christmas",
                "Assets/CarpFlow/Art/Themes_V4/Halloween",
            };
            string[] patterns =
            {
                "v4_meta_theme_unlock_*.png",
                "v4_meta_icon_scope_*.png",
            };
            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder)) continue;
                foreach (string pat in patterns)
                {
                    foreach (string file in Directory.GetFiles(folder, pat, SearchOption.TopDirectoryOnly))
                    {
                        string assetPath = file.Replace('\\', '/');
                        ConfigureSingleSprite(assetPath, ComputeMetaSpriteBorder(assetPath), uncompressed: true);
                    }
                }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        [MenuItem("CarpFlow/V4/Sync Chapter Clear Popup Only")]
        public static void SyncChapterClearPopupOnly()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("[MetaSyncBuilder] Exit Play Mode before syncing Chapter Clear Popup.");
                return;
            }

            ConfigureChapterClearSpritesOnly();
            LoadFonts();

            var themeCatV4 = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(ThemeCatalogV4Path);
            if (themeCatV4 != null)
            {
                SyncMetaThemeOverrides(themeCatV4);
                EditorUtility.SetDirty(themeCatV4);
            }

            var scene = SceneManager.GetActiveScene();
            if (!string.Equals(scene.path, V4MainScenePath, StringComparison.OrdinalIgnoreCase))
            {
                scene = EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);
            }

            var router = FindMainRouter(scene);
            if (router != null)
            {
                BuildChapterClearPopup(router.transform as RectTransform);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MetaSyncBuilder] Synced ChapterClearPopup cleanly!");
        }

        private static void ConfigureChapterClearSpritesOnly()
        {
            string[] folders =
            {
                "Assets/CarpFlow/Art/UI_V4/Meta",
                "Assets/CarpFlow/Art/Themes_V4/Tet",
                "Assets/CarpFlow/Art/Themes_V4/Christmas",
                "Assets/CarpFlow/Art/Themes_V4/Halloween",
            };
            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder)) continue;
                foreach (string file in Directory.GetFiles(folder, "v4_meta_popup_*.png", SearchOption.TopDirectoryOnly))
                {
                    string assetPath = file.Replace('\\', '/');
                    ConfigureSingleSprite(assetPath, ComputeMetaSpriteBorder(assetPath), uncompressed: true);
                }
            }
            foreach (string iconFile in new[] { "v4_meta_icon_star_white.png", "v4_meta_icon_clock_gold.png" })
            {
                string iconPath = "Assets/CarpFlow/Art/UI_V4/Meta/" + iconFile;
                if (File.Exists(iconPath))
                {
                    ConfigureSingleSprite(iconPath, Vector4.zero, uncompressed: true);
                }
            }
            string maskPath = "Assets/CarpFlow/Art/UI_V4/Meta/v4_meta_preview_mask.png";
            if (File.Exists(maskPath))
            {
                ConfigureSingleSprite(maskPath, ComputeMetaSpriteBorder(maskPath), uncompressed: true);
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void ConfigureCollectionThemesSpritesOnly()
        {
            if (Directory.Exists("Assets/CarpFlow/Art/UI_V4/Themes"))
            {
                foreach (string file in Directory.GetFiles("Assets/CarpFlow/Art/UI_V4/Themes", "v4_theme_*.png", SearchOption.TopDirectoryOnly))
                {
                    ConfigureSingleSprite(file.Replace('\\', '/'), Vector4.zero, uncompressed: true);
                }
            }

            string[] folders =
            {
                "Assets/CarpFlow/Art/UI_V4/Meta",
                "Assets/CarpFlow/Art/Themes_V4/Tet",
                "Assets/CarpFlow/Art/Themes_V4/Christmas",
                "Assets/CarpFlow/Art/Themes_V4/Halloween",
            };
            string[] patterns =
            {
                "v4_col_theme_*.png",
                "v4_meta_pillbtn_*.png",
                "v4_meta_card_*.png",
                "v4_meta_counter_pill.png",
                "v4_meta_shop_preview_*.png",
                "v4_meta_chip_mode.png",
                "v4_meta_ch_pill_*.png",
                "v4_meta_status_*.png",
            };
            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder)) continue;
                foreach (string pat in patterns)
                {
                    foreach (string file in Directory.GetFiles(folder, pat, SearchOption.TopDirectoryOnly))
                    {
                        string assetPath = file.Replace('\\', '/');
                        ConfigureSingleSprite(assetPath, ComputeMetaSpriteBorder(assetPath), uncompressed: true);
                    }
                }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        // ─────────────────────────── 1. Asset Importers ───────────────────────────

        private static void ConfigureRoadmapSpritesOnly()
        {
            string[] folders =
            {
                "Assets/CarpFlow/Art/UI_V4/Meta",
                "Assets/CarpFlow/Art/Themes_V4/Tet",
                "Assets/CarpFlow/Art/Themes_V4/Christmas",
                "Assets/CarpFlow/Art/Themes_V4/Halloween",
            };
            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder)) continue;
                foreach (string file in Directory.GetFiles(folder, "v4_meta_roadmap_*.png", SearchOption.TopDirectoryOnly))
                {
                    string assetPath = file.Replace('\\', '/');
                    ConfigureSingleSprite(assetPath, ComputeMetaSpriteBorder(assetPath), uncompressed: true);
                }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void ConfigureImportedSprites()
        {
            string[] iconFolders =
            {
                "Assets/CarpFlow/Art/UI_V4/Food",
                "Assets/CarpFlow/Art/UI_V4/SoundPacks",
                "Assets/CarpFlow/Art/UI_V4/Themes",
            };

            foreach (string folder in iconFolders)
            {
                if (!Directory.Exists(folder)) continue;
                foreach (string file in Directory.GetFiles(folder, "*.png", SearchOption.TopDirectoryOnly))
                {
                    ConfigureSingleSprite(file.Replace('\\', '/'), Vector4.zero, uncompressed: false);
                }
            }

            if (Directory.Exists("Assets/CarpFlow/Art/UI_V4/Meta"))
            {
                foreach (string file in Directory.GetFiles("Assets/CarpFlow/Art/UI_V4/Meta", "*.png", SearchOption.TopDirectoryOnly))
                {
                    string assetPath = file.Replace('\\', '/');
                    ConfigureSingleSprite(assetPath, ComputeMetaSpriteBorder(assetPath), uncompressed: true);
                }
            }

            string[] themeFolders =
            {
                "Assets/CarpFlow/Art/Themes_V4/Tet",
                "Assets/CarpFlow/Art/Themes_V4/Christmas",
                "Assets/CarpFlow/Art/Themes_V4/Halloween",
            };
            foreach (string folder in themeFolders)
            {
                if (!Directory.Exists(folder)) continue;
                foreach (string pat in new[] { "v4_meta_*.png", "v4_col_*.png" })
                {
                    foreach (string file in Directory.GetFiles(folder, pat, SearchOption.TopDirectoryOnly))
                    {
                        string assetPath = file.Replace('\\', '/');
                        ConfigureSingleSprite(assetPath, ComputeMetaSpriteBorder(assetPath), uncompressed: true);
                    }
                }
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void ConfigureSingleSprite(string assetPath, Vector4 border, bool uncompressed)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                dirty = true;
            }
            if (importer.filterMode != FilterMode.Bilinear)
            {
                importer.filterMode = FilterMode.Bilinear;
                dirty = true;
            }
            if (uncompressed && importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                dirty = true;
            }
            if ((importer.spriteBorder - border).sqrMagnitude > 0.01f)
            {
                importer.spriteBorder = border;
                dirty = true;
            }
            if (dirty) importer.SaveAndReimport();
        }

        private static Vector4 ComputeMetaSpriteBorder(string assetPath)
        {
            string key = Path.GetFileNameWithoutExtension(assetPath);
            if (key.StartsWith("v4_meta_roadmap_", StringComparison.OrdinalIgnoreCase))
            {
                if (key == "v4_meta_roadmap_card_cleared" || key == "v4_meta_roadmap_card_locked")
                    return new Vector4(60f, 60f, 60f, 60f);
                if (key == "v4_meta_roadmap_card_current")
                    return new Vector4(90f, 90f, 90f, 90f);

                if (key == "v4_meta_roadmap_pill_lv" ||
                    key == "v4_meta_roadmap_pill_now" ||
                    key == "v4_meta_roadmap_prog_track" ||
                    key == "v4_meta_roadmap_prog_fill" ||
                    key == "v4_meta_roadmap_star_pill")
                {
                    var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    if (imp == null) return Vector4.zero;
                    imp.GetSourceTextureWidthAndHeight(out int rw, out int rh);
                    if (rw <= 8 || rh <= 8) return Vector4.zero;
                    float cap = Mathf.Clamp(Mathf.Round(rh * 0.48f), 4f, Mathf.Max(4f, rw * 0.44f));
                    return new Vector4(cap, 0f, cap, 0f);
                }
                return Vector4.zero;
            }

            if (key.StartsWith("v4_meta_btn_play_circle", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("v4_meta_dot_green", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("v4_meta_plus_gold", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("v4_meta_koi_pedestal_disc", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("v4_meta_sfx_excl_icon_", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("v4_meta_icon_", StringComparison.OrdinalIgnoreCase) ||
                key == "v4_meta_theme_unlock_modal" ||
                key == "v4_meta_theme_unlock_sunburst" ||
                key == "v4_meta_theme_unlock_glow" ||
                key.StartsWith("v4_meta_theme_unlock_sparkle_", StringComparison.OrdinalIgnoreCase))
            {
                return Vector4.zero;
            }

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return Vector4.zero;
            importer.GetSourceTextureWidthAndHeight(out int w, out int h);
            if (w <= 8 || h <= 8) return Vector4.zero;

            float l, b, r, t;
            if (key == "v4_meta_sfx_icon_box")
            {
                l = r = b = t = Mathf.Min(24f, Mathf.Floor(Mathf.Min(w, h) * 0.25f));
            }
            else if (key == "v4_meta_preview_mask")
            {
                l = r = b = t = 48f;
            }
            else if (key == "v4_meta_shop_preview_mask" || key == "v4_meta_shop_preview_border")
            {
                l = r = b = t = 32f;
            }
            else if (key == "v4_meta_pillbtn_green" || key == "v4_meta_pillbtn_gold" || key == "v4_meta_pillbtn_blue")
            {
                // Full-capsule 3D bevel buttons: keep left/right caps (and dual specular dots) 3-sliced with T=0, B=0
                l = Mathf.Clamp(Mathf.Round(h * 0.56f), 4f, Mathf.Max(4f, w * 0.44f));
                r = Mathf.Clamp(Mathf.Round(h * 0.48f), 4f, Mathf.Max(4f, w * 0.44f));
                t = b = 0f;
            }
            else if (key == "v4_meta_popup_banner_scrim" || key == "v4_meta_popup_sfx_play_btn" ||
                     key == "v4_meta_popup_btn_basic" || key == "v4_meta_popup_btn_bundle")
            {
                return Vector4.zero;
            }
            else if (key == "v4_meta_popup_banner_border")
            {
                l = r = t = b = 56f;
            }
            else if (key == "v4_meta_popup_thumb_border")
            {
                l = r = t = b = 40f;
            }
            else if (key == "v4_meta_popup_timer_pill" || key == "v4_meta_popup_best_tag")
            {
                l = r = 32f;
                t = b = 0f;
            }
            else if (key == "v4_col_theme_btn_gold" || key == "v4_meta_theme_unlock_btn_green")
            {
                // Keep left specular shine highlights cleanly inside the left 3-slice cap
                l = Mathf.Clamp(Mathf.Round(h * 0.56f), 4f, Mathf.Max(4f, w * 0.44f));
                r = Mathf.Clamp(Mathf.Round(h * 0.48f), 4f, Mathf.Max(4f, w * 0.44f));
                t = b = 0f;
            }
            else if (key == "v4_col_theme_hero_bg" || key.StartsWith("v4_col_theme_card_", StringComparison.OrdinalIgnoreCase))
            {
                l = r = t = b = 54f;
            }
            else if (key == "v4_meta_pillbtn_locked")
            {
                l = r = Mathf.Clamp(Mathf.Round(h * 0.50f), 4f, Mathf.Max(4f, w * 0.46f));
                t = b = 0f;
            }
            else if (key.StartsWith("v4_meta_card_", StringComparison.OrdinalIgnoreCase))
            {
                float bx = Mathf.Min(52f, Mathf.Round(w * 0.09f));
                float by = Mathf.Min(52f, Mathf.Round(h * 0.08f));
                l = r = bx;
                t = b = by;
            }
            else if (key.StartsWith("v4_meta_popup_frame_", StringComparison.OrdinalIgnoreCase) ||
                     key == "v4_meta_popup_basic_card" ||
                     key == "v4_meta_popup_bundle_card")
            {
                l = r = Mathf.Round(w * 0.14f);
                t = b = Mathf.Round(h * 0.08f);
            }
            else if (key.StartsWith("v4_meta_food_card_", StringComparison.OrdinalIgnoreCase) ||
                     key == "v4_meta_food_daily_card" ||
                     key == "v4_meta_sfx_trial_card" ||
                     key.StartsWith("v4_meta_sfx_excl_ch", StringComparison.OrdinalIgnoreCase) ||
                     key.StartsWith("v4_meta_sfx_tile_", StringComparison.OrdinalIgnoreCase) ||
                     key == "v4_meta_feed_tray" ||
                     key.StartsWith("v4_meta_feed_slot_", StringComparison.OrdinalIgnoreCase) ||
                     key == "v4_meta_food_bag_strip" ||
                     key == "v4_meta_popup_sfx_strip" ||
                     key.StartsWith("v4_meta_popup_item_", StringComparison.OrdinalIgnoreCase))
            {
                float bx = Mathf.Min(36f, Mathf.Floor(w * 0.20f));
                float by = Mathf.Min(36f, Mathf.Floor(h * 0.20f));
                l = r = bx;
                t = b = by;
            }
            else if (key == "v4_meta_tab_track" || key == "v4_meta_tab_active")
            {
                // Segmented tab tracks & active pills: horizontal 3-slice so circular end-caps never stretch on wide screens
                l = r = Mathf.Clamp(Mathf.Round(h * 0.52f), 4f, Mathf.Max(4f, w * 0.46f));
                t = b = 0f;
            }
            else
            {
                // All small capsule pills & tracks: horizontal 3-slice so semicircular ends never pinch into < >
                l = r = Mathf.Clamp(Mathf.Round(h * 0.52f), 4f, Mathf.Max(4f, w * 0.46f));
                t = b = 0f;
            }

            l = Mathf.Clamp(l, 0f, Mathf.Max(0f, w * 0.45f - 2f));
            r = Mathf.Clamp(r, 0f, Mathf.Max(0f, w * 0.45f - 2f));
            b = Mathf.Clamp(b, 0f, Mathf.Max(0f, h * 0.45f - 2f));
            t = Mathf.Clamp(t, 0f, Mathf.Max(0f, h * 0.45f - 2f));
            return new Vector4(l, b, r, t);
        }

        private static Sprite MetaSpr(string key) =>
            Spr("Meta/" + key + (key.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "" : ".png"));

        private static void LoadFonts()
        {
            _font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            _outline = AssetDatabase.LoadAssetAtPath<Material>(FontOutlinePath);
        }

        private static Material EnsureHeroButtonShadowMaterial()
        {
            if (_font == null || _font.material == null) return _outline;
            const string shadowMatPath = "Assets/CarpFlow/Fonts/LilitaOne-Regular DropShadow.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(shadowMatPath);
            if (mat == null)
            {
                mat = new Material(_font.material);
                AssetDatabase.CreateAsset(mat, shadowMatPath);
            }
            if (mat.shader != _font.material.shader) mat.shader = _font.material.shader;
            mat.SetTexture("_MainTex", _font.material.GetTexture("_MainTex"));
            mat.EnableKeyword("OUTLINE_ON");
            mat.SetColor("_OutlineColor", new Color(0.027f, 0.071f, 0.169f, 0.55f));
            mat.SetFloat("_OutlineWidth", 0.08f);
            mat.EnableKeyword("UNDERLAY_ON");
            mat.SetColor("_UnderlayColor", new Color(0.027f, 0.071f, 0.169f, 0.80f));
            mat.SetFloat("_UnderlayOffsetX", 0f);
            mat.SetFloat("_UnderlayOffsetY", -0.85f);
            mat.SetFloat("_UnderlayDilate", 0.25f);
            mat.SetFloat("_UnderlaySoftness", 0.10f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ─────────────────────────── 2. Separate Config Assets ───────────────────────────

        private static void SyncConfigAssets()
        {
            // KoiFoodConfig
            var foodCfg = AssetDatabase.LoadAssetAtPath<KoiFoodConfig>(KoiFoodConfigPath);
            if (foodCfg == null)
            {
                foodCfg = ScriptableObject.CreateInstance<KoiFoodConfig>();
                AssetDatabase.CreateAsset(foodCfg, KoiFoodConfigPath);
            }
            foodCfg.PopulateDefaults();
            string[] foodSprNames = { "Food/v4_food_pellets.png", "Food/v4_food_spirulina.png", "Food/v4_food_shrimp.png", "Food/v4_food_silkworm.png" };
            string[] foodDropSprNames = { "Food/v4_food_drop_pellets.png", "Food/v4_food_drop_spirulina.png", "Food/v4_food_drop_shrimp.png", "Food/v4_food_drop_silkworm.png" };
            for (int i = 0; i < foodCfg.foods.Count && i < foodSprNames.Length; i++)
            {
                foodCfg.foods[i].icon = Spr(foodSprNames[i]);
                if (i < foodDropSprNames.Length)
                    foodCfg.foods[i].dropSprite = Spr(foodDropSprNames[i]);
            }
            EditorUtility.SetDirty(foodCfg);

            // ChapterMonetizationConfig
            var chCfg = AssetDatabase.LoadAssetAtPath<ChapterMonetizationConfig>(ChapterConfigPath);
            if (chCfg == null)
            {
                chCfg = ScriptableObject.CreateInstance<ChapterMonetizationConfig>();
                AssetDatabase.CreateAsset(chCfg, ChapterConfigPath);
            }
            chCfg.PopulateDefaults();
            foreach (var ch in chCfg.chapters)
            {
                if (ch == null) continue;
                ch.previewSprite = ch.themeId switch
                {
                    "default" => Spr("Themes/v4_theme_preview_default.png"),
                    "halloween" => Spr("Themes/v4_theme_preview_halloween.png"),
                    "christmas" => Spr("Themes/v4_theme_preview_christmas.png"),
                    "tet" => Spr("Themes/v4_theme_preview_tet.png"),
                    _ => ch.previewSprite
                };
                ch.heroPreviewSprite = ch.themeId switch
                {
                    "default" => Spr("Themes/v4_theme_hero_default.png"),
                    "halloween" => Spr("Themes/v4_theme_hero_halloween.png"),
                    "christmas" => Spr("Themes/v4_theme_hero_christmas.png"),
                    "tet" => Spr("Themes/v4_theme_hero_tet.png"),
                    _ => ch.heroPreviewSprite
                };
                ch.wideBannerSprite = ch.themeId switch
                {
                    "halloween" => Spr("Themes/v4_theme_banner_halloween.png"),
                    "christmas" => Spr("Themes/v4_theme_banner_christmas.png"),
                    "tet" => Spr("Themes/v4_theme_banner_tet.png"),
                    _ => ch.previewSprite
                };
                ch.unlockShowcaseSprite = ch.themeId switch
                {
                    "default" => Spr("Themes/v4_theme_unlock_art_default.png"),
                    "halloween" => Spr("Themes/v4_theme_unlock_art_halloween.png"),
                    "christmas" => Spr("Themes/v4_theme_unlock_art_christmas.png"),
                    "tet" => Spr("Themes/v4_theme_unlock_art_tet.png"),
                    _ => ch.unlockShowcaseSprite
                };
            }
            EditorUtility.SetDirty(chCfg);

            // SoundPackCatalog & 18 Sound Packs
            SyncSoundPacks();

            // ThemeCatalog_V4 runtime persistence + Figma Meta overrides
            var themeCatV4 = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(ThemeCatalogV4Path);
            if (themeCatV4 != null)
            {
                themeCatV4.forceCatalogDefaultAtRuntime = false;
                SyncMetaThemeOverrides(themeCatV4);
                EditorUtility.SetDirty(themeCatV4);
            }

            // Link onto GameConfig
            var gc = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (gc != null)
            {
                gc.koiFood = foodCfg;
                gc.chapterMonetization = chCfg;
                EditorUtility.SetDirty(gc);
            }

            AssetDatabase.SaveAssets();
        }

        private static void SyncSoundPacks()
        {
            var cat = AssetDatabase.LoadAssetAtPath<SoundPackCatalog>(SoundPackCatalogPath);
            if (cat == null) return;
            cat.forceCatalogDefaultAtRuntime = false;
            EditorUtility.SetDirty(cat);

            var meta = new Dictionary<string, (int price, bool unlockedDef, bool inShop, bool excl, int ch, string tag, string shortName, string shortSub, string colShort)>(StringComparer.OrdinalIgnoreCase)
            {
                ["zen_classic"] = (0, true, false, false, 0, "", "Classic Zen", "Water & Guzheng", "Zen"),
                ["tropical_kalimba_breeze"] = (450, false, true, false, 0, "HOT", "Sunny Kalimba", "Wooden Marimba", "Kalimba"),
                ["lunar_festival"] = (450, false, true, false, 0, "NEW", "Lunar Lantern", "Bamboo Flute", "Lantern"),
                ["neon_arcade_8bit"] = (500, false, true, false, 0, "RETRO", "8-Bit Arcade", "Retro Chiptune", "8-Bit"),
                ["deep_heal_singing_bowl"] = (550, false, true, false, 0, "ZEN", "Midnight Healing", "Singing Bowls", "Healing"),
                ["cartoon_boing_comedy"] = (550, false, true, false, 0, "FUN", "Cartoon Boing!", "Playful Springs", "Boing!"),
                ["moonlit_halloween"] = (550, false, true, false, 0, "", "Moonlit Spook", "Celesta & Chimes", "Spook"),
                ["lofi_rain_garden"] = (600, false, true, false, 0, "CHILL", "Lo-Fi Rain", "Cozy Rain & Piano", "Lo-Fi"),
                ["cheeky_pizzicato_prank"] = (600, false, true, false, 0, "", "Mischief", "Pizzicato Caper", "Prank"),
                ["crystal_aurora"] = (650, false, true, false, 0, "", "Crystal Aurora", "Glass Harp", "Aurora"),
                ["sakura_musicbox_dream"] = (650, false, true, false, 0, "DREAMY", "Sakura Piano", "Anime Grand Piano", "Sakura"),
                ["street_hiphop_koi"] = (650, false, true, false, 0, "", "Hip-Hop", "808 & Vinyl", "Hip-Hop"),
                ["funky_disco_groove"] = (650, false, true, false, 0, "", "Funky Disco", "Slap Bass Groove", "Disco"),
                ["velvet_jazz_lounge"] = (700, false, true, false, 0, "", "Velvet Jazz", "Lounge Vibes", "Jazz"),
                ["samurai_taiko_epic"] = (750, false, true, false, 0, "EPIC", "Dragon Epic", "Taiko War Drums", "Dragon"),
                ["theme_halloween_party"] = (650, false, false, true, 2, "CH.2 24H", "Halloween Spooky", "Theremin & cauldron", "Halloween"),
                ["theme_christmas_noel"] = (650, false, false, true, 3, "CH.3 24H", "Christmas Jingle", "Sleigh bells & chimes", "Christmas"),
                ["theme_tet_xuan"] = (650, false, false, true, 4, "CH.4 24H", "Tết Fireworks", "Đàn Tranh, drums & fireworks", "Tết"),
            };

            if (cat.packs == null) return;
            foreach (var p in cat.packs)
            {
                if (p == null || string.IsNullOrEmpty(p.packId)) continue;
                var iconSpr = Spr($"SoundPacks/v4_sfx_{p.packId}.png");
                if (iconSpr != null) p.previewIcon = iconSpr;

                if (meta.TryGetValue(p.packId, out var m))
                {
                    p.gemPrice = m.price;
                    p.unlockedByDefault = m.unlockedDef;
                    p.availableInShop = m.inShop;
                    p.isChapterExclusive = m.excl;
                    p.exclusiveChapterNumber = m.ch;
                    p.shopBadgeTag = m.tag;
                    p.shortCardName = m.shortName;
                    p.shortSubtitle = m.shortSub;
                    p.collectionShortName = m.colShort;
                }
                EditorUtility.SetDirty(p);
            }
        }

        private static void SyncMetaThemeOverrides(ThemeCatalog themeCatV4)
        {
            if (themeCatV4 == null || themeCatV4.themes == null) return;
            const string metaDir = "Assets/CarpFlow/Art/UI_V4/Meta";
            if (!Directory.Exists(metaDir)) return;

            string[] metaPatterns = { "v4_meta_*.png", "v4_col_*.png" };
            var baseMap = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            foreach (string pat in metaPatterns)
            {
                foreach (string file in Directory.GetFiles(metaDir, pat, SearchOption.TopDirectoryOnly))
                {
                    string path = file.Replace('\\', '/');
                    string key = Path.GetFileNameWithoutExtension(path);
                    var spr = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    if (spr != null) baseMap[key] = spr;
                }
            }

            foreach (var t in themeCatV4.themes)
            {
                if (t == null) continue;
                string folder = t.themeId?.ToLowerInvariant() switch
                {
                    "tet" => "Assets/CarpFlow/Art/Themes_V4/Tet",
                    "christmas" => "Assets/CarpFlow/Art/Themes_V4/Christmas",
                    "halloween" => "Assets/CarpFlow/Art/Themes_V4/Halloween",
                    _ => metaDir
                };
                if (!Directory.Exists(folder)) continue;

                foreach (string pat in metaPatterns)
                {
                    foreach (string file in Directory.GetFiles(folder, pat, SearchOption.TopDirectoryOnly))
                    {
                        string path = file.Replace('\\', '/');
                        string key = Path.GetFileNameWithoutExtension(path);
                        var themedSpr = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                        baseMap.TryGetValue(key, out var defSpr);
                        if (themedSpr != null)
                            t.SetSpriteOverride(key, defSpr != null ? defSpr : themedSpr, themedSpr);
                    }
                }
                EditorUtility.SetDirty(t);
            }
        }

        // ─────────────────────────── 3. Home Lobby & Feed Koi Mode ───────────────────────────

        private static void BuildHomeFeedAndLimitedPack(
            HomeScreen home,
            out HomeFeedModeController feedCtrl,
            out HomeLimitedPackWidget limitedWidget,
            out HomeLimitedPackWidget[] limitedWidgets)
        {
            var homeContent = home.transform.Find("HomeContent") as RectTransform;
            if (homeContent == null)
            {
                feedCtrl = null;
                limitedWidget = null;
                limitedWidgets = null;
                return;
            }

            // Clean old dynamic builds for idempotency
            DestroyImmediateIfExists(homeContent.Find("HomeModeSwitch"));
            DestroyImmediateIfExists(homeContent.Find("FeedModeTopBanner"));
            DestroyImmediateIfExists(homeContent.Find("BottomFeedTray"));
            DestroyImmediateIfExists(homeContent.Find("SprinkleFeedFX"));
            DestroyImmediateIfExists(homeContent.Find("SprinkleFoodLayer"));

            // Adjust WinStreakBar below HomeModeSwitch cleanly
            var winStreak = homeContent.Find("WinStreakBar") as RectTransform;
            if (winStreak != null)
            {
                winStreak.anchoredPosition = new Vector2(0f, -322f);
            }

            // Replace StreakBtn in RightSideBadges with 3 chapter-specific LimitedPackBadges (Ch.2 Halloween, Ch.3 Christmas, Ch.4 Lunar New Year)
            var rightBadges = homeContent.Find("RightSideBadges") as RectTransform;
            limitedWidget = null;
            limitedWidgets = null;
            if (rightBadges != null)
            {
                var oldStreak = rightBadges.Find("StreakBtn");
                if (oldStreak != null) DestroyImmediateIfExists(oldStreak);
                DestroyImmediateIfExists(rightBadges.Find("LimitedPackBadge"));
                DestroyImmediateIfExists(rightBadges.Find("LimitedPackBadge_Ch3"));
                DestroyImmediateIfExists(rightBadges.Find("LimitedPackBadge_Ch4"));

                var specs = new[]
                {
                    (ch: 2, name: "LimitedPackBadge", icon: "Themes/v4_icon_limited_pack.png"),
                    (ch: 3, name: "LimitedPackBadge_Ch3", icon: "SoundPacks/v4_sfx_theme_christmas_noel.png"),
                    (ch: 4, name: "LimitedPackBadge_Ch4", icon: "SoundPacks/v4_sfx_theme_tet_xuan.png"),
                };
                var built = new HomeLimitedPackWidget[specs.Length];
                for (int s = 0; s < specs.Length; s++)
                {
                    var spec = specs[s];
                    var badgeRt = Place(Child(rightBadges, spec.name), Vector2.zero, new Vector2(144f, 158f));
                    var orb = Place(Child(badgeRt, "Orb"), new Vector2(0f, 4f), new Vector2(134f, 134f));
                    var orbImg = Img(orb, "Icons/v4_side_badge_orb.png", Color.white, true, true);
                    var btn = Get<Button>(badgeRt.gameObject);
                    btn.targetGraphic = orbImg;
                    Get<UIButtonFx>(badgeRt.gameObject);

                    var iconRt = Place(Child(orb, "Icon"), new Vector2(0f, 2f), new Vector2(90f, 90f));
                    var iconImg = Img(iconRt, spec.icon, Color.white, false, true);

                    var alertRt = PlaceTopRight(Child(orb, "Badge"), new Vector2(-10f, -10f), new Vector2(34f, 34f));
                    Img(alertRt, "Icons/v4_alert_badge_red.png", Color.white, false, true);

                    var titlePill = Place(Child(badgeRt, "TitlePill"), new Vector2(0f, 69f), new Vector2(166f, 40f));
                    Img(titlePill, "Common/v4_pill_red.png", Color.white, false, false);
                    var titleLbl = TextStretch(titlePill, "Label", "LIMITED PACK", 21f, Color.white, TextAlignmentOptions.Center, true);

                    var timerPill = PlaceBottom(Child(badgeRt, "TimerPill"), new Vector2(0f, 12f), new Vector2(144f, 46f));
                    Img(timerPill, "Meta/v4_meta_popup_timer_pill.png", Color.white, false, false);
                    var timerTxt = TextStretch(timerPill, "Label", "24:00", 28f, Color.white, TextAlignmentOptions.Center, false);

                    var w = Get<HomeLimitedPackWidget>(badgeRt.gameObject);
                    var lwSo = new SerializedObject(w);
                    lwSo.FindProperty("chapterNumber").intValue = spec.ch;
                    SetProp(lwSo, "packButton", btn);
                    SetProp(lwSo, "iconImage", iconImg);
                    SetProp(lwSo, "titleLabel", titleLbl);
                    SetProp(lwSo, "timerText", timerTxt);
                    SetProp(lwSo, "alertDot", alertRt.gameObject);
                    lwSo.ApplyModifiedPropertiesWithoutUndo();
                    badgeRt.gameObject.SetActive(false);
                    built[s] = w;
                }
                limitedWidget = built[0];
                limitedWidgets = built;
            }

            // SprinkleFoodLayer strictly beneath water (above Bg)
            var foodLayer = Stretch(Child(homeContent, "SprinkleFoodLayer"));
            Transform waterTr = null;
            for (int c = 0; c < homeContent.childCount; c++)
            {
                var ch = homeContent.GetChild(c);
                if (string.Equals(ch.name, "water", StringComparison.OrdinalIgnoreCase))
                {
                    waterTr = ch;
                    break;
                }
            }
            if (waterTr != null)
            {
                int waterIdx = waterTr.GetSiblingIndex();
                int foodIdx = foodLayer.GetSiblingIndex();
                if (foodIdx > waterIdx) foodLayer.SetSiblingIndex(waterIdx);
                else if (foodIdx < waterIdx - 1) foodLayer.SetSiblingIndex(waterIdx - 1);
            }
            else
            {
                var bgTr = homeContent.Find("Bg");
                foodLayer.SetSiblingIndex(bgTr != null ? bgTr.GetSiblingIndex() + 1 : 1);
            }

            // SprinkleFX Layer behind chrome (ripples & +EXP text above water & Koi)
            var fxLayer = Stretch(Child(homeContent, "SprinkleFeedFX"), 0f, 200f, 0f, 260f);
            var pondTr = homeContent.Find("InteractiveZenPond");
            if (pondTr != null)
            {
                int targetFxIdx = pondTr.GetSiblingIndex() + 1;
                if (fxLayer.GetSiblingIndex() < targetFxIdx) targetFxIdx--;
                fxLayer.SetSiblingIndex(targetFxIdx);
            }
            else if (waterTr != null)
            {
                int targetFxIdx = waterTr.GetSiblingIndex() + 1;
                if (fxLayer.GetSiblingIndex() < targetFxIdx) targetFxIdx--;
                fxLayer.SetSiblingIndex(targetFxIdx);
            }
            else
            {
                fxLayer.SetSiblingIndex(foodLayer.GetSiblingIndex() + 1);
            }

            // HomeModeSwitch (526x68 centered top) with clear gap above WinStreakBar
            var swRt = PlaceTop(Child(homeContent, "HomeModeSwitch"), new Vector2(0f, -184f), new Vector2(526f, 68f));
            var wsRt = homeContent.Find("WinStreakBar") as RectTransform;
            if (wsRt != null && wsRt.anchorMin.y > 0.9f && wsRt.anchorMax.y > 0.9f && wsRt.anchoredPosition.y > -294f)
            {
                wsRt.anchoredPosition = new Vector2(wsRt.anchoredPosition.x, -294f);
            }
            var swBg = Img(swRt, "Meta/v4_meta_tab_track.png", Color.white, false, false);
            var swHlg = Get<HorizontalLayoutGroup>(swRt.gameObject);
            swHlg.padding = new RectOffset(6, 6, 6, 6);
            swHlg.spacing = 6f;
            swHlg.childControlWidth = swHlg.childControlHeight = true;
            swHlg.childForceExpandWidth = swHlg.childForceExpandHeight = true;

            var playModeBtnRt = Child(swRt, "PlayModeBtn");
            var playPillImg = Img(playModeBtnRt, "Meta/v4_meta_tab_active.png", Color.white, true, false);
            var playModeBtn = Get<Button>(playModeBtnRt.gameObject);
            playModeBtn.targetGraphic = playPillImg;
            Get<UIButtonFx>(playModeBtnRt.gameObject);
            var playRow = Stretch(Child(playModeBtnRt, "Row"), 10f, 0f, 10f, 0f);
            var pModeHlg = Get<HorizontalLayoutGroup>(playRow.gameObject);
            pModeHlg.spacing = 10f;
            pModeHlg.childAlignment = TextAnchor.MiddleCenter;
            pModeHlg.childControlWidth = pModeHlg.childControlHeight = false;
            var playIconRt = Place(Child(playRow, "PlayIcon"), Vector2.zero, new Vector2(18f, 18f));
            Img(playIconRt, "Meta/v4_meta_icon_play_sm.png", Color.white, false, true);
            var playModeLbl = Text(playRow, "Label", "Play", 26f, Vector2.zero, new Vector2(78f, 44f), Color.white, TextAlignmentOptions.Center, false);

            var feedModeBtnRt = Child(swRt, "FeedModeBtn");
            var feedPillImg = Img(feedModeBtnRt, "Meta/v4_meta_tab_active.png", new Color(1f, 1f, 1f, 0f), true, false);
            var feedModeBtn = Get<Button>(feedModeBtnRt.gameObject);
            feedModeBtn.targetGraphic = feedPillImg;
            Get<UIButtonFx>(feedModeBtnRt.gameObject);
            var feedRow = Stretch(Child(feedModeBtnRt, "Row"), 10f, 0f, 10f, 0f);
            var fHlg = Get<HorizontalLayoutGroup>(feedRow.gameObject);
            fHlg.spacing = 10f;
            fHlg.childAlignment = TextAnchor.MiddleCenter;
            fHlg.childControlWidth = fHlg.childControlHeight = false;
            var bagIconRt = Place(Child(feedRow, "BagIcon"), Vector2.zero, new Vector2(36f, 36f));
            Img(bagIconRt, "Food/v4_food_bag_mini.png", Color.white, false, true);
            var feedModeLbl = Text(feedRow, "Label", "Feed", 26f, Vector2.zero, new Vector2(72f, 44f), new Color32(174, 215, 246, 255), TextAlignmentOptions.Center, false);
            var countPillRt = Place(Child(feedRow, "CountPill"), Vector2.zero, new Vector2(68f, 36f));
            Img(countPillRt, "Meta/v4_meta_status_equipped.png", Color.white, false, false);
            var countPillTxt = TextStretch(countPillRt, "Label", "0", 21f, Color.white, TextAlignmentOptions.Center, false);

            LayoutRebuilder.ForceRebuildLayoutImmediate(swRt);
            V4ThemePaletteHelper.ApplySlicedFit(swBg, Spr("Meta/v4_meta_tab_track.png"));
            V4ThemePaletteHelper.ApplySlicedFit(playPillImg, Spr("Meta/v4_meta_tab_active.png"));
            V4ThemePaletteHelper.ApplySlicedFit(feedPillImg, Spr("Meta/v4_meta_tab_active.png"));

            // FeedModeTopBanner (352x74 centered below HomeModeSwitch)
            var topBanRt = PlaceTop(Child(homeContent, "FeedModeTopBanner"), new Vector2(0f, -304f), new Vector2(352f, 74f));
            var topBanBg = Img(topBanRt, "Meta/v4_meta_feed_banner.png", Color.white, false, false);
            var topBanLbl = TextStretch(topBanRt, "Label", "Tap pond to feed", 25f, Color.white, TextAlignmentOptions.Center, false);
            topBanRt.gameObject.SetActive(false);

            // BottomFeedTray (stretch bottom above TabBar)
            var trayRt = PlaceBottom(Child(homeContent, "BottomFeedTray"), new Vector2(0f, 358f), new Vector2(0f, 316f));
            trayRt.anchorMin = new Vector2(0f, 0f);
            trayRt.anchorMax = new Vector2(1f, 0f);
            trayRt.offsetMin = new Vector2(31f, 200f);
            trayRt.offsetMax = new Vector2(-31f, 516f);
            var trayBg = Img(trayRt, "Meta/v4_meta_feed_tray.png", Color.white, false, false);
            var trayTitle = TextTopLeft(trayRt, "Title", "FEED BAG (0)", 22f, new Vector2(160f, -24f), new Vector2(280f, 32f), new Color32(174, 215, 246, 255), false);

            var pouchesRow = Stretch(Child(trayRt, "PouchesRow"), 16f, 16f, 16f, 52f);
            var pHlg = Get<HorizontalLayoutGroup>(pouchesRow.gameObject);
            pHlg.spacing = 14f;
            pHlg.childControlWidth = pHlg.childControlHeight = true;
            pHlg.childForceExpandWidth = pHlg.childForceExpandHeight = true;

            string[] defaultIds = { "pellets", "spirulina", "shrimp", "silkworm" };
            string[] defaultNames = { "Pellets", "Spirulina", "Shrimp", "Silkworm" };
            string[] defaultIcons = { "Food/v4_food_pellets.png", "Food/v4_food_spirulina.png", "Food/v4_food_shrimp.png", "Food/v4_food_silkworm.png" };
            string[] defaultSlotSprites = { "Meta/v4_meta_feed_slot_pellets.png", "Meta/v4_meta_feed_slot_spirulina.png", "Meta/v4_meta_feed_slot_pellets.png", "Meta/v4_meta_feed_slot_silkworm.png" };
            var slotRefs = new HomeFeedModeController.FoodSlotUI[4];

            for (int i = 0; i < 4; i++)
            {
                var sRt = Child(pouchesRow, $"Slot_{i}");
                var borderImg = Img(sRt, defaultSlotSprites[i], Color.white, true, false);
                var sBtn = Get<Button>(sRt.gameObject);
                sBtn.targetGraphic = borderImg;
                Get<UIButtonFx>(sRt.gameObject);

                var inner = Stretch(Child(sRt, "Inner"), 4f, 4f, 4f, 4f);
                var innerBg = Img(inner, null, new Color(1f, 1f, 1f, 0f), false, false);

                var selBadge = PlaceTop(Child(sRt, "SelectedBadge"), new Vector2(0f, -18f), new Vector2(124f, 30f));
                Img(selBadge, "Meta/v4_meta_feed_selected_pill.png", Color.white, false, false);
                var selTxt = TextStretch(selBadge, "Label", "SELECTED", 16f, Color.white, TextAlignmentOptions.Center, false);
                selBadge.gameObject.SetActive(i == 0);

                var icon = Place(Child(sRt, "Icon"), new Vector2(0f, 18f), new Vector2(96f, 96f));
                var iconImg = Img(icon, defaultIcons[i], Color.white, false, true);

                var nameTxt = TextBottom(sRt, "Name", defaultNames[i], 22f, new Vector2(0f, 52f), new Vector2(150f, 30f), Color.white);
                var cntTxt = TextBottom(sRt, "Count", "×0", 22f, new Vector2(0f, 24f), new Vector2(150f, 30f), new Color32(124, 232, 255, 255));

                var plusRt = PlaceTopRight(Child(sRt, "PlusShopBtn"), new Vector2(-24f, -24f), new Vector2(40f, 40f));
                var plusImg = Img(plusRt, "Meta/v4_meta_plus_gold.png", Color.white, true, true);
                var plusBtn = Get<Button>(plusRt.gameObject);
                plusBtn.targetGraphic = plusImg;
                Get<UIButtonFx>(plusRt.gameObject);

                slotRefs[i] = new HomeFeedModeController.FoodSlotUI
                {
                    foodId = defaultIds[i],
                    slotButton = sBtn,
                    borderImage = borderImg,
                    backgroundImage = innerBg,
                    iconImage = iconImg,
                    nameText = nameTxt,
                    countText = cntTxt,
                    selectedBadge = selBadge.gameObject,
                    selectedBadgeText = selTxt,
                    plusShopButton = plusBtn
                };
            }
            trayRt.gameObject.SetActive(false);

            feedCtrl = Get<HomeFeedModeController>(homeContent.gameObject);
            var fcSo = new SerializedObject(feedCtrl);
            SetProp(fcSo, "homeScreen", home);
            SetProp(fcSo, "zenPondContainer", homeContent.Find("InteractiveZenPond") as RectTransform);
            SetProp(fcSo, "modeSwitchRoot", swRt);
            SetProp(fcSo, "modeSwitchTrackBg", swBg);
            SetProp(fcSo, "playModeButton", playModeBtn);
            SetProp(fcSo, "playModePillBg", playPillImg);
            SetProp(fcSo, "playModeLabel", playModeLbl);
            SetProp(fcSo, "feedModeButton", feedModeBtn);
            SetProp(fcSo, "feedModePillBg", feedPillImg);
            SetProp(fcSo, "feedModeLabel", feedModeLbl);
            SetProp(fcSo, "feedModeCountPill", countPillRt.gameObject);
            SetProp(fcSo, "feedModeCountText", countPillTxt);
            SetProp(fcSo, "feedModeTopBanner", topBanRt);
            SetProp(fcSo, "feedModeTopBannerBg", topBanBg);
            SetProp(fcSo, "feedModeTopBannerLabel", topBanLbl);
            SetProp(fcSo, "bottomFeedTray", trayRt);
            SetProp(fcSo, "bottomFeedTrayBg", trayBg);
            SetProp(fcSo, "feedBagTitleText", trayTitle);
            SetProp(fcSo, "sprinkleFxLayer", fxLayer);
            SetProp(fcSo, "foodUnderWaterLayer", foodLayer);
            SetProp(fcSo, "switchTrackSprite", MetaSpr("v4_meta_tab_track"));
            SetProp(fcSo, "switchActiveTabSprite", MetaSpr("v4_meta_tab_active"));
            SetProp(fcSo, "feedBannerSprite", MetaSpr("v4_meta_feed_banner"));
            SetProp(fcSo, "feedTraySprite", MetaSpr("v4_meta_feed_tray"));
            SetProp(fcSo, "selectedBadgeSprite", MetaSpr("v4_meta_feed_selected_pill"));
            SetProp(fcSo, "plusGoldSprite", MetaSpr("v4_meta_plus_gold"));
            SetProp(fcSo, "slotSelectedSprite", MetaSpr("v4_meta_feed_slot_shrimp"));
            SetObjectArray(fcSo, "slotDefaultSprites", new Object[]
            {
                MetaSpr("v4_meta_feed_slot_pellets"),
                MetaSpr("v4_meta_feed_slot_spirulina"),
                MetaSpr("v4_meta_feed_slot_pellets"),
                MetaSpr("v4_meta_feed_slot_silkworm")
            });
            SetObjectArray(fcSo, "playModeObjects", new Object[]
            {
                homeContent.Find("WinStreakBar")?.gameObject,
                homeContent.Find("LeftSideBadges")?.gameObject,
                homeContent.Find("RightSideBadges")?.gameObject,
                homeContent.Find("LevelDifficultyPill")?.gameObject,
                homeContent.Find("PlayButton")?.gameObject,
            });
            var foodArrProp = fcSo.FindProperty("foodSlots");
            foodArrProp.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                var el = foodArrProp.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("foodId").stringValue = slotRefs[i].foodId;
                el.FindPropertyRelative("slotButton").objectReferenceValue = slotRefs[i].slotButton;
                el.FindPropertyRelative("borderImage").objectReferenceValue = slotRefs[i].borderImage;
                el.FindPropertyRelative("backgroundImage").objectReferenceValue = slotRefs[i].backgroundImage;
                el.FindPropertyRelative("iconImage").objectReferenceValue = slotRefs[i].iconImage;
                el.FindPropertyRelative("nameText").objectReferenceValue = slotRefs[i].nameText;
                el.FindPropertyRelative("countText").objectReferenceValue = slotRefs[i].countText;
                el.FindPropertyRelative("selectedBadge").objectReferenceValue = slotRefs[i].selectedBadge;
                el.FindPropertyRelative("selectedBadgeText").objectReferenceValue = slotRefs[i].selectedBadgeText;
                el.FindPropertyRelative("plusShopButton").objectReferenceValue = slotRefs[i].plusShopButton;
            }
            fcSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // ─────────────────────────── 4. Shop Sub-Tabs ───────────────────────────

        private static ShopTabController BuildShopSubTabs(ShopView shop)
        {
            var root = shop.transform as RectTransform;
            DestroyImmediateIfExists(root.Find("ShopTabs"));
            DestroyImmediateIfExists(root.Find("FoodTabPanel"));
            DestroyImmediateIfExists(root.Find("ThemeTabPanel"));
            DestroyImmediateIfExists(root.Find("SfxTabPanel"));

            var marketScroll = root.Find("Scroll") as RectTransform;
            if (marketScroll != null)
            {
                marketScroll.offsetMin = new Vector2(0f, 184f);
                marketScroll.offsetMax = new Vector2(0f, -210f);
            }

            // Segmented Tabs Bar (Market | Food | Theme | SFX)
            var tabsRt = StretchTop(Child(root, "ShopTabs"), 31f, 31f, -196f, -134f);
            var trackImg = Img(tabsRt, "Meta/v4_meta_tab_track.png", Color.white, false, false);
            var hlg = Get<HorizontalLayoutGroup>(tabsRt.gameObject);
            hlg.padding = new RectOffset(6, 6, 6, 6);
            hlg.spacing = 6f;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = hlg.childForceExpandHeight = true;

            string[] tabTitles = { "Market", "Food", "Theme", "SFX" };
            var btns = new Object[4];
            var bgs = new Object[4];
            var lbls = new Object[4];
            var dots = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                var tRt = Child(tabsRt, $"Tab_{tabTitles[i]}");
                var pBg = Img(tRt, "Meta/v4_meta_tab_active.png", i == 0 ? Color.white : new Color(1f, 1f, 1f, 0f), true, false);
                var b = Get<Button>(tRt.gameObject);
                b.targetGraphic = pBg;
                Get<UIButtonFx>(tRt.gameObject);
                var l = TextStretch(tRt, "Label", tabTitles[i], 24f, i == 0 ? Color.white : new Color32(174, 215, 246, 255), TextAlignmentOptions.Center, false);
                var dotRt = PlaceTopRight(Child(tRt, "NotifyDot"), new Vector2(-14f, -12f), new Vector2(12f, 12f));
                var dotImg = Img(dotRt, "Meta/v4_meta_dot_green.png", Color.white, false, true);
                dotRt.gameObject.SetActive(false);
                btns[i] = b;
                bgs[i] = pBg;
                lbls[i] = l;
                dots[i] = dotImg;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(tabsRt);
            V4ThemePaletteHelper.ApplySlicedFit(trackImg, Spr("Meta/v4_meta_tab_track.png"));
            var activeTabSprRef = Spr("Meta/v4_meta_tab_active.png");
            for (int i = 0; i < bgs.Length; i++)
            {
                if (bgs[i] is Image pillBg)
                    V4ThemePaletteHelper.ApplySlicedFit(pillBg, activeTabSprRef);
            }

            var foodView = BuildShopFoodPanel(root);
            var themeView = BuildShopThemePanel(root);
            var sfxView = BuildShopSfxPanel(root);

            var ctrl = Get<ShopTabController>(root.gameObject);
            var so = new SerializedObject(ctrl);
            SetProp(so, "trackBackground", trackImg);
            SetObjectArray(so, "tabButtons", btns);
            SetObjectArray(so, "tabPillBgs", bgs);
            SetObjectArray(so, "tabLabels", lbls);
            SetObjectArray(so, "notifyDots", dots);
            SetProp(so, "trackSprite", MetaSpr("v4_meta_tab_track"));
            SetProp(so, "activeTabSprite", MetaSpr("v4_meta_tab_active"));
            SetProp(so, "notifyDotSprite", MetaSpr("v4_meta_dot_green"));
            SetObjectArray(so, "tabPanels", new Object[]
            {
                marketScroll != null ? marketScroll.gameObject : null,
                foodView.gameObject,
                themeView.gameObject,
                sfxView.gameObject
            });
            SetProp(so, "foodTabView", foodView);
            SetProp(so, "themeTabView", themeView);
            SetProp(so, "sfxTabView", sfxView);
            return ctrl;
        }

        private static ShopFoodTabView BuildShopFoodPanel(RectTransform root)
        {
            var panel = Stretch(Child(root, "FoodTabPanel"), 0f, 184f, 0f, 210f);
            var content = CreateVerticalScroll(panel, out _, 31, 31, 6, 24, 16f);

            // Bag Summary Strip (with left Food Bag Icon)
            var strip = LayoutBox(content, "BagStrip", 104f);
            var stripBg = Img(strip, "Meta/v4_meta_food_bag_strip.png", Color.white, false, false);
            Img(PlaceLeft(Child(strip, "BagIcon"), new Vector2(56f, 0f), new Vector2(72f, 72f)), "Food/v4_food_pellets.png", Color.white, false, true);
            var bagTitle = TextLeft(strip, "BagCount", "YOUR BAG: 0", 26f, new Vector2(272f, 16f), new Vector2(320f, 34f), Color.white, true);
            var bagSub = TextLeft(strip, "BagSub", "Feed Blessed (3/3) Koi for EXP", 21f, new Vector2(342f, -18f), new Vector2(460f, 30f), new Color32(174, 215, 246, 255), false);
            var feedBtn = Btn(strip, "FeedBtn", "Meta/v4_meta_pillbtn_green.png", new Vector2(260f, 0f), new Vector2(198f, 76f), "Feed", 28f);
            feedBtn.GetComponent<RectTransform>().anchorMin = feedBtn.GetComponent<RectTransform>().anchorMax = new Vector2(1f, 0.5f);
            feedBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-118f, 0f);
            ConfigureSimplePillButtonLabel(feedBtn.GetComponent<RectTransform>(), 10f, 11f, 2f);

            // Daily Free Row
            var dailyHdrRow = LayoutBox(content, "DailyHeaderRow", 42f);
            var dailyHdr = TextLeft(dailyHdrRow, "Header", "DAILY FREE", 28f, new Vector2(160f, 0f), new Vector2(320f, 36f), new Color32(255, 225, 77, 255), true);
            var cntPill = PlaceRight(Child(dailyHdrRow, "CounterPill"), new Vector2(-56f, 0f), new Vector2(114f, 40f));
            var cntPillBg = Img(cntPill, "Meta/v4_meta_counter_pill.png", Color.white, false, false);
            var cntTxt = TextStretch(cntPill, "Label", "3 / 3", 21f, Color.white, TextAlignmentOptions.Center, false);

            var dailyCard = LayoutBox(content, "DailyFreeCard", 156f);
            var dailyCardBg = Img(dailyCard, "Meta/v4_meta_food_daily_card.png", Color.white, false, false);
            var dailyIcon = Img(PlaceLeft(Child(dailyCard, "Icon"), new Vector2(76f, 0f), new Vector2(106f, 106f)), "Food/v4_food_pellets.png", Color.white, false, true);
            var dailyTitle = TextLeft(dailyCard, "Title", "Koi Pellets ×5", 28f, new Vector2(280f, 18f), new Vector2(320f, 38f), Color.white, false);
            var dailySub = TextLeft(dailyCard, "Subtitle", "Watch to claim", 21f, new Vector2(280f, -20f), new Vector2(320f, 32f), new Color32(174, 215, 246, 255), false);
            var watchBtn = Btn(dailyCard, "WatchAdBtn", "Meta/v4_meta_pillbtn_green.png", Vector2.zero, new Vector2(240f, 84f));
            watchBtn.GetComponent<RectTransform>().anchorMin = watchBtn.GetComponent<RectTransform>().anchorMax = new Vector2(1f, 0.5f);
            watchBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-136f, 0f);
            BuildFoodWatchAdButtonContent(watchBtn.GetComponent<RectTransform>(), out var watchRowRt, out var watchIconImg, out var watchLblTmp);

            // Food Shop Grid
            var shopHdr = TextLayout(content, "FoodShopHeader", "FOOD SHOP", 28f, new Color32(255, 225, 77, 255), true);
            var gridGo = LayoutContainer(content, "FoodGrid");
            var glg = Get<GridLayoutGroup>(gridGo.gameObject);
            glg.cellSize = new Vector2(385f, 455f);
            glg.spacing = new Vector2(24f, 24f);
            glg.childAlignment = TextAnchor.UpperCenter;

            // FoodCard Template
            var tpl = Place(Child(gridGo, "FoodCardTemplate"), Vector2.zero, new Vector2(385f, 455f));
            Img(tpl, "Meta/v4_meta_food_card_common.png", Color.white, false, false);
            var tagPill = PlaceTop(Child(tpl, "TagPill"), new Vector2(0f, -24f), new Vector2(210f, 38f));
            Img(tagPill, "Meta/v4_meta_tag_common.png", Color.white, false, false);
            TextStretch(tagPill, "Label", "COMMON", 17f, Color.white, TextAlignmentOptions.Center, false);
            var ownedTxt = TextTopRight(tpl, "OwnedText", "×0", 22f, new Vector2(-46f, -30f), new Vector2(80f, 34f), new Color32(174, 215, 246, 255), false);
            ownedTxt.gameObject.SetActive(false);
            Img(Place(Child(tpl, "Icon"), new Vector2(0f, 54f), new Vector2(180f, 180f)), "Food/v4_food_pellets.png", Color.white, false, true);
            Text(tpl, "Title", "Koi Pellets ×10", 28f, new Vector2(0f, -64f), new Vector2(350f, 38f), Color.white, TextAlignmentOptions.Center, false);
            Text(tpl, "ExpText", "+15 EXP / feed", 22f, new Vector2(0f, -100f), new Vector2(340f, 32f), new Color32(124, 232, 255, 255), TextAlignmentOptions.Center, false);
            var fBuyBtn = Btn(tpl, "BuyBtn", "Meta/v4_meta_pillbtn_gold.png", new Vector2(0f, -168f), new Vector2(304f, 88f), "30 Gems", 26f);
            ConfigureSimplePillButtonLabel(fBuyBtn.GetComponent<RectTransform>(), 12f, 13f, 2f);
            tpl.gameObject.SetActive(false);

            var view = Get<ShopFoodTabView>(panel.gameObject);
            var so = new SerializedObject(view);
            SetProp(so, "bagStripBg", stripBg);
            SetProp(so, "bagCountText", bagTitle);
            SetProp(so, "bagSubtitleText", bagSub);
            SetProp(so, "feedModeShortcutButton", feedBtn);
            SetProp(so, "feedModeShortcutBg", feedBtn.GetComponent<Image>());
            SetProp(so, "dailyHeaderText", dailyHdr);
            SetProp(so, "dailyCounterPillBg", cntPillBg);
            SetProp(so, "dailyCounterText", cntTxt);
            SetProp(so, "dailyCardBg", dailyCardBg);
            SetProp(so, "dailyFoodIcon", dailyIcon);
            SetProp(so, "dailyTitleText", dailyTitle);
            SetProp(so, "dailySubtitleText", dailySub);
            SetProp(so, "dailyWatchAdButton", watchBtn);
            SetProp(so, "dailyWatchAdBg", watchBtn.GetComponent<Image>());
            SetProp(so, "dailyWatchAdContentRow", watchRowRt);
            SetProp(so, "dailyWatchAdIcon", watchIconImg);
            SetProp(so, "dailyWatchAdLabel", watchLblTmp);
            SetProp(so, "foodShopHeaderText", shopHdr);
            SetProp(so, "gridViewport", content);
            SetProp(so, "foodGrid", glg);
            SetProp(so, "cardTemplate", tpl.gameObject);
            SetProp(so, "btnGreenSprite", MetaSpr("v4_meta_pillbtn_green"));
            SetProp(so, "btnGoldSprite", MetaSpr("v4_meta_pillbtn_gold"));
            SetProp(so, "btnDisabledSprite", MetaSpr("v4_meta_pillbtn_locked"));
            SetProp(so, "bagStripSprite", MetaSpr("v4_meta_food_bag_strip"));
            SetProp(so, "dailyCardSprite", MetaSpr("v4_meta_food_daily_card"));
            SetProp(so, "counterPillSprite", MetaSpr("v4_meta_counter_pill"));
            SetProp(so, "foodCardCommonSprite", MetaSpr("v4_meta_food_card_common"));
            SetProp(so, "foodCardRareSprite", MetaSpr("v4_meta_food_card_rare"));
            SetProp(so, "foodCardPopularSprite", MetaSpr("v4_meta_food_card_popular"));
            SetProp(so, "foodCardBestSprite", MetaSpr("v4_meta_food_card_best"));
            SetProp(so, "tagCommonSprite", MetaSpr("v4_meta_tag_common"));
            SetProp(so, "tagRareSprite", MetaSpr("v4_meta_tag_rare"));
            SetProp(so, "tagPopularSprite", MetaSpr("v4_meta_tag_popular"));
            SetProp(so, "tagBestSprite", MetaSpr("v4_meta_tag_best"));

            panel.gameObject.SetActive(false);
            return view;
        }

        private static ShopThemeTabView BuildShopThemePanel(RectTransform root)
        {
            var panel = Stretch(Child(root, "ThemeTabPanel"), 0f, 184f, 0f, 210f);
            var content = CreateVerticalScroll(panel, out _, 31, 31, 6, 24, 16f);

            var hdrRow = LayoutBox(content, "HeaderRow", 42f);
            var hdr = TextLeft(hdrRow, "Header", "CHAPTER THEMES", 28f, new Vector2(180f, 0f), new Vector2(360f, 36f), new Color32(147, 197, 253, 255), true);
            var cntPill = PlaceRight(Child(hdrRow, "CounterPill"), new Vector2(-56f, 0f), new Vector2(114f, 40f));
            var cntBg = Img(cntPill, "Meta/v4_meta_counter_pill.png", Color.white, false, false);
            var cntTxt = TextStretch(cntPill, "Label", "1 / 4", 21f, Color.white, TextAlignmentOptions.Center, false);

            var gridGo = LayoutContainer(content, "ThemeGrid");
            var glg = Get<GridLayoutGroup>(gridGo.gameObject);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;
            glg.cellSize = new Vector2(385f, 620f);
            glg.spacing = new Vector2(24f, 22f);
            glg.childAlignment = TextAnchor.UpperCenter;

            var tpl = Place(Child(gridGo, "ThemeCardTemplate"), Vector2.zero, new Vector2(385f, 620f));
            Img(tpl, "Meta/v4_meta_card_default.png", Color.white, false, false);
            var prevMask = StretchTop(Child(tpl, "PreviewMask"), 20f, 20f, -389f, -20f);
            Img(prevMask, "Meta/v4_meta_shop_preview_mask.png", Color.white, false, false);
            Get<Mask>(prevMask.gameObject).showMaskGraphic = false;
            Img(Stretch(Child(prevMask, "Preview")), "Themes/v4_theme_preview_default.png", Color.white, false, false);
            var chPill = PlaceTopLeft(Child(prevMask, "ChapterPill"), new Vector2(88f, -28f), new Vector2(148f, 40f));
            Img(chPill, "Meta/v4_meta_ch_pill_1.png", Color.white, false, false);
            var chLbl = TextStretch(chPill, "Label", "CHAPTER 1", 17f, new Color32(187, 247, 208, 255), TextAlignmentOptions.Center, false);
            chLbl.verticalAlignment = VerticalAlignmentOptions.Middle;
            chLbl.rectTransform.offsetMin = new Vector2(6f, 1f);
            chLbl.rectTransform.offsetMax = new Vector2(-6f, -1f);

            var prevBorder = StretchTop(Child(tpl, "PreviewBorder"), 20f, 20f, -389f, -20f);
            Img(prevBorder, "Meta/v4_meta_shop_preview_border.png", new Color32(59, 130, 246, 255), false, false);

            var titleRt = StretchTop(Child(tpl, "Title"), 14f, 14f, -448f, -404f);
            var titleTmp = Get<TextMeshProUGUI>(titleRt.gameObject);
            StyleText(titleTmp, 27f, Color.white, true, TextAlignmentOptions.Center);
            titleTmp.text = "Classic Zen";

            Material btnShadowMat = EnsureHeroButtonShadowMaterial();
            var pBtn = Btn(tpl, "PrimaryBtn", "Meta/v4_meta_pillbtn_green.png", Vector2.zero, new Vector2(332f, 92f));
            var pBtnRt = PlaceTop(pBtn.GetComponent<RectTransform>(), new Vector2(0f, -460f), new Vector2(332f, 92f));
            var pRowRt = Stretch(Child(pBtnRt, "ContentRow"), 12f, 16f, 12f, 4f);
            var pRowHlg = Get<HorizontalLayoutGroup>(pRowRt.gameObject);
            pRowHlg.spacing = 8f;
            pRowHlg.childAlignment = TextAnchor.MiddleCenter;
            pRowHlg.childControlWidth = true;
            pRowHlg.childControlHeight = false;
            pRowHlg.childForceExpandWidth = false;
            pRowHlg.childForceExpandHeight = false;
            var pLockRt = Child(pRowRt, "LockIcon");
            pLockRt.sizeDelta = new Vector2(24f, 24f);
            Img(pLockRt, "Icons/v4_icon_lock.png", new Color32(203, 213, 225, 255), false, true);
            var pLockLe = Get<LayoutElement>(pLockRt.gameObject);
            pLockLe.preferredWidth = 24f;
            pLockLe.preferredHeight = 24f;
            pLockLe.minWidth = 24f;
            pLockRt.gameObject.SetActive(false);
            var pLblRt = Child(pRowRt, "Label");
            pLblRt.sizeDelta = new Vector2(0f, 56f);
            var pLbl = Get<TextMeshProUGUI>(pLblRt.gameObject);
            StyleText(pLbl, 26f, Color.white, false, TextAlignmentOptions.Center);
            pLbl.verticalAlignment = VerticalAlignmentOptions.Middle;
            pLbl.textWrappingMode = TextWrappingModes.NoWrap;
            pLbl.text = "EQUIPPED";
            if (btnShadowMat != null) pLbl.fontSharedMaterial = btnShadowMat;

            var pChkRt = PlaceRight(Child(pBtnRt, "CheckIcon"), new Vector2(-40f, 2f), new Vector2(22f, 22f));
            Img(pChkRt, "Meta/v4_meta_icon_check_sm.png", Color.white, false, true);
            pChkRt.gameObject.SetActive(false);

            var subIapBtnRt = PlaceTop(Child(tpl, "SubIapBtn"), new Vector2(0f, -564f), new Vector2(330f, 34f));
            var subIapTxt = Get<TextMeshProUGUI>(subIapBtnRt.gameObject);
            StyleText(subIapTxt, 21f, new Color32(253, 230, 138, 255), false, TextAlignmentOptions.Center);
            subIapTxt.text = "$4.99 - Theme Only";
            var subIapBtn = Get<Button>(subIapBtnRt.gameObject);
            subIapBtn.targetGraphic = subIapTxt;
            tpl.gameObject.SetActive(false);

            var footerRow = LayoutBox(content, "FooterRow", 36f);
            var fHlg = Get<HorizontalLayoutGroup>(footerRow.gameObject);
            fHlg.spacing = 8f;
            fHlg.childAlignment = TextAnchor.MiddleCenter;
            fHlg.childControlWidth = true;
            fHlg.childControlHeight = false;
            fHlg.childForceExpandWidth = false;
            fHlg.childForceExpandHeight = false;
            var fIconRt = Place(Child(footerRow, "SparkleIcon"), Vector2.zero, new Vector2(24f, 24f));
            Img(fIconRt, "Meta/v4_meta_icon_sparkle.png", Color.white, false, true);
            var fIconLe = Get<LayoutElement>(fIconRt.gameObject);
            fIconLe.preferredWidth = 24f;
            fIconLe.preferredHeight = 24f;
            fIconLe.minWidth = 24f;
            var fTxtRt = Child(footerRow, "FooterHint");
            fTxtRt.sizeDelta = new Vector2(0f, 34f);
            var footerTxt = Get<TextMeshProUGUI>(fTxtRt.gameObject);
            StyleText(footerTxt, 21f, new Color32(196, 230, 255, 255), false, TextAlignmentOptions.Left);
            footerTxt.verticalAlignment = VerticalAlignmentOptions.Middle;
            footerTxt.textWrappingMode = TextWrappingModes.NoWrap;
            footerTxt.text = "Clear Chapter 2 to 4 for -43% Bundle + Exclusive Sound";

            var view = Get<ShopThemeTabView>(panel.gameObject);
            var so = new SerializedObject(view);
            SetProp(so, "sectionHeaderText", hdr);
            SetProp(so, "counterPillBg", cntBg);
            SetProp(so, "counterText", cntTxt);
            SetProp(so, "footerHintText", footerTxt);
            SetProp(so, "gridViewport", content);
            SetProp(so, "themeGrid", glg);
            SetProp(so, "cardTemplate", tpl.gameObject);
            SetProp(so, "btnGreenSprite", MetaSpr("v4_meta_pillbtn_green"));
            SetProp(so, "btnBlueSprite", MetaSpr("v4_meta_pillbtn_blue"));
            SetProp(so, "btnGoldSprite", MetaSpr("v4_meta_pillbtn_gold"));
            SetProp(so, "btnDisabledSprite", MetaSpr("v4_meta_pillbtn_locked"));
            SetProp(so, "counterPillSprite", MetaSpr("v4_meta_counter_pill"));
            SetProp(so, "cardEquippedSprite", MetaSpr("v4_meta_card_equipped"));
            SetProp(so, "cardDefaultSprite", MetaSpr("v4_meta_card_default"));
            SetProp(so, "previewBorderSprite", MetaSpr("v4_meta_shop_preview_border"));
            SetObjectArray(so, "chPillSprites", new Object[]
            {
                MetaSpr("v4_meta_ch_pill_1"),
                MetaSpr("v4_meta_ch_pill_2"),
                MetaSpr("v4_meta_ch_pill_3"),
                MetaSpr("v4_meta_ch_pill_4")
            });
            SetProp(so, "lockIconSprite", Spr("Icons/v4_icon_lock.png"));
            SetProp(so, "checkIconSprite", MetaSpr("v4_meta_icon_check_sm"));
            SetProp(so, "buttonShadowMaterial", btnShadowMat);

            panel.gameObject.SetActive(false);
            return view;
        }

        private static ShopSfxTabView BuildShopSfxPanel(RectTransform root)
        {
            var panel = Stretch(Child(root, "SfxTabPanel"), 0f, 184f, 0f, 210f);
            var content = CreateVerticalScroll(panel, out _, 31, 31, 6, 24, 16f);

            var trialHdr = TextLayout(content, "TrialHeader", "DAILY TRIAL", 28f, new Color32(107, 212, 255, 255), true);
            var trialCard = LayoutBox(content, "TrialCard", 156f);
            var trialCardBg = Img(trialCard, "Meta/v4_meta_sfx_trial_card.png", Color.white, false, false);
            var trialBox = PlaceLeft(Child(trialCard, "IconBox"), new Vector2(72f, 0f), new Vector2(114f, 114f));
            var trialBoxBg = Img(trialBox, "Meta/v4_meta_sfx_icon_box.png", Color.white, false, false);
            var trialIcon = Img(Stretch(Child(trialBox, "Icon"), 12f, 12f, 12f, 12f), "SoundPacks/v4_sfx_lunar_festival.png", Color.white, false, true);
            var trialTitle = TextLeft(trialCard, "Title", "Lunar Lantern", 28f, new Vector2(288f, 18f), new Vector2(290f, 38f), Color.white, false);
            var trialSub = TextLeft(trialCard, "Subtitle", "Free for 1 Level - 3/3 Ads", 21f, new Vector2(288f, -20f), new Vector2(290f, 32f), new Color32(174, 215, 246, 255), false);
            var prevBtn = Btn(trialCard, "PreviewBtn", "Meta/v4_meta_btn_play_circle.png", Vector2.zero, new Vector2(64f, 64f));
            prevBtn.GetComponent<RectTransform>().anchorMin = prevBtn.GetComponent<RectTransform>().anchorMax = new Vector2(1f, 0.5f);
            prevBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-292f, 0f);
            var watchBtn = Btn(trialCard, "WatchAdBtn", "Meta/v4_meta_pillbtn_green.png", Vector2.zero, new Vector2(228f, 84f), "WATCH AD", 25f);
            watchBtn.GetComponent<RectTransform>().anchorMin = watchBtn.GetComponent<RectTransform>().anchorMax = new Vector2(1f, 0.5f);
            watchBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-132f, 0f);
            ConfigureSimplePillButtonLabel(watchBtn.GetComponent<RectTransform>(), 10f, 12f, 2f);

            var hdrRow = LayoutBox(content, "PacksHeaderRow", 42f);
            var packsHdr = TextLeft(hdrRow, "Header", "BGM + SFX PACKS", 28f, new Vector2(180f, 0f), new Vector2(360f, 36f), new Color32(107, 212, 255, 255), true);
            var cntPill = PlaceRight(Child(hdrRow, "CounterPill"), new Vector2(-56f, 0f), new Vector2(124f, 40f));
            var cntBg = Img(cntPill, "Meta/v4_meta_counter_pill.png", Color.white, false, false);
            var cntTxt = TextStretch(cntPill, "Label", "1 / 15", 21f, Color.white, TextAlignmentOptions.Center, false);

            var gridGo = LayoutContainer(content, "SfxGrid");
            var glg = Get<GridLayoutGroup>(gridGo.gameObject);
            glg.cellSize = new Vector2(252f, 355f);
            glg.spacing = new Vector2(18f, 18f);
            glg.childAlignment = TextAnchor.UpperCenter;

            var tpl = Place(Child(gridGo, "SfxCardTemplate"), Vector2.zero, new Vector2(252f, 355f));
            Img(tpl, "Meta/v4_meta_card_default.png", Color.white, false, false);
            var tagPill = PlaceTopLeft(Child(tpl, "TagPill"), new Vector2(60f, -28f), new Vector2(96f, 32f));
            Img(tagPill, "Meta/v4_meta_sfx_tag_red.png", Color.white, false, false);
            TextStretch(tagPill, "Label", "HOT", 15f, Color.white, TextAlignmentOptions.Center, false);
            var cPrevBtn = Btn(tpl, "PreviewBtn", "Meta/v4_meta_btn_play_circle.png", Vector2.zero, new Vector2(46f, 46f));
            PlaceTopRight(cPrevBtn.GetComponent<RectTransform>(), new Vector2(-34f, -32f), new Vector2(46f, 46f));
            Img(Place(Child(tpl, "Icon"), new Vector2(0f, 48f), new Vector2(120f, 120f)), "SoundPacks/v4_sfx_zen_classic.png", Color.white, false, true);
            Text(tpl, "Title", "Classic Zen", 23f, new Vector2(0f, -38f), new Vector2(228f, 34f), Color.white, TextAlignmentOptions.Center, false);
            Text(tpl, "Subtitle", "Water & Guzheng", 17f, new Vector2(0f, -68f), new Vector2(228f, 26f), new Color32(174, 215, 246, 255), TextAlignmentOptions.Center, false);
            var actBtn = Btn(tpl, "ActionBtn", "Meta/v4_meta_pillbtn_gold.png", new Vector2(0f, -124f), new Vector2(214f, 74f));
            BuildSfxActionButtonContent(actBtn.GetComponent<RectTransform>(), out _, out _, out _);
            tpl.gameObject.SetActive(false);

            var footerRow = LayoutBox(content, "FooterRow", 36f);
            var sfHlg = Get<HorizontalLayoutGroup>(footerRow.gameObject);
            sfHlg.spacing = 8f;
            sfHlg.childAlignment = TextAnchor.MiddleCenter;
            sfHlg.childControlWidth = sfHlg.childControlHeight = false;
            Img(Place(Child(footerRow, "SparkleIcon"), Vector2.zero, new Vector2(24f, 24f)), "Meta/v4_meta_icon_sparkle.png", Color.white, false, true);
            var footerTxt = Text(footerRow, "FooterHint", "3 Festive Packs in Chapter Bundles", 21f, Vector2.zero, new Vector2(420f, 34f), new Color32(196, 230, 255, 255), TextAlignmentOptions.Left, false);

            var view = Get<ShopSfxTabView>(panel.gameObject);
            var so = new SerializedObject(view);
            SetProp(so, "dailyTrialHeaderText", trialHdr);
            SetProp(so, "dailyTrialCardBg", trialCardBg);
            SetProp(so, "dailyTrialIconBox", trialBoxBg);
            SetProp(so, "dailyTrialIcon", trialIcon);
            SetProp(so, "dailyTrialTitleText", trialTitle);
            SetProp(so, "dailyTrialSubText", trialSub);
            SetProp(so, "dailyTrialPreviewButton", prevBtn);
            SetProp(so, "dailyTrialWatchAdButton", watchBtn);
            SetProp(so, "dailyTrialWatchAdBg", watchBtn.GetComponent<Image>());
            SetProp(so, "dailyTrialWatchAdLabel", watchBtn.transform.Find("Label").GetComponent<TMP_Text>());
            SetProp(so, "packsHeaderText", packsHdr);
            SetProp(so, "counterPillBg", cntBg);
            SetProp(so, "counterText", cntTxt);
            SetProp(so, "gridViewport", content);
            SetProp(so, "sfxGrid", glg);
            SetProp(so, "cardTemplate", tpl.gameObject);
            SetProp(so, "footerHintText", footerTxt);
            SetProp(so, "btnGreenSprite", MetaSpr("v4_meta_pillbtn_green"));
            SetProp(so, "btnBlueSprite", MetaSpr("v4_meta_pillbtn_blue"));
            SetProp(so, "btnGoldSprite", MetaSpr("v4_meta_pillbtn_gold"));
            SetProp(so, "trialCardSprite", MetaSpr("v4_meta_sfx_trial_card"));
            SetProp(so, "iconBoxSprite", MetaSpr("v4_meta_sfx_icon_box"));
            SetProp(so, "playCircleSprite", MetaSpr("v4_meta_btn_play_circle"));
            SetProp(so, "counterPillSprite", MetaSpr("v4_meta_counter_pill"));
            SetProp(so, "cardEquippedSprite", MetaSpr("v4_meta_card_equipped"));
            SetProp(so, "cardDefaultSprite", MetaSpr("v4_meta_card_default"));
            SetProp(so, "tagRedSprite", MetaSpr("v4_meta_sfx_tag_red"));
            SetProp(so, "tagGreenSprite", MetaSpr("v4_meta_sfx_tag_green"));
            SetProp(so, "tagPurpleSprite", MetaSpr("v4_meta_sfx_tag_purple"));
            SetProp(so, "checkIconSprite", MetaSpr("v4_meta_icon_check_sm"));

            panel.gameObject.SetActive(false);
            return view;
        }

        // ─────────────────────────── 5. Collection (Koi + Themes + SFX) ───────────────────────────

        private static CollectionTabController BuildCollectionSubTabs(KoiSanctuaryTabView ks)
        {
            var root = ks.transform as RectTransform;
            DestroyImmediateIfExists(root.Find("CollectionTabs"));
            DestroyImmediateIfExists(root.Find("ThemesTabRoot"));
            DestroyImmediateIfExists(root.Find("SfxTabRoot"));

            var header = root.Find("HeaderBar") as RectTransform;
            var headerTitle = header?.Find("Title")?.GetComponent<TMP_Text>();
            var unlockedPill = header?.Find("UnlockedPill") as RectTransform;
            var unlockedPillBg = unlockedPill?.GetComponent<Image>();
            var unlockedPillTxt = unlockedPill?.Find("Label")?.GetComponent<TMP_Text>();

            // CollectionTabs right under HeaderBar
            var colTabsRt = StretchTop(Child(root, "CollectionTabs"), 35f, 35f, -172f, -110f);
            var trackBg = Img(colTabsRt, "Meta/v4_meta_tab_track.png", Color.white, false, false);
            var hlg = Get<HorizontalLayoutGroup>(colTabsRt.gameObject);
            hlg.padding = new RectOffset(6, 6, 6, 6);
            hlg.spacing = 6f;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = hlg.childForceExpandHeight = true;

            string[] titles = { "Koi", "Themes", "SFX" };
            var btns = new Object[3];
            var bgs = new Object[3];
            var lbls = new Object[3];
            var dots = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                var tRt = Child(colTabsRt, $"Tab_{titles[i]}");
                var pBg = Img(tRt, "Meta/v4_meta_tab_active.png", i == 0 ? Color.white : new Color(1f, 1f, 1f, 0f), true, false);
                var b = Get<Button>(tRt.gameObject);
                b.targetGraphic = pBg;
                Get<UIButtonFx>(tRt.gameObject);
                var l = TextStretch(tRt, "Label", titles[i], 24f, i == 0 ? Color.white : new Color32(174, 215, 246, 255), TextAlignmentOptions.Center, false);
                var dotRt = PlaceTopRight(Child(tRt, "NotifyDot"), new Vector2(-14f, -12f), new Vector2(12f, 12f));
                var dotImg = Img(dotRt, "Meta/v4_meta_dot_green.png", Color.white, false, true);
                dotRt.gameObject.SetActive(false);
                btns[i] = b;
                bgs[i] = pBg;
                lbls[i] = l;
                dots[i] = dotImg;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(colTabsRt);
            V4ThemePaletteHelper.ApplySlicedFit(trackBg, Spr("Meta/v4_meta_tab_track.png"));
            var colActiveTabSprRef = Spr("Meta/v4_meta_tab_active.png");
            for (int i = 0; i < bgs.Length; i++)
            {
                if (bgs[i] is Image pillBg)
                    V4ThemePaletteHelper.ApplySlicedFit(pillBg, colActiveTabSprRef);
            }

            // Reparent existing Koi children into KoiTabRoot without losing any references
            var koiTabRoot = root.Find("KoiTabRoot") as RectTransform;
            if (koiTabRoot == null)
            {
                koiTabRoot = Stretch(Child(root, "KoiTabRoot"));
            }
            string[] koiChildren = { "CategoryTabs", "SummonedTray", "GridScroll", "SelectedInfoPanel" };
            foreach (string childName in koiChildren)
            {
                var existing = root.Find(childName) ?? koiTabRoot.Find(childName);
                if (existing != null) existing.SetParent(koiTabRoot, true);
            }

            var catTabs = koiTabRoot.Find("CategoryTabs") as RectTransform;
            if (catTabs != null) catTabs.anchoredPosition = new Vector2(0f, -213f);
            var sumTray = koiTabRoot.Find("SummonedTray") as RectTransform;
            if (sumTray != null)
            {
                sumTray.anchorMin = new Vector2(0f, 1f);
                sumTray.anchorMax = new Vector2(1f, 1f);
                sumTray.pivot = new Vector2(0.5f, 1f);
                sumTray.offsetMin = new Vector2(35f, -432f);
                sumTray.offsetMax = new Vector2(-35f, -274f);
            }
            var gridScroll = koiTabRoot.Find("GridScroll") as RectTransform;
            if (gridScroll != null)
            {
                gridScroll.offsetMin = new Vector2(31f, 826f);
                gridScroll.offsetMax = new Vector2(-31f, -448f);
            }

            // Enhance Koi CardTemplate with LevelBadge, UpgradeArrowBadge & ExpBarMini
            var cardTpl = gridScroll?.Find("Viewport/GridContent/CardTemplate") as RectTransform;
            if (cardTpl != null)
            {
                DestroyImmediateIfExists(cardTpl.Find("LevelBadge"));
                DestroyImmediateIfExists(cardTpl.Find("UpgradeArrowBadge"));
                DestroyImmediateIfExists(cardTpl.Find("ExpBarMini"));

                var lvBadge = PlaceTopLeft(Child(cardTpl, "LevelBadge"), new Vector2(40f, -37f), new Vector2(64f, 64f));
                var lvBadgeImg = Img(lvBadge, "Icons/v4_star_gold.png", Color.white, false, false);
                lvBadgeImg.type = Image.Type.Simple;
                var lvBadgeTxt = TextStretch(lvBadge, "Label", "1", 25f, Color.black, TextAlignmentOptions.Center, false);
                if (lvBadgeTxt != null)
                {
                    lvBadgeTxt.enableAutoSizing = false;
                    lvBadgeTxt.rectTransform.offsetMin = new Vector2(6f, 2f);
                    lvBadgeTxt.rectTransform.offsetMax = new Vector2(-6f, -2f);
                }
                lvBadge.gameObject.SetActive(false);

                var arrBadge = PlaceTopRight(Child(cardTpl, "UpgradeArrowBadge"), new Vector2(-22f, -22f), new Vector2(32f, 32f));
                var arrImg = Img(arrBadge, "Common/v4_league_up_arrow.png", new Color32(31, 255, 0, 255), false, true);
                arrImg.type = Image.Type.Simple;
                arrBadge.gameObject.SetActive(false);

                var expMini = PlaceBottom(Child(cardTpl, "ExpBarMini"), new Vector2(0f, 64f), new Vector2(146f, 12f));
                Img(expMini, "Meta/v4_meta_koi_exp_bar_track.png", Color.white, false, false);
                var fillRt = Stretch(Child(expMini, "Fill"), 2f, 2f, 2f, 2f);
                var sfImg = Get<SlicedFilledImage>(fillRt.gameObject);
                sfImg.sprite = MetaSpr("v4_meta_koi_exp_bar_fill_teal");
                sfImg.fillDirection = SlicedFilledImage.FillDirection.Left;
                sfImg.fillAmount = 1f;
                sfImg.raycastTarget = false;
                expMini.gameObject.SetActive(false);
            }

            // Enhance SelectedInfoPanel with ExpLabelPill & 2-Row UpgradeBonusGroup
            var infoPanel = koiTabRoot.Find("SelectedInfoPanel") as RectTransform;
            if (infoPanel != null)
            {
                DestroyImmediateIfExists(infoPanel.Find("MysteryPedestal/ExpHeader"));
                DestroyImmediateIfExists(infoPanel.Find("MysteryPedestal/ExpLabelPill"));
                DestroyImmediateIfExists(infoPanel.Find("MysteryPedestal/SelectedLevelBadge"));
                DestroyImmediateIfExists(infoPanel.Find("UpgradeBonusGroup"));

                var pedestal = infoPanel.Find("MysteryPedestal") as RectTransform;
                RectTransform expPillRt = null;
                RectTransform selLvRt = null;
                TMP_Text selLvTxt = null;
                if (pedestal != null)
                {
                    selLvRt = Child(pedestal, "SelectedLevelBadge");
                    selLvRt.anchorMin = new Vector2(0f, 1f);
                    selLvRt.anchorMax = new Vector2(0f, 1f);
                    selLvRt.pivot = new Vector2(0.5f, 1f);
                    selLvRt.anchoredPosition = new Vector2(40f, -7f);
                    selLvRt.sizeDelta = new Vector2(64f, 64f);
                    var selLvImg = Img(selLvRt, "Icons/v4_star_gold.png", Color.white, false, false);
                    selLvImg.type = Image.Type.Simple;
                    selLvTxt = TextStretch(selLvRt, "Label", "1", 25f, Color.black, TextAlignmentOptions.Center, false);
                    if (selLvTxt != null)
                    {
                        selLvTxt.enableAutoSizing = true;
                        selLvTxt.fontSizeMin = 15f;
                        selLvTxt.fontSizeMax = 25f;
                        selLvTxt.rectTransform.offsetMin = new Vector2(8f, 2f);
                        selLvTxt.rectTransform.offsetMax = new Vector2(-8f, -2f);
                    }
                    selLvRt.gameObject.SetActive(false);

                    foreach (string topShiftName in new[] { "BlessingAura", "SelectedFish" })
                    {
                        var childRt = pedestal.Find(topShiftName) as RectTransform;
                        if (childRt != null) childRt.anchoredPosition = new Vector2(0f, 44f);
                    }
                    foreach (string topShiftName in new[] { "MagicDust", "PuzzleRoot", "LockedSilhouette" })
                    {
                        var childRt = pedestal.Find(topShiftName) as RectTransform;
                        if (childRt != null) childRt.anchoredPosition = new Vector2(0f, 42f);
                    }
                    if (pedestal.Find("ShrineDisc") is RectTransform discRt)
                        discRt.anchoredPosition = new Vector2(0f, -67f);

                    var pTrack = (pedestal.Find("ShardBar") ?? pedestal.Find("ProgressTrack")) as RectTransform;
                    if (pTrack != null) pTrack.anchoredPosition = new Vector2(0f, -146f);
                    float yPos = pTrack != null ? pTrack.anchoredPosition.y - 36f : -182f;
                    expPillRt = Place(Child(pedestal, "ExpLabelPill"), new Vector2(0f, yPos), new Vector2(136f, 28f));
                    Img(expPillRt, "Meta/v4_meta_koi_exp_label_pill.png", Color.white, false, false);
                    TextStretch(expPillRt, "Label", "EXP", 16f, new Color32(255, 224, 152, 255), TextAlignmentOptions.Center, false);
                    expPillRt.gameObject.SetActive(false);
                }

                var rewBox = infoPanel.Find("EffectRewardBox") as RectTransform;
                var upgGroup = Child(infoPanel, "UpgradeBonusGroup");
                if (rewBox != null)
                {
                    upgGroup.anchorMin = rewBox.anchorMin;
                    upgGroup.anchorMax = rewBox.anchorMax;
                    upgGroup.pivot = rewBox.pivot;
                    upgGroup.offsetMin = rewBox.offsetMin;
                    upgGroup.offsetMax = rewBox.offsetMax;
                }
                else
                {
                    StretchTop(upgGroup, 276f, 26f, -451.5f, -214.5f);
                }

                Img(upgGroup, "Sanctuary/v4_sanctuary_reward_box.png", Color.white, false, false);
                var upgHdrRt = StretchTop(Child(upgGroup, "Header"), 22f, 22f, -44f, -14f);
                var upgHdr = Get<TextMeshProUGUI>(upgHdrRt.gameObject);
                StyleText(upgHdr, 20f, new Color32(255, 225, 77, 255), false, TextAlignmentOptions.Left);
                upgHdr.text = "UPGRADE BONUS (LV.2 → LV.3)";

                Img(PlaceTopLeft(Child(upgGroup, "AuraIcon"), new Vector2(40f, -76f), new Vector2(36f, 36f)), "Meta/v4_meta_icon_sparkle.png", Color.white, false, true);
                var upgAuraRt = StretchTop(Child(upgGroup, "Aura"), 68f, 160f, -98f, -54f);
                var upgAura = Get<TextMeshProUGUI>(upgAuraRt.gameObject);
                StyleText(upgAura, 25f, new Color32(255, 213, 79, 255), false, TextAlignmentOptions.Left);
                upgAura.text = "Lv.3 Aura";

                var upgAuraSubRt = StretchTop(Child(upgGroup, "AuraSub"), 200f, 22f, -98f, -54f);
                var upgAuraSub = Get<TextMeshProUGUI>(upgAuraSubRt.gameObject);
                StyleText(upgAuraSub, 21f, new Color32(156, 197, 230, 255), false, TextAlignmentOptions.Right);
                upgAuraSub.text = "Visual Glow";

                var upgDivRt = StretchTop(Child(upgGroup, "Divider"), 22f, 22f, -114f, -112f);
                var upgDiv = Get<Image>(upgDivRt.gameObject);
                upgDiv.color = new Color(1f, 1f, 1f, 0.14f);
                upgDiv.raycastTarget = false;

                Img(PlaceBottomLeft(Child(upgGroup, "Star"), new Vector2(44f, 54f), new Vector2(44f, 44f)), "Sanctuary/v4_sanctuary_passive_badge.png", Color.white, false, true);
                var upgDeltaRt = Child(upgGroup, "BonusDelta");
                upgDeltaRt.anchorMin = new Vector2(0f, 0f);
                upgDeltaRt.anchorMax = new Vector2(1f, 0f);
                upgDeltaRt.pivot = new Vector2(0.5f, 0f);
                upgDeltaRt.offsetMin = new Vector2(78f, 28f);
                upgDeltaRt.offsetMax = new Vector2(-20f, 80f);
                var upgDelta = Get<TextMeshProUGUI>(upgDeltaRt.gameObject);
                StyleText(upgDelta, 27f, new Color32(82, 255, 168, 255), false, TextAlignmentOptions.Left);
                upgDelta.text = "+5% → +7% Gems";
                upgGroup.gameObject.SetActive(false);

                var ksSo = new SerializedObject(ks);
                SetProp(ksSo, "selectedProgressHeaderText", null);
                SetProp(ksSo, "selectedLevelBadgeRoot", selLvRt != null ? selLvRt.gameObject : null);
                SetProp(ksSo, "selectedLevelBadgeBg", selLvRt != null ? selLvRt.GetComponent<Image>() : null);
                SetProp(ksSo, "selectedLevelBadgeText", selLvTxt);
                SetProp(ksSo, "selectedExpLabelPillRoot", expPillRt != null ? expPillRt.gameObject : null);
                SetProp(ksSo, "selectedRewardsBoxRoot", rewBox != null ? rewBox.gameObject : null);
                SetProp(ksSo, "selectedUpgradeSectionHeaderText", upgHdr);
                SetProp(ksSo, "selectedUpgradeBonusGroup", upgGroup.gameObject);
                SetProp(ksSo, "selectedUpgradeAuraLabel", upgAura);
                SetProp(ksSo, "selectedUpgradeBonusDeltaText", upgDelta);
                SetProp(ksSo, "blessButtonBg", infoPanel.Find("BlessBtn")?.GetComponent<Image>());
                SetProp(ksSo, "lvPillNormalSprite", MetaSpr("v4_meta_koi_lv_pill"));
                SetProp(ksSo, "lvPillGoldSprite", MetaSpr("v4_meta_koi_lv_pill_gold"));
                SetProp(ksSo, "expFillTealSprite", MetaSpr("v4_meta_koi_exp_bar_fill_teal"));
                SetProp(ksSo, "expFillGoldSprite", MetaSpr("v4_meta_koi_exp_bar_fill_gold"));
            }

            var themesTab = BuildCollectionThemesPanel(root);
            var sfxTab = BuildCollectionSfxPanel(root);

            var ctrl = Get<CollectionTabController>(root.gameObject);
            var so = new SerializedObject(ctrl);
            SetProp(so, "headerTitleText", headerTitle);
            SetProp(so, "counterPillBg", unlockedPillBg);
            SetProp(so, "counterPillText", unlockedPillTxt);
            SetProp(so, "trackBackground", trackBg);
            SetObjectArray(so, "tabButtons", btns);
            SetObjectArray(so, "tabPillBgs", bgs);
            SetObjectArray(so, "tabLabels", lbls);
            SetObjectArray(so, "notifyDots", dots);
            SetProp(so, "trackSprite", MetaSpr("v4_meta_tab_track"));
            SetProp(so, "activeTabSprite", MetaSpr("v4_meta_tab_active"));
            SetProp(so, "counterPillSprite", MetaSpr("v4_meta_counter_pill"));
            SetProp(so, "collectionCounterPillSprite", MetaSpr("v4_col_theme_counter_pill"));
            SetProp(so, "notifyDotSprite", MetaSpr("v4_meta_dot_green"));
            SetObjectArray(so, "tabPanels", new Object[]
            {
                koiTabRoot.gameObject,
                themesTab.gameObject,
                sfxTab.gameObject
            });
            SetProp(so, "koiTabView", ks);
            SetProp(so, "themesTabView", themesTab);
            SetProp(so, "sfxTabView", sfxTab);
            return ctrl;
        }

        private static CollectionThemesTabView BuildCollectionThemesPanel(RectTransform root)
        {
            var panel = Stretch(Child(root, "ThemesTabRoot"), 0f, 184f, 0f, 184f);
            var content = CreateVerticalScroll(panel, out _, 31, 31, 22, 24, 31f);
            var contentVlg = content.GetComponent<VerticalLayoutGroup>();

            // Hero Card (443 tall on 794w = Figma 362x202 ratio, gold border, 3 mode chips)
            var hero = LayoutBox(content, "HeroCard", 443f);
            hero.gameObject.SetActive(true);
            var heroBg = Img(hero, "Meta/v4_col_theme_hero_bg.png", Color.white, false, false);
            var hThumbRt = PlaceLeft(Child(hero, "Thumb"), new Vector2(162f, 0f), new Vector2(272f, 390f));
            var hThumb = Img(hThumbRt, "Themes/v4_theme_hero_halloween.png", Color.white, false, false);
            var hChPill = PlaceTopLeft(Child(hThumbRt, "ChapterPill"), new Vector2(97f, -39f), new Vector2(158f, 42f));
            var hChPillBg = Img(hChPill, "Meta/v4_meta_ch_pill_2.png", Color.white, false, false);
            var hChTxt = TextStretch(hChPill, "Label", "CHAPTER 2", 18f, new Color32(253, 230, 138, 255), TextAlignmentOptions.Center, false);
            hChTxt.verticalAlignment = VerticalAlignmentOptions.Middle;
            hChTxt.rectTransform.offsetMin = new Vector2(6f, 1f);
            hChTxt.rectTransform.offsetMax = new Vector2(-6f, -1f);

            var hRight = Stretch(Child(hero, "RightCol"), 329f, 26f, 26f, 26f);
            var hTitle = TextTop(hRight, "HeroTitle", "HALLOWEEN HARVEST", 35f, Vector2.zero, new Vector2(0f, 48f), Color.white, false);
            hTitle.rectTransform.anchorMin = new Vector2(0f, 1f);
            hTitle.rectTransform.anchorMax = new Vector2(1f, 1f);
            hTitle.rectTransform.sizeDelta = new Vector2(0f, 48f);
            hTitle.alignment = TextAlignmentOptions.Left;
            hTitle.enableAutoSizing = true;
            hTitle.fontSizeMin = 24f;
            hTitle.fontSizeMax = 35f;

            var chipsRow = PlaceTop(Child(hRight, "ModeChips"), new Vector2(0f, -62f), new Vector2(0f, 42f));
            chipsRow.anchorMin = new Vector2(0f, 1f);
            chipsRow.anchorMax = new Vector2(1f, 1f);
            chipsRow.sizeDelta = new Vector2(0f, 42f);
            var cHlg = Get<HorizontalLayoutGroup>(chipsRow.gameObject);
            cHlg.spacing = 13f;
            cHlg.childAlignment = TextAnchor.MiddleLeft;
            cHlg.childControlWidth = cHlg.childControlHeight = false;
            string[] modeNames = { "Home", "Map", "Gameplay" };
            float[] modeWidths = { 106f, 96f, 142f };
            var chipBgs = new Object[3];
            var chipLbls = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                var cRt = Place(Child(chipsRow, $"Chip_{modeNames[i]}"), Vector2.zero, new Vector2(modeWidths[i], 42f));
                chipBgs[i] = Img(cRt, "Meta/v4_meta_chip_mode.png", Color.white, false, false);
                var cLbl = TextStretch(cRt, "Label", modeNames[i], 19f, new Color32(153, 246, 228, 255), TextAlignmentOptions.Center, false);
                cLbl.verticalAlignment = VerticalAlignmentOptions.Middle;
                cLbl.rectTransform.offsetMin = new Vector2(6f, 1f);
                cLbl.rectTransform.offsetMax = new Vector2(-6f, -1f);
                chipLbls[i] = cLbl;
            }

            var hDesc = TextTop(hRight, "HeroDesc", "Spooky pond, lanterns & mist", 24f, new Vector2(0f, -128f), new Vector2(0f, 64f), new Color32(186, 230, 253, 255), false);
            hDesc.rectTransform.anchorMin = new Vector2(0f, 1f);
            hDesc.rectTransform.anchorMax = new Vector2(1f, 1f);
            hDesc.rectTransform.sizeDelta = new Vector2(0f, 64f);
            hDesc.alignment = TextAlignmentOptions.TopLeft;

            Material hBtnShadowMat = EnsureHeroButtonShadowMaterial();
            var hBtn = Btn(hRight, "HeroBtn", "Meta/v4_col_theme_btn_gold.png", Vector2.zero, new Vector2(0f, 101f));
            var hBtnRt = hBtn.GetComponent<RectTransform>();
            hBtnRt.anchorMin = new Vector2(0f, 0f);
            hBtnRt.anchorMax = new Vector2(1f, 0f);
            hBtnRt.pivot = new Vector2(0.5f, 0f);
            hBtnRt.anchoredPosition = new Vector2(0f, 46f);
            hBtnRt.sizeDelta = new Vector2(0f, 101f);
            var hBtnRowRt = Stretch(Child(hBtnRt, "ContentRow"), 12f, 18f, 12f, 4f);
            var hBtnRowHlg = Get<HorizontalLayoutGroup>(hBtnRowRt.gameObject);
            hBtnRowHlg.spacing = 8f;
            hBtnRowHlg.childAlignment = TextAnchor.MiddleCenter;
            hBtnRowHlg.childControlWidth = true;
            hBtnRowHlg.childControlHeight = false;
            hBtnRowHlg.childForceExpandWidth = false;
            hBtnRowHlg.childForceExpandHeight = false;
            var hBtnLockRt = Child(hBtnRowRt, "LockIcon");
            hBtnLockRt.sizeDelta = new Vector2(26f, 26f);
            var hBtnLockImg = Img(hBtnLockRt, "Icons/v4_icon_lock.png", new Color32(203, 213, 225, 255), false, true);
            var hBtnLockLe = Get<LayoutElement>(hBtnLockRt.gameObject);
            hBtnLockLe.preferredWidth = 26f;
            hBtnLockLe.preferredHeight = 26f;
            hBtnLockLe.minWidth = 26f;
            hBtnLockRt.gameObject.SetActive(false);
            var hBtnLblRt = Child(hBtnRowRt, "Label");
            hBtnLblRt.sizeDelta = new Vector2(0f, 60f);
            var hBtnLblTmp = Get<TextMeshProUGUI>(hBtnLblRt.gameObject);
            StyleText(hBtnLblTmp, 30f, Color.white, false, TextAlignmentOptions.Center);
            hBtnLblTmp.verticalAlignment = VerticalAlignmentOptions.Middle;
            hBtnLblTmp.textWrappingMode = TextWrappingModes.NoWrap;
            hBtnLblTmp.text = "1,000 Gems";
            if (hBtnShadowMat != null) hBtnLblTmp.fontSharedMaterial = hBtnShadowMat;

            var hSubRt = PlaceBottom(Child(hRight, "HeroSubBtn"), new Vector2(0f, 4f), new Vector2(0f, 36f));
            hSubRt.anchorMin = new Vector2(0f, 0f);
            hSubRt.anchorMax = new Vector2(1f, 0f);
            hSubRt.sizeDelta = new Vector2(0f, 36f);
            var hSubTxt = Get<TextMeshProUGUI>(hSubRt.gameObject);
            StyleText(hSubTxt, 22f, new Color32(148, 163, 184, 255), false, TextAlignmentOptions.Center);
            hSubTxt.text = "or $4.99";
            var hSubBtn = Get<Button>(hSubRt.gameObject);
            hSubBtn.targetGraphic = hSubTxt;

            // 2-Col Theme Grid (384x461 on 856w = Figma 175x210 ratio)
            var gridGo = LayoutContainer(content, "ColThemeGrid");
            var glg = Get<GridLayoutGroup>(gridGo.gameObject);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;
            glg.cellSize = new Vector2(384f, 461f);
            glg.spacing = new Vector2(26f, 26f);
            glg.childAlignment = TextAnchor.UpperCenter;

            var tpl = Place(Child(gridGo, "ColThemeCardTemplate"), Vector2.zero, new Vector2(384f, 461f));
            var tplImg = Img(tpl, "Meta/v4_col_theme_card_default.png", Color.white, true, false);
            var tplBtn = Get<Button>(tpl.gameObject);
            tplBtn.targetGraphic = tplImg;
            Get<UIButtonFx>(tpl.gameObject);

            var mask = StretchTop(Child(tpl, "PreviewMask"), 22f, 22f, -320f, -22f);
            Img(Stretch(Child(mask, "Preview")), "Themes/v4_theme_preview_default.png", Color.white, false, false);
            var colTitleRt = StretchTop(Child(tpl, "Title"), 14f, 14f, -378f, -332f);
            var colTitleTmp = Get<TextMeshProUGUI>(colTitleRt.gameObject);
            StyleText(colTitleTmp, 29f, Color.white, false, TextAlignmentOptions.Center);
            colTitleTmp.text = "Classic Zen";

            var stBadge = PlaceBottom(Child(tpl, "StatusBadge"), new Vector2(0f, 20f), new Vector2(160f, 50f));
            Img(stBadge, "Meta/v4_meta_status_equipped.png", Color.white, false, false);
            var badgeHlg = Get<HorizontalLayoutGroup>(stBadge.gameObject);
            badgeHlg.padding = new RectOffset(22, 22, 0, 0);
            badgeHlg.spacing = 8f;
            badgeHlg.childAlignment = TextAnchor.MiddleCenter;
            badgeHlg.childControlWidth = true;
            badgeHlg.childControlHeight = false;
            badgeHlg.childForceExpandWidth = false;
            badgeHlg.childForceExpandHeight = false;
            var badgeCsf = Get<ContentSizeFitter>(stBadge.gameObject);
            badgeCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            badgeCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            var stLock = Child(stBadge, "LockIcon");
            Img(stLock, "Icons/v4_icon_lock.png", new Color32(203, 213, 225, 255), false, true);
            var stLockLe = Get<LayoutElement>(stLock.gameObject);
            stLockLe.preferredWidth = 24f;
            stLockLe.preferredHeight = 24f;
            stLockLe.minWidth = 24f;
            stLock.gameObject.SetActive(false);

            var stLblRt = Child(stBadge, "Label");
            stLblRt.sizeDelta = new Vector2(0f, 44f);
            var stLbl = Get<TextMeshProUGUI>(stLblRt.gameObject);
            StyleText(stLbl, 20f, Color.white, false, TextAlignmentOptions.Center);
            stLbl.verticalAlignment = VerticalAlignmentOptions.Middle;
            stLbl.margin = Vector4.zero;
            stLbl.text = "EQUIPPED";
            stLbl.textWrappingMode = TextWrappingModes.NoWrap;
            tpl.gameObject.SetActive(false);

            var view = Get<CollectionThemesTabView>(panel.gameObject);
            var so = new SerializedObject(view);
            SetProp(so, "heroCardBg", heroBg);
            SetProp(so, "heroThumbImage", hThumb);
            SetProp(so, "heroChapterPillBg", hChPillBg);
            SetProp(so, "heroChapterText", hChTxt);
            SetProp(so, "heroTitleText", hTitle);
            SetObjectArray(so, "heroModeChipBgs", chipBgs);
            SetObjectArray(so, "heroModeChipLabels", chipLbls);
            SetProp(so, "heroDescText", hDesc);
            SetProp(so, "heroPrimaryBtn", hBtn);
            SetProp(so, "heroPrimaryBg", hBtn.GetComponent<Image>());
            SetProp(so, "heroBtnContentRow", hBtnRowRt);
            SetProp(so, "heroBtnLockIcon", hBtnLockImg);
            SetProp(so, "heroPrimaryLabel", hBtnLblTmp);
            SetProp(so, "heroSubIapBtn", hSubBtn);
            SetProp(so, "heroSubIapText", hSubTxt);
            SetProp(so, "buttonShadowMaterial", hBtnShadowMat);
            SetProp(so, "gridViewport", content);
            SetProp(so, "contentLayoutGroup", contentVlg);
            SetProp(so, "themeGrid", glg);
            SetProp(so, "cardTemplate", tpl.gameObject);
            SetProp(so, "btnGreenSprite", MetaSpr("v4_meta_pillbtn_green"));
            SetProp(so, "btnBlueSprite", MetaSpr("v4_meta_pillbtn_blue"));
            SetProp(so, "btnGoldSprite", MetaSpr("v4_meta_pillbtn_gold"));
            SetProp(so, "btnDisabledSprite", MetaSpr("v4_meta_pillbtn_locked"));
            SetProp(so, "heroCardBgSprite", MetaSpr("v4_col_theme_hero_bg"));
            SetProp(so, "heroGoldBtnSprite", MetaSpr("v4_col_theme_btn_gold"));
            SetProp(so, "cardSelectedSprite", MetaSpr("v4_col_theme_card_selected"));
            SetProp(so, "cardEquippedSprite", MetaSpr("v4_col_theme_card_equipped"));
            SetProp(so, "cardActiveChSprite", MetaSpr("v4_col_theme_card_active_ch"));
            SetProp(so, "cardDefaultSprite", MetaSpr("v4_col_theme_card_default"));
            SetObjectArray(so, "chPillSprites", new Object[]
            {
                MetaSpr("v4_meta_ch_pill_1"),
                MetaSpr("v4_meta_ch_pill_2"),
                MetaSpr("v4_meta_ch_pill_3"),
                MetaSpr("v4_meta_ch_pill_4")
            });
            SetProp(so, "chipModeSprite", MetaSpr("v4_meta_chip_mode"));
            SetProp(so, "statusEquippedSprite", MetaSpr("v4_meta_status_equipped"));
            SetProp(so, "statusInShopSprite", MetaSpr("v4_meta_status_inshop"));
            SetProp(so, "statusActiveChSprite", MetaSpr("v4_meta_status_activech"));
            SetProp(so, "statusLockedSprite", MetaSpr("v4_meta_status_locked"));
            SetProp(so, "lockIconSprite", Spr("Icons/v4_icon_lock.png"));
            SetProp(so, "checkIconSprite", MetaSpr("v4_meta_icon_check_sm"));

            panel.gameObject.SetActive(false);
            return view;
        }

        private static CollectionSfxTabView BuildCollectionSfxPanel(RectTransform root)
        {
            var panel = Stretch(Child(root, "SfxTabRoot"), 0f, 184f, 0f, 184f);
            var content = CreateVerticalScroll(panel, out _, 31, 31, 8, 24, 14f);

            var cHdrRow = LayoutBox(content, "CoreHeaderRow", 40f);
            var cHdr = TextLeft(cHdrRow, "Header", "CORE PACKS (1 / 15)", 26f, new Vector2(190f, 0f), new Vector2(380f, 34f), new Color32(107, 212, 255, 255), true);
            var shopBtnRt = PlaceRight(Child(cHdrRow, "ShopBtn"), new Vector2(-60f, 0f), new Vector2(120f, 36f));
            var shopBtnTxt = Get<TextMeshProUGUI>(shopBtnRt.gameObject);
            StyleText(shopBtnTxt, 23f, new Color32(255, 225, 77, 255), false, TextAlignmentOptions.Right);
            shopBtnTxt.text = "Shop →";
            var shopBtn = Get<Button>(shopBtnRt.gameObject);
            shopBtn.targetGraphic = shopBtnTxt;

            var coreGridGo = LayoutContainer(content, "CoreGrid");
            var glg = Get<GridLayoutGroup>(coreGridGo.gameObject);
            glg.cellSize = new Vector2(146f, 170f);
            glg.spacing = new Vector2(14f, 16f);
            glg.childAlignment = TextAnchor.UpperCenter;

            var tileTpl = Place(Child(coreGridGo, "CoreTileTemplate"), Vector2.zero, new Vector2(146f, 170f));
            var tileBg = Img(tileTpl, "Meta/v4_meta_sfx_tile_used.png", Color.white, true, false);
            var tileBtn = Get<Button>(tileTpl.gameObject);
            tileBtn.targetGraphic = tileBg;
            Get<UIButtonFx>(tileTpl.gameObject);
            Img(Place(Child(tileTpl, "Icon"), new Vector2(0f, 34f), new Vector2(68f, 68f)), "SoundPacks/v4_sfx_zen_classic.png", Color.white, false, true);
            Text(tileTpl, "Title", "Zen", 16f, new Vector2(0f, -24f), new Vector2(138f, 24f), Color.white, TextAlignmentOptions.Center, false);
            var tPill = PlaceBottom(Child(tileTpl, "StatusPill"), new Vector2(0f, 14f), new Vector2(120f, 34f));
            Img(tPill, "Meta/v4_meta_sfx_used_pill.png", Color.white, false, false);
            var tChk = PlaceLeft(Child(tPill, "CheckIcon"), new Vector2(20f, 0f), new Vector2(16f, 16f));
            Img(tChk, "Meta/v4_meta_icon_check_sm.png", Color.white, false, true);
            TextStretch(tPill, "Label", "USED", 16f, Color.white, TextAlignmentOptions.Center, false);
            tileTpl.gameObject.SetActive(false);

            var eHdrRow = LayoutBox(content, "ExclHeaderRow", 42f);
            var eHdr = TextLeft(eHdrRow, "Header", "CHAPTER EXCLUSIVE (0 / 3)", 26f, new Vector2(210f, 0f), new Vector2(420f, 34f), new Color32(255, 225, 77, 255), true);
            var eBadge = PlaceRight(Child(eHdrRow, "Badge"), new Vector2(-84f, 0f), new Vector2(168f, 38f));
            var eBadgeBg = Img(eBadge, "Meta/v4_meta_badge_24h.png", Color.white, false, false);
            TextStretch(eBadge, "Label", "24H BUNDLE", 17f, Color.white, TextAlignmentOptions.Center, false);

            var exclList = LayoutContainer(content, "ExclusiveList");
            var eVlg = Get<VerticalLayoutGroup>(exclList.gameObject);
            eVlg.spacing = 18f;
            eVlg.childControlWidth = true;
            eVlg.childControlHeight = true;
            eVlg.childForceExpandWidth = true;
            eVlg.childForceExpandHeight = false;

            var exclTpl = LayoutBox(exclList, "ExclusiveCardTemplate", 204f);
            var exBg = Img(exclTpl, "Meta/v4_meta_sfx_excl_ch2.png", Color.white, true, false);
            var exBtn = Get<Button>(exclTpl.gameObject);
            exBtn.targetGraphic = exBg;
            Get<UIButtonFx>(exclTpl.gameObject);
            var exBox = PlaceLeft(Child(exclTpl, "IconBox"), new Vector2(88f, 0f), new Vector2(138f, 138f));
            Img(exBox, "Meta/v4_meta_sfx_excl_icon_ch2.png", Color.white, false, false);
            Img(Stretch(Child(exBox, "Icon"), 10f, 10f, 10f, 10f), "SoundPacks/v4_sfx_theme_halloween_party.png", Color.white, false, true);
            var exTitle = TextTopLeft(exclTpl, "Title", "Halloween Spooky", 27f, Vector2.zero, Vector2.zero, Color.white, false);
            var exTitleRt = exTitle.rectTransform;
            exTitleRt.anchorMin = new Vector2(0f, 0.5f);
            exTitleRt.anchorMax = new Vector2(1f, 0.5f);
            exTitleRt.pivot = new Vector2(0.5f, 0.5f);
            exTitleRt.anchoredPosition = new Vector2(32f, 57f);
            exTitleRt.sizeDelta = new Vector2(-296f, 38f);
            exTitle.enableAutoSizing = true;
            exTitle.fontSizeMin = 20f;
            exTitle.fontSizeMax = 27f;
            exTitle.textWrappingMode = TextWrappingModes.NoWrap;
            exTitle.overflowMode = TextOverflowModes.Ellipsis;
            var stPill = Child(exclTpl, "StatusPill");
            stPill.anchorMin = new Vector2(0f, 0.5f);
            stPill.anchorMax = new Vector2(0f, 0.5f);
            stPill.pivot = new Vector2(0f, 0.5f);
            stPill.anchoredPosition = new Vector2(180f, 0f);
            stPill.sizeDelta = new Vector2(236f, 52f);
            Img(stPill, "Meta/v4_meta_pill_missed.png", Color.white, false, false);
            var stLock = PlaceLeft(Child(stPill, "LockIcon"), new Vector2(28f, 0f), new Vector2(20f, 20f));
            Img(stLock, "Icons/v4_icon_lock.png", Color.white, false, true);
            stLock.gameObject.SetActive(false);
            TextStretch(stPill, "Label", "Chapter 2 - Lv.30", 18f, Color.white, TextAlignmentOptions.Center, false);
            var exSub = TextTopLeft(exclTpl, "Subtitle", "Theremin & cauldron", 20f, Vector2.zero, Vector2.zero, new Color32(174, 215, 246, 255), false);
            var exSubRt = exSub.rectTransform;
            exSubRt.anchorMin = new Vector2(0f, 0.5f);
            exSubRt.anchorMax = new Vector2(1f, 0.5f);
            exSubRt.pivot = new Vector2(0.5f, 0.5f);
            exSubRt.anchoredPosition = new Vector2(32f, -57f);
            exSubRt.sizeDelta = new Vector2(-296f, 36f);
            exSub.enableAutoSizing = true;
            exSub.fontSizeMin = 16f;
            exSub.fontSizeMax = 24f;
            exSub.textWrappingMode = TextWrappingModes.NoWrap;
            exSub.overflowMode = TextOverflowModes.Ellipsis;
            var exPrevBtn = Btn(exclTpl, "PreviewBtn", "Meta/v4_meta_btn_play_circle.png", Vector2.zero, new Vector2(76f, 76f));
            exPrevBtn.GetComponent<RectTransform>().anchorMin = exPrevBtn.GetComponent<RectTransform>().anchorMax = new Vector2(1f, 0.5f);
            exPrevBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-64f, 0f);
            exclTpl.gameObject.SetActive(false);

            var footerTxt = TextLayout(content, "FooterNote", "EXCLUSIVE SFX - Never sold in Shop", 21f, new Color32(255, 225, 77, 255), false);
            footerTxt.alignment = TextAlignmentOptions.Center;

            var view = Get<CollectionSfxTabView>(panel.gameObject);
            var so = new SerializedObject(view);
            SetProp(so, "coreHeaderText", cHdr);
            SetProp(so, "shopShortcutButton", shopBtn);
            SetProp(so, "coreViewport", content);
            SetProp(so, "coreGrid", glg);
            SetProp(so, "coreTileTemplate", tileTpl.gameObject);
            SetProp(so, "exclusiveHeaderText", eHdr);
            SetProp(so, "exclusiveBadgeBg", eBadgeBg);
            SetProp(so, "exclusiveListRoot", exclList);
            SetProp(so, "exclusiveCardTemplate", exclTpl.gameObject);
            SetProp(so, "footerNoteText", footerTxt);
            SetProp(so, "tileUsedSprite", MetaSpr("v4_meta_sfx_tile_used"));
            SetProp(so, "tileOwnedSprite", MetaSpr("v4_meta_sfx_tile_owned"));
            SetProp(so, "tileLockedSprite", MetaSpr("v4_meta_sfx_tile_locked"));
            SetProp(so, "pillUsedSprite", MetaSpr("v4_meta_sfx_used_pill"));
            SetProp(so, "pillEquipSprite", MetaSpr("v4_meta_sfx_equip_pill"));
            SetProp(so, "pillPriceSprite", MetaSpr("v4_meta_sfx_price_pill"));
            SetProp(so, "badge24hSprite", MetaSpr("v4_meta_badge_24h"));
            SetProp(so, "exclCardCh2Sprite", MetaSpr("v4_meta_sfx_excl_ch2"));
            SetProp(so, "exclCardCh3Sprite", MetaSpr("v4_meta_sfx_excl_ch3"));
            SetProp(so, "exclCardCh4Sprite", MetaSpr("v4_meta_sfx_excl_ch4"));
            SetProp(so, "exclIconBgCh2Sprite", MetaSpr("v4_meta_sfx_excl_icon_ch2"));
            SetProp(so, "exclIconBgCh3Sprite", MetaSpr("v4_meta_sfx_excl_icon_ch3"));
            SetProp(so, "exclIconBgCh4Sprite", MetaSpr("v4_meta_sfx_excl_icon_ch4"));
            SetProp(so, "pillMissedSprite", MetaSpr("v4_meta_pill_missed"));
            SetProp(so, "pillChapterSprite", MetaSpr("v4_meta_pill_chapter"));
            SetProp(so, "playCircleSprite", MetaSpr("v4_meta_btn_play_circle"));
            SetProp(so, "checkIconSprite", MetaSpr("v4_meta_icon_check_sm"));
            SetProp(so, "lockIconSprite", Spr("Icons/v4_icon_lock.png"));

            panel.gameObject.SetActive(false);
            return view;
        }

        // ─────────────────────────── 6. Chapter Clear 24h Flash Sale Popup ───────────────────────────

        private static Sprite ThemeMetaSpr(string themeFolder, string key)
        {
            string file = key.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? key : key + ".png";
            if (!string.IsNullOrEmpty(themeFolder))
            {
                var themed = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/CarpFlow/Art/Themes_V4/{themeFolder}/{file}");
                if (themed != null) return themed;
            }
            return MetaSpr(key);
        }

        private static void WireChapterPalette(
            SerializedObject so, string propName, string frameKey, string themeFolder,
            Color dimCol, Color subCol, Color scrimCol, Color thumbBorderCol,
            Color tierCol, Color perkCol, Color oldPrCol, Color gemCol, Color footerCol)
        {
            var p = so.FindProperty(propName);
            if (p == null) return;
            p.FindPropertyRelative("frame").objectReferenceValue = MetaSpr(frameKey);
            p.FindPropertyRelative("basicCard").objectReferenceValue = ThemeMetaSpr(themeFolder, "v4_meta_popup_basic_card");
            p.FindPropertyRelative("bundleCard").objectReferenceValue = ThemeMetaSpr(themeFolder, "v4_meta_popup_bundle_card");
            p.FindPropertyRelative("timerPill").objectReferenceValue = ThemeMetaSpr(themeFolder, "v4_meta_popup_timer_pill");
            p.FindPropertyRelative("sfxStrip").objectReferenceValue = ThemeMetaSpr(themeFolder, "v4_meta_popup_sfx_strip");
            p.FindPropertyRelative("sfxPlayBtn").objectReferenceValue = ThemeMetaSpr(themeFolder, "v4_meta_popup_sfx_play_btn");
            p.FindPropertyRelative("tierBasic").objectReferenceValue = ThemeMetaSpr(themeFolder, "v4_meta_popup_tier_basic");
            p.FindPropertyRelative("itemSfx").objectReferenceValue = ThemeMetaSpr(themeFolder, "v4_meta_popup_item_sfx");
            p.FindPropertyRelative("itemBooster").objectReferenceValue = ThemeMetaSpr(themeFolder, "v4_meta_popup_item_booster");
            p.FindPropertyRelative("basicBtn").objectReferenceValue = ThemeMetaSpr(themeFolder, "v4_meta_popup_btn_basic");
            p.FindPropertyRelative("bundleBtn").objectReferenceValue = ThemeMetaSpr(themeFolder, "v4_meta_popup_btn_bundle");
            p.FindPropertyRelative("dimColor").colorValue = dimCol;
            p.FindPropertyRelative("subtitleColor").colorValue = subCol;
            p.FindPropertyRelative("scrimColor").colorValue = scrimCol;
            p.FindPropertyRelative("thumbBorderColor").colorValue = thumbBorderCol;
            p.FindPropertyRelative("tierBasicTextColor").colorValue = tierCol;
            p.FindPropertyRelative("perkTextColor").colorValue = perkCol;
            p.FindPropertyRelative("oldPriceColor").colorValue = oldPrCol;
            p.FindPropertyRelative("gemsLinkColor").colorValue = gemCol;
            p.FindPropertyRelative("footerColor").colorValue = footerCol;
        }

        private static void BuildChapterClearPopup(RectTransform canvasRoot)
        {
            DestroyImmediateIfExists(canvasRoot.Find("ChapterClearPopup"));

            var root = Stretch(Child(canvasRoot, "ChapterClearPopup"));
            var cg = Get<CanvasGroup>(root.gameObject);
            var dim = Stretch(Child(root, "Dim"));
            var dimImg = Img(dim, null, new Color32(5, 7, 20, 220), true, false);

            var panel = Place(Child(root, "Panel"), new Vector2(0f, 12f), new Vector2(786f, 1433f));
            var frameBgRt = Stretch(Child(panel, "FrameBg"), -66f, -102f, -66f, -34f);
            var panelBg = Img(frameBgRt, "Meta/v4_meta_popup_frame_ch2.png", Color.white, false, false);

            Material shadowMat = EnsureHeroButtonShadowMaterial();

            var hdrRibbon = PlaceTop(Child(panel, "Header"), new Vector2(0f, 70f), new Vector2(615f, 123f));
            Img(hdrRibbon, "Common/v4_ribbon_gold.png", Color.white, false, false);
            var hdrTitle = TextStretch(hdrRibbon, "Title", "CHAPTER 2 CLEAR!", 42f, Color.white, TextAlignmentOptions.Center, false);
            if (hdrTitle != null)
            {
                hdrTitle.enableAutoSizing = true;
                hdrTitle.fontSizeMin = 28f;
                hdrTitle.fontSizeMax = 42f;
                if (shadowMat != null) hdrTitle.fontSharedMaterial = shadowMat;
                hdrTitle.rectTransform.offsetMin = new Vector2(44f, 18f);
                hdrTitle.rectTransform.offsetMax = new Vector2(-44f, -4f);
            }

            var closeBtn = Btn(panel, "CloseBtn", "Icons/v4_btn_close_red.png", Vector2.zero, new Vector2(80f, 80f));
            PlaceTopRight(closeBtn.GetComponent<RectTransform>(), new Vector2(-30f, 4f), new Vector2(80f, 80f));

            var hdrSub = TextTop(panel, "Subtitle", "Keep Forever!", 30f, new Vector2(0f, -66f), new Vector2(716f, 42f), new Color32(255, 216, 89, 255), false);
            if (hdrSub != null)
            {
                hdrSub.enableAutoSizing = true;
                hdrSub.fontSizeMin = 22f;
                hdrSub.fontSizeMax = 30f;
                hdrSub.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // Hero Banner (-127, 716 x 294) clipped by mask + crisp sibling golden border
            var banWrap = PlaceTop(Child(panel, "BannerWrap"), new Vector2(0f, -127f), new Vector2(716f, 294f));
            Img(banWrap, "Meta/v4_meta_preview_mask.png", Color.white, false, false);
            Get<Mask>(banWrap.gameObject).showMaskGraphic = false;
            var banImg = Img(Stretch(Child(banWrap, "BannerImage")), "Themes/v4_theme_banner_halloween.png", Color.white, false, false);

            var banScrimRt = PlaceBottom(Child(banWrap, "BannerScrim"), Vector2.zero, new Vector2(716f, 128f));
            var banScrimImg = Img(banScrimRt, "Meta/v4_meta_popup_banner_scrim.png", new Color32(10, 7, 26, 255), false, false);

            var offerPill = PlaceTopLeft(Child(banWrap, "OfferPill"), new Vector2(94f, -42f), new Vector2(152f, 48f));
            Img(offerPill, "Common/v4_pill_red.png", Color.white, false, false);
            var offerTag = TextStretch(offerPill, "Label", "24H OFFER", 21f, Color.white, TextAlignmentOptions.Center, false);
            if (offerTag != null)
            {
                offerTag.rectTransform.offsetMin = new Vector2(8f, 2f);
                offerTag.rectTransform.offsetMax = new Vector2(-8f, -2f);
            }

            var timerPill = PlaceTopRight(Child(banWrap, "TimerPill"), new Vector2(-114f, -42f), new Vector2(196f, 48f));
            var timerPillBg = Img(timerPill, "Meta/v4_meta_popup_timer_pill.png", Color.white, false, false);
            var timerHlg = Get<HorizontalLayoutGroup>(timerPill.gameObject);
            timerHlg.padding = new RectOffset(14, 14, 0, 0);
            timerHlg.spacing = 8f;
            timerHlg.childAlignment = TextAnchor.MiddleCenter;
            timerHlg.childControlWidth = false;
            timerHlg.childControlHeight = false;
            timerHlg.childForceExpandWidth = false;
            timerHlg.childForceExpandHeight = false;
            var clockRt = Child(timerPill, "ClockIcon");
            clockRt.sizeDelta = new Vector2(22f, 22f);
            Img(clockRt, "Meta/v4_meta_icon_clock_gold.png", Color.white, false, true);
            var timerLblRt = Child(timerPill, "Label");
            timerLblRt.sizeDelta = new Vector2(118f, 36f);
            var timerTxt = Get<TextMeshProUGUI>(timerLblRt.gameObject);
            StyleText(timerTxt, 20f, new Color32(255, 224, 102, 255), false, TextAlignmentOptions.Center);
            timerTxt.text = "23:59:59";
            timerTxt.textWrappingMode = TextWrappingModes.NoWrap;

            var sfxStrip = PlaceBottom(Child(banWrap, "SoundStrip"), new Vector2(0f, 18f), new Vector2(672f, 79f));
            var sfxStripBg = Img(sfxStrip, "Meta/v4_meta_popup_sfx_strip.png", Color.white, false, false);
            var sfxIcon = Img(PlaceLeft(Child(sfxStrip, "Icon"), new Vector2(44f, 0f), new Vector2(64f, 64f)), "SoundPacks/v4_sfx_theme_halloween_party.png", Color.white, false, true);
            var sfxTitle = TextLeft(sfxStrip, "Title", "Spooky Sound Pack", 25f, new Vector2(315f, 0f), new Vector2(450f, 44f), Color.white, false);
            if (sfxTitle != null)
            {
                sfxTitle.enableAutoSizing = true;
                sfxTitle.fontSizeMin = 18f;
                sfxTitle.fontSizeMax = 25f;
                sfxTitle.textWrappingMode = TextWrappingModes.NoWrap;
            }
            var sfxPrevBtn = Btn(sfxStrip, "PreviewBtn", "Meta/v4_meta_popup_sfx_play_btn.png", Vector2.zero, new Vector2(96f, 48f));
            PlaceRight(sfxPrevBtn.GetComponent<RectTransform>(), new Vector2(-60f, 0f), new Vector2(96f, 48f));
            sfxPrevBtn.GetComponent<Image>().type = Image.Type.Simple;

            var banBorderRt = PlaceTop(Child(panel, "BannerBorder"), new Vector2(0f, -127f), new Vector2(716f, 294f));
            Img(banBorderRt, "Meta/v4_meta_popup_banner_border.png", Color.white, false, false);

            // Dual Cards Row (-465, 716 x 808): both BasicCard & BundleCard enforced equal 343px width via LayoutElement
            var cardsRow = PlaceTop(Child(panel, "CardsRow"), new Vector2(0f, -465f), new Vector2(716f, 808f));
            var cHlg = Get<HorizontalLayoutGroup>(cardsRow.gameObject);
            cHlg.spacing = 30f;
            cHlg.childControlWidth = cHlg.childControlHeight = true;
            cHlg.childForceExpandWidth = cHlg.childForceExpandHeight = true;

            // Basic Card (343 x 808)
            var basicCard = Child(cardsRow, "BasicCard");
            basicCard.sizeDelta = new Vector2(343f, 808f);
            var basicLe = Get<LayoutElement>(basicCard.gameObject);
            basicLe.minWidth = 0f;
            basicLe.preferredWidth = 343f;
            basicLe.flexibleWidth = 1f;
            var basicBg = Img(basicCard, "Meta/v4_meta_popup_basic_card.png", Color.white, false, false);
            basicBg.pixelsPerUnitMultiplier = 1.37f;
            var tierBasic = PlaceTop(Child(basicCard, "Tier"), new Vector2(0f, -32f), new Vector2(118f, 44f));
            var tierBasicBg = Img(tierBasic, "Meta/v4_meta_popup_tier_basic.png", Color.white, false, false);
            var tierBasicLbl = TextStretch(tierBasic, "Label", "BASIC", 19f, new Color32(232, 219, 249, 255), TextAlignmentOptions.Center, false);

            var bThumbWrap = PlaceTop(Child(basicCard, "ThumbWrap"), new Vector2(0f, -98f), new Vector2(246f, 202f));
            Img(bThumbWrap, "Meta/v4_meta_preview_mask.png", Color.white, false, false);
            Get<Mask>(bThumbWrap.gameObject).showMaskGraphic = false;
            var bThumb = Img(Stretch(Child(bThumbWrap, "Thumb")), "Themes/v4_theme_preview_halloween.png", Color.white, false, false);
            var bThumbBorder = Img(PlaceTop(Child(basicCard, "ThumbBorder"), new Vector2(0f, -98f), new Vector2(246f, 202f)), "Meta/v4_meta_popup_thumb_border.png", new Color32(167, 139, 250, 255), false, false);

            var bName = TextTop(basicCard, "ThemeName", "Halloween Harvest", 27f, new Vector2(0f, -320f), new Vector2(300f, 42f), Color.white, false);
            if (bName != null)
            {
                bName.enableAutoSizing = true;
                bName.fontSizeMin = 20f;
                bName.fontSizeMax = 27f;
                bName.textWrappingMode = TextWrappingModes.NoWrap;
            }

            var perksBox = PlaceTop(Child(basicCard, "PerksList"), new Vector2(0f, -378f), new Vector2(290f, 124f));
            var pVlg = Get<VerticalLayoutGroup>(perksBox.gameObject);
            pVlg.spacing = 4f;
            pVlg.childControlWidth = true;
            pVlg.childControlHeight = true;
            pVlg.childForceExpandHeight = false;
            string[] perkLines = { "Theme Effect", "Permanent Unlock", "All Game Modes" };
            var perkLblObjs = new Object[perkLines.Length];
            var perkChkObjs = new Object[perkLines.Length];
            Color32 perkCol = new Color32(203, 213, 225, 255);
            for (int i = 0; i < perkLines.Length; i++)
            {
                var pRow = LayoutBox(perksBox, $"Perk_{i}", 38f);
                var pRowHlg = Get<HorizontalLayoutGroup>(pRow.gameObject);
                pRowHlg.padding = new RectOffset(8, 0, 0, 0);
                pRowHlg.spacing = 10f;
                pRowHlg.childAlignment = TextAnchor.MiddleLeft;
                pRowHlg.childControlWidth = false;
                pRowHlg.childControlHeight = false;
                pRowHlg.childForceExpandWidth = false;
                pRowHlg.childForceExpandHeight = false;
                var chkRt = Child(pRow, "Chk");
                chkRt.sizeDelta = new Vector2(20f, 20f);
                perkChkObjs[i] = Img(chkRt, "Meta/v4_meta_icon_check_sm.png", perkCol, false, true);
                var lblRt = Child(pRow, "Label");
                lblRt.sizeDelta = new Vector2(244f, 36f);
                var pTxt = Get<TextMeshProUGUI>(lblRt.gameObject);
                StyleText(pTxt, 22f, perkCol, false, TextAlignmentOptions.MidlineLeft);
                pTxt.text = perkLines[i];
                pTxt.enableAutoSizing = true;
                pTxt.fontSizeMin = 18f;
                pTxt.fontSizeMax = 22f;
                pTxt.textWrappingMode = TextWrappingModes.NoWrap;
                perkLblObjs[i] = pTxt;
            }

            var bOldPrice = TextTop(basicCard, "OldPrice", "$4.99", 25f, new Vector2(0f, -568f), new Vector2(290f, 36f), new Color32(148, 163, 184, 255), false);
            bOldPrice.fontStyle = FontStyles.Strikethrough;
            var bIapBtn = Btn(basicCard, "BuyIapBtn", "Meta/v4_meta_popup_btn_basic.png", Vector2.zero, new Vector2(290f, 110f), "$2.99", 35f);
            PlaceTop(bIapBtn.GetComponent<RectTransform>(), new Vector2(0f, -614f), new Vector2(290f, 110f));
            bIapBtn.GetComponent<Image>().type = Image.Type.Simple;
            var bIapLbl = bIapBtn.transform.Find("Label")?.GetComponent<TMP_Text>();
            if (bIapLbl != null)
            {
                if (shadowMat != null) bIapLbl.fontSharedMaterial = shadowMat;
                bIapLbl.rectTransform.offsetMin = new Vector2(12f, 20f);
                bIapLbl.rectTransform.offsetMax = new Vector2(-12f, -10f);
            }

            var bGemLinkRt = PlaceTop(Child(basicCard, "BuyGemsBtn"), new Vector2(0f, -734f), new Vector2(290f, 42f));
            var bGemLinkTxt = TextStretch(bGemLinkRt, "Label", "or 650 Gems", 22f, new Color32(216, 194, 245, 255), TextAlignmentOptions.Center, false);
            var bGemBtn = Get<Button>(bGemLinkRt.gameObject);
            bGemBtn.targetGraphic = bGemLinkTxt;
            Get<UIButtonFx>(bGemLinkRt.gameObject);

            // Bundle Card (343 x 808)
            var bundleCard = Child(cardsRow, "BundleCard");
            bundleCard.sizeDelta = new Vector2(343f, 808f);
            var bundleLe = Get<LayoutElement>(bundleCard.gameObject);
            bundleLe.minWidth = 0f;
            bundleLe.preferredWidth = 343f;
            bundleLe.flexibleWidth = 1f;
            var bundleBg = Img(bundleCard, "Meta/v4_meta_popup_bundle_card.png", Color.white, false, false);
            bundleBg.pixelsPerUnitMultiplier = 1.37f;

            var bestTag = PlaceTop(Child(bundleCard, "BestTag"), new Vector2(0f, 28f), new Vector2(224f, 48f));
            var bestTagBg = Img(bestTag, "Meta/v4_meta_popup_best_tag.png", Color.white, false, false);
            var bestHlg = Get<HorizontalLayoutGroup>(bestTag.gameObject);
            bestHlg.padding = new RectOffset(16, 16, 0, 0);
            bestHlg.spacing = 8f;
            bestHlg.childAlignment = TextAnchor.MiddleCenter;
            bestHlg.childControlWidth = false;
            bestHlg.childControlHeight = false;
            bestHlg.childForceExpandWidth = false;
            bestHlg.childForceExpandHeight = false;
            var starRt = Child(bestTag, "StarIcon");
            starRt.sizeDelta = new Vector2(20f, 20f);
            Img(starRt, "Meta/v4_meta_icon_star_white.png", Color.white, false, true);
            var bestLblRt = Child(bestTag, "Label");
            bestLblRt.sizeDelta = new Vector2(142f, 36f);
            var bestTagLbl = Get<TextMeshProUGUI>(bestLblRt.gameObject);
            StyleText(bestTagLbl, 19f, Color.white, true, TextAlignmentOptions.Center);
            bestTagLbl.text = "BEST VALUE";
            bestTagLbl.textWrappingMode = TextWrappingModes.NoWrap;

            var tierBundle = PlaceTop(Child(bundleCard, "Tier"), new Vector2(0f, -32f), new Vector2(142f, 44f));
            var tierBundleBg = Img(tierBundle, "Meta/v4_meta_popup_tier_bundle.png", Color.white, false, false);
            TextStretch(tierBundle, "Label", "BUNDLE", 19f, new Color32(253, 230, 138, 255), TextAlignmentOptions.Center, false);

            var bdThumbWrap = PlaceTopLeft(Child(bundleCard, "ThumbWrap"), new Vector2(93f, -159f), new Vector2(118f, 118f));
            Img(bdThumbWrap, "Meta/v4_meta_preview_mask.png", Color.white, false, false);
            Get<Mask>(bdThumbWrap.gameObject).showMaskGraphic = false;
            var bdThumb = Img(Stretch(Child(bdThumbWrap, "Thumb")), "Themes/v4_theme_preview_halloween.png", Color.white, false, false);
            var bdThumbBorder = Img(PlaceTopLeft(Child(bundleCard, "ThumbBorder"), new Vector2(93f, -159f), new Vector2(118f, 118f)), "Meta/v4_meta_popup_thumb_border.png", new Color32(167, 139, 250, 255), false, false);

            var bdTName = TextTopLeft(bundleCard, "ThemeName", "Halloween\nHarvest", 27f, new Vector2(244f, -159f), new Vector2(152f, 96f), Color.white, false);
            if (bdTName != null)
            {
                bdTName.alignment = TextAlignmentOptions.MidlineLeft;
                bdTName.enableAutoSizing = true;
                bdTName.fontSizeMin = 20f;
                bdTName.fontSizeMax = 27f;
                bdTName.lineSpacing = 8f;
                bdTName.textWrappingMode = TextWrappingModes.Normal;
            }

            var itemSfx = PlaceTop(Child(bundleCard, "ItemSfx"), new Vector2(0f, -292f), new Vector2(290f, 97f));
            var itemSfxBg = Img(itemSfx, "Meta/v4_meta_popup_item_sfx.png", Color.white, false, false);
            var bdSfx = Img(PlaceLeft(Child(itemSfx, "SfxThumb"), new Vector2(44f, 0f), new Vector2(82f, 82f)), "SoundPacks/v4_sfx_theme_halloween_party.png", Color.white, false, true);
            var bdSName = TextLeft(itemSfx, "SfxName", "Spooky Pack", 24f, new Vector2(182f, 0f), new Vector2(180f, 60f), new Color32(255, 213, 79, 255), false);
            if (bdSName != null)
            {
                bdSName.enableAutoSizing = true;
                bdSName.fontSizeMin = 18f;
                bdSName.fontSizeMax = 24f;
                bdSName.alignment = TextAlignmentOptions.MidlineLeft;
            }

            var itemBoost = PlaceTop(Child(bundleCard, "ItemBooster"), new Vector2(0f, -400f), new Vector2(290f, 114f));
            var itemBoostBg = Img(itemBoost, "Meta/v4_meta_popup_item_booster.png", Color.white, false, false);
            Img(PlaceLeft(Child(itemBoost, "Boost1"), new Vector2(46f, 0f), new Vector2(68f, 68f)), "Boosters/v4_booster_art_ascend.png", Color.white, false, true);
            Img(PlaceLeft(Child(itemBoost, "Boost2"), new Vector2(104f, 0f), new Vector2(48f, 68f)), "Boosters/v4_booster_art_rainbow.png", Color.white, false, true);
            var bdBoost = TextLeft(itemBoost, "Boosters", "×2 Boosters", 23f, new Vector2(208f, 0f), new Vector2(136f, 46f), new Color32(167, 243, 208, 255), false);
            if (bdBoost != null)
            {
                bdBoost.enableAutoSizing = true;
                bdBoost.fontSizeMin = 18f;
                bdBoost.fontSizeMax = 23f;
                bdBoost.alignment = TextAlignmentOptions.MidlineLeft;
                bdBoost.textWrappingMode = TextWrappingModes.NoWrap;
            }

            var bdOldPrice = TextTop(bundleCard, "OldPrice", "$6.99", 25f, new Vector2(0f, -568f), new Vector2(290f, 36f), new Color32(203, 213, 225, 255), false);
            bdOldPrice.fontStyle = FontStyles.Strikethrough;
            var bdIapBtn = Btn(bundleCard, "BuyIapBtn", "Meta/v4_meta_popup_btn_bundle.png", Vector2.zero, new Vector2(290f, 110f), "$3.99", 35f);
            PlaceTop(bdIapBtn.GetComponent<RectTransform>(), new Vector2(0f, -614f), new Vector2(290f, 110f));
            bdIapBtn.GetComponent<Image>().type = Image.Type.Simple;
            var bdIapLbl = bdIapBtn.transform.Find("Label")?.GetComponent<TMP_Text>();
            if (bdIapLbl != null)
            {
                if (shadowMat != null) bdIapLbl.fontSharedMaterial = shadowMat;
                bdIapLbl.rectTransform.offsetMin = new Vector2(12f, 20f);
                bdIapLbl.rectTransform.offsetMax = new Vector2(-12f, -10f);
            }
            var bdSave = TextTop(bundleCard, "SaveLabel", "SAVE 43%", 22f, new Vector2(0f, -734f), new Vector2(290f, 42f), new Color32(110, 231, 183, 255), false);

            var popFooter = TextBottom(panel, "FooterNote", "Later in Shop: Theme $4.99 (1,000 Gems)\nSound Pack 24h Only", 22f, new Vector2(0f, 44f), new Vector2(716f, 68f), new Color32(213, 190, 244, 255));
            if (popFooter != null)
            {
                popFooter.alignment = TextAlignmentOptions.Center;
                popFooter.enableAutoSizing = true;
                popFooter.fontSizeMin = 18f;
                popFooter.fontSizeMax = 22f;
            }

            var popup = Get<ChapterClearPopup>(root.gameObject);
            var so = new SerializedObject(popup);
            SetProp(so, "panel", panel);
            SetProp(so, "dimOverlay", dimImg);
            SetProp(so, "panelBackground", panelBg);
            SetProp(so, "headerTitleText", hdrTitle);
            SetProp(so, "headerSubtitleText", hdrSub);
            SetProp(so, "closeButton", closeBtn);
            SetProp(so, "bannerImage", banImg);
            SetProp(so, "bannerScrimImage", banScrimImg);
            SetProp(so, "offerTagText", offerTag);
            SetProp(so, "countdownText", timerTxt);
            SetProp(so, "soundIconImage", sfxIcon);
            SetProp(so, "soundTitleText", sfxTitle);
            SetProp(so, "soundPreviewButton", sfxPrevBtn);
            SetProp(so, "basicCardBg", basicBg);
            SetProp(so, "basicThemeThumb", bThumb);
            SetProp(so, "basicThumbBorder", bThumbBorder);
            SetProp(so, "tierBasicText", tierBasicLbl);
            SetProp(so, "basicThemeNameText", bName);
            SetObjectArray(so, "perkTexts", perkLblObjs);
            SetObjectArray(so, "perkCheckIcons", perkChkObjs);
            SetProp(so, "basicOldPriceText", bOldPrice);
            SetProp(so, "basicPriceText", bIapLbl);
            SetProp(so, "basicIapButton", bIapBtn);
            SetProp(so, "basicGemsButton", bGemBtn);
            SetProp(so, "basicGemsLinkButton", bGemBtn);
            SetProp(so, "basicGemsText", bGemLinkTxt);
            SetProp(so, "bundleCardBg", bundleBg);
            SetProp(so, "bundleThemeThumb", bdThumb);
            SetProp(so, "bundleThumbBorder", bdThumbBorder);
            SetProp(so, "bundleSoundThumb", bdSfx);
            SetProp(so, "bundleThemeNameText", bdTName);
            SetProp(so, "bundleSoundNameText", bdSName);
            SetProp(so, "bundleBoosterText", bdBoost);
            SetProp(so, "bundleIapButton", bdIapBtn);
            SetProp(so, "bundlePriceText", bdIapLbl);
            SetProp(so, "timerPillBg", timerPillBg);
            SetProp(so, "sfxStripBg", sfxStripBg);
            SetProp(so, "sfxPlayBtnBg", sfxPrevBtn.GetComponent<Image>());
            SetProp(so, "bestTagBg", bestTagBg);
            SetProp(so, "tierBasicBg", tierBasicBg);
            SetProp(so, "tierBundleBg", tierBundleBg);
            SetProp(so, "itemSfxBg", itemSfxBg);
            SetProp(so, "itemBoosterBg", itemBoostBg);
            SetProp(so, "basicIapBtnBg", bIapBtn.GetComponent<Image>());
            SetProp(so, "bundleIapBtnBg", bdIapBtn.GetComponent<Image>());
            SetProp(so, "bundleOldPriceText", bdOldPrice);
            SetProp(so, "bundleSaveText", bdSave);
            SetProp(so, "footerNoteText", popFooter);

            WireChapterPalette(so, "classicPalette", "v4_meta_popup_frame_ch2", null,
                new Color32(5, 7, 20, 220), new Color32(255, 216, 89, 255), new Color32(10, 7, 26, 255), new Color32(167, 139, 250, 255),
                new Color32(221, 214, 254, 255), new Color32(203, 213, 225, 255), new Color32(148, 163, 184, 255), new Color32(186, 230, 253, 255), new Color32(196, 181, 253, 255));
            WireChapterPalette(so, "ch2Palette", "v4_meta_popup_frame_ch2", "Halloween",
                new Color32(21, 11, 35, 220), new Color32(255, 216, 89, 255), new Color32(21, 12, 34, 255), new Color32(167, 139, 250, 255),
                new Color32(232, 219, 249, 255), new Color32(210, 185, 244, 255), new Color32(210, 185, 244, 255), new Color32(216, 194, 245, 255), new Color32(213, 190, 244, 255));
            WireChapterPalette(so, "ch3Palette", "v4_meta_popup_frame_ch3", "Christmas",
                new Color32(12, 29, 34, 220), new Color32(255, 240, 184, 255), new Color32(12, 29, 34, 255), new Color32(145, 221, 244, 255),
                new Color32(217, 243, 251, 255), new Color32(181, 232, 248, 255), new Color32(181, 232, 248, 255), new Color32(190, 235, 249, 255), new Color32(186, 234, 248, 255));
            WireChapterPalette(so, "ch4Palette", "v4_meta_popup_frame_ch4", "Tet",
                new Color32(32, 9, 12, 220), new Color32(255, 240, 184, 255), new Color32(31, 10, 12, 255), new Color32(244, 211, 144, 255),
                new Color32(250, 238, 218, 255), new Color32(246, 223, 182, 255), new Color32(245, 219, 173, 255), new Color32(247, 227, 192, 255), new Color32(247, 225, 187, 255));

            SetProp(so, "frameCh2Sprite", MetaSpr("v4_meta_popup_frame_ch2"));
            SetProp(so, "frameCh3Sprite", MetaSpr("v4_meta_popup_frame_ch3"));
            SetProp(so, "frameCh4Sprite", MetaSpr("v4_meta_popup_frame_ch4"));
            SetProp(so, "basicCardSprite", MetaSpr("v4_meta_popup_basic_card"));
            SetProp(so, "bundleCardSprite", MetaSpr("v4_meta_popup_bundle_card"));
            SetProp(so, "bestTagSprite", MetaSpr("v4_meta_popup_best_tag"));
            SetProp(so, "tierBasicSprite", MetaSpr("v4_meta_popup_tier_basic"));
            SetProp(so, "tierBundleSprite", MetaSpr("v4_meta_popup_tier_bundle"));
            SetProp(so, "sfxStripSprite", MetaSpr("v4_meta_popup_sfx_strip"));
            SetProp(so, "sfxPlayBtnSprite", MetaSpr("v4_meta_popup_sfx_play_btn"));
            SetProp(so, "timerPillSprite", MetaSpr("v4_meta_popup_timer_pill"));
            SetProp(so, "itemSfxBgSprite", MetaSpr("v4_meta_popup_item_sfx"));
            SetProp(so, "itemBoosterBgSprite", MetaSpr("v4_meta_popup_item_booster"));
            SetProp(so, "btnBlueSprite", MetaSpr("v4_meta_popup_btn_basic"));
            SetProp(so, "btnGreenSprite", MetaSpr("v4_meta_popup_btn_bundle"));

            root.gameObject.SetActive(false);
        }

        private static void BuildThemeUnlockedPopup(RectTransform canvasRoot)
        {
            if (canvasRoot == null) return;
            DestroyImmediateIfExists(canvasRoot.Find("ThemeUnlockedPopup"));

            var root = Stretch(Child(canvasRoot, "ThemeUnlockedPopup"));
            var clearTr = canvasRoot.Find("ChapterClearPopup");
            if (clearTr != null)
            {
                root.SetSiblingIndex(clearTr.GetSiblingIndex() + 1);
            }

            Get<CanvasGroup>(root.gameObject);
            var dim = Stretch(Child(root, "Dim"));
            var dimImg = Img(dim, null, new Color32(5, 7, 20, 224), true, false);

            var backGlow = Place(Child(root, "BackGlow"), new Vector2(0f, 202f), new Vector2(834f, 834f));
            var backGlowImg = Img(backGlow, "Meta/v4_meta_theme_unlock_glow.png", Color.white, false, true);

            var panel = Place(Child(root, "Panel"), new Vector2(0f, 26f), new Vector2(759f, 1071f));
            var modalBgRt = Stretch(Child(panel, "ModalBg"), -35f, -35f, -35f, -35f);
            var modalBgImg = Img(modalBgRt, "Meta/v4_meta_theme_unlock_modal.png", Color.white, false, false);

            var sunburstRt = PlaceTop(Child(panel, "Sunburst"), new Vector2(0f, -9f), new Vector2(742f, 614f));
            var sunburstImg = Img(sunburstRt, "Meta/v4_meta_theme_unlock_sunburst.png", Color.white, false, false);

            Material shadowMat = EnsureHeroButtonShadowMaterial();

            var hdrRibbon = PlaceTop(Child(panel, "HeaderRibbon"), new Vector2(0f, 61f), new Vector2(615f, 123f));
            var hdrRibbonImg = Img(hdrRibbon, "Common/v4_ribbon_gold.png", Color.white, false, false);
            var hdrTitle = TextStretch(hdrRibbon, "Title", "THEME UNLOCKED!", 42f, Color.white, TextAlignmentOptions.Center, false);
            if (hdrTitle != null)
            {
                hdrTitle.enableAutoSizing = true;
                hdrTitle.fontSizeMin = 28f;
                hdrTitle.fontSizeMax = 42f;
                if (shadowMat != null) hdrTitle.fontSharedMaterial = shadowMat;
                hdrTitle.rectTransform.offsetMin = new Vector2(48f, 22f);
                hdrTitle.rectTransform.offsetMax = new Vector2(-48f, -6f);
            }

            var closeBtn = Btn(panel, "CloseBtn", "Icons/v4_btn_close_red.png", Vector2.zero, new Vector2(84f, 84f));
            PlaceTopRight(closeBtn.GetComponent<RectTransform>(), new Vector2(-28f, -2f), new Vector2(84f, 84f));

            var heroWrap = PlaceTop(Child(panel, "HeroArtWrap"), new Vector2(0f, -97f), new Vector2(654f, 452f));
            var heroArtImg = Img(Stretch(Child(heroWrap, "HeroArt"), -35f, -35f, -35f, -35f), "Themes/v4_theme_unlock_art_halloween.png", Color.white, false, false);

            var permPill = Child(heroWrap, "PermanentPill");
            permPill.anchorMin = permPill.anchorMax = new Vector2(0f, 1f);
            permPill.pivot = new Vector2(0f, 1f);
            permPill.anchoredPosition = new Vector2(21f, -21f);
            permPill.sizeDelta = new Vector2(176f, 44f);
            var permBgImg = Img(permPill, "Meta/v4_meta_theme_unlock_perm_pill.png", Color.white, false, false);
            var permHlg = Get<HorizontalLayoutGroup>(permPill.gameObject);
            permHlg.padding = new RectOffset(20, 20, 0, 0);
            permHlg.childAlignment = TextAnchor.MiddleCenter;
            permHlg.childControlWidth = true;
            permHlg.childControlHeight = false;
            permHlg.childForceExpandWidth = false;
            permHlg.childForceExpandHeight = false;
            var permCsf = Get<ContentSizeFitter>(permPill.gameObject);
            permCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            permCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
            var permLblRt = Child(permPill, "Label");
            permLblRt.sizeDelta = new Vector2(0f, 40f);
            var permLbl = Get<TextMeshProUGUI>(permLblRt.gameObject);
            StyleText(permLbl, 22f, Color.white, false, TextAlignmentOptions.Center);
            permLbl.text = "PERMANENT";
            permLbl.textWrappingMode = TextWrappingModes.NoWrap;

            var sparkleTr = PlaceTopRight(Child(panel, "SparkleTR"), new Vector2(-62f, -105f), new Vector2(53f, 53f));
            Img(sparkleTr, "Meta/v4_meta_theme_unlock_sparkle_tr.png", Color.white, false, true);

            var sparkleBl = PlaceTopLeft(Child(panel, "SparkleBL"), new Vector2(55f, -538f), new Vector2(40f, 40f));
            Img(sparkleBl, "Meta/v4_meta_theme_unlock_sparkle_bl.png", Color.white, false, true);

            var themeTitle = TextTop(panel, "ThemeTitle", "Halloween Harvest", 50f, new Vector2(0f, -579f), new Vector2(688f, 70f), Color.white, false);
            if (themeTitle != null)
            {
                themeTitle.enableAutoSizing = true;
                themeTitle.fontSizeMin = 34f;
                themeTitle.fontSizeMax = 50f;
                if (shadowMat != null) themeTitle.fontSharedMaterial = shadowMat;
            }

            var scopeChips = PlaceTop(Child(panel, "ScopeChips"), new Vector2(0f, -672f), new Vector2(688f, 58f));
            var scHlg = Get<HorizontalLayoutGroup>(scopeChips.gameObject);
            scHlg.spacing = 18f;
            scHlg.childAlignment = TextAnchor.MiddleCenter;
            scHlg.childControlWidth = true;
            scHlg.childControlHeight = false;
            scHlg.childForceExpandWidth = false;
            scHlg.childForceExpandHeight = false;

            string[] scopeNames = { "Home", "Map", "Gameplay" };
            string[] scopeIcons =
            {
                "Meta/v4_meta_icon_scope_home.png",
                "Meta/v4_meta_icon_scope_map.png",
                "Meta/v4_meta_icon_scope_gameplay.png"
            };
            var chipBgs = new Object[3];
            var chipLbls = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                var cRt = Child(scopeChips, $"Chip_{scopeNames[i]}");
                cRt.sizeDelta = new Vector2(180f, 58f);
                chipBgs[i] = Img(cRt, "Meta/v4_meta_theme_unlock_chip.png", Color.white, false, false);
                var cHlg = Get<HorizontalLayoutGroup>(cRt.gameObject);
                cHlg.padding = new RectOffset(22, 22, 0, 0);
                cHlg.spacing = 11f;
                cHlg.childAlignment = TextAnchor.MiddleCenter;
                cHlg.childControlWidth = true;
                cHlg.childControlHeight = false;
                cHlg.childForceExpandWidth = false;
                cHlg.childForceExpandHeight = false;
                var cCsf = Get<ContentSizeFitter>(cRt.gameObject);
                cCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                cCsf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

                var icRt = Child(cRt, "Icon");
                icRt.sizeDelta = new Vector2(29f, 29f);
                Img(icRt, scopeIcons[i], Color.white, false, true);
                var icLe = Get<LayoutElement>(icRt.gameObject);
                icLe.preferredWidth = 29f;
                icLe.preferredHeight = 29f;
                icLe.minWidth = 29f;

                var lblRt = Child(cRt, "Label");
                lblRt.sizeDelta = new Vector2(0f, 44f);
                var cLbl = Get<TextMeshProUGUI>(lblRt.gameObject);
                StyleText(cLbl, 26f, Color.white, false, TextAlignmentOptions.Center);
                cLbl.text = scopeNames[i];
                cLbl.textWrappingMode = TextWrappingModes.NoWrap;
                chipLbls[i] = cLbl;
            }

            var claimBtn = Btn(panel, "ClaimBtn", "Meta/v4_meta_theme_unlock_btn_green.png", Vector2.zero, new Vector2(518f, 140f), "Claim", 48f);
            PlaceTop(claimBtn.GetComponent<RectTransform>(), new Vector2(0f, -786f), new Vector2(518f, 140f));
            var claimLbl = claimBtn.transform.Find("Label")?.GetComponent<TMP_Text>();
            if (claimLbl != null)
            {
                if (shadowMat != null) claimLbl.fontSharedMaterial = shadowMat;
                claimLbl.rectTransform.offsetMin = new Vector2(8f, 22f);
                claimLbl.rectTransform.offsetMax = new Vector2(-8f, -10f);
            }

            var goColRt = PlaceTop(Child(panel, "GoToCollectionBtn"), new Vector2(0f, -952f), new Vector2(460f, 52f));
            var goColTxt = Get<TextMeshProUGUI>(goColRt.gameObject);
            StyleText(goColTxt, 29f, new Color32(199, 229, 255, 220), false, TextAlignmentOptions.Center);
            goColTxt.text = "<u>Go to COLLECTION</u>";
            goColTxt.raycastTarget = true;
            var goColBtn = Get<Button>(goColRt.gameObject);
            goColBtn.targetGraphic = goColTxt;
            Get<UIButtonFx>(goColRt.gameObject);

            var popup = Get<ThemeUnlockedPopup>(root.gameObject);
            var so = new SerializedObject(popup);
            SetProp(so, "panel", panel);
            SetProp(so, "dimOverlay", dimImg);
            SetProp(so, "backGlowImage", backGlowImg);
            SetProp(so, "modalBg", modalBgImg);
            SetProp(so, "sunburstImage", sunburstImg);
            SetProp(so, "ribbonBg", hdrRibbonImg);
            SetProp(so, "ribbonTitleText", hdrTitle);
            SetProp(so, "closeButton", closeBtn);
            SetProp(so, "heroArtImage", heroArtImg);
            SetProp(so, "permanentPillBg", permBgImg);
            SetProp(so, "permanentPillText", permLbl);
            SetProp(so, "sparkleTr", sparkleTr);
            SetProp(so, "sparkleBl", sparkleBl);
            SetProp(so, "themeTitleText", themeTitle);
            SetObjectArray(so, "scopeChipBgs", chipBgs);
            SetObjectArray(so, "scopeChipLabels", chipLbls);
            SetProp(so, "claimButton", claimBtn);
            SetProp(so, "claimBtnBg", claimBtn.GetComponent<Image>());
            SetProp(so, "claimBtnLabel", claimLbl);
            SetProp(so, "goToCollectionButton", goColBtn);
            SetProp(so, "goToCollectionText", goColTxt);
            SetProp(so, "modalSprite", MetaSpr("v4_meta_theme_unlock_modal"));
            SetProp(so, "sunburstSprite", MetaSpr("v4_meta_theme_unlock_sunburst"));
            SetProp(so, "chipSprite", MetaSpr("v4_meta_theme_unlock_chip"));
            SetProp(so, "permPillSprite", MetaSpr("v4_meta_theme_unlock_perm_pill"));
            SetProp(so, "claimBtnSprite", MetaSpr("v4_meta_theme_unlock_btn_green"));

            root.gameObject.SetActive(false);
        }

        private static void BuildChapterRoadmapPopup(RectTransform canvasRoot)
        {
            if (canvasRoot == null) return;
            DestroyImmediateIfExists(canvasRoot.Find("ChapterRoadmapPopup"));

            const float S = 2.195f;
            var root = Stretch(Child(canvasRoot, "ChapterRoadmapPopup"));
            var clearTr = canvasRoot.Find("ChapterClearPopup");
            if (clearTr != null)
            {
                root.SetSiblingIndex(clearTr.GetSiblingIndex() + 1);
            }

            Get<CanvasGroup>(root.gameObject);
            var dim = Stretch(Child(root, "Dim"));
            Img(dim, null, new Color(8f / 255f, 16f / 255f, 36f / 255f, 0.80f), true, false);

            var panel = Place(Child(root, "Panel"), new Vector2(0f, 15f * S), new Vector2(358f * S, 638f * S));
            float modalPad = 22f * S;
            var frameBgRt = Stretch(Child(panel, "FrameBg"), -modalPad, -modalPad, -modalPad, -modalPad);
            var modalBg = Img(frameBgRt, "Meta/v4_meta_roadmap_modal.png", Color.white, false, false);
            modalBg.type = Image.Type.Simple;

            // Header Ribbon (Figma: w=280, h=56, top=-24 inside 358x638)
            var hdrRibbon = PlaceTop(Child(panel, "Header"), new Vector2(0f, 24f * S), new Vector2(280f * S, 56f * S));
            var ribbonBg = Img(hdrRibbon, "Common/v4_ribbon_gold.png", Color.white, false, false);
            var hdrTitle = Text(hdrRibbon, "Title", "CHAPTER JOURNEY", 19.5f * S, new Vector2(0f, 4.5f * S), new Vector2(216f * S, 40f * S), Color.white, TextAlignmentOptions.Center, true);
            hdrTitle.enableAutoSizing = true;
            hdrTitle.fontSizeMin = 28f;
            hdrTitle.fontSizeMax = 19.5f * S;
            hdrTitle.textWrappingMode = TextWrappingModes.NoWrap;

            // Close Button (Figma: x=328, y=-14, size=38)
            var closeBtn = Btn(panel, "CloseBtn", "Icons/v4_btn_close_red.png", Vector2.zero, new Vector2(38f * S, 38f * S));
            PlaceTopRight(closeBtn.GetComponent<RectTransform>(), new Vector2(-11f * S, -5f * S), new Vector2(38f * S, 38f * S));

            // SummaryBar (Figma: x=16, y=42, w=326, h=40)
            var summaryRt = PlaceTop(Child(panel, "SummaryBar"), new Vector2(0f, -42f * S), new Vector2(326f * S, 40f * S));
            var summaryBg = Img(summaryRt, "Meta/v4_meta_roadmap_summary_bar.png", Color.white, false, false);
            summaryBg.type = Image.Type.Simple;

            var pinIcon = Img(PlaceLeft(Child(summaryRt, "MapPin"), new Vector2(14f * S + 7.5f * S, 0f), new Vector2(15f * S, 15f * S)), "Meta/v4_meta_roadmap_icon_mappin.png", Color.white, false, true);
            pinIcon.type = Image.Type.Simple;
            var chaptersProgTxt = TextLeft(summaryRt, "ChaptersLabel", "3 / 4 Chapters", 13f * S, new Vector2(35f * S + 80f * S, 0f), new Vector2(160f * S, 24f * S), Color.white, false);

            var starsGroup = PlaceRight(Child(summaryRt, "StarsGroup"), new Vector2(-14f * S - 72f * S, 0f), new Vector2(144f * S, 24f * S));
            var sgHlg = Get<HorizontalLayoutGroup>(starsGroup.gameObject);
            sgHlg.spacing = 5f * S;
            sgHlg.childAlignment = TextAnchor.MiddleRight;
            sgHlg.childControlWidth = false;
            sgHlg.childControlHeight = false;
            sgHlg.childForceExpandWidth = false;
            sgHlg.childForceExpandHeight = false;

            var summaryStarRt = Child(starsGroup, "StarSprite");
            summaryStarRt.sizeDelta = new Vector2(17f * S, 17f * S);
            var summaryStarIcon = Img(summaryStarRt, "Meta/v4_meta_roadmap_star.png", Color.white, false, true);
            summaryStarIcon.type = Image.Type.Simple;

            var totalStarsTxt = Text(starsGroup, "TotalStarsLabel", "123 / 180", 13.5f * S, Vector2.zero, new Vector2(90f * S, 24f * S), new Color32(255, 224, 102, 255), TextAlignmentOptions.Right, false);
            totalStarsTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var tsCsf = Get<ContentSizeFitter>(totalStarsTxt.gameObject);
            tsCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            // RoadmapScroll (Figma: x=12, y=92, w=334, h=526)
            var scrollRt = PlaceTop(Child(panel, "RoadmapScroll"), new Vector2(0f, -92f * S), new Vector2(334f * S, 526f * S));
            var sr = Get<ScrollRect>(scrollRt.gameObject);
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;

            var viewport = Stretch(Child(scrollRt, "Viewport"));
            Get<RectMask2D>(viewport.gameObject);
            var vpRay = Img(viewport, null, new Color(0f, 0f, 0f, 0f), true, false);
            sr.viewport = viewport;

            var content = Child(viewport, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 526f * S);
            sr.content = content;

            // Journey Spine lines (under nodes)
            var spineMutedRt = Child(content, "JourneySpineMuted");
            spineMutedRt.anchorMin = spineMutedRt.anchorMax = new Vector2(0f, 1f);
            spineMutedRt.pivot = new Vector2(0.5f, 1f);
            spineMutedRt.anchoredPosition = new Vector2(18f * S, -284f * S);
            spineMutedRt.sizeDelta = new Vector2(4f * S, 240f * S);
            var spineMutedImg = Img(spineMutedRt, "Common/v4_white_pixel.png", new Color32(77, 128, 191, 115), false, false);
            spineMutedImg.type = Image.Type.Simple;

            var spineActiveRt = Child(content, "JourneySpineActive");
            spineActiveRt.anchorMin = spineActiveRt.anchorMax = new Vector2(0f, 1f);
            spineActiveRt.pivot = new Vector2(0.5f, 1f);
            spineActiveRt.anchoredPosition = new Vector2(18f * S, -52f * S);
            spineActiveRt.sizeDelta = new Vector2(4f * S, 232f * S);
            var spineActiveImg = Img(spineActiveRt, "Common/v4_white_pixel.png", new Color32(56, 189, 248, 255), false, false);
            spineActiveImg.type = Image.Type.Simple;

            const int totalChapters = 8;
            var rowRefs = new ChapterRoadmapPopup.ChapterRowRefs[totalChapters];
            Sprite[] thumbSprites =
            {
                MetaSpr("v4_meta_roadmap_thumb_ch1"),
                MetaSpr("v4_meta_roadmap_thumb_ch2"),
                MetaSpr("v4_meta_roadmap_thumb_ch3"),
                MetaSpr("v4_meta_roadmap_thumb_ch4"),
            };
            string[] previewNames =
            {
                "Classic Zen",
                "Halloween",
                "Christmas",
                "Tết Lunar",
                "Celestial Pond",
                "Dragon Spire",
                "Starlight Reef",
                "Eternal Sanctuary",
            };

            float cursorY = 0f;
            for (int i = 0; i < totalChapters; i++)
            {
                bool hasTheme = i < 4;
                float cardH = (hasTheme ? 104f : 82f) * S;
                float cardY = cursorY * S;
                float contentLeft = (hasTheme ? 88f : 16f) * S;

                var cardRt = Child(content, $"ChapterCard_{i + 1}");
                cardRt.anchorMin = cardRt.anchorMax = new Vector2(0f, 1f);
                cardRt.pivot = new Vector2(0f, 1f);
                cardRt.anchoredPosition = new Vector2(38f * S, -cardY);
                cardRt.sizeDelta = new Vector2(290f * S, cardH);

                var cardBgRt = Stretch(Child(cardRt, "Bg"));
                var cardBg = Img(cardBgRt, "Meta/v4_meta_roadmap_card_cleared.png", Color.white, false, false);
                if (cardBg.sprite != null && cardBg.sprite.border != Vector4.zero)
                {
                    cardBg.type = Image.Type.Sliced;
                    cardBg.pixelsPerUnitMultiplier = 3f / S;
                }
                else
                {
                    cardBg.type = Image.Type.Simple;
                }

                RectTransform thumbWrap = null;
                Image thumbImg = null;
                RectTransform lockOverlay = null;
                Image lockThumbIcon = null;
                RectTransform thumbBorderRt = null;
                Image thumbBorderImg = null;

                if (hasTheme)
                {
                    // ThumbWrap (x=10, y=10, w=70, h=84)
                    thumbWrap = Child(cardRt, "ThumbWrap");
                    thumbWrap.anchorMin = thumbWrap.anchorMax = new Vector2(0f, 1f);
                    thumbWrap.pivot = new Vector2(0f, 1f);
                    thumbWrap.anchoredPosition = new Vector2(10f * S, -10f * S);
                    thumbWrap.sizeDelta = new Vector2(70f * S, 84f * S);
                    var thumbMaskImg = Img(thumbWrap, "Meta/v4_meta_roadmap_thumb_mask.png", Color.white, false, false);
                    thumbMaskImg.type = Image.Type.Simple;
                    Get<Mask>(thumbWrap.gameObject).showMaskGraphic = false;

                    var thumbImgRt = Stretch(Child(thumbWrap, "Image"));
                    thumbImg = Img(thumbImgRt, $"Meta/v4_meta_roadmap_thumb_ch{i + 1}.png", Color.white, false, false);
                    thumbImg.type = Image.Type.Simple;

                    lockOverlay = Stretch(Child(thumbWrap, "LockOverlay"));
                    Img(lockOverlay, null, new Color(10f / 255f, 15f / 255f, 36f / 255f, 0.56f), false, false);
                    var lockThumbRt = Place(Child(lockOverlay, "LockThumb"), Vector2.zero, new Vector2(24f * S, 24f * S));
                    lockThumbIcon = Img(lockThumbRt, "Meta/v4_meta_roadmap_icon_lock_thumb.png", Color.white, false, true);
                    lockThumbIcon.type = Image.Type.Simple;
                    lockOverlay.gameObject.SetActive(false);

                    thumbBorderRt = Child(cardRt, $"ThumbBorder_{i + 1}");
                    thumbBorderRt.anchorMin = thumbBorderRt.anchorMax = new Vector2(0f, 1f);
                    thumbBorderRt.pivot = new Vector2(0f, 1f);
                    thumbBorderRt.anchoredPosition = new Vector2(10f * S, -10f * S);
                    thumbBorderRt.sizeDelta = new Vector2(70f * S, 84f * S);
                    thumbBorderImg = Img(thumbBorderRt, "Meta/v4_meta_roadmap_thumb_border_normal.png", Color.white, false, false);
                    thumbBorderImg.type = Image.Type.Simple;
                }

                // TopMeta row
                var topMeta = Child(cardRt, "TopMeta");
                topMeta.anchorMin = topMeta.anchorMax = new Vector2(0f, 1f);
                topMeta.pivot = new Vector2(0f, 1f);
                topMeta.anchoredPosition = new Vector2(contentLeft, (hasTheme ? -12f : -11f) * S);
                topMeta.sizeDelta = new Vector2((hasTheme ? 165f : 190f) * S, 18f * S);
                var tmHlg = Get<HorizontalLayoutGroup>(topMeta.gameObject);
                tmHlg.spacing = 5f * S;
                tmHlg.childAlignment = TextAnchor.MiddleLeft;
                tmHlg.childControlWidth = false;
                tmHlg.childControlHeight = false;
                tmHlg.childForceExpandWidth = false;
                tmHlg.childForceExpandHeight = false;

                var chLbl = Text(topMeta, "ChapterLbl", $"CHAPTER. {i + 1}", 10.5f * S, Vector2.zero, new Vector2(58f * S, 14f * S), new Color32(173, 224, 255, 255), TextAlignmentOptions.Left, false);
                chLbl.textWrappingMode = TextWrappingModes.NoWrap;
                var chCsf = Get<ContentSizeFitter>(chLbl.gameObject);
                chCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

                var nowPill = Child(topMeta, "NowPill");
                nowPill.sizeDelta = new Vector2(31f * S, 17f * S);
                var nowPillBg = Img(nowPill, "Meta/v4_meta_roadmap_pill_now.png", Color.white, false, false);
                var nowPillLbl = TextStretch(nowPill, "Label", "NOW", 9f * S, Color.white, TextAlignmentOptions.Center, false);
                nowPill.gameObject.SetActive(false);

                var lvPill = Child(topMeta, "LvRangePill");
                lvPill.sizeDelta = new Vector2(50f * S, 14.5f * S);
                var lvPillBg = Img(lvPill, "Meta/v4_meta_roadmap_pill_lv.png", Color.white, false, false);
                var lvPillHlg = Get<HorizontalLayoutGroup>(lvPill.gameObject);
                lvPillHlg.padding = new RectOffset(Mathf.RoundToInt(5.5f * S), Mathf.RoundToInt(5.5f * S), 0, 0);
                lvPillHlg.childAlignment = TextAnchor.MiddleCenter;
                lvPillHlg.childControlWidth = true;
                lvPillHlg.childControlHeight = true;
                lvPillHlg.childForceExpandWidth = false;
                lvPillHlg.childForceExpandHeight = false;
                var lvPillCsf = Get<ContentSizeFitter>(lvPill.gameObject);
                lvPillCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                int stLv = i * 15 + 1;
                int edLv = (i + 1) * 15;
                var lvTxt = Text(lvPill, "Label", $"Lv. {stLv}–{edLv}", 9.5f * S, Vector2.zero, new Vector2(40f * S, 13f * S), new Color32(214, 240, 255, 242), TextAlignmentOptions.Center, false);
                lvTxt.textWrappingMode = TextWrappingModes.NoWrap;
                Get<ContentSizeFitter>(lvTxt.gameObject).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

                // Title
                var titleRt = Child(cardRt, "Title");
                titleRt.anchorMin = titleRt.anchorMax = new Vector2(0f, 1f);
                titleRt.pivot = new Vector2(0f, 1f);
                titleRt.anchoredPosition = new Vector2(contentLeft, (hasTheme ? -34f : -32f) * S);
                titleRt.sizeDelta = new Vector2((hasTheme ? 124f : 192f) * S, 26f * S);
                var titleTxt = Get<TextMeshProUGUI>(titleRt.gameObject);
                StyleText(titleTxt, (hasTheme ? 16f : 15.5f) * S, Color.white, false, TextAlignmentOptions.MidlineLeft);
                titleTxt.text = previewNames[i];
                titleTxt.textWrappingMode = TextWrappingModes.NoWrap;

                float bottomY = (hasTheme ? -65f : -57f) * S;

                // StarRow (cleared)
                var starRow = Child(cardRt, "StarRow");
                starRow.anchorMin = starRow.anchorMax = new Vector2(0f, 1f);
                starRow.pivot = new Vector2(0f, 1f);
                starRow.anchoredPosition = new Vector2(contentLeft, bottomY);
                starRow.sizeDelta = new Vector2((hasTheme ? 115f : 150f) * S, 18f * S);
                var sIcon = Img(PlaceLeft(Child(starRow, "StarSprite"), new Vector2(7.5f * S, 0f), new Vector2(15f * S, 15f * S)), "Meta/v4_meta_roadmap_star.png", Color.white, false, true);
                sIcon.type = Image.Type.Simple;
                var sTxt = TextLeft(starRow, "StarCount", "45 / 45", 12f * S, new Vector2(20f * S + 45f * S, 0f), new Vector2(90f * S, 18f * S), new Color32(110, 231, 183, 255), false);

                // ProgRow (current)
                var progRow = Child(cardRt, "ProgRow");
                progRow.anchorMin = progRow.anchorMax = new Vector2(0f, 1f);
                progRow.pivot = new Vector2(0f, 1f);
                progRow.anchoredPosition = new Vector2(contentLeft, (hasTheme ? -66f : -57f) * S);
                progRow.sizeDelta = new Vector2((hasTheme ? 124f : 164f) * S, 16f * S);
                float trackW = (hasTheme ? 78f : 108f) * S;
                var pTrackRt = PlaceLeft(Child(progRow, "MiniProgTrack"), new Vector2(trackW * 0.5f, 0f), new Vector2(trackW, 10f * S));
                var pTrackImg = Img(pTrackRt, "Meta/v4_meta_roadmap_prog_track.png", Color.white, false, false);
                var pFillRt = Stretch(Child(pTrackRt, "Fill"), 2f, 2f, 2f, 2f);
                var pFillImg = Get<SlicedFilledImage>(pFillRt.gameObject);
                pFillImg.sprite = MetaSpr("v4_meta_roadmap_prog_fill");
                pFillImg.color = Color.white;
                pFillImg.raycastTarget = false;
                pFillImg.fillDirection = SlicedFilledImage.FillDirection.Right;
                pFillImg.fillAmount = 0.8f;
                float progTxtLeft = trackW + 7f * S;
                var pTxt = TextLeft(progRow, "ProgText", "12/15", 11.5f * S, new Vector2(progTxtLeft + 20f * S, 0f), new Vector2(40f * S, 16f * S), new Color32(255, 240, 168, 255), false);
                progRow.gameObject.SetActive(false);

                // RewardRow (locked)
                var rewardRow = Child(cardRt, "RewardRow");
                rewardRow.anchorMin = rewardRow.anchorMax = new Vector2(0f, 1f);
                rewardRow.pivot = new Vector2(0f, 1f);
                rewardRow.anchoredPosition = new Vector2(contentLeft, bottomY);
                rewardRow.sizeDelta = new Vector2((hasTheme ? 122f : 176f) * S, 16f * S);
                var spIcon = Img(PlaceLeft(Child(rewardRow, "ThemeSparkle"), new Vector2(6.5f * S, 0f), new Vector2(13f * S, 13f * S)),
                    hasTheme ? "Meta/v4_meta_roadmap_icon_sparkle.png" : "Meta/v4_meta_roadmap_star.png",
                    hasTheme ? Color.white : new Color(1f, 1f, 1f, 0.85f), false, true);
                spIcon.type = Image.Type.Simple;
                float rwWidth = (hasTheme ? 100f : 158f) * S;
                float rwLeft = 18f * S;
                var rwTxt = TextLeft(rewardRow, "RewardText", hasTheme ? "Theme" : "45 Stars", 11.5f * S, new Vector2(rwLeft + rwWidth * 0.5f, 0f), new Vector2(rwWidth, 16f * S), new Color32(173, 224, 255, 235), false);
                rewardRow.gameObject.SetActive(false);

                // CTA Button (centered vertically on right)
                var ctaRt = PlaceRight(Child(cardRt, "BtnCta"), new Vector2(-(10f * S + 32f * S), 0f), new Vector2(64f * S, 38f * S));
                float btnPad = 10f * S;
                var ctaBgRt = Stretch(Child(ctaRt, "Bg"), -btnPad, -btnPad, -btnPad, -btnPad);
                var ctaBg = Img(ctaBgRt, "Meta/v4_meta_roadmap_btn_view.png", Color.white, true, false);
                ctaBg.type = Image.Type.Simple;
                var ctaBtn = Get<Button>(ctaRt.gameObject);
                ctaBtn.targetGraphic = ctaBg;
                Get<UIButtonFx>(ctaRt.gameObject);
                var ctaLbl = TextStretch(ctaRt, "Label", "View", 13.5f * S, Color.white, TextAlignmentOptions.Center, false);

                // Timeline Node (vertically centered with card)
                var nodeRt = Child(content, $"NodeCh_{i + 1}");
                nodeRt.anchorMin = nodeRt.anchorMax = new Vector2(0f, 1f);
                nodeRt.pivot = new Vector2(0.5f, 0.5f);
                nodeRt.anchoredPosition = new Vector2(18f * S, -(cardY + cardH * 0.5f));
                nodeRt.sizeDelta = new Vector2(26f * S, 26f * S);
                var nodeBgRt = Stretch(Child(nodeRt, "Bg"));
                var nodeBg = Img(nodeBgRt, "Meta/v4_meta_roadmap_node_cleared.png", Color.white, false, false);
                nodeBg.type = Image.Type.Simple;
                var nodeIconRt = Place(Child(nodeRt, "Icon"), Vector2.zero, new Vector2(13f * S, 13f * S));
                var nodeIcon = Img(nodeIconRt, "Meta/v4_meta_roadmap_icon_check.png", Color.white, false, true);
                nodeIcon.type = Image.Type.Simple;
                var nodeNumTxt = TextStretch(nodeRt, "Num", (i + 1).ToString(), 14f * S, Color.white, TextAlignmentOptions.Center, false);
                nodeNumTxt.gameObject.SetActive(false);

                rowRefs[i] = new ChapterRoadmapPopup.ChapterRowRefs
                {
                    cardRoot = cardRt,
                    cardBg = cardBg,
                    cardBgRect = cardBgRt,
                    thumbWrapRoot = thumbWrap != null ? thumbWrap.gameObject : null,
                    thumbImage = thumbImg,
                    thumbBorderRoot = thumbBorderRt != null ? thumbBorderRt.gameObject : null,
                    thumbBorder = thumbBorderImg,
                    thumbLockOverlay = lockOverlay != null ? lockOverlay.gameObject : null,
                    thumbLockIcon = lockThumbIcon,
                    chapterLabelText = chLbl,
                    nowPillRoot = nowPill.gameObject,
                    nowPillBg = nowPillBg,
                    nowPillLabel = nowPillLbl,
                    levelRangePillBg = lvPillBg,
                    levelRangeText = lvTxt,
                    titleText = titleTxt,
                    starRowRoot = starRow.gameObject,
                    starIcon = sIcon,
                    starCountText = sTxt,
                    progRowRoot = progRow.gameObject,
                    progTrackBg = pTrackImg,
                    progFillImage = pFillImg,
                    progText = pTxt,
                    rewardRowRoot = rewardRow.gameObject,
                    sparkleIcon = spIcon,
                    rewardText = rwTxt,
                    ctaButton = ctaBtn,
                    ctaRect = ctaRt,
                    ctaBg = ctaBg,
                    ctaBgRect = ctaBgRt,
                    ctaLabel = ctaLbl,
                    nodeRoot = nodeRt,
                    nodeBg = nodeBg,
                    nodeBgRect = nodeBgRt,
                    nodeIcon = nodeIcon,
                    nodeNumberText = nodeNumTxt,
                };

                cursorY += (hasTheme ? 104f : 82f) + 12f;
            }

            // Future Chapter Teaser (Chapter 9) + Content scrollable height
            var teaserRt = Child(content, "ChapterCard_9_Teaser");
            teaserRt.anchorMin = teaserRt.anchorMax = new Vector2(0f, 1f);
            teaserRt.pivot = new Vector2(0f, 1f);
            teaserRt.anchoredPosition = new Vector2(38f * S, -(cursorY * S));
            teaserRt.sizeDelta = new Vector2(290f * S, 48f * S);
            content.sizeDelta = new Vector2(0f, (cursorY + 48f + 36f) * S);
            var teaserBg = Img(teaserRt, "Meta/v4_meta_roadmap_card_teaser.png", Color.white, false, false);
            teaserBg.type = Image.Type.Simple;

            var tLeftRow = PlaceLeft(Child(teaserRt, "LeftRow"), new Vector2(15f * S + 104f * S, 0f), new Vector2(208f * S, 20f * S));
            var tlHlg = Get<HorizontalLayoutGroup>(tLeftRow.gameObject);
            tlHlg.spacing = 8f * S;
            tlHlg.childAlignment = TextAnchor.MiddleLeft;
            tlHlg.childControlWidth = true;
            tlHlg.childControlHeight = false;
            tlHlg.childForceExpandWidth = false;
            tlHlg.childForceExpandHeight = false;
            var tChTxt = Text(tLeftRow, "ChapterLbl", "CHAPTER 9", 11f * S, Vector2.zero, new Vector2(62f * S, 16f * S), new Color32(173, 224, 255, 217), TextAlignmentOptions.Left, false);
            tChTxt.textWrappingMode = TextWrappingModes.NoWrap;
            var tTitleTxt = Text(tLeftRow, "Title", "New Chapter Coming Soon", 12f * S, Vector2.zero, new Vector2(120f * S, 18f * S), new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Left, false);
            tTitleTxt.textWrappingMode = TextWrappingModes.NoWrap;
            LayoutRebuilder.ForceRebuildLayoutImmediate(tLeftRow);

            var soonRt = PlaceRight(Child(teaserRt, "SoonPill"), new Vector2(-(14f * S + 20f * S), 0f), new Vector2(40f * S, 17f * S));
            var soonBg = Img(soonRt, "Meta/v4_meta_roadmap_pill_lv.png", Color.white, false, false);
            var soonTxt = TextStretch(soonRt, "Label", "Soon", 10f * S, new Color32(214, 240, 255, 217), TextAlignmentOptions.Center, false);

            // ScrollBottomFade (Figma: x=0, bottom of 526, w=334, h=38)
            var fadeRt = PlaceBottom(Child(scrollRt, "ScrollBottomFade"), Vector2.zero, new Vector2(334f * S, 38f * S));
            var fadeImg = Img(fadeRt, "Meta/v4_meta_roadmap_scroll_fade.png", Color.white, false, false);
            fadeImg.type = Image.Type.Simple;

            // LevelGridView Sub-View (Figma 03d / 34: 3x5 Grid, HeaderBar, DifficultyLegend, no FooterActions)
            var gridViewRt = Stretch(Child(panel, "LevelGridView"));

            // Grid HeaderBar (Figma: x=16, y=42, w=326, h=48)
            var gridHeaderRt = PlaceTop(Child(gridViewRt, "HeaderBar"), new Vector2(0f, -42f * S), new Vector2(326f * S, 48f * S));
            var gridHeaderBg = Img(gridHeaderRt, "Meta/v4_meta_roadmap_grid_header.png", Color.white, false, false);
            gridHeaderBg.type = Image.Type.Simple;

            var backBtnRt = PlaceLeft(Child(gridHeaderRt, "BackBtn"), new Vector2(8f * S + 17f * S, 0f), new Vector2(34f * S, 34f * S));
            var gridBackBtnBg = Img(backBtnRt, "Meta/v4_meta_roadmap_btn_back.png", Color.white, true, false);
            gridBackBtnBg.type = Image.Type.Simple;
            var gridBackBtn = Get<Button>(backBtnRt.gameObject);
            gridBackBtn.targetGraphic = gridBackBtnBg;
            Get<UIButtonFx>(backBtnRt.gameObject);
            var backChevronImg = Img(Place(Child(backBtnRt, "Chevron"), Vector2.zero, new Vector2(18f * S, 18f * S)), "Meta/v4_meta_roadmap_icon_back.png", Color.white, false, true);
            backChevronImg.type = Image.Type.Simple;

            var gThumbWrap = PlaceLeft(Child(gridHeaderRt, "ChapterThumb"), new Vector2(52f * S + 18f * S, 0f), new Vector2(36f * S, 36f * S));
            var gThumbMask = Img(gThumbWrap, "Meta/v4_meta_roadmap_thumb_mask.png", Color.white, false, false);
            gThumbMask.type = Image.Type.Simple;
            Get<Mask>(gThumbWrap.gameObject).showMaskGraphic = false;
            var gridThumbImg = Img(Stretch(Child(gThumbWrap, "Image")), "Meta/v4_meta_roadmap_thumb_ch2.png", Color.white, false, false);
            gridThumbImg.type = Image.Type.Simple;
            var gThumbBorder = Img(PlaceLeft(Child(gridHeaderRt, "ThumbBorder"), new Vector2(52f * S + 18f * S, 0f), new Vector2(36f * S, 36f * S)), "Meta/v4_meta_roadmap_thumb_border_normal.png", Color.white, false, false);
            gThumbBorder.type = Image.Type.Simple;

            var gridTitleTxt = TextLeft(gridHeaderRt, "ChapterTitle", "Halloween", 16f * S, new Vector2(98f * S + 60f * S, 0f), new Vector2(120f * S, 28f * S), Color.white, true);
            gridTitleTxt.enableAutoSizing = true;
            gridTitleTxt.fontSizeMin = 22f;
            gridTitleTxt.fontSizeMax = 16f * S;
            gridTitleTxt.textWrappingMode = TextWrappingModes.NoWrap;

            var starPillRt = PlaceRight(Child(gridHeaderRt, "StarSummaryPill"), new Vector2(-10f * S, 0f), new Vector2(92f * S, 26f * S));
            starPillRt.pivot = new Vector2(1f, 0.5f);
            var gridStarPillBg = Img(starPillRt, "Meta/v4_meta_roadmap_star_pill.png", Color.white, false, false);
            var spHlg = Get<HorizontalLayoutGroup>(starPillRt.gameObject);
            spHlg.padding = new RectOffset(Mathf.RoundToInt(9f * S), Mathf.RoundToInt(9f * S), Mathf.RoundToInt(3f * S), Mathf.RoundToInt(3f * S));
            spHlg.spacing = 5f * S;
            spHlg.childAlignment = TextAnchor.MiddleCenter;
            spHlg.childControlWidth = false;
            spHlg.childControlHeight = false;
            spHlg.childForceExpandWidth = false;
            spHlg.childForceExpandHeight = false;
            Get<ContentSizeFitter>(starPillRt.gameObject).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var spStarRt = Child(starPillRt, "Star");
            spStarRt.sizeDelta = new Vector2(15f * S, 15f * S);
            var spStarImg = Img(spStarRt, "Meta/v4_meta_roadmap_star.png", Color.white, false, true);
            spStarImg.type = Image.Type.Simple;
            var gridStarCountTxt = Text(starPillRt, "StarCount", "41 / 45", 13f * S, Vector2.zero, new Vector2(54f * S, 20f * S), new Color32(255, 229, 122, 255), TextAlignmentOptions.Center, false);
            gridStarCountTxt.textWrappingMode = TextWrappingModes.NoWrap;
            Get<ContentSizeFitter>(gridStarCountTxt.gameObject).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            // DifficultyLegend (Figma: x=16, y=100, w=326, h=18)
            var legendRt = PlaceTop(Child(gridViewRt, "DifficultyLegend"), new Vector2(0f, -100f * S), new Vector2(326f * S, 18f * S));
            var lgHlg = Get<HorizontalLayoutGroup>(legendRt.gameObject);
            lgHlg.spacing = 16f * S;
            lgHlg.childAlignment = TextAnchor.MiddleCenter;
            lgHlg.childControlWidth = false;
            lgHlg.childControlHeight = false;
            lgHlg.childForceExpandWidth = false;
            lgHlg.childForceExpandHeight = false;

            (Image normSwatch, TMP_Text normTxt) = BuildLegendChip(legendRt, "LegendNormal", "Normal", "Meta/v4_meta_roadmap_swatch_normal.png", new Color32(173, 224, 255, 255), S);
            BuildLegendChip(legendRt, "LegendHard", "Hard", "Meta/v4_meta_roadmap_swatch_hard.png", new Color32(255, 208, 166, 255), S);
            BuildLegendChip(legendRt, "LegendSuperHard", "Super Hard", "Meta/v4_meta_roadmap_swatch_super.png", new Color32(255, 194, 242, 255), S);

            // LevelGrid (Figma: x=16, y=128, w=326, h=490 -> 3x5 tiles 102x90, gap 10)
            var gridContainerRt = PlaceTop(Child(gridViewRt, "LevelGrid"), new Vector2(0f, -128f * S), new Vector2(326f * S, 490f * S));
            var tileRefs = new ChapterRoadmapPopup.LevelTileRefs[15];
            float tileShadowPad = 10f * S;
            for (int i = 0; i < 15; i++)
            {
                int col = i % 3;
                int rowIdx = i / 3;
                var tileRt = PlaceTopLeft(Child(gridContainerRt, $"LevelTile_{i}"), new Vector2((col * 112f + 51f) * S, -(rowIdx * 100f + 45f) * S), new Vector2(102f * S, 90f * S));
                var tileBgRt = Stretch(Child(tileRt, "Bg"), -tileShadowPad, -tileShadowPad, -tileShadowPad, -tileShadowPad);
                var tileBg = Img(tileBgRt, "Meta/v4_meta_roadmap_tile_normal.png", Color.white, true, false);
                tileBg.type = Image.Type.Simple;
                var tileBtn = Get<Button>(tileRt.gameObject);
                tileBtn.targetGraphic = tileBg;
                Get<UIButtonFx>(tileRt.gameObject);

                var tileNumTxt = TextTop(tileRt, "Number", (16 + i).ToString(), 28f * S, new Vector2(0f, -14f * S), new Vector2(102f * S, 32f * S), Color.white, true);
                tileNumTxt.alignment = TextAlignmentOptions.Center;

                var star0 = Img(PlaceTopLeft(Child(tileRt, "Star_0"), new Vector2(26f * S, -68f * S), new Vector2(20f * S, 20f * S)), "Meta/v4_meta_roadmap_star.png", Color.white, false, true);
                star0.type = Image.Type.Simple;
                var star1 = Img(PlaceTopLeft(Child(tileRt, "Star_1"), new Vector2(51f * S, -64.5f * S), new Vector2(23f * S, 23f * S)), "Meta/v4_meta_roadmap_star.png", Color.white, false, true);
                star1.type = Image.Type.Simple;
                var star2 = Img(PlaceTopLeft(Child(tileRt, "Star_2"), new Vector2(76f * S, -68f * S), new Vector2(20f * S, 20f * S)), "Meta/v4_meta_roadmap_star.png", Color.white, false, true);
                star2.type = Image.Type.Simple;

                tileRefs[i] = new ChapterRoadmapPopup.LevelTileRefs
                {
                    root = tileRt,
                    button = tileBtn,
                    bg = tileBg,
                    numberText = tileNumTxt,
                    stars = new[] { star0, star1, star2 },
                };
            }

            gridViewRt.gameObject.SetActive(false);

            // Keep ribbon & close button topmost over both views
            hdrRibbon.SetAsLastSibling();
            closeBtn.transform.SetAsLastSibling();

            var popup = Get<ChapterRoadmapPopup>(root.gameObject);
            var so = new SerializedObject(popup);
            SetProp(so, "summaryBarRoot", summaryRt.gameObject);
            SetProp(so, "roadmapScrollRoot", scrollRt.gameObject);
            SetProp(so, "levelGridViewRoot", gridViewRt.gameObject);
            SetProp(so, "panel", panel);
            SetProp(so, "modalBg", modalBg);
            SetProp(so, "ribbonBg", ribbonBg);
            SetProp(so, "headerTitleText", hdrTitle);
            SetProp(so, "closeButton", closeBtn);
            SetProp(so, "gridHeaderBg", gridHeaderBg);
            SetProp(so, "gridBackButton", gridBackBtn);
            SetProp(so, "gridBackBtnBg", gridBackBtnBg);
            SetProp(so, "gridThumbRoot", gThumbWrap.gameObject);
            SetProp(so, "gridThumbBorderRoot", gThumbBorder.gameObject);
            SetProp(so, "gridThumbImage", gridThumbImg);
            SetProp(so, "gridTitleRect", gridTitleTxt.rectTransform);
            SetProp(so, "gridTitleText", gridTitleTxt);
            SetProp(so, "gridStarPillBg", gridStarPillBg);
            SetProp(so, "gridStarCountText", gridStarCountTxt);
            SetProp(so, "legendNormalSwatch", normSwatch);
            SetProp(so, "legendNormalText", normTxt);
            SetProp(so, "summaryBarBg", summaryBg);
            SetProp(so, "mapPinIcon", pinIcon);
            SetProp(so, "chaptersProgressText", chaptersProgTxt);
            SetProp(so, "summaryStarIcon", summaryStarIcon);
            SetProp(so, "totalStarsText", totalStarsTxt);
            SetProp(so, "scrollRect", sr);
            SetProp(so, "scrollContent", content);
            SetProp(so, "spineMutedImage", spineMutedImg);
            SetProp(so, "spineActiveImage", spineActiveImg);
            SetProp(so, "scrollBottomFade", fadeImg);
            SetProp(so, "fallbackChapterConfig", AssetDatabase.LoadAssetAtPath<ChapterMonetizationConfig>(ChapterConfigPath));
            SetProp(so, "teaserCardRect", teaserRt);
            SetProp(so, "teaserCardBg", teaserBg);
            SetProp(so, "teaserChapterText", tChTxt);
            SetProp(so, "teaserTitleText", tTitleTxt);
            SetProp(so, "teaserSoonPillBg", soonBg);
            SetProp(so, "teaserSoonText", soonTxt);

            SetProp(so, "modalSprite", MetaSpr("v4_meta_roadmap_modal"));
            SetProp(so, "summaryBarSprite", MetaSpr("v4_meta_roadmap_summary_bar"));
            SetProp(so, "cardClearedSprite", MetaSpr("v4_meta_roadmap_card_cleared"));
            SetProp(so, "cardCurrentSprite", MetaSpr("v4_meta_roadmap_card_current"));
            SetProp(so, "cardLockedSprite", MetaSpr("v4_meta_roadmap_card_locked"));
            SetProp(so, "cardTeaserSprite", MetaSpr("v4_meta_roadmap_card_teaser"));
            SetProp(so, "pillLvSprite", MetaSpr("v4_meta_roadmap_pill_lv"));
            SetProp(so, "btnViewSprite", MetaSpr("v4_meta_roadmap_btn_view"));
            SetProp(so, "btnPlaySprite", MetaSpr("v4_meta_roadmap_btn_play"));
            SetProp(so, "btnLockedSprite", MetaSpr("v4_meta_roadmap_btn_locked"));
            SetProp(so, "nodeClearedSprite", MetaSpr("v4_meta_roadmap_node_cleared"));
            SetProp(so, "nodeCurrentSprite", MetaSpr("v4_meta_roadmap_node_current"));
            SetProp(so, "nodeLockedSprite", MetaSpr("v4_meta_roadmap_node_locked"));
            SetProp(so, "thumbBorderNormalSprite", MetaSpr("v4_meta_roadmap_thumb_border_normal"));
            SetProp(so, "thumbBorderCurrentSprite", MetaSpr("v4_meta_roadmap_thumb_border_current"));
            SetProp(so, "iconCheckSprite", MetaSpr("v4_meta_roadmap_icon_check"));
            SetProp(so, "iconLockDotSprite", MetaSpr("v4_meta_roadmap_icon_lock_dot"));
            SetProp(so, "scrollFadeSprite", MetaSpr("v4_meta_roadmap_scroll_fade"));
            SetProp(so, "gridHeaderSprite", MetaSpr("v4_meta_roadmap_grid_header"));
            SetProp(so, "gridBackBtnSprite", MetaSpr("v4_meta_roadmap_btn_back"));
            SetProp(so, "gridStarPillSprite", MetaSpr("v4_meta_roadmap_star_pill"));
            SetProp(so, "tileNormalSprite", MetaSpr("v4_meta_roadmap_tile_normal"));
            SetProp(so, "tileNormalGlowSprite", MetaSpr("v4_meta_roadmap_tile_normal_glow"));
            SetProp(so, "tileHardSprite", MetaSpr("v4_meta_roadmap_tile_hard"));
            SetProp(so, "tileHardGlowSprite", MetaSpr("v4_meta_roadmap_tile_hard_glow"));
            SetProp(so, "tileSuperSprite", MetaSpr("v4_meta_roadmap_tile_super"));
            SetProp(so, "tileSuperGlowSprite", MetaSpr("v4_meta_roadmap_tile_super_glow"));
            SetProp(so, "swatchNormalSprite", MetaSpr("v4_meta_roadmap_swatch_normal"));
            SetObjectArray(so, "chapterThumbSprites", thumbSprites);

            var tilesProp = so.FindProperty("levelTiles");
            if (tilesProp != null)
            {
                tilesProp.arraySize = tileRefs.Length;
                for (int i = 0; i < tileRefs.Length; i++)
                {
                    var el = tilesProp.GetArrayElementAtIndex(i);
                    var tr = tileRefs[i];
                    el.FindPropertyRelative("root").objectReferenceValue = tr.root;
                    el.FindPropertyRelative("button").objectReferenceValue = tr.button;
                    el.FindPropertyRelative("bg").objectReferenceValue = tr.bg;
                    el.FindPropertyRelative("numberText").objectReferenceValue = tr.numberText;
                    var sp = el.FindPropertyRelative("stars");
                    sp.arraySize = tr.stars.Length;
                    for (int s = 0; s < tr.stars.Length; s++)
                        sp.GetArrayElementAtIndex(s).objectReferenceValue = tr.stars[s];
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var rowsProp = so.FindProperty("rows");
            if (rowsProp != null)
            {
                rowsProp.arraySize = rowRefs.Length;
                for (int i = 0; i < rowRefs.Length; i++)
                {
                    var el = rowsProp.GetArrayElementAtIndex(i);
                    var rr = rowRefs[i];
                    el.FindPropertyRelative("cardRoot").objectReferenceValue = rr.cardRoot;
                    el.FindPropertyRelative("cardBg").objectReferenceValue = rr.cardBg;
                    el.FindPropertyRelative("cardBgRect").objectReferenceValue = rr.cardBgRect;
                    el.FindPropertyRelative("thumbWrapRoot").objectReferenceValue = rr.thumbWrapRoot;
                    el.FindPropertyRelative("thumbImage").objectReferenceValue = rr.thumbImage;
                    el.FindPropertyRelative("thumbBorderRoot").objectReferenceValue = rr.thumbBorderRoot;
                    el.FindPropertyRelative("thumbBorder").objectReferenceValue = rr.thumbBorder;
                    el.FindPropertyRelative("thumbLockOverlay").objectReferenceValue = rr.thumbLockOverlay;
                    el.FindPropertyRelative("thumbLockIcon").objectReferenceValue = rr.thumbLockIcon;
                    el.FindPropertyRelative("chapterLabelText").objectReferenceValue = rr.chapterLabelText;
                    el.FindPropertyRelative("nowPillRoot").objectReferenceValue = rr.nowPillRoot;
                    el.FindPropertyRelative("nowPillBg").objectReferenceValue = rr.nowPillBg;
                    el.FindPropertyRelative("nowPillLabel").objectReferenceValue = rr.nowPillLabel;
                    el.FindPropertyRelative("levelRangePillBg").objectReferenceValue = rr.levelRangePillBg;
                    el.FindPropertyRelative("levelRangeText").objectReferenceValue = rr.levelRangeText;
                    el.FindPropertyRelative("titleText").objectReferenceValue = rr.titleText;
                    el.FindPropertyRelative("starRowRoot").objectReferenceValue = rr.starRowRoot;
                    el.FindPropertyRelative("starIcon").objectReferenceValue = rr.starIcon;
                    el.FindPropertyRelative("starCountText").objectReferenceValue = rr.starCountText;
                    el.FindPropertyRelative("progRowRoot").objectReferenceValue = rr.progRowRoot;
                    el.FindPropertyRelative("progTrackBg").objectReferenceValue = rr.progTrackBg;
                    el.FindPropertyRelative("progFillImage").objectReferenceValue = rr.progFillImage;
                    el.FindPropertyRelative("progText").objectReferenceValue = rr.progText;
                    el.FindPropertyRelative("rewardRowRoot").objectReferenceValue = rr.rewardRowRoot;
                    el.FindPropertyRelative("sparkleIcon").objectReferenceValue = rr.sparkleIcon;
                    el.FindPropertyRelative("rewardText").objectReferenceValue = rr.rewardText;
                    el.FindPropertyRelative("ctaButton").objectReferenceValue = rr.ctaButton;
                    el.FindPropertyRelative("ctaRect").objectReferenceValue = rr.ctaRect;
                    el.FindPropertyRelative("ctaBg").objectReferenceValue = rr.ctaBg;
                    el.FindPropertyRelative("ctaBgRect").objectReferenceValue = rr.ctaBgRect;
                    el.FindPropertyRelative("ctaLabel").objectReferenceValue = rr.ctaLabel;
                    el.FindPropertyRelative("nodeRoot").objectReferenceValue = rr.nodeRoot;
                    el.FindPropertyRelative("nodeBg").objectReferenceValue = rr.nodeBg;
                    el.FindPropertyRelative("nodeBgRect").objectReferenceValue = rr.nodeBgRect;
                    el.FindPropertyRelative("nodeIcon").objectReferenceValue = rr.nodeIcon;
                    el.FindPropertyRelative("nodeNumberText").objectReferenceValue = rr.nodeNumberText;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(popup);
            root.gameObject.SetActive(false);
        }

        private static (Image swatch, TMP_Text label) BuildLegendChip(
            RectTransform parent, string name, string label, string swatchRelPath, Color textColor, float scale)
        {
            var chipRt = Child(parent, name);
            chipRt.sizeDelta = new Vector2(60f * scale, 18f * scale);
            var hlg = Get<HorizontalLayoutGroup>(chipRt.gameObject);
            hlg.spacing = 5f * scale;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            Get<ContentSizeFitter>(chipRt.gameObject).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            var swRt = Child(chipRt, "Swatch");
            swRt.sizeDelta = new Vector2(10f * scale, 10f * scale);
            var swImg = Img(swRt, swatchRelPath, Color.white, false, true);
            swImg.type = Image.Type.Simple;

            var txt = Text(chipRt, "Label", label, 10.5f * scale, Vector2.zero, new Vector2(54f * scale, 16f * scale), textColor, TextAlignmentOptions.Left, false);
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            Get<ContentSizeFitter>(txt.gameObject).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            return (swImg, txt);
        }

        private static void GenerateChapterLevelGridSprites()
        {
            static Color32 C(byte r, byte g, byte b, float a = 1f) =>
                new Color32(r, g, b, (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));

            const string metaDir = "Assets/CarpFlow/Art/UI_V4/Meta";
            Directory.CreateDirectory(metaDir);

            // Hard & Super Hard tile + swatch + back icon (shared across themes)
            Color32 hardTop = C(245, 102, 22);
            Color32 hardBot = C(176, 32, 12);
            Color32 hardStroke = C(255, 178, 98, 0.90f);
            Color32 superTop = C(209, 36, 168);
            Color32 superBot = C(96, 14, 150);
            Color32 superStroke = C(255, 152, 232, 0.90f);
            Color32 goldStroke = C(255, 224, 102, 1.0f);
            Color32 goldGlow = C(255, 214, 64, 0.50f);
            Color32 softShadow = C(0, 0, 0, 0.28f);

            SaveRoundedPanelPng(Path.Combine(metaDir, "v4_meta_roadmap_tile_hard.png"), 244, 220, 20f, 28f, hardTop, hardBot, hardStroke, 3.0f, 0.12f, softShadow, 7f, 0f, 3f);
            SaveRoundedPanelPng(Path.Combine(metaDir, "v4_meta_roadmap_tile_hard_glow.png"), 244, 220, 20f, 28f, hardTop, hardBot, goldStroke, 4.4f, 0.12f, goldGlow, 9f, 0f, 0f);
            SaveRoundedPanelPng(Path.Combine(metaDir, "v4_meta_roadmap_tile_super.png"), 244, 220, 20f, 28f, superTop, superBot, superStroke, 3.0f, 0.12f, softShadow, 7f, 0f, 3f);
            SaveRoundedPanelPng(Path.Combine(metaDir, "v4_meta_roadmap_tile_super_glow.png"), 244, 220, 20f, 28f, superTop, superBot, goldStroke, 4.4f, 0.12f, goldGlow, 9f, 0f, 0f);
            SaveRoundedPanelPng(Path.Combine(metaDir, "v4_meta_roadmap_swatch_hard.png"), 28, 28, 0f, 7f, hardTop, hardBot, hardStroke, 2.0f, 0f, default, 0f, 0f, 0f);
            SaveRoundedPanelPng(Path.Combine(metaDir, "v4_meta_roadmap_swatch_super.png"), 28, 28, 0f, 7f, superTop, superBot, superStroke, 2.0f, 0f, default, 0f, 0f, 0f);
            SaveChevronIconPng(Path.Combine(metaDir, "v4_meta_roadmap_icon_back.png"), 48, 48);

            var themeSpecs = new[]
            {
                (
                    folder: metaDir,
                    headerBg: C(7, 36, 77, 0.92f), headerStroke: C(59, 148, 245, 0.45f),
                    backBg: C(20, 74, 140, 0.95f), backStroke: C(59, 148, 245, 0.70f),
                    pillBg: C(11, 38, 82, 0.95f),
                    normTop: C(24, 86, 166), normBot: C(11, 45, 94), normStroke: C(72, 166, 255, 0.80f)
                ),
                (
                    folder: "Assets/CarpFlow/Art/Themes_V4/Tet",
                    headerBg: C(61, 11, 18, 0.92f), headerStroke: C(235, 171, 41, 0.45f),
                    backBg: C(107, 31, 41, 0.95f), backStroke: C(235, 171, 41, 0.70f),
                    pillBg: C(54, 10, 16, 0.95f),
                    normTop: C(104, 24, 35), normBot: C(62, 12, 20), normStroke: C(235, 174, 48, 0.78f)
                ),
                (
                    folder: "Assets/CarpFlow/Art/Themes_V4/Christmas",
                    headerBg: C(14, 50, 61, 0.92f), headerStroke: C(60, 195, 236, 0.45f),
                    backBg: C(33, 92, 112, 0.95f), backStroke: C(60, 195, 236, 0.70f),
                    pillBg: C(11, 42, 52, 0.95f),
                    normTop: C(30, 90, 110), normBot: C(15, 50, 62), normStroke: C(72, 204, 242, 0.78f)
                ),
                (
                    folder: "Assets/CarpFlow/Art/Themes_V4/Halloween",
                    headerBg: C(30, 11, 66, 0.92f), headerStroke: C(122, 82, 204, 0.45f),
                    backBg: C(66, 31, 128, 0.95f), backStroke: C(122, 82, 204, 0.70f),
                    pillBg: C(26, 9, 58, 0.95f),
                    normTop: C(56, 24, 120), normBot: C(32, 12, 72), normStroke: C(142, 102, 220, 0.78f)
                ),
            };

            Color32 pillStroke = C(255, 216, 89, 0.65f);
            foreach (var ts in themeSpecs)
            {
                Directory.CreateDirectory(ts.folder);
                SaveRoundedPanelPng(Path.Combine(ts.folder, "v4_meta_roadmap_grid_header.png"), 652, 96, 0f, 28f, ts.headerBg, ts.headerBg, ts.headerStroke, 2.4f, 0f, default, 0f, 0f, 0f);
                SaveRoundedPanelPng(Path.Combine(ts.folder, "v4_meta_roadmap_btn_back.png"), 68, 68, 0f, 20f, ts.backBg, ts.backBg, ts.backStroke, 2.4f, 0f, default, 0f, 0f, 0f);
                SaveRoundedPanelPng(Path.Combine(ts.folder, "v4_meta_roadmap_star_pill.png"), 192, 56, 0f, 27.5f, ts.pillBg, ts.pillBg, pillStroke, 2.4f, 0f, default, 0f, 0f, 0f);
                SaveRoundedPanelPng(Path.Combine(ts.folder, "v4_meta_roadmap_tile_normal.png"), 244, 220, 20f, 28f, ts.normTop, ts.normBot, ts.normStroke, 2.8f, 0.12f, softShadow, 7f, 0f, 3f);
                SaveRoundedPanelPng(Path.Combine(ts.folder, "v4_meta_roadmap_tile_normal_glow.png"), 244, 220, 20f, 28f, ts.normTop, ts.normBot, goldStroke, 4.4f, 0.12f, goldGlow, 9f, 0f, 0f);
                SaveRoundedPanelPng(Path.Combine(ts.folder, "v4_meta_roadmap_swatch_normal.png"), 28, 28, 0f, 7f, ts.normTop, ts.normBot, ts.normStroke, 2.0f, 0f, default, 0f, 0f, 0f);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void SaveRoundedPanelPng(
            string path, int w, int h, float pad, float radius,
            Color32 topCol, Color32 botCol, Color32 strokeCol, float strokeWidth,
            float sheenAlpha, Color32 outerCol, float outerSigma, float outerOffsetX, float outerOffsetY)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];

            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float hx = (w - 2f * pad) * 0.5f;
            float hy = (h - 2f * pad) * 0.5f;
            float r = Mathf.Min(radius, Mathf.Min(hx, hy));

            float shHx = Mathf.Max(4f, hx - 10f);
            float shHy = 22f;
            float shCx = cx;
            float shCy = cy + hy - 6f - shHy;
            float shR = Mathf.Min(18f, Mathf.Min(shHx, shHy));

            Color topF = topCol;
            Color botF = botCol;
            Color strF = strokeCol;
            Color outF = outerCol;

            for (int y = 0; y < h; y++)
            {
                float py = y + 0.5f;
                float tGrad = Mathf.Clamp01((cy + hy - py) / Mathf.Max(1f, 2f * hy));
                Color fillCol = Color.Lerp(topF, botF, tGrad);

                for (int x = 0; x < w; x++)
                {
                    float px = x + 0.5f;
                    float dist = RoundedRectSdf(px, py, cx, cy, hx, hy, r);

                    // Outer glow / drop shadow behind panel
                    Color bg = new Color(0f, 0f, 0f, 0f);
                    if (outerCol.a > 0 && outerSigma > 0.1f)
                    {
                        float oDist = RoundedRectSdf(px - outerOffsetX, py + outerOffsetY, cx, cy, hx, hy, r);
                        if (oDist > -1f)
                        {
                            float g = Mathf.Exp(-(Mathf.Max(0f, oDist) * Mathf.Max(0f, oDist)) / (2f * outerSigma * outerSigma));
                            float fade = pad > 0.5f ? Mathf.Clamp01(1f - oDist / pad) : 1f;
                            bg = new Color(outF.r, outF.g, outF.b, outF.a * g * fade);
                        }
                    }

                    // Interior fill
                    float fillCov = Mathf.Clamp01(0.5f - dist);
                    Color fg = new Color(fillCol.r, fillCol.g, fillCol.b, fillCol.a * fillCov);

                    // Top sheen inside interior
                    if (sheenAlpha > 0.001f && fillCov > 0.001f)
                    {
                        float sDist = RoundedRectSdf(px, py, shCx, shCy, shHx, shHy, shR);
                        float sCov = Mathf.Clamp01(0.5f - sDist) * fillCov;
                        if (sCov > 0.001f)
                        {
                            float sa = sheenAlpha * sCov;
                            fg = AlphaOver(new Color(1f, 1f, 1f, sa), fg);
                        }
                    }

                    // Inside border stroke
                    if (strokeWidth > 0.01f && strokeCol.a > 0)
                    {
                        float strokeCov = fillCov * Mathf.Clamp01(dist + strokeWidth + 0.5f);
                        if (strokeCov > 0.001f)
                        {
                            fg = AlphaOver(new Color(strF.r, strF.g, strF.b, strF.a * strokeCov), fg);
                        }
                    }

                    Color finalCol = AlphaOver(fg, bg);
                    pixels[y * w + x] = (Color32)finalCol;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void SaveChevronIconPng(string path, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];
            Vector2 pTop = new Vector2(30f, 38f);
            Vector2 pMid = new Vector2(16.5f, 24f);
            Vector2 pBot = new Vector2(30f, 10f);
            const float halfThick = 3.2f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float d = Mathf.Min(DistToSegment(p, pTop, pMid), DistToSegment(p, pMid, pBot)) - halfThick;
                    float a = Mathf.Clamp01(0.5f - d);
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static float RoundedRectSdf(float px, float py, float cx, float cy, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(px - cx) - (hx - r);
            float qy = Mathf.Abs(py - cy) - (hy - r);
            float outLen = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            return outLen + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            return Vector2.Distance(p, a + ab * t);
        }

        private static Color AlphaOver(Color src, Color dst)
        {
            float outA = src.a + dst.a * (1f - src.a);
            if (outA < 0.0001f) return new Color(0f, 0f, 0f, 0f);
            float r = (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA;
            float g = (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA;
            float b = (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA;
            return new Color(r, g, b, outA);
        }

        private static void WireMapChapterBannerRoadmap(MapTabView map)
        {
            if (map == null) return;
            var bannerRt = map.transform.Find("ChapterBanner") as RectTransform;
            if (bannerRt == null) return;

            var bannerImg = bannerRt.GetComponent<Image>();
            if (bannerImg != null) bannerImg.raycastTarget = true;

            var btn = Get<Button>(bannerRt.gameObject);
            if (bannerImg != null) btn.targetGraphic = bannerImg;
            Get<UIButtonFx>(bannerRt.gameObject);

            DestroyImmediateIfExists(bannerRt.Find("RoadmapDropdownChevron"));
            var chevRt = PlaceRight(Child(bannerRt, "RoadmapDropdownChevron"), new Vector2(-42f, 0f), new Vector2(44f, 44f));
            var chevImg = Img(chevRt, "Meta/v4_meta_roadmap_chevron_badge.png", Color.white, false, true);
            chevImg.type = Image.Type.Simple;

            var chapNumRt = bannerRt.Find("ChapterNum") as RectTransform;
            if (chapNumRt != null)
            {
                chapNumRt.anchoredPosition = new Vector2(-14f, 21f);
                chapNumRt.sizeDelta = new Vector2(360f, 30f);
            }
            var chapTitleRt = bannerRt.Find("ChapterTitle") as RectTransform;
            if (chapTitleRt != null)
            {
                chapTitleRt.anchoredPosition = new Vector2(-14f, -11f);
                chapTitleRt.sizeDelta = new Vector2(360f, 40f);
            }

            var mapSo = new SerializedObject(map);
            SetProp(mapSo, "chapterBannerButton", btn);
            EditorUtility.SetDirty(map);
            EditorUtility.SetDirty(bannerRt.gameObject);
        }

        private static void ExtendCheatPanelMetaButtons(CheatPanelPopup cheat)
        {
            if (cheat == null) return;
            var cpSo = new SerializedObject(cheat);
            var resetBtn = cpSo.FindProperty("resetSaveButton")?.objectReferenceValue as Button;
            if (resetBtn == null || resetBtn.transform.parent == null) return;
            var pageMeta = resetBtn.transform.parent.parent as RectTransform;
            if (pageMeta == null) return;

            DestroyImmediateIfExists(pageMeta.Find("V4MetaActionsRow"));
            var row = LayoutRow(pageMeta, "V4MetaActionsRow", 78f, 12f);
            row.SetSiblingIndex(Mathf.Max(0, resetBtn.transform.parent.GetSiblingIndex()));

            var foodBtn = FlexBtn(row, "AddFood20Btn", "+20 Food", new Color32(28, 148, 92, 255));
            var expBtn = FlexBtn(row, "AddExp100Btn", "+100 EXP", new Color32(42, 134, 212, 255));
            var offerBtn = FlexBtn(row, "TriggerOfferBtn", "Ch.2 Offer", new Color32(186, 62, 118, 255));
            var unlockPopBtn = FlexBtn(row, "TriggerThemeUnlockBtn", "Theme Pop", new Color32(230, 140, 24, 255));

            SetProp(cpSo, "addFood20Button", foodBtn);
            SetProp(cpSo, "addExp100Button", expBtn);
            SetProp(cpSo, "triggerCh2OfferButton", offerBtn);
            SetProp(cpSo, "triggerThemeUnlockButton", unlockPopBtn);
            EditorUtility.SetDirty(cheat);
        }

        // ─────────────────────────── Helpers ───────────────────────────

        private static void ConfigureSimplePillButtonLabel(RectTransform btnRt, float horizPad, float bottomPad, float topPad)
        {
            if (btnRt == null) return;
            var lbl = btnRt.Find("Label")?.GetComponent<TMP_Text>();
            if (lbl == null) return;
            Stretch(lbl.rectTransform, horizPad, bottomPad, horizPad, topPad);
            lbl.alignment = TextAlignmentOptions.Center;
            lbl.verticalAlignment = VerticalAlignmentOptions.Middle;
            lbl.margin = Vector4.zero;
            EditorUtility.SetDirty(lbl.gameObject);
        }

        private static HorizontalLayoutGroup EnsureCenteredContentRow(RectTransform btnRt, float horizPad, float bottomPad, float topPad, float spacing, out RectTransform rowRt)
        {
            rowRt = Stretch(Child(btnRt, "ContentRow"), horizPad, bottomPad, horizPad, topPad);
            var hlg = Get<HorizontalLayoutGroup>(rowRt.gameObject);
            hlg.padding = new RectOffset(0, 0, 0, 0);
            hlg.spacing = spacing;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            return hlg;
        }

        private static void BuildFoodWatchAdButtonContent(RectTransform btnRt, out RectTransform contentRowRt, out Image adIconImg, out TMP_Text labelTmp)
        {
            DestroyImmediateIfExists(btnRt.Find("Image"));
            DestroyImmediateIfExists(btnRt.Find("Label"));

            EnsureCenteredContentRow(btnRt, 12f, 12f, 2f, 8f, out contentRowRt);

            var adIconRt = Child(contentRowRt, "AdIcon");
            adIconRt.sizeDelta = new Vector2(44f, 44f);
            adIconImg = Img(adIconRt, "Icons/v4_icon_advideo.png", Color.white, false, true);
            var adLe = Get<LayoutElement>(adIconRt.gameObject);
            adLe.preferredWidth = 44f;
            adLe.preferredHeight = 44f;
            adLe.minWidth = 44f;

            var lblRt = Child(contentRowRt, "Label");
            lblRt.sizeDelta = new Vector2(0f, 50f);
            labelTmp = Get<TextMeshProUGUI>(lblRt.gameObject);
            StyleText(labelTmp, 25f, Color.white, true, TextAlignmentOptions.Center);
            labelTmp.verticalAlignment = VerticalAlignmentOptions.Middle;
            labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
            labelTmp.margin = Vector4.zero;
            labelTmp.text = "WATCH AD";
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRowRt);
        }

        private static void BuildSfxActionButtonContent(RectTransform btnRt, out RectTransform contentRowRt, out Image checkIconImg, out TMP_Text labelTmp)
        {
            var oldLbl = btnRt.Find("Label")?.GetComponent<TMP_Text>();
            string existingText = oldLbl != null && !string.IsNullOrEmpty(oldLbl.text) ? oldLbl.text : "450 Gems";
            DestroyImmediateIfExists(btnRt.Find("Label"));
            DestroyImmediateIfExists(btnRt.Find("CheckIcon"));

            EnsureCenteredContentRow(btnRt, 10f, 11f, 2f, 6f, out contentRowRt);

            var lblRt = Child(contentRowRt, "Label");
            lblRt.sizeDelta = new Vector2(0f, 44f);
            labelTmp = Get<TextMeshProUGUI>(lblRt.gameObject);
            StyleText(labelTmp, 21f, Color.white, true, TextAlignmentOptions.Center);
            labelTmp.verticalAlignment = VerticalAlignmentOptions.Middle;
            labelTmp.textWrappingMode = TextWrappingModes.NoWrap;
            labelTmp.margin = Vector4.zero;
            labelTmp.text = existingText;

            var chkRt = Child(contentRowRt, "CheckIcon");
            chkRt.sizeDelta = new Vector2(18f, 18f);
            checkIconImg = Img(chkRt, "Meta/v4_meta_icon_check_sm.png", Color.white, false, true);
            var chkLe = Get<LayoutElement>(chkRt.gameObject);
            chkLe.preferredWidth = 18f;
            chkLe.preferredHeight = 18f;
            chkLe.minWidth = 18f;
            chkRt.gameObject.SetActive(false);

            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRowRt);
        }

        private static UIRouter FindMainRouter(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var r = root.GetComponentInChildren<UIRouter>(true);
                if (r != null && r.GetComponentInChildren<HomeScreen>(true) != null) return r;
            }
            return null;
        }

        private static RectTransform CreateVerticalScroll(RectTransform parent, out ScrollRect sr, int padL, int padR, int padT, int padB, float spacing)
        {
            var scrollRt = Stretch(Child(parent, "Scroll"));
            sr = Get<ScrollRect>(scrollRt.gameObject);
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;

            var vp = Stretch(Child(scrollRt, "Viewport"));
            Get<RectMask2D>(vp.gameObject);
            sr.viewport = vp;

            var content = PlaceTop(Child(vp, "Content"), Vector2.zero, new Vector2(0f, 1200f));
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, 1200f);
            sr.content = content;

            var vlg = Get<VerticalLayoutGroup>(content.gameObject);
            vlg.padding = new RectOffset(padL, padR, padT, padB);
            vlg.spacing = spacing;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = Get<ContentSizeFitter>(content.gameObject);
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return content;
        }

        private static RectTransform LayoutContainer(Transform parent, string name)
        {
            var rt = Child(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            return rt;
        }

        private static RectTransform LayoutBox(Transform parent, string name, float height)
        {
            var rt = Child(parent, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(0f, height);
            var le = Get<LayoutElement>(rt.gameObject);
            le.preferredHeight = height;
            le.minHeight = height;
            return rt;
        }

        private static RectTransform LayoutRow(Transform parent, string name, float height, float spacing)
        {
            var rt = LayoutBox(parent, name, height);
            var hlg = Get<HorizontalLayoutGroup>(rt.gameObject);
            hlg.spacing = spacing;
            hlg.childControlWidth = hlg.childControlHeight = true;
            hlg.childForceExpandWidth = hlg.childForceExpandHeight = true;
            return rt;
        }

        private static TMP_Text TextLayout(Transform parent, string name, string text, float size, Color color, bool outline)
        {
            var rt = LayoutBox(parent, name, size + 10f);
            var tmp = Get<TextMeshProUGUI>(rt.gameObject);
            StyleText(tmp, size, color, outline, TextAlignmentOptions.Left);
            tmp.text = text;
            return tmp;
        }

        private static Button FlexBtn(Transform parent, string name, string label, Color bgCol)
        {
            var rt = Child(parent, name);
            var img = Img(rt, "Common/v4_solid_rounded.png", bgCol, true, false);
            var btn = Get<Button>(rt.gameObject);
            btn.targetGraphic = img;
            TextStretch(rt, "Label", label, 22f, Color.white, TextAlignmentOptions.Center, false);
            return btn;
        }

        private static Sprite Spr(string relPath) => AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + relPath);

        private static Image Img(RectTransform rt, string sprRelPath, Color col, bool raycast, bool preserveAspect)
        {
            var img = Get<Image>(rt.gameObject);
            if (!string.IsNullOrEmpty(sprRelPath))
            {
                var spr = Spr(sprRelPath);
                if (spr != null)
                {
                    V4ThemePaletteHelper.ApplySlicedFit(img, spr);
                }
            }
            img.color = col;
            img.raycastTarget = raycast;
            img.preserveAspect = preserveAspect;
            return img;
        }

        private static Button Btn(Transform parent, string name, string sprRelPath, Vector2 pos, Vector2 size, string label = null, float fontSize = 26f)
        {
            var rt = Place(Child(parent, name), pos, size);
            var img = Img(rt, sprRelPath, Color.white, true, string.IsNullOrEmpty(label));
            var btn = Get<Button>(rt.gameObject);
            btn.targetGraphic = img;
            Get<UIButtonFx>(rt.gameObject);
            if (!string.IsNullOrEmpty(label))
            {
                TextStretch(rt, "Label", label, fontSize, Color.white, TextAlignmentOptions.Center, true);
            }
            return btn;
        }

        private static void StyleText(TMP_Text tmp, float size, Color col, bool outline, TextAlignmentOptions align)
        {
            if (_font != null) tmp.font = _font;
            if (outline && _outline != null) tmp.fontSharedMaterial = _outline;
            tmp.fontSize = size;
            tmp.color = col;
            tmp.alignment = align;
            tmp.raycastTarget = false;
        }

        private static TMP_Text TextStretch(Transform parent, string name, string text, float size, Color col, TextAlignmentOptions align, bool outline)
        {
            var rt = Stretch(Child(parent, name), 6f, 2f, 6f, 2f);
            var tmp = Get<TextMeshProUGUI>(rt.gameObject);
            StyleText(tmp, size, col, outline, align);
            tmp.text = text;
            return tmp;
        }

        private static TMP_Text Text(Transform parent, string name, string text, float size, Vector2 pos, Vector2 box, Color col, TextAlignmentOptions align, bool outline)
        {
            var rt = Place(Child(parent, name), pos, box);
            var tmp = Get<TextMeshProUGUI>(rt.gameObject);
            StyleText(tmp, size, col, outline, align);
            tmp.text = text;
            return tmp;
        }

        private static TMP_Text TextLeft(Transform parent, string name, string text, float size, Vector2 pos, Vector2 box, Color col, bool outline)
        {
            var rt = PlaceLeft(Child(parent, name), pos, box);
            var tmp = Get<TextMeshProUGUI>(rt.gameObject);
            StyleText(tmp, size, col, outline, TextAlignmentOptions.Left);
            tmp.text = text;
            return tmp;
        }

        private static TMP_Text TextTop(Transform parent, string name, string text, float size, Vector2 pos, Vector2 box, Color col, bool outline)
        {
            var rt = PlaceTop(Child(parent, name), pos, box);
            var tmp = Get<TextMeshProUGUI>(rt.gameObject);
            StyleText(tmp, size, col, outline, TextAlignmentOptions.Center);
            tmp.text = text;
            return tmp;
        }

        private static TMP_Text TextBottom(Transform parent, string name, string text, float size, Vector2 pos, Vector2 box, Color col)
        {
            var rt = PlaceBottom(Child(parent, name), pos, box);
            var tmp = Get<TextMeshProUGUI>(rt.gameObject);
            StyleText(tmp, size, col, false, TextAlignmentOptions.Center);
            tmp.text = text;
            return tmp;
        }

        private static TMP_Text TextTopLeft(Transform parent, string name, string text, float size, Vector2 pos, Vector2 box, Color col, bool outline)
        {
            var rt = PlaceTopLeft(Child(parent, name), pos, box);
            var tmp = Get<TextMeshProUGUI>(rt.gameObject);
            StyleText(tmp, size, col, outline, TextAlignmentOptions.Left);
            tmp.text = text;
            return tmp;
        }

        private static TMP_Text TextTopRight(Transform parent, string name, string text, float size, Vector2 pos, Vector2 box, Color col, bool outline)
        {
            var rt = PlaceTopRight(Child(parent, name), pos, box);
            var tmp = Get<TextMeshProUGUI>(rt.gameObject);
            StyleText(tmp, size, col, outline, TextAlignmentOptions.Right);
            tmp.text = text;
            return tmp;
        }

        private static TMP_Text TextBottomLeft(Transform parent, string name, string text, float size, Vector2 pos, Vector2 box, Color col, bool outline)
        {
            var rt = PlaceBottomLeft(Child(parent, name), pos, box);
            var tmp = Get<TextMeshProUGUI>(rt.gameObject);
            StyleText(tmp, size, col, outline, TextAlignmentOptions.Left);
            tmp.text = text;
            return tmp;
        }

        private static RectTransform Child(Transform parent, string name)
        {
            var existing = parent.Find(name) as RectTransform;
            if (existing != null) return existing;
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        private static RectTransform Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        private static RectTransform StretchTop(RectTransform rt, float left, float right, float bottomY, float topY)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, bottomY);
            rt.offsetMax = new Vector2(-right, topY);
            return rt;
        }

        private static RectTransform Place(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static RectTransform PlaceTop(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static RectTransform PlaceBottom(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static RectTransform PlaceLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static RectTransform PlaceRight(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static RectTransform PlaceTopLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static RectTransform PlaceTopRight(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static RectTransform PlaceBottomLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static T Get<T>(GameObject go) where T : Component =>
            go.TryGetComponent<T>(out var comp) ? comp : go.AddComponent<T>();

        private static void DestroyImmediateIfExists(Transform tr)
        {
            if (tr != null) Object.DestroyImmediate(tr.gameObject);
        }

        private static void SetProp(SerializedObject so, string propName, Object obj)
        {
            var p = so.FindProperty(propName);
            if (p != null) p.objectReferenceValue = obj;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectArray(SerializedObject so, string propName, Object[] objs)
        {
            var p = so.FindProperty(propName);
            if (p == null) return;
            p.arraySize = objs.Length;
            for (int i = 0; i < objs.Length; i++)
                p.GetArrayElementAtIndex(i).objectReferenceValue = objs[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
