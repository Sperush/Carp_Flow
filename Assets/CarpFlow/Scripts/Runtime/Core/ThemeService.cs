using System;
using System.Collections.Generic;
using System.Reflection;
using CarpFlow.Gameplay;
using CarpFlow.Localization;
using CarpFlow.UI;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CarpFlow.Core
{
    /// <summary>
    /// Centralized runtime theme manager: handles O(1) sprite swapping, Water2D colors,
    /// HUD tints, ambient festive petals, and persistent theme selection.
    /// </summary>
    public class ThemeService
    {
        private readonly GameConfig _config;
        private readonly SaveService _save;
        private readonly ThemeCatalog _catalog;
        private readonly ThemeCatalog _v4Catalog;
        private readonly Transform _hostRoot;
        private ThemeAmbientPetalFx _petalFx;
        private ThemeAmbientPetalFx _fallbackPetalFx;
        private bool _isHomeVisible;

        // Legacy canonical base sprite name -> original default Sprite
        private readonly Dictionary<string, Sprite> _defaultSpritesByName = new(StringComparer.Ordinal);
        // Any themed/default Sprite instance -> canonical base sprite name
        private readonly Dictionary<Sprite, string> _spriteToCanonicalName = new();
        // Component/field instance key -> canonical base sprite name (captured on first visit)
        private readonly Dictionary<int, string> _baselineByComponentId = new();

        // V4 isolated lookup tables (never cross-contaminate legacy scenes)
        private readonly Dictionary<string, Sprite> _v4DefaultSpritesByName = new(StringComparer.Ordinal);
        private readonly Dictionary<Sprite, string> _v4SpriteToCanonicalName = new();
        private readonly Dictionary<int, string> _v4BaselineByComponentId = new();

        // Reusable scan buffers to avoid per-apply heap allocations
        private static readonly List<GameObject> RootBuffer = new(32);
        private static readonly List<Image> ImageBuffer = new(128);
        private static readonly List<SlicedFilledImage> SlicedImageBuffer = new(32);
        private static readonly List<Selectable> SelectableBuffer = new(64);
        private static readonly List<SpriteRenderer> RendererBuffer = new(64);
        private static readonly List<MonoBehaviour> BehaviourBuffer = new(128);
        private static readonly List<Pond> PondBuffer = new(4);
        private static readonly List<GameHUD> HudBuffer = new(4);
        private static readonly List<TMP_Text> TextBuffer = new(128);
        private static readonly List<TabBarItem> TabBarItemBuffer = new(8);
        private static readonly Dictionary<Type, FieldInfo[]> SpriteFieldCache = new(64);

        public ThemeCatalog Catalog => _catalog;
        public ThemeCatalog V4Catalog => _v4Catalog;
        public ThemeDefinition CurrentTheme { get; private set; }
        public ThemeDefinition CurrentV4Theme { get; private set; }
        public string CurrentThemeId => CurrentTheme != null ? CurrentTheme.themeId : "default";
        public string CurrentV4ThemeId => CurrentV4Theme != null ? CurrentV4Theme.themeId : "default";
        public IReadOnlyList<ThemeDefinition> AvailableThemes =>
            _catalog != null && _catalog.themes != null ? _catalog.themes : Array.Empty<ThemeDefinition>();
        public IReadOnlyList<ThemeDefinition> AvailableV4Themes =>
            _v4Catalog != null && _v4Catalog.themes != null ? _v4Catalog.themes : Array.Empty<ThemeDefinition>();

        public ThemeService(GameConfig config, SaveService save, Transform hostRoot = null)
        {
            _config = config;
            _save = save;
            _catalog = config != null ? config.themes : null;
            _v4Catalog = config != null ? config.v4Themes : null;
            _hostRoot = hostRoot;

#if UNITY_EDITOR
            if (_catalog == null)
            {
                _catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<ThemeCatalog>("Assets/CarpFlow/Data/ThemeCatalog.asset");
            }
            if (_v4Catalog == null)
            {
                _v4Catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<ThemeCatalog>("Assets/CarpFlow/Data/ThemeCatalog_V4.asset");
            }
#endif

            BuildLookupTables();

            string catalogDefault = _catalog != null && !string.IsNullOrEmpty(_catalog.defaultThemeId)
                ? _catalog.defaultThemeId
                : "default";

            string initialId = catalogDefault;
            if (save != null && save.Data != null && (_catalog == null || !_catalog.forceCatalogDefaultAtRuntime))
            {
                bool catalogDefaultChanged = !string.Equals(save.Data.lastCatalogDefaultThemeId, catalogDefault, StringComparison.OrdinalIgnoreCase);
                if (!catalogDefaultChanged && !string.IsNullOrEmpty(save.Data.themeId))
                {
                    initialId = save.Data.themeId;
                }
            }

            CurrentTheme = _catalog != null ? _catalog.Get(initialId) : null;
            if (_v4Catalog != null)
            {
                string v4Default = !string.IsNullOrEmpty(_v4Catalog.defaultThemeId) ? _v4Catalog.defaultThemeId : "default";
                string v4InitId = _v4Catalog.forceCatalogDefaultAtRuntime || save?.Data == null || string.IsNullOrEmpty(save.Data.themeId)
                    ? v4Default
                    : save.Data.themeId;
                CurrentV4Theme = _v4Catalog.Get(v4InitId);
            }

            if (CurrentTheme != null && save != null && save.Data != null)
            {
                bool needsSave = !string.Equals(save.Data.themeId, CurrentTheme.themeId, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(save.Data.lastCatalogDefaultThemeId, catalogDefault, StringComparison.OrdinalIgnoreCase);
                save.Data.themeId = CurrentTheme.themeId;
                save.Data.lastCatalogDefaultThemeId = catalogDefault;
                if (needsSave)
                {
                    save.Save();
                }
            }

            ApplyToAllLoadedScenes();
            UpdatePetalFx();
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void BuildLookupTables()
        {
            BuildLookupTablesForCatalog(_catalog, _defaultSpritesByName, _spriteToCanonicalName);
            BuildLookupTablesForCatalog(_v4Catalog, _v4DefaultSpritesByName, _v4SpriteToCanonicalName);
        }

        private static void BuildLookupTablesForCatalog(
            ThemeCatalog catalog,
            Dictionary<string, Sprite> defaultSpritesByName,
            Dictionary<Sprite, string> spriteToCanonicalName)
        {
            defaultSpritesByName.Clear();
            spriteToCanonicalName.Clear();

            if (catalog == null || catalog.themes == null) return;

            for (int i = 0; i < catalog.themes.Count; i++)
            {
                var theme = catalog.themes[i];
                if (theme == null || theme.spriteOverrides == null) continue;

                for (int j = 0; j < theme.spriteOverrides.Count; j++)
                {
                    var ov = theme.spriteOverrides[j];
                    if (string.IsNullOrEmpty(ov.spriteName)) continue;

                    if (ov.defaultSprite != null)
                    {
                        Sprite defSpr = ResolveRuntimeSprite(ov.defaultSprite);
                        if (defSpr != null)
                        {
                            defaultSpritesByName[ov.spriteName] = defSpr;
                            spriteToCanonicalName[defSpr] = ov.spriteName;
                        }
                        spriteToCanonicalName[ov.defaultSprite] = ov.spriteName;
                    }

                    if (ov.themedSprite != null)
                    {
                        Sprite themedSpr = theme.isDefaultTheme
                            ? ResolveRuntimeSprite(ov.themedSprite)
                            : ov.themedSprite;
                        if (themedSpr != null)
                        {
                            spriteToCanonicalName[themedSpr] = ov.spriteName;
                        }
                        spriteToCanonicalName[ov.themedSprite] = ov.spriteName;
                    }
                }
            }
        }

        private static Sprite ResolveRuntimeSprite(Sprite sprite)
        {
#if !UNITY_EDITOR
            return CarpFlow.Internal.VaultSpriteRestorer.ResolveSprite(sprite);
#else
            return sprite;
#endif
        }

        public bool SetTheme(string themeId, bool save = true)
        {
            if (IsV4Scene(SceneManager.GetActiveScene()) && _v4Catalog != null)
            {
                return SetV4Theme(themeId, save);
            }

            if (_catalog == null) return false;
            var next = _catalog.Get(themeId);
            if (next == null) return false;

            CurrentTheme = next;
            if (save && _save != null && _save.Data != null)
            {
                _save.Data.themeId = next.themeId;
                if (_catalog != null && !string.IsNullOrEmpty(_catalog.defaultThemeId))
                {
                    _save.Data.lastCatalogDefaultThemeId = _catalog.defaultThemeId;
                }
                _save.Save();
            }

            ApplyToAllLoadedScenes();
            UpdatePetalFx();
            EventBus<ThemeChangedEvent>.Raise(new ThemeChangedEvent { themeId = next.themeId });
            return true;
        }

        public bool SetV4Theme(string themeId, bool save = false)
        {
            if (_v4Catalog == null) return false;
            var next = _v4Catalog.Get(themeId);
            if (next == null) return false;

            CurrentV4Theme = next;
            if (save && _save != null && _save.Data != null && !_v4Catalog.forceCatalogDefaultAtRuntime)
            {
                _save.Data.themeId = next.themeId;
                _save.Save();
            }

            ApplyToAllLoadedScenes();
            UpdatePetalFx();
            EventBus<ThemeChangedEvent>.Raise(new ThemeChangedEvent { themeId = next.themeId });
            return true;
        }

        public ThemeDefinition CycleNextTheme()
        {
            if (_catalog == null) return null;
            var next = _catalog.GetNext(CurrentThemeId);
            if (next == null) return null;
            SetTheme(next.themeId, save: true);
            return next;
        }

        public string GetDisplayName(ThemeDefinition theme)
        {
            if (theme == null) return string.Empty;
            var loc = LocalizationManager.Instance;
            if (loc != null && !string.IsNullOrEmpty(theme.displayNameKey))
            {
                return loc.GetWithFallback(theme.displayNameKey, theme.fallbackDisplayName);
            }
            return string.IsNullOrEmpty(theme.fallbackDisplayName) ? theme.themeId : theme.fallbackDisplayName;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _isHomeVisible = false;
            UpdatePetalFx();
            ApplyToScene(scene);
        }

        public void ApplyToAllLoadedScenes()
        {
            int count = SceneManager.sceneCount;
            for (int i = 0; i < count; i++)
            {
                ApplyToScene(SceneManager.GetSceneAt(i));
            }
        }

        public static bool IsV4Scene(Scene scene)
        {
            return scene.IsValid() && scene.name.EndsWith("_V4", StringComparison.OrdinalIgnoreCase);
        }

        private static bool HasLoadedV4Scene()
        {
            int count = SceneManager.sceneCount;
            for (int i = 0; i < count; i++)
            {
                if (IsV4Scene(SceneManager.GetSceneAt(i))) return true;
            }
            return false;
        }

        private static bool IsSceneOptedOut(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return false;
            if (IsV4Scene(scene)) return true;

            var roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && roots[i].GetComponentInChildren<ThemeOverrideOptOut>(true) != null)
                    return true;
            }
            return false;
        }

        public void ApplyToScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;

            if (IsV4Scene(scene))
            {
                if (CurrentV4Theme == null) return;
                RootBuffer.Clear();
                scene.GetRootGameObjects(RootBuffer);
                for (int i = 0; i < RootBuffer.Count; i++)
                {
                    var root = RootBuffer[i];
                    if (root == null) continue;
                    if (root.GetComponent<ThemeOverrideOptOut>() != null) continue;
                    ApplyThemeToHierarchy(root, CurrentV4Theme, _v4DefaultSpritesByName, _v4SpriteToCanonicalName, _v4BaselineByComponentId, skipOptOutSubtrees: true);
                }
                RootBuffer.Clear();
                return;
            }

            if (CurrentTheme == null) return;
            if (IsSceneOptedOut(scene)) return;

            RootBuffer.Clear();
            scene.GetRootGameObjects(RootBuffer);
            for (int i = 0; i < RootBuffer.Count; i++)
            {
                var root = RootBuffer[i];
                if (root != null) ApplyToGameObjectInternal(root);
            }
            RootBuffer.Clear();
        }

        public void ApplyToGameObject(GameObject root)
        {
            if (root == null) return;
            if (IsV4Scene(root.scene))
            {
                if (CurrentV4Theme == null) return;
                if (root.GetComponentInParent<ThemeOverrideOptOut>(true) != null) return;
                ApplyThemeToHierarchy(root, CurrentV4Theme, _v4DefaultSpritesByName, _v4SpriteToCanonicalName, _v4BaselineByComponentId, skipOptOutSubtrees: true);
                return;
            }

            if (CurrentTheme == null) return;
            if (root.GetComponentInParent<ThemeOverrideOptOut>(true) != null ||
                root.GetComponentInChildren<ThemeOverrideOptOut>(true) != null ||
                IsSceneOptedOut(root.scene))
                return;
            ApplyToGameObjectInternal(root);
        }

        private void ApplyToGameObjectInternal(GameObject root)
        {
            ApplyThemeToHierarchy(root, CurrentTheme, _defaultSpritesByName, _spriteToCanonicalName, _baselineByComponentId);
        }

        public void RegisterAmbientPetalFx(ThemeAmbientPetalFx fx)
        {
            if (fx == null || ReferenceEquals(_petalFx, fx)) return;
            if (_fallbackPetalFx != null && !ReferenceEquals(_fallbackPetalFx, fx))
            {
                _fallbackPetalFx.Configure(false, Color.white, Color.white);
            }
            _petalFx = fx;
            UpdatePetalFx();
        }

        public void SetHomeVisible(bool visible)
        {
            if (_isHomeVisible != visible)
            {
                _isHomeVisible = visible;
                UpdatePetalFx();
            }
            if (visible && _petalFx != null && _petalFx.gameObject.activeSelf)
            {
                _petalFx.AlignToCamera();
            }
        }

        public void RefreshAmbientPetalsBounds()
        {
            if (_isHomeVisible && _petalFx != null && _petalFx.gameObject.activeSelf)
            {
                _petalFx.AlignToCamera();
            }
        }

        private void UpdatePetalFx()
        {
            ThemeDefinition activeTheme = (HasLoadedV4Scene() && CurrentV4Theme != null) ? CurrentV4Theme : CurrentTheme;
            bool shouldShow = _isHomeVisible && activeTheme != null && activeTheme.enableFestivePetals;
            if (_petalFx == null)
            {
                if (!shouldShow || _hostRoot == null) return;
                var fxGo = new GameObject("[ThemeAmbientPetals]");
                fxGo.transform.SetParent(_hostRoot, false);
                _fallbackPetalFx = fxGo.AddComponent<ThemeAmbientPetalFx>();
                _petalFx = _fallbackPetalFx;
            }

            _petalFx.Configure(
                shouldShow,
                activeTheme != null ? activeTheme.petalPrimaryColor : Color.white,
                activeTheme != null ? activeTheme.petalSecondaryColor : Color.white,
                activeTheme != null ? activeTheme.ambientParticleStyle : AmbientParticleStyle.Petal,
                activeTheme != null ? activeTheme.ambientMainSheet : null,
                activeTheme != null ? activeTheme.ambientBatSheet : null,
                activeTheme != null ? activeTheme.ambientWispSheet : null);
        }

        /// <summary>
        /// Shared zero-allocation hierarchy theming pass used by both runtime ThemeService and Editor previews.
        /// </summary>
        public static void ApplyThemeToHierarchy(
            GameObject root,
            ThemeDefinition theme,
            Dictionary<string, Sprite> defaultSprites,
            Dictionary<Sprite, string> spriteToCanonical,
            Dictionary<int, string> baselineByComponentId,
            bool skipOptOutSubtrees = false)
        {
            if (root == null || theme == null) return;

            // 1. UI Images
            ImageBuffer.Clear();
            root.GetComponentsInChildren(true, ImageBuffer);
            for (int i = 0; i < ImageBuffer.Count; i++)
            {
                var img = ImageBuffer[i];
                if (img == null) continue;
                if (skipOptOutSubtrees && img.GetComponentInParent<ThemeOverrideOptOut>(true) != null) continue;

                string canonical = ResolveCanonicalName(img.GetInstanceID(), img.sprite, defaultSprites, spriteToCanonical, baselineByComponentId);
                if (!string.IsNullOrEmpty(canonical))
                {
                    Sprite target = ResolveThemedOrDefault(canonical, theme, defaultSprites);
                    if (target != null && !ReferenceEquals(img.sprite, target))
                    {
                        bool hasExplicitOverride = img.overrideSprite != null && !ReferenceEquals(img.overrideSprite, img.sprite);
                        if (!hasExplicitOverride) img.overrideSprite = null;
                        img.sprite = target;
                    }

                    if (!theme.isV4Theme && string.Equals(canonical, "bar_bottom_game", StringComparison.Ordinal))
                    {
                        img.color = theme.hudBottomBarTint;
                    }
                }
            }
            ImageBuffer.Clear();

            // 2. SlicedFilledImages (capacity slider, progress slider, etc.)
            SlicedImageBuffer.Clear();
            root.GetComponentsInChildren(true, SlicedImageBuffer);
            for (int i = 0; i < SlicedImageBuffer.Count; i++)
            {
                var sfi = SlicedImageBuffer[i];
                if (sfi == null) continue;
                if (skipOptOutSubtrees && sfi.GetComponentInParent<ThemeOverrideOptOut>(true) != null) continue;

                string canonical = ResolveCanonicalName(sfi.GetInstanceID(), sfi.sprite, defaultSprites, spriteToCanonical, baselineByComponentId);
                if (!string.IsNullOrEmpty(canonical))
                {
                    Sprite target = ResolveThemedOrDefault(canonical, theme, defaultSprites);
                    if (target != null && !ReferenceEquals(sfi.sprite, target))
                    {
                        sfi.sprite = target;
                    }
                }
            }
            SlicedImageBuffer.Clear();

            // 3. Selectable SpriteSwap states
            SelectableBuffer.Clear();
            root.GetComponentsInChildren(true, SelectableBuffer);
            for (int i = 0; i < SelectableBuffer.Count; i++)
            {
                var sel = SelectableBuffer[i];
                if (sel == null || sel.transition != Selectable.Transition.SpriteSwap) continue;
                if (skipOptOutSubtrees && sel.GetComponentInParent<ThemeOverrideOptOut>(true) != null) continue;

                var ss = sel.spriteState;
                bool changed = false;
                if (TrySwapSpriteRef(ss.highlightedSprite, theme, defaultSprites, spriteToCanonical, out var hl))
                {
                    ss.highlightedSprite = hl;
                    changed = true;
                }
                if (TrySwapSpriteRef(ss.pressedSprite, theme, defaultSprites, spriteToCanonical, out var pr))
                {
                    ss.pressedSprite = pr;
                    changed = true;
                }
                if (TrySwapSpriteRef(ss.selectedSprite, theme, defaultSprites, spriteToCanonical, out var sl))
                {
                    ss.selectedSprite = sl;
                    changed = true;
                }
                if (TrySwapSpriteRef(ss.disabledSprite, theme, defaultSprites, spriteToCanonical, out var ds))
                {
                    ss.disabledSprite = ds;
                    changed = true;
                }
                if (changed) sel.spriteState = ss;
            }
            SelectableBuffer.Clear();

            // 4. World SpriteRenderers
            RendererBuffer.Clear();
            root.GetComponentsInChildren(true, RendererBuffer);
            for (int i = 0; i < RendererBuffer.Count; i++)
            {
                var sr = RendererBuffer[i];
                if (sr == null) continue;
                if (skipOptOutSubtrees && sr.GetComponentInParent<ThemeOverrideOptOut>(true) != null) continue;

                string canonical = ResolveCanonicalName(sr.GetInstanceID(), sr.sprite, defaultSprites, spriteToCanonical, baselineByComponentId);
                if (!string.IsNullOrEmpty(canonical))
                {
                    Sprite target = ResolveThemedOrDefault(canonical, theme, defaultSprites);
                    if (target != null && !ReferenceEquals(sr.sprite, target))
                    {
                        sr.sprite = target;
                    }
                }
            }
            RendererBuffer.Clear();

            // 5. CarpFlow MonoBehaviour Sprite & Sprite[] fields (level icons, gift icons, spLevel, etc.)
            BehaviourBuffer.Clear();
            root.GetComponentsInChildren(true, BehaviourBuffer);
            for (int i = 0; i < BehaviourBuffer.Count; i++)
            {
                var mb = BehaviourBuffer[i];
                if (mb == null) continue;
                if (skipOptOutSubtrees && mb.GetComponentInParent<ThemeOverrideOptOut>(true) != null) continue;

                Type type = mb.GetType();
                string ns = type.Namespace;
                if (string.IsNullOrEmpty(ns) || !ns.StartsWith("CarpFlow", StringComparison.Ordinal))
                    continue;

                FieldInfo[] fields = GetSpriteFields(type);
                for (int f = 0; f < fields.Length; f++)
                {
                    var field = fields[f];
                    object val = field.GetValue(mb);
                    if (val == null) continue;

                    if (field.FieldType == typeof(Sprite))
                    {
                        if (val is Sprite sp && TrySwapSpriteRef(sp, theme, defaultSprites, spriteToCanonical, out var rep))
                        {
                            field.SetValue(mb, rep);
                        }
                    }
                    else if (field.FieldType == typeof(Sprite[]))
                    {
                        if (val is Sprite[] arr)
                        {
                            for (int k = 0; k < arr.Length; k++)
                            {
                                if (arr[k] != null && TrySwapSpriteRef(arr[k], theme, defaultSprites, spriteToCanonical, out var rep))
                                {
                                    arr[k] = rep;
                                }
                            }
                        }
                    }
                }
            }
            BehaviourBuffer.Clear();

            // 6. Pond water shader colors
            PondBuffer.Clear();
            root.GetComponentsInChildren(true, PondBuffer);
            for (int i = 0; i < PondBuffer.Count; i++)
            {
                PondBuffer[i]?.ApplyWaterTheme(theme);
            }
            PondBuffer.Clear();

            // 7. GameHUD tints & capacity colors
            HudBuffer.Clear();
            root.GetComponentsInChildren(true, HudBuffer);
            for (int i = 0; i < HudBuffer.Count; i++)
            {
                HudBuffer[i]?.ApplyTheme(theme);
            }
            HudBuffer.Clear();

            // 8. Semantic UI text & container contrast colors (V4 vs Legacy)
            if (theme.isV4Theme)
            {
                ApplyV4ThemeVisuals(root, theme);
            }
            else
            {
                ApplyUiContrastTheme(root, theme);
            }
        }

        private static Material FindTmpOutlineMaterial(TMP_FontAsset font)
        {
            if (font == null) return null;
            var loc = LocalizationManager.Instance;
            Material locMat = loc != null ? loc.CurrentOutlineMaterial : null;
            if (locMat != null) return locMat;
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/CarpFlow/Art/Fonts/LilitaOne-Regular Outline Atlas Material.mat");
#else
            return null;
#endif
        }

        private static void ApplyV4ThemeVisuals(GameObject root, ThemeDefinition theme)
        {
            if (root == null || theme == null) return;

            // HomeScreen-specific overrides (Play button sprite/label, WinStreak fill, ZenWater material)
            if (root.GetComponentInChildren<HomeScreen>(true) is HomeScreen home)
            {
                var playBtnT = home.transform.Find("HomeContent/PlayButton");
                if (playBtnT != null)
                {
                    if (theme.homePlayButtonSprite != null && playBtnT.TryGetComponent<Image>(out var playImg))
                    {
                        playImg.overrideSprite = null;
                        playImg.sprite = theme.isDefaultTheme
                            ? ResolveRuntimeSprite(theme.homePlayButtonSprite)
                            : theme.homePlayButtonSprite;
                    }
                    var playLbl = playBtnT.Find("Label")?.GetComponent<TMP_Text>();
                    if (playLbl != null)
                    {
                        playLbl.color = theme.homePlayButtonTextColor;
                        if (playLbl.font != null)
                        {
                            Material targetMat = theme.homePlayButtonTextOutline
                                ? FindTmpOutlineMaterial(playLbl.font) ?? playLbl.font.material
                                : playLbl.font.material;
                            if (targetMat != null && !ReferenceEquals(playLbl.fontSharedMaterial, targetMat))
                            {
                                playLbl.fontSharedMaterial = targetMat;
                            }
                        }
                    }
                }

                var streakFillT = home.transform.Find("HomeContent/WinStreakBar/Track/Fill");
                if (streakFillT != null && theme.homeWinStreakFillSprite != null && streakFillT.TryGetComponent<SlicedFilledImage>(out var streakFill))
                {
                    streakFill.sprite = theme.isDefaultTheme
                        ? ResolveRuntimeSprite(theme.homeWinStreakFillSprite)
                        : theme.homeWinStreakFillSprite;
                }

                var streakTitle = home.transform.Find("HomeContent/WinStreakBar/Title")?.GetComponent<TMP_Text>();
                if (streakTitle != null)
                {
                    streakTitle.color = theme.v4AccentTextColor;
                    Material outMat = FindTmpOutlineMaterial(streakTitle.font);
                    if (outMat != null && !ReferenceEquals(streakTitle.fontSharedMaterial, outMat))
                    {
                        streakTitle.fontSharedMaterial = outMat;
                    }
                }

                var timerLbl = home.transform.Find("HomeContent/TopBar/HeartPill/TimerSub/Label")?.GetComponent<TMP_Text>();
                if (timerLbl != null)
                {
                    timerLbl.color = theme.isDefaultTheme ? new Color32(123, 231, 255, 255) : theme.v4SecondaryTextColor;
                }

                var homeBgImg = home.transform.Find("HomeContent/Bg")?.GetComponent<Image>();
                if (homeBgImg != null && theme.zenWaterMaterial != null && !ReferenceEquals(homeBgImg.material, theme.zenWaterMaterial))
                {
                    homeBgImg.material = theme.zenWaterMaterial;
                }
            }

            // CurrencyView floating header heart timer
            var curTimerLbl = root.transform.Find("HeartPill/TimerSub/Label")?.GetComponent<TMP_Text>()
                           ?? root.transform.Find("CurrencyView/HeartPill/TimerSub/Label")?.GetComponent<TMP_Text>();
            if (curTimerLbl != null)
            {
                curTimerLbl.color = theme.isDefaultTheme ? new Color32(123, 231, 255, 255) : theme.v4SecondaryTextColor;
            }

            // ShopView semantic section & subtitle colors
            if (root.GetComponentInChildren<ShopView>(true) is ShopView shop)
            {
                Transform st = shop.transform;
                var spHdr = st.Find("Scroll/Viewport/Content/SpecialsHeader/Label")?.GetComponent<TMP_Text>();
                if (spHdr != null) spHdr.color = theme.isDefaultTheme ? new Color32(154, 216, 255, 255) : theme.v4SectionHeaderColor;

                var bsHdr = st.Find("Scroll/Viewport/Content/BoosterHeader/Label")?.GetComponent<TMP_Text>();
                if (bsHdr != null) bsHdr.color = theme.isDefaultTheme ? new Color32(89, 202, 255, 255) : theme.v4SectionHeaderColor;

                var silSub = st.Find("Scroll/Viewport/Content/ChestRow/SilverChestCard/Sub")?.GetComponent<TMP_Text>();
                if (silSub != null) silSub.color = theme.v4SecondaryTextColor;

                var silBadge = st.Find("Scroll/Viewport/Content/ChestRow/SilverChestCard/Badge/Label")?.GetComponent<TMP_Text>();
                if (silBadge != null) silBadge.color = theme.v4SecondaryTextColor;
            }

            // KoiSanctuaryTabView semantic colors & tray '+' icons
            if (root.GetComponentInChildren<KoiSanctuaryTabView>(true) is KoiSanctuaryTabView sanctuary)
            {
                Transform kt = sanctuary.transform;
                var slotRow = kt.Find("SummonedTray/SlotRow");
                if (slotRow != null)
                {
                    for (int s = 0; s < slotRow.childCount; s++)
                    {
                        var plusTxt = slotRow.GetChild(s).Find("EmptyPlus")?.GetComponent<TMP_Text>();
                        if (plusTxt != null) plusTxt.color = theme.v4EmptySlotIconColor;
                    }
                }
                var counterLbl = kt.Find("Header/CounterPill/Counter")?.GetComponent<TMP_Text>();
                if (counterLbl != null)
                {
                    counterLbl.color = theme.isDefaultTheme ? new Color32(124, 232, 255, 255) : Color.white;
                }
                var sumRecallT = kt.Find("SelectedInfoPanel/SummonRecallBtn");
                if (sumRecallT != null)
                {
                    var sumBtn = sumRecallT.GetComponent<Button>();
                    var sumImg = sumRecallT.GetComponent<Image>();
                    bool isDisabledLook = (sumBtn != null && !sumBtn.interactable) ||
                        (sumImg != null && sumImg.sprite != null && sumImg.sprite.name.IndexOf("disabled", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (isDisabledLook)
                    {
                        Color disCol = theme.isDefaultTheme ? new Color(0.604f, 0.722f, 0.851f, 1f) : theme.v4DisabledTextColor;
                        var sumLbl = sumRecallT.Find("Label")?.GetComponent<TMP_Text>();
                        if (sumLbl != null) sumLbl.color = disCol;
                        var lockIco = sumRecallT.Find("LockIcon")?.GetComponent<Image>();
                        if (lockIco != null) lockIco.color = disCol;
                    }
                }
                sanctuary.ApplyV4ThemeColors(theme);
            }

            // DragonLeagueTabView semantic colors
            if (root.GetComponentInChildren<DragonLeagueTabView>(true) is DragonLeagueTabView league)
            {
                league.ApplyV4ThemeColors(theme);
            }

            // MapTabView mode switcher inactive label
            if (root.GetComponentInChildren<MapTabView>(true) is MapTabView mapTab)
            {
                mapTab.ApplyV4ThemeColors(theme);
            }

            // ShopThemeTabView & CollectionThemesTabView (09e / 09f live button/card/text theming)
            var shopThemeViews = root.GetComponentsInChildren<ShopThemeTabView>(true);
            for (int i = 0; i < shopThemeViews.Length; i++)
            {
                var stv = shopThemeViews[i];
                if (stv != null && stv.GetComponentInParent<ThemeOverrideOptOut>(true) == null)
                    stv.ApplyV4Theme(theme);
            }
            var colThemeViews = root.GetComponentsInChildren<CollectionThemesTabView>(true);
            for (int i = 0; i < colThemeViews.Length; i++)
            {
                var ctv = colThemeViews[i];
                if (ctv != null && ctv.GetComponentInParent<ThemeOverrideOptOut>(true) == null)
                    ctv.ApplyV4Theme(theme);
            }

            // LuckySpinPopup subtle timer & spin count labels + bonus chest bar fill
            if (root.GetComponentInChildren<LuckySpinPopup>(true) is LuckySpinPopup spinPopup)
            {
                Transform pt = spinPopup.transform;
                var resetLbl = pt.Find("Panel/ResetTimerPill/Label")?.GetComponent<TMP_Text>();
                if (resetLbl != null) resetLbl.color = theme.v4SecondaryTextColor;
                var adCnt = pt.Find("Panel/SpinAdBtn/Count")?.GetComponent<TMP_Text>();
                if (adCnt != null) adCnt.color = theme.v4SecondaryTextColor;
                var bonusFill = pt.Find("Panel/BonusChestBox/Track/Fill")?.GetComponent<SlicedFilledImage>();
                if (bonusFill != null && theme.spinBonusFillSprite != null)
                {
                    bonusFill.sprite = theme.isDefaultTheme
                        ? ResolveRuntimeSprite(theme.spinBonusFillSprite)
                        : theme.spinBonusFillSprite;
                }
            }

            // EditProfilePopup locked gem slot InnerBevel tint + 16b TabSwitcher/FrameGrid theme sync
            if (root.GetComponentInChildren<EditProfilePopup>(true) is EditProfilePopup editProfile)
            {
                Transform gridT = editProfile.transform.Find("Panel/AvatarGrid");
                if (gridT != null)
                {
                    for (int a = 0; a < gridT.childCount; a++)
                    {
                        Transform slotT = gridT.GetChild(a);
                        if (slotT.name.EndsWith("_7", StringComparison.Ordinal)) continue;
                        var pillImg = slotT.Find("UnlockPill")?.GetComponent<Image>();
                        if (pillImg != null && pillImg.sprite != null && pillImg.sprite.name.IndexOf("pass", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        var innerBevel = slotT.Find("LockedFrameBg/InnerBevel")?.GetComponent<Image>();
                        if (innerBevel != null)
                        {
                            innerBevel.color = theme.v4AvatarLockedInnerColor;
                        }
                    }
                }
                editProfile.ApplyV4Theme(theme);
            }

            // DragonPassPopup themed badges, buttons & secondary descriptions
            if (root.GetComponentInChildren<DragonPassPopup>(true) is DragonPassPopup passPopup)
            {
                passPopup.ApplyV4Theme(theme);
            }

            // GameHUD locked booster pills
            if (root.GetComponentInChildren<GameHUD>(true) is GameHUD gameHud)
            {
                Transform ht = gameHud.transform;
                for (int b = 0; b < 3; b++)
                {
                    var ul = ht.Find($"BottomLayout/Booster_{b}/Lock/UnlockPill/UnlockLabel")?.GetComponent<TMP_Text>();
                    if (ul != null) ul.color = theme.v4SecondaryTextColor;
                }
            }

            // TabBar selected/unselected label colors & vertical dividers
            var tabBars = root.GetComponentsInChildren<TabBar>(true);
            for (int i = 0; i < tabBars.Length; i++)
            {
                var tb = tabBars[i];
                if (tb != null && tb.GetComponentInParent<ThemeOverrideOptOut>(true) == null)
                {
                    tb.ApplyDividerColor(theme.tabDividerColor);
                    tb.SyncDividersForActiveTab();
                }
            }

            // LoadingScreen V4 Splash palette & animated Koi Wave Slider theme
            var loadingScreens = root.GetComponentsInChildren<LoadingScreen>(true);
            for (int i = 0; i < loadingScreens.Length; i++)
            {
                var ls = loadingScreens[i];
                if (ls != null && ls.GetComponentInParent<ThemeOverrideOptOut>(true) == null)
                {
                    ls.ApplyV4Theme(theme);
                }
            }

            TabBarItemBuffer.Clear();
            root.GetComponentsInChildren(true, TabBarItemBuffer);
            for (int i = 0; i < TabBarItemBuffer.Count; i++)
            {
                var item = TabBarItemBuffer[i];
                if (item != null && item.GetComponentInParent<ThemeOverrideOptOut>(true) == null)
                {
                    item.ApplyThemeTextColors(theme.tabSelectedTextColor, theme.tabUnselectedTextColor);
                }
            }
            TabBarItemBuffer.Clear();

            // Popup Dimmers ("Dim" / "Dimmer")
            ImageBuffer.Clear();
            root.GetComponentsInChildren(true, ImageBuffer);
            for (int i = 0; i < ImageBuffer.Count; i++)
            {
                var img = ImageBuffer[i];
                if (img == null || img.sprite != null) continue;
                string n = img.gameObject.name;
                if (string.Equals(n, "Dim", StringComparison.Ordinal) || string.Equals(n, "Dimmer", StringComparison.Ordinal))
                {
                    Color c = theme.v4DimmerColor;
                    if (img.color.a > 0.05f && img.color.a < 0.95f)
                    {
                        c.a = theme.v4DimmerColor.a;
                        img.color = c;
                    }
                }
            }
            ImageBuffer.Clear();
        }

        private static void ApplyUiContrastTheme(GameObject root, ThemeDefinition theme)
        {
            if (root == null || theme == null) return;

            var loc = LocalizationManager.Instance;

            TextBuffer.Clear();
            root.GetComponentsInChildren(true, TextBuffer);
            for (int i = 0; i < TextBuffer.Count; i++)
            {
                var tmp = TextBuffer[i];
                if (tmp == null) continue;

                Transform t = tmp.transform;
                string n = t.name;

                if (string.Equals(n, "Hint", StringComparison.Ordinal) && HasAncestorNamed(t, "ChestInfoPopup"))
                {
                    tmp.color = theme.popupSubtleTextColor;
                    if (tmp.TryGetComponent<LocalizedText>(out var locComp))
                    {
                        locComp.UseOutline = !theme.isDefaultTheme;
                    }
                    else if (loc != null)
                    {
                        loc.ApplyFontAndMaterial(tmp, !theme.isDefaultTheme);
                    }
                    continue;
                }

                if (string.Equals(n, "Name", StringComparison.Ordinal) &&
                    (HasAncestorNamed(t, "FishUnlockPopup") ||
                     (t.parent != null && string.Equals(t.parent.name, "InfoArea", StringComparison.Ordinal) && HasAncestorNamed(t, "FishCollectionPanel"))))
                {
                    tmp.color = theme.fishTitleAccentColor;
                    continue;
                }

                if ((HasAncestorNamed(t, "NoAdsPopup") &&
                     ((string.Equals(n, "Text", StringComparison.Ordinal) && t.parent != null &&
                       (string.Equals(t.parent.name, "Line1", StringComparison.Ordinal) || string.Equals(t.parent.name, "Line2", StringComparison.Ordinal))) ||
                      (string.Equals(n, "Label", StringComparison.Ordinal) && t.parent != null && string.Equals(t.parent.name, "NotNowBtn", StringComparison.Ordinal)))) ||
                    (string.Equals(n, "Counter", StringComparison.Ordinal) && t.parent != null &&
                     string.Equals(t.parent.name, "Header", StringComparison.Ordinal) && HasAncestorNamed(t, "FishCollectionPanel")))
                {
                    tmp.color = theme.popupSecondaryTextColor;
                    continue;
                }

                if ((string.Equals(n, "Label", StringComparison.Ordinal) || string.Equals(n, "Item Label", StringComparison.Ordinal)) &&
                    HasAncestorNamed(t, "SettingsPopup") &&
                    (HasAncestorNamed(t, "Language") || HasAncestorNamed(t, "Theme")))
                {
                    tmp.color = theme.dropdownTextColor;
                }
            }
            TextBuffer.Clear();

            ImageBuffer.Clear();
            root.GetComponentsInChildren(true, ImageBuffer);
            for (int i = 0; i < ImageBuffer.Count; i++)
            {
                var img = ImageBuffer[i];
                if (img == null) continue;

                Transform t = img.transform;
                string n = t.name;

                if (HasAncestorNamed(t, "SettingsPopup"))
                {
                    if ((string.Equals(n, "ToggleRow", StringComparison.Ordinal) ||
                         string.Equals(n, "Language", StringComparison.Ordinal) ||
                         string.Equals(n, "Theme", StringComparison.Ordinal)) &&
                        (t.parent == null || string.Equals(t.parent.name, "Panel", StringComparison.Ordinal)))
                    {
                        img.color = theme.dropdownBoxTint;
                        continue;
                    }

                    if (string.Equals(n, "Handle", StringComparison.Ordinal) && HasAncestorNamed(t, "Scrollbar"))
                    {
                        img.color = theme.dropdownHandleColor;
                        continue;
                    }
                }

                if (HasAncestorNamed(t, "DailyTaskPopup"))
                {
                    if (string.Equals(n, "TaskList", StringComparison.Ordinal))
                    {
                        img.color = theme.dailyTaskListWellColor;
                    }
                    else if (string.Equals(n, "Task_0", StringComparison.Ordinal) ||
                             string.Equals(n, "Task_1", StringComparison.Ordinal) ||
                             string.Equals(n, "Task_2", StringComparison.Ordinal) ||
                             string.Equals(n, "Task_3", StringComparison.Ordinal))
                    {
                        img.color = theme.dailyTaskItemCardColor;
                    }
                    else if (string.Equals(n, "bgr", StringComparison.Ordinal) && t.parent != null &&
                             (string.Equals(t.parent.name, "OverallBar", StringComparison.Ordinal) ||
                              string.Equals(t.parent.name, "Progress", StringComparison.Ordinal)))
                    {
                        img.color = theme.dailyTaskProgressBgColor;
                    }
                    else if (string.Equals(n, "WinStreakBanner", StringComparison.Ordinal))
                    {
                        img.color = theme.dailyStreakBannerColor;
                    }
                }
            }
            ImageBuffer.Clear();
        }

        private static bool HasAncestorNamed(Transform t, string ancestorName)
        {
            Transform cur = t;
            while (cur != null)
            {
                if (string.Equals(cur.name, ancestorName, StringComparison.Ordinal))
                    return true;
                cur = cur.parent;
            }
            return false;
        }

        private static string ResolveCanonicalName(
            int componentId,
            Sprite currentSprite,
            Dictionary<string, Sprite> defaultSprites,
            Dictionary<Sprite, string> spriteToCanonical,
            Dictionary<int, string> baselineByComponentId)
        {
            if (baselineByComponentId != null && baselineByComponentId.TryGetValue(componentId, out string cached))
            {
                return cached;
            }

            if (currentSprite == null) return null;

            string canonical = null;
            if (spriteToCanonical != null && spriteToCanonical.TryGetValue(currentSprite, out string mapped))
            {
                canonical = mapped;
            }
            else if (!string.IsNullOrEmpty(currentSprite.name))
            {
                canonical = currentSprite.name;
                if (defaultSprites != null && !defaultSprites.ContainsKey(canonical))
                {
                    defaultSprites[canonical] = currentSprite;
                }
            }

            if (!string.IsNullOrEmpty(canonical) && baselineByComponentId != null)
            {
                baselineByComponentId[componentId] = canonical;
            }
            return canonical;
        }

        private static bool TrySwapSpriteRef(
            Sprite current,
            ThemeDefinition theme,
            Dictionary<string, Sprite> defaultSprites,
            Dictionary<Sprite, string> spriteToCanonical,
            out Sprite replacement)
        {
            replacement = null;
            if (current == null) return false;

            string canonical = null;
            if (spriteToCanonical != null && spriteToCanonical.TryGetValue(current, out var mapped))
            {
                canonical = mapped;
            }
            else if (!string.IsNullOrEmpty(current.name))
            {
                canonical = current.name;
                if (defaultSprites != null && !defaultSprites.ContainsKey(canonical))
                {
                    defaultSprites[canonical] = current;
                }
            }

            if (string.IsNullOrEmpty(canonical)) return false;

            Sprite target = ResolveThemedOrDefault(canonical, theme, defaultSprites);
            if (target != null && !ReferenceEquals(current, target))
            {
                replacement = target;
                return true;
            }
            return false;
        }

        private static Sprite ResolveThemedOrDefault(string canonicalName, ThemeDefinition theme, Dictionary<string, Sprite> defaultSprites)
        {
            if (theme != null && theme.TryGetSprite(canonicalName, out var themed))
            {
                return theme.isDefaultTheme ? ResolveRuntimeSprite(themed) : themed;
            }
            if (defaultSprites != null && defaultSprites.TryGetValue(canonicalName, out var def))
            {
                return def;
            }
            return null;
        }

        private static FieldInfo[] GetSpriteFields(Type type)
        {
            if (SpriteFieldCache.TryGetValue(type, out var cached)) return cached;

            var list = new List<FieldInfo>(4);
            Type cur = type;
            while (cur != null && cur != typeof(MonoBehaviour) && cur != typeof(object))
            {
                FieldInfo[] declared = cur.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                for (int i = 0; i < declared.Length; i++)
                {
                    var fi = declared[i];
                    if (fi.IsInitOnly) continue;
                    Type ft = fi.FieldType;
                    if (ft == typeof(Sprite) || ft == typeof(Sprite[]))
                    {
                        list.Add(fi);
                    }
                }
                cur = cur.BaseType;
            }

            cached = list.ToArray();
            SpriteFieldCache[type] = cached;
            return cached;
        }
    }
}
