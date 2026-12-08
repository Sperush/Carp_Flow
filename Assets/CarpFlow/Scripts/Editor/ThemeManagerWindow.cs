using System;
using System.Collections.Generic;
using System.IO;
using CarpFlow.Core;
using CarpFlow.Localization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Editor window and quick utilities to Add, Edit, Remove, Sync, and Preview visual themes.
    /// Menu: CarpFlow > Theme > Theme Manager.
    /// </summary>
    public class ThemeManagerWindow : EditorWindow
    {
        private const string ThemeDataDir = "Assets/CarpFlow/Data/Themes";
        private const string ThemeArtDir = "Assets/CarpFlow/Art/Themes";
        private const string CatalogPath = "Assets/CarpFlow/Data/ThemeCatalog.asset";
        private const string GameConfigPath = "Assets/CarpFlow/Data/GameConfig.asset";
        private const string LocDbPath = "Assets/CarpFlow/Resources/Localization/LocalizationDatabase.asset";
        private const string PlayerDataPath = "Assets/CarpFlow/Resources/PlayerData.asset";

        private ThemeCatalog _catalog;
        private Vector2 _scroll;
        private string _newThemeId = "";
        private string _newThemeName = "";

        [MenuItem("CarpFlow/Theme/Theme Manager")]
        public static void Open()
        {
            var win = GetWindow<ThemeManagerWindow>("Theme Manager");
            win.minSize = new Vector2(460f, 520f);
            win.Show();
        }

        [MenuItem("CarpFlow/Theme/Switch to Tet Theme")]
        public static void SwitchToTet()
        {
            SwitchThemeById("tet");
        }

        [MenuItem("CarpFlow/Theme/Switch to Christmas Theme")]
        public static void SwitchToChristmas()
        {
            SwitchThemeById("christmas");
        }

        [MenuItem("CarpFlow/Theme/Switch to Default Theme")]
        public static void SwitchToDefault()
        {
            SwitchThemeById("default");
        }

        [MenuItem("CarpFlow/Theme/Rebuild & Sync Theme Catalog")]
        public static void RebuildAndSyncMenu()
        {
            RebuildAndSyncAllThemes();
        }

        private void OnEnable()
        {
            _catalog = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(CatalogPath);
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("CarpFlow Theme Manager", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Quản lý toàn bộ giao diện (Theme) theo hướng Data-Driven.\n" +
                "- Thêm/sửa/xóa theme trực tiếp bằng ScriptableObject.\n" +
                "- Đặt ảnh trùng tên vào thư mục Art/Themes/<ThemeName>/ rồi bấm Sync để tự khớp & đồng bộ 9-slice border.",
                MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            _catalog = (ThemeCatalog)EditorGUILayout.ObjectField("Theme Catalog", _catalog, typeof(ThemeCatalog), false);
            if (GUILayout.Button("Rebuild & Sync All", GUILayout.Width(150)))
            {
                RebuildAndSyncAllThemes();
                _catalog = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(CatalogPath);
            }
            EditorGUILayout.EndHorizontal();

            if (_catalog == null)
            {
                EditorGUILayout.HelpBox("ThemeCatalog.asset chưa được tạo. Bấm 'Rebuild & Sync All' để khởi tạo.", MessageType.Warning);
                return;
            }

            EditorGUILayout.Space(6);
            string activeId = GetActiveThemeId();
            EditorGUILayout.LabelField($"Active Theme: {activeId}", EditorStyles.miniBoldLabel);

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (_catalog.themes != null)
            {
                for (int i = 0; i < _catalog.themes.Count; i++)
                {
                    var theme = _catalog.themes[i];
                    if (theme == null) continue;
                    DrawThemeCard(theme, string.Equals(theme.themeId, activeId, StringComparison.OrdinalIgnoreCase));
                }
            }
            EditorGUILayout.EndScrollView();

            DrawCreateThemeBox();
        }

        private void DrawThemeCard(ThemeDefinition theme, bool isActive)
        {
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.BeginHorizontal();
            string badge = isActive ? " [ACTIVE]" : "";
            EditorGUILayout.LabelField($"{theme.fallbackDisplayName} ({theme.themeId}){badge}", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            int count = theme.spriteOverrides != null ? theme.spriteOverrides.Count : 0;
            EditorGUILayout.LabelField($"{count} sprites", EditorStyles.miniLabel, GUILayout.Width(72));
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(isActive ? "Re-Apply" : "Preview / Apply"))
            {
                SwitchThemeById(theme.themeId);
            }
            if (GUILayout.Button("Sync Art Folder", GUILayout.Width(115)))
            {
                SyncThemeFromArtFolder(theme);
            }
            if (GUILayout.Button("Ping", GUILayout.Width(52)))
            {
                Selection.activeObject = theme;
                EditorGUIUtility.PingObject(theme);
            }
            GUI.enabled = !theme.isDefaultTheme;
            if (GUILayout.Button("Remove", GUILayout.Width(68)))
            {
                if (EditorUtility.DisplayDialog("Remove Theme", $"Xóa '{theme.fallbackDisplayName}' khỏi ThemeCatalog?", "Xóa", "Hủy"))
                {
                    Undo.RecordObject(_catalog, "Remove Theme");
                    _catalog.Remove(theme.themeId);
                    EditorUtility.SetDirty(_catalog);
                    AssetDatabase.SaveAssets();
                    GUIUtility.ExitGUI();
                }
            }
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private void DrawCreateThemeBox()
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Add New Theme", EditorStyles.boldLabel);
            _newThemeId = EditorGUILayout.TextField("Theme ID (lowercase)", _newThemeId);
            _newThemeName = EditorGUILayout.TextField("Display Name", _newThemeName);

            GUI.enabled = !string.IsNullOrWhiteSpace(_newThemeId);
            if (GUILayout.Button("+ Create & Register Theme"))
            {
                CreateNewTheme(_newThemeId.Trim().ToLowerInvariant(), string.IsNullOrWhiteSpace(_newThemeName) ? _newThemeId.Trim() : _newThemeName.Trim());
                _newThemeId = "";
                _newThemeName = "";
            }
            GUI.enabled = true;
            EditorGUILayout.EndVertical();
        }

        private static string GetActiveThemeId()
        {
            if (Application.isPlaying)
            {
                var svc = Services.Get<ThemeService>();
                if (svc != null) return svc.CurrentThemeId;
            }
            var pd = AssetDatabase.LoadAssetAtPath<PlayerData>(PlayerDataPath);
            return pd != null && !string.IsNullOrEmpty(pd.themeId) ? pd.themeId : "default";
        }

        public static void SwitchThemeById(string themeId)
        {
            if (Application.isPlaying)
            {
                var svc = Services.Get<ThemeService>();
                if (svc != null && svc.SetTheme(themeId, save: true))
                {
                    Debug.Log($"[ThemeManager] Runtime switched to theme '{themeId}'.");
                    return;
                }
            }

            var catalog = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(CatalogPath);
            if (catalog == null)
            {
                Debug.LogWarning("[ThemeManager] ThemeCatalog not found. Run Rebuild & Sync Theme Catalog first.");
                return;
            }

            var theme = catalog.Get(themeId);
            if (theme == null)
            {
                Debug.LogWarning($"[ThemeManager] Theme '{themeId}' not found.");
                return;
            }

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
                }
            }

            if (Application.isPlaying)
            {
                var themeSvc = Services.Get<ThemeService>();
                if (themeSvc != null)
                {
                    themeSvc.SetTheme(theme.themeId, save: true);
                    Debug.Log($"[ThemeManager] Switched runtime theme to '{theme.themeId}'.");
                    return;
                }
            }

            int sceneCount = SceneManager.sceneCount;
            var loadedScenePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int s = 0; s < sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.IsValid() || !scene.isLoaded || ThemeService.IsV4Scene(scene)) continue;
                foreach (var root in scene.GetRootGameObjects())
                {
                    ThemeService.ApplyThemeToHierarchy(root, theme, defaultMap, spriteToCanonical, baseline);
                }
                if (!string.IsNullOrEmpty(scene.path))
                {
                    loadedScenePaths.Add(scene.path.Replace('\\', '/'));
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            string[] requiredScenePaths =
            {
                "Assets/CarpFlow/Scenes/CarpFlow_Loading.unity",
                "Assets/CarpFlow/Scenes/CarpFlow_Main.unity"
            };
            foreach (string scenePath in requiredScenePaths)
            {
                if (loadedScenePaths.Contains(scenePath)) continue;
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) continue;

                var openedScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                if (openedScene.IsValid() && openedScene.isLoaded)
                {
                    foreach (var root in openedScene.GetRootGameObjects())
                    {
                        ThemeService.ApplyThemeToHierarchy(root, theme, defaultMap, spriteToCanonical, baseline);
                    }
                    EditorSceneManager.MarkSceneDirty(openedScene);
                    EditorSceneManager.SaveScene(openedScene);
                    EditorSceneManager.CloseScene(openedScene, true);
                }
            }

            catalog.defaultThemeId = theme.themeId;
            EditorUtility.SetDirty(catalog);

            var pd = AssetDatabase.LoadAssetAtPath<PlayerData>(PlayerDataPath);
            if (pd != null)
            {
                pd.themeId = theme.themeId;
                pd.lastCatalogDefaultThemeId = theme.themeId;
                EditorUtility.SetDirty(pd);
            }

            AssetDatabase.SaveAssets();
            SceneView.RepaintAll();
            Debug.Log($"[ThemeManager] Switched default theme to '{theme.themeId}' across catalog, PlayerData, and Loading/Main scenes.");
        }

        public static void CreateNewTheme(string themeId, string displayName)
        {
            EnsureFolder(ThemeDataDir);
            EnsureFolder(ThemeArtDir);

            string folderName = char.ToUpperInvariant(themeId[0]) + themeId.Substring(1);
            EnsureFolder($"{ThemeArtDir}/{folderName}");

            string assetPath = $"{ThemeDataDir}/Theme_{folderName}.asset";
            var def = AssetDatabase.LoadAssetAtPath<ThemeDefinition>(assetPath);
            if (def == null)
            {
                def = CreateInstance<ThemeDefinition>();
                AssetDatabase.CreateAsset(def, assetPath);
            }

            def.themeId = themeId;
            def.displayNameKey = $"ui.theme.{themeId}";
            def.fallbackDisplayName = displayName;
            def.isDefaultTheme = false;

            SyncThemeFromArtFolder(def, folderName);

            var catalog = EnsureCatalog();
            catalog.AddOrUpdate(def);
            EditorUtility.SetDirty(def);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Selection.activeObject = def;
            EditorGUIUtility.PingObject(def);
        }

        public static void RebuildAndSyncAllThemes()
        {
            EnsureFolder(ThemeDataDir);
            EnsureFolder(ThemeArtDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var baseSprites = BuildBaseSpriteIndex();
            EnsureUiIconImport("Assets/CarpFlow/Art/UI/home_theme_tet.png");
            EnsureUiIconImport("Assets/CarpFlow/Art/UI/home_theme_christmas.png");
            EnsureUiIconImport("Assets/CarpFlow/Art/UI/home_theme_default.png");

            // 1. Default Theme
            var defTheme = GetOrCreateTheme($"{ThemeDataDir}/Theme_Default.asset");
            defTheme.themeId = "default";
            defTheme.displayNameKey = "ui.theme.default";
            defTheme.fallbackDisplayName = "Classic Zen";
            defTheme.isDefaultTheme = true;
            defTheme.previewIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/home_theme_default.png");
            defTheme.hudBottomBarTint = new Color(0.8443396f, 0.868689f, 1f, 1f);
            defTheme.normalCapacityColor = new Color32(0, 190, 240, 255);
            defTheme.warningCapacityColor = new Color32(245, 70, 70, 255);
            defTheme.overrideWaterColors = false;
            defTheme.enableFestivePetals = false;
            defTheme.popupSubtleTextColor = new Color32(0, 96, 140, 255);
            defTheme.popupSecondaryTextColor = new Color32(199, 217, 255, 255);
            defTheme.fishTitleAccentColor = new Color32(255, 74, 109, 255);
            defTheme.dropdownTextColor = new Color32(255, 248, 228, 255);
            defTheme.dropdownBoxTint = new Color32(14, 60, 78, 235);
            defTheme.dropdownHandleColor = new Color32(0, 220, 255, 255);
            defTheme.dailyTaskListWellColor = new Color32(89, 166, 204, 153);
            defTheme.dailyTaskItemCardColor = new Color32(184, 224, 242, 255);
            defTheme.dailyTaskProgressBgColor = new Color32(0, 105, 118, 255);
            defTheme.dailyStreakBannerColor = new Color32(28, 69, 99, 250);
            EditorUtility.SetDirty(defTheme);

            // 2. Tet Theme
            var tetTheme = GetOrCreateTheme($"{ThemeDataDir}/Theme_Tet.asset");
            tetTheme.themeId = "tet";
            tetTheme.displayNameKey = "ui.theme.tet";
            tetTheme.fallbackDisplayName = "Lunar New Year";
            tetTheme.isDefaultTheme = false;
            tetTheme.previewIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/home_theme_tet.png");
            tetTheme.hudBottomBarTint = Color.white;
            tetTheme.normalCapacityColor = new Color32(255, 204, 62, 255);
            tetTheme.warningCapacityColor = new Color32(255, 78, 66, 255);
            tetTheme.overrideWaterColors = true;
            tetTheme.waterShallowColor = new Color(0.28f, 0.78f, 0.72f, 1f);
            tetTheme.waterDeepColor = new Color(0.11f, 0.48f, 0.49f, 1f);
            tetTheme.waterEdgeColor = new Color(0.86f, 0.62f, 0.16f, 0.88f);
            tetTheme.waterCausticColor = new Color(1f, 0.94f, 0.70f, 0.88f);
            tetTheme.waterRippleCrestColor = new Color(0.92f, 0.98f, 1.0f, 1f);
            tetTheme.enableFestivePetals = true;
            tetTheme.petalPrimaryColor = new Color(1f, 0.56f, 0.68f, 0.92f);
            tetTheme.petalSecondaryColor = new Color(1f, 0.84f, 0.20f, 0.92f);
            tetTheme.popupSubtleTextColor = new Color32(255, 244, 212, 255);
            tetTheme.popupSecondaryTextColor = new Color32(255, 242, 204, 255);
            tetTheme.fishTitleAccentColor = new Color32(255, 225, 77, 255);
            tetTheme.dropdownTextColor = new Color32(255, 244, 212, 255);
            tetTheme.dropdownBoxTint = new Color32(62, 10, 16, 240);
            tetTheme.dropdownHandleColor = new Color32(255, 209, 71, 255);
            tetTheme.dailyTaskListWellColor = new Color32(62, 9, 14, 185);
            tetTheme.dailyTaskItemCardColor = new Color32(124, 24, 32, 255);
            tetTheme.dailyTaskProgressBgColor = new Color32(58, 6, 10, 255);
            tetTheme.dailyStreakBannerColor = new Color32(92, 14, 22, 250);

            SyncThemeFromArtFolder(tetTheme, "Tet", baseSprites);

            // 3. Christmas Theme
            var xmasTheme = GetOrCreateTheme($"{ThemeDataDir}/Theme_Christmas.asset");
            xmasTheme.themeId = "christmas";
            xmasTheme.displayNameKey = "ui.theme.christmas";
            xmasTheme.fallbackDisplayName = "Christmas";
            xmasTheme.isDefaultTheme = false;
            xmasTheme.previewIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/CarpFlow/Art/UI/home_theme_christmas.png");
            xmasTheme.hudBottomBarTint = Color.white;
            xmasTheme.normalCapacityColor = new Color32(255, 212, 74, 255);
            xmasTheme.warningCapacityColor = new Color32(255, 72, 68, 255);
            xmasTheme.overrideWaterColors = true;
            xmasTheme.waterShallowColor = new Color(0.44f, 0.84f, 0.96f, 1f);
            xmasTheme.waterDeepColor = new Color(0.14f, 0.48f, 0.68f, 1f);
            xmasTheme.waterEdgeColor = new Color(0.92f, 0.97f, 1f, 0.90f);
            xmasTheme.waterCausticColor = new Color(0.94f, 0.99f, 1f, 0.88f);
            xmasTheme.waterRippleCrestColor = new Color(0.92f, 0.98f, 1.0f, 1f);
            xmasTheme.enableFestivePetals = true;
            xmasTheme.petalPrimaryColor = new Color(0.96f, 0.99f, 1f, 0.95f);
            xmasTheme.petalSecondaryColor = new Color(0.76f, 0.93f, 1f, 0.92f);
            xmasTheme.popupSubtleTextColor = new Color32(236, 255, 244, 255);
            xmasTheme.popupSecondaryTextColor = new Color32(220, 248, 235, 255);
            xmasTheme.fishTitleAccentColor = new Color32(255, 225, 77, 255);
            xmasTheme.dropdownTextColor = new Color32(240, 255, 246, 255);
            xmasTheme.dropdownBoxTint = new Color32(8, 42, 30, 240);
            xmasTheme.dropdownHandleColor = new Color32(255, 212, 74, 255);
            xmasTheme.dailyTaskListWellColor = new Color32(7, 36, 25, 190);
            xmasTheme.dailyTaskItemCardColor = new Color32(18, 78, 54, 255);
            xmasTheme.dailyTaskProgressBgColor = new Color32(6, 30, 20, 255);
            xmasTheme.dailyStreakBannerColor = new Color32(160, 24, 32, 250);

            SyncThemeFromArtFolder(xmasTheme, "Christmas", baseSprites);

            // Populate Default theme's explicit default mappings from all themed sets so switching back never misses any sprite
            defTheme.spriteOverrides.Clear();
            foreach (var ov in tetTheme.spriteOverrides)
            {
                if (ov.defaultSprite != null)
                {
                    defTheme.SetSpriteOverride(ov.spriteName, ov.defaultSprite, ov.defaultSprite);
                }
            }
            foreach (var ov in xmasTheme.spriteOverrides)
            {
                if (ov.defaultSprite != null)
                {
                    defTheme.SetSpriteOverride(ov.spriteName, ov.defaultSprite, ov.defaultSprite);
                }
            }
            EditorUtility.SetDirty(defTheme);

            // 4. Catalog + GameConfig + Localization + PlayerData
            var catalog = EnsureCatalog();
            catalog.AddOrUpdate(defTheme);
            catalog.AddOrUpdate(tetTheme);
            catalog.AddOrUpdate(xmasTheme);
            if (string.IsNullOrEmpty(catalog.defaultThemeId) || catalog.Get(catalog.defaultThemeId) == null)
            {
                catalog.defaultThemeId = "default";
            }
            EditorUtility.SetDirty(catalog);

            var gameCfg = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (gameCfg != null)
            {
                gameCfg.themes = catalog;
                EditorUtility.SetDirty(gameCfg);
            }

            var locDb = AssetDatabase.LoadAssetAtPath<LocalizationDatabase>(LocDbPath);
            if (locDb != null)
            {
                locDb.EnsureThemeTerms();
                EditorUtility.SetDirty(locDb);
            }

            var pd = AssetDatabase.LoadAssetAtPath<PlayerData>(PlayerDataPath);
            if (pd != null)
            {
                if (string.IsNullOrEmpty(pd.themeId))
                {
                    pd.themeId = catalog.defaultThemeId;
                }
                if (string.IsNullOrEmpty(pd.lastCatalogDefaultThemeId))
                {
                    pd.lastCatalogDefaultThemeId = catalog.defaultThemeId;
                }
                EditorUtility.SetDirty(pd);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[ThemeManager] Synced ThemeCatalog ({catalog.themes.Count} themes, Tet={tetTheme.spriteOverrides.Count}, Christmas={xmasTheme.spriteOverrides.Count}).");
        }

        public static void SyncThemeFromArtFolder(ThemeDefinition theme, string folderOverride = null, Dictionary<string, (Sprite sprite, string assetPath)> baseSprites = null)
        {
            if (theme == null) return;
            baseSprites ??= BuildBaseSpriteIndex();

            string folderName = folderOverride;
            if (string.IsNullOrEmpty(folderName) && !string.IsNullOrEmpty(theme.themeId))
            {
                folderName = char.ToUpperInvariant(theme.themeId[0]) + theme.themeId.Substring(1);
            }

            string folderPath = $"{ThemeArtDir}/{folderName}";
            if (!AssetDatabase.IsValidFolder(folderPath))
            {
                Debug.LogWarning($"[ThemeManager] Art folder not found: {folderPath}");
                return;
            }

            theme.spriteOverrides.Clear();
            string[] files = Directory.GetFiles(folderPath, "*.png", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < files.Length; i++)
            {
                string assetPath = files[i].Replace('\\', '/');
                string key = Path.GetFileNameWithoutExtension(assetPath);

                Sprite baseSprite = null;
                string baseAssetPath = null;
                if (baseSprites.TryGetValue(key, out var baseEntry))
                {
                    baseSprite = baseEntry.sprite;
                    baseAssetPath = baseEntry.assetPath;
                }

                SyncImporterSettings(assetPath, baseAssetPath);
                Sprite themedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                if (themedSprite != null)
                {
                    theme.SetSpriteOverride(key, baseSprite, themedSprite);
                }
            }

            EditorUtility.SetDirty(theme);
        }

        private static Dictionary<string, (Sprite sprite, string assetPath)> BuildBaseSpriteIndex()
        {
            var dict = new Dictionary<string, (Sprite, string)>(StringComparer.OrdinalIgnoreCase);
            string[] searchRoots =
            {
                "Assets/CarpFlow/Art/Backgrounds",
                "Assets/CarpFlow/Art/Gameplay",
                "Assets/CarpFlow/Art/Popups",
                "Assets/CarpFlow/Art/UI"
            };

            foreach (var root in searchRoots)
            {
                if (!AssetDatabase.IsValidFolder(root)) continue;
                string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { root });
                foreach (var g in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(g);
                    if (path.StartsWith(ThemeArtDir, StringComparison.OrdinalIgnoreCase)) continue;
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

        private static void SyncImporterSettings(string targetPath, string basePath)
        {
            var targetImp = AssetImporter.GetAtPath(targetPath) as TextureImporter;
            if (targetImp == null) return;

            var baseImp = !string.IsNullOrEmpty(basePath) ? AssetImporter.GetAtPath(basePath) as TextureImporter : null;
            bool dirty = false;

            if (targetImp.textureType != TextureImporterType.Sprite)
            {
                targetImp.textureType = TextureImporterType.Sprite;
                dirty = true;
            }
            if (targetImp.spriteImportMode != SpriteImportMode.Single)
            {
                targetImp.spriteImportMode = SpriteImportMode.Single;
                dirty = true;
            }
            if (!targetImp.alphaIsTransparency)
            {
                targetImp.alphaIsTransparency = true;
                dirty = true;
            }

            float ppu = baseImp != null ? baseImp.spritePixelsToUnits : 100f;
            if (!Mathf.Approximately(targetImp.spritePixelsToUnits, ppu))
            {
                targetImp.spritePixelsToUnits = ppu;
                dirty = true;
            }

            Vector4 border = baseImp != null ? baseImp.spriteBorder : Vector4.zero;
            if (targetImp.spriteBorder != border)
            {
                targetImp.spriteBorder = border;
                dirty = true;
            }

            if (baseImp != null && targetImp.mipmapEnabled != baseImp.mipmapEnabled)
            {
                targetImp.mipmapEnabled = baseImp.mipmapEnabled;
                dirty = true;
            }

            if (dirty)
            {
                targetImp.SaveAndReimport();
            }
        }

        private static void EnsureUiIconImport(string path)
        {
            if (!File.Exists(path)) return;
            SyncImporterSettings(path, null);
        }

        private static ThemeDefinition GetOrCreateTheme(string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<ThemeDefinition>(path);
            if (existing != null) return existing;
            var created = CreateInstance<ThemeDefinition>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        private static ThemeCatalog EnsureCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ThemeCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = CreateInstance<ThemeCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            return catalog;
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
