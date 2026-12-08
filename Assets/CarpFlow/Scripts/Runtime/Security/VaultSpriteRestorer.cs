using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CarpFlow.Internal
{
    /// <summary>
    /// Restores encrypted GPU-native (ASTC/ETC2 LZ4) sprite assets at runtime directly from a
    /// zero-copy <see cref="SeekableVaultStream"/> backed by <see cref="AssetBundle.LoadFromStream(System.IO.Stream)"/>.
    /// Zero per-frame Update() overhead.
    /// </summary>
    internal static class VaultSpriteRestorer
    {
        // Obfuscated Resources token for "Data/lib_icu_cmap_v4" (seed 0x3C92D851u)
        private static readonly ushort[] SpriteVaultTokens =
        {
            0x96C0, 0xEBB4, 0x87CA, 0x3802, 0xF9B2, 0x23B5, 0x64F4, 0xEFF5, 0x829D, 0xA8D9,
            0x5D3A, 0x5F9A, 0x0FC8, 0x3958, 0x143B, 0xAEE3, 0x9051, 0x0AC3, 0xC92C, 0xC39C
        };

        internal static readonly byte[] SpriteDomainTag =
        {
            0x63, 0x66, 0x5F, 0x73, 0x70, 0x72, 0x5F, 0x76, 0x34
        };

        private static bool _initialized;
        private static TextAsset _vaultAsset;
        private static SeekableVaultStream _stream;
        private static AssetBundle _bundle;
        private static Dictionary<string, Sprite> _spritesByName;
        private static readonly HashSet<Sprite> ProtectedThemeSprites = new HashSet<Sprite>();

        // Reusable lists to avoid per-scene temporary allocations
        private static readonly List<GameObject> RootBuffer = new List<GameObject>(32);
        private static readonly List<Image> ImageBuffer = new List<Image>(128);
        private static readonly List<SlicedFilledImage> SlicedImageBuffer = new List<SlicedFilledImage>(32);
        private static readonly List<Selectable> SelectableBuffer = new List<Selectable>(64);
        private static readonly List<SpriteRenderer> RendererBuffer = new List<SpriteRenderer>(64);
        private static readonly List<ParticleSystemRenderer> ParticleRendererBuffer = new List<ParticleSystemRenderer>(32);
        private static readonly List<ParticleSystem> ParticleBuffer = new List<ParticleSystem>(32);
        private static readonly Dictionary<Type, FieldInfo[]> SpriteFieldCache = new Dictionary<Type, FieldInfo[]>(64);
        private static readonly HashSet<int> RestoredPrefabIds = new HashSet<int>();
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        internal static void Initialize(GameConfig config)
        {
            if (_initialized) return;
            _initialized = true;

            string vaultPath = PondFluidLutSynthesizer.DecodeLutSymbol(SpriteVaultTokens, 0x3C92D851u);
            TextAsset asset = Resources.Load<TextAsset>(vaultPath);
            if (asset == null) return;

            try
            {
                _vaultAsset = asset;
                _stream = new SeekableVaultStream(asset, SpriteDomainTag);
                _bundle = AssetBundle.LoadFromStream(_stream);
                if (_bundle == null)
                {
                    DisposeStream();
                    _vaultAsset = null;
                    return;
                }

                Sprite[] loaded = _bundle.LoadAllAssets<Sprite>();
                if (loaded == null || loaded.Length == 0) return;

                _spritesByName = new Dictionary<string, Sprite>(loaded.Length, StringComparer.Ordinal);
                for (int i = 0; i < loaded.Length; i++)
                {
                    Sprite spr = loaded[i];
                    if (spr != null && !string.IsNullOrEmpty(spr.name))
                    {
                        _spritesByName[spr.name] = spr;
                    }
                }

                RegisterProtectedThemeSprites(config);
                RestoreConfigSprites(config);
                RestoreAllLoadedScenes();
                SceneManager.sceneLoaded += OnSceneLoaded;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[VaultSpriteRestorer] Initialization skipped: {e.Message}");
            }
        }

        internal static Sprite ResolveSprite(Sprite current)
        {
            if (!_initialized || !TryGetReplacement(current, out var replacement))
                return current;

            return replacement;
        }

        private static bool TryGetReplacement(Sprite current, out Sprite replacement)
        {
            replacement = null;
            if (current == null || _spritesByName == null || _spritesByName.Count == 0)
                return false;
            if (ProtectedThemeSprites.Contains(current))
                return false;

            if (_spritesByName.TryGetValue(current.name, out var rep) && rep != null && !ReferenceEquals(current, rep))
            {
                replacement = rep;
                return true;
            }
            return false;
        }

        private static void RegisterProtectedThemeSprites(GameConfig config)
        {
            ProtectedThemeSprites.Clear();
            if (config == null) return;

            RegisterCatalogProtectedSprites(config.themes);
            RegisterCatalogProtectedSprites(config.v4Themes);
        }

        private static void RegisterCatalogProtectedSprites(ThemeCatalog catalog)
        {
            if (catalog == null || catalog.themes == null) return;
            var themes = catalog.themes;
            for (int i = 0; i < themes.Count; i++)
            {
                var theme = themes[i];
                if (theme == null || theme.isDefaultTheme) continue;

                if (theme.homePlayButtonSprite != null) ProtectedThemeSprites.Add(theme.homePlayButtonSprite);
                if (theme.homeWinStreakFillSprite != null) ProtectedThemeSprites.Add(theme.homeWinStreakFillSprite);
                if (theme.spinBonusFillSprite != null) ProtectedThemeSprites.Add(theme.spinBonusFillSprite);

                if (theme.spriteOverrides == null) continue;
                var overrides = theme.spriteOverrides;
                for (int j = 0; j < overrides.Count; j++)
                {
                    var ov = overrides[j];
                    if (ov.themedSprite != null && !ReferenceEquals(ov.themedSprite, ov.defaultSprite))
                    {
                        ProtectedThemeSprites.Add(ov.themedSprite);
                    }
                }
            }
        }

        internal static void RestoreGameObject(GameObject root)
        {
            if (!_initialized || root == null || _spritesByName == null || _spritesByName.Count == 0)
                return;

            RestoreHierarchy(root);
        }

        private static void RestoreConfigSprites(GameConfig config)
        {
            if (config == null || _spritesByName == null) return;

            SwapSprite(ref config.koiSprite);
            SwapSprite(ref config.cloudSprite);
            SwapSprite(ref config.dragonSprite);
            SwapSprite(ref config.gemIcon);

            if (config.boosters != null && config.boosters.boosters != null)
            {
                var defs = config.boosters.boosters;
                for (int i = 0; i < defs.Length; i++)
                {
                    if (defs[i] == null) continue;
                    SwapSprite(ref defs[i].icon);
                    SwapSprite(ref defs[i].banner);
                }
            }

            if (config.luckySpin != null)
            {
                SwapSprite(ref config.luckySpin.rareFishIcon);
                SwapSprite(ref config.luckySpin.heartIcon);
            }

            if (config.tutorials != null)
            {
                SwapSprite(ref config.tutorials.handSprite);
                SwapSprite(ref config.tutorials.bubbleSprite);
            }

            if (config.fishCollection != null)
            {
                var fc = config.fishCollection;
                SwapSprite(ref fc.defaultFishSprite);
                SwapSprite(ref fc.lockIconSprite);

                if (fc.swimFrames != null)
                {
                    for (int i = 0; i < fc.swimFrames.Length; i++)
                    {
                        SwapSprite(ref fc.swimFrames[i]);
                    }
                }

                if (fc.fishList != null)
                {
                    for (int i = 0; i < fc.fishList.Count; i++)
                    {
                        var f = fc.fishList[i];
                        if (f != null) SwapSprite(ref f.customSprite);
                    }
                }
            }

            if (config.cavePrefab != null)
            {
                RestorePrefabAsset(config.cavePrefab.gameObject);
            }
            if (config.bambooPrefab != null)
            {
                RestorePrefabAsset(config.bambooPrefab.gameObject);
            }

            if (config.vfx != null && config.vfx.entries != null)
            {
                var entries = config.vfx.entries;
                for (int i = 0; i < entries.Length; i++)
                {
                    if (entries[i] != null && entries[i].prefab != null)
                    {
                        RestorePrefabAsset(entries[i].prefab);
                    }
                }
            }

            if (config.themes != null && config.themes.themes != null)
            {
                RestoreThemeCatalogSprites(config.themes);
            }
            if (config.v4Themes != null && config.v4Themes.themes != null)
            {
                RestoreThemeCatalogSprites(config.v4Themes);
            }
            if (config.soundPacks != null && config.soundPacks.packs != null)
            {
                var packs = config.soundPacks.packs;
                for (int i = 0; i < packs.Count; i++)
                {
                    if (packs[i] != null) SwapSprite(ref packs[i].previewIcon);
                }
            }
        }

        private static void RestoreThemeCatalogSprites(ThemeCatalog catalog)
        {
            if (catalog == null || catalog.themes == null) return;
            var themes = catalog.themes;
            for (int i = 0; i < themes.Count; i++)
            {
                var theme = themes[i];
                if (theme == null) continue;

                SwapSprite(ref theme.previewIcon);
                if (theme.isDefaultTheme)
                {
                    SwapSprite(ref theme.homePlayButtonSprite);
                    SwapSprite(ref theme.homeWinStreakFillSprite);
                    SwapSprite(ref theme.spinBonusFillSprite);
                }
                if (theme.spriteOverrides == null) continue;

                var overrides = theme.spriteOverrides;
                for (int j = 0; j < overrides.Count; j++)
                {
                    var ov = overrides[j];
                    SwapSprite(ref ov.defaultSprite);
                    if (theme.isDefaultTheme)
                    {
                        SwapSprite(ref ov.themedSprite);
                    }
                    overrides[j] = ov;
                }
                theme.InvalidateCache();
            }
        }

        private static void RestoreAllLoadedScenes()
        {
            int count = SceneManager.sceneCount;
            for (int i = 0; i < count; i++)
            {
                RestoreScene(SceneManager.GetSceneAt(i));
            }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RestoreScene(scene);
        }

        private static void RestoreScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || _spritesByName == null || _spritesByName.Count == 0)
                return;

            RootBuffer.Clear();
            scene.GetRootGameObjects(RootBuffer);
            for (int i = 0; i < RootBuffer.Count; i++)
            {
                GameObject root = RootBuffer[i];
                if (root != null)
                {
                    RestoreHierarchy(root);
                }
            }
            RootBuffer.Clear();
        }

        private static void RestorePrefabAsset(GameObject prefabRoot)
        {
            if (prefabRoot == null || prefabRoot.scene.IsValid()) return;
            if (!RestoredPrefabIds.Add(prefabRoot.GetInstanceID())) return;
            RestoreHierarchy(prefabRoot);
        }

        private static void RestoreHierarchy(GameObject root)
        {
            ImageBuffer.Clear();
            root.GetComponentsInChildren<Image>(true, ImageBuffer);
            for (int i = 0; i < ImageBuffer.Count; i++)
            {
                Image img = ImageBuffer[i];
                if (img == null) continue;

                Sprite baseSprite = img.sprite;
                Sprite activeOverride = img.overrideSprite;
                bool hasExplicitOverride = activeOverride != null && !ReferenceEquals(activeOverride, baseSprite);

                if (TryGetReplacement(baseSprite, out var replacement))
                {
                    // Image.overrideSprite getter returns m_Sprite when m_OverrideSprite is null.
                    // Assigning overrideSprite unconditionally would lock m_OverrideSprite and block runtime img.sprite swaps.
                    if (!hasExplicitOverride)
                    {
                        img.overrideSprite = null;
                    }
                    img.sprite = replacement;
                }

                if (hasExplicitOverride && TryGetReplacement(activeOverride, out var ovReplacement))
                {
                    img.overrideSprite = ovReplacement;
                }
            }
            ImageBuffer.Clear();

            SlicedImageBuffer.Clear();
            root.GetComponentsInChildren<SlicedFilledImage>(true, SlicedImageBuffer);
            for (int i = 0; i < SlicedImageBuffer.Count; i++)
            {
                SlicedFilledImage sfi = SlicedImageBuffer[i];
                if (sfi != null && TryGetReplacement(sfi.sprite, out var replacement))
                {
                    sfi.sprite = replacement;
                }
            }
            SlicedImageBuffer.Clear();

            SelectableBuffer.Clear();
            root.GetComponentsInChildren<Selectable>(true, SelectableBuffer);
            for (int i = 0; i < SelectableBuffer.Count; i++)
            {
                Selectable sel = SelectableBuffer[i];
                if (sel == null || sel.transition != Selectable.Transition.SpriteSwap) continue;

                SpriteState ss = sel.spriteState;
                bool changed = false;
                if (TryGetReplacement(ss.highlightedSprite, out var hl))
                {
                    ss.highlightedSprite = hl;
                    changed = true;
                }
                if (TryGetReplacement(ss.pressedSprite, out var pr))
                {
                    ss.pressedSprite = pr;
                    changed = true;
                }
                if (TryGetReplacement(ss.selectedSprite, out var sl))
                {
                    ss.selectedSprite = sl;
                    changed = true;
                }
                if (TryGetReplacement(ss.disabledSprite, out var ds))
                {
                    ss.disabledSprite = ds;
                    changed = true;
                }
                if (changed) sel.spriteState = ss;
            }
            SelectableBuffer.Clear();

            RestoreComponentRenderers(root);
            RestoreCarpFlowBehaviourFields(root);
        }

        private static void RestoreComponentRenderers(GameObject root)
        {
            RendererBuffer.Clear();
            root.GetComponentsInChildren<SpriteRenderer>(true, RendererBuffer);
            for (int i = 0; i < RendererBuffer.Count; i++)
            {
                SpriteRenderer sr = RendererBuffer[i];
                if (sr != null && TryGetReplacement(sr.sprite, out var replacement))
                {
                    sr.sprite = replacement;
                }
            }
            RendererBuffer.Clear();

            ParticleRendererBuffer.Clear();
            root.GetComponentsInChildren<ParticleSystemRenderer>(true, ParticleRendererBuffer);
            for (int i = 0; i < ParticleRendererBuffer.Count; i++)
            {
                ParticleSystemRenderer psr = ParticleRendererBuffer[i];
                Material mat = psr != null ? psr.sharedMaterial : null;
                if (mat == null || mat.mainTexture == null) continue;

                if (_spritesByName.TryGetValue(mat.mainTexture.name, out var psSprite) && psSprite != null && psSprite.texture != null)
                {
                    mat.mainTexture = psSprite.texture;
                    if (mat.HasProperty(BaseMapId))
                    {
                        mat.SetTexture(BaseMapId, psSprite.texture);
                    }
                }
            }
            ParticleRendererBuffer.Clear();

            ParticleBuffer.Clear();
            root.GetComponentsInChildren<ParticleSystem>(true, ParticleBuffer);
            for (int i = 0; i < ParticleBuffer.Count; i++)
            {
                ParticleSystem ps = ParticleBuffer[i];
                if (ps == null) continue;

                var tsa = ps.textureSheetAnimation;
                if (!tsa.enabled || tsa.mode != ParticleSystemAnimationMode.Sprites) continue;

                int count = tsa.spriteCount;
                for (int s = 0; s < count; s++)
                {
                    if (TryGetReplacement(tsa.GetSprite(s), out var rep))
                    {
                        tsa.SetSprite(s, rep);
                    }
                }
            }
            ParticleBuffer.Clear();
        }

        private static void RestoreCarpFlowBehaviourFields(GameObject root)
        {
            // Snapshot local list because prefab restoration or nested components might touch other hierarchies
            var behaviours = new List<MonoBehaviour>(root.GetComponentsInChildren<MonoBehaviour>(true));
            for (int i = 0; i < behaviours.Count; i++)
            {
                MonoBehaviour mb = behaviours[i];
                if (mb == null) continue;

                Type type = mb.GetType();
                string ns = type.Namespace;
                if (string.IsNullOrEmpty(ns) || !ns.StartsWith("CarpFlow", StringComparison.Ordinal))
                    continue;

                FieldInfo[] fields = GetRestorableFields(type);
                for (int f = 0; f < fields.Length; f++)
                {
                    FieldInfo field = fields[f];
                    object val = field.GetValue(mb);
                    if (val == null) continue;

                    Type ft = field.FieldType;
                    if (ft == typeof(Sprite))
                    {
                        if (val is Sprite sp && TryGetReplacement(sp, out var rep))
                        {
                            field.SetValue(mb, rep);
                        }
                    }
                    else if (ft == typeof(Sprite[]))
                    {
                        if (val is Sprite[] arr)
                        {
                            for (int k = 0; k < arr.Length; k++)
                            {
                                if (TryGetReplacement(arr[k], out var rep))
                                {
                                    arr[k] = rep;
                                }
                            }
                        }
                    }
                    else if (ft == typeof(List<Sprite>))
                    {
                        if (val is List<Sprite> list)
                        {
                            for (int k = 0; k < list.Count; k++)
                            {
                                if (TryGetReplacement(list[k], out var rep))
                                {
                                    list[k] = rep;
                                }
                            }
                        }
                    }
                    else if (ft == typeof(GameObject))
                    {
                        if (val is GameObject go) RestorePrefabIfAsset(go);
                    }
                    else if (ft == typeof(GameObject[]))
                    {
                        if (val is GameObject[] goArr)
                        {
                            for (int k = 0; k < goArr.Length; k++) RestorePrefabIfAsset(goArr[k]);
                        }
                    }
                    else if (ft == typeof(List<GameObject>))
                    {
                        if (val is List<GameObject> goList)
                        {
                            for (int k = 0; k < goList.Count; k++) RestorePrefabIfAsset(goList[k]);
                        }
                    }
                    else if (typeof(Component).IsAssignableFrom(ft))
                    {
                        if (val is Component comp && comp != null) RestorePrefabIfAsset(comp.gameObject);
                    }
                    else if (ft.IsArray && typeof(Component).IsAssignableFrom(ft.GetElementType()))
                    {
                        if (val is Array compArr)
                        {
                            for (int k = 0; k < compArr.Length; k++)
                            {
                                if (compArr.GetValue(k) is Component comp && comp != null)
                                {
                                    RestorePrefabIfAsset(comp.gameObject);
                                }
                            }
                        }
                    }
                }
            }
        }

        private static void RestorePrefabIfAsset(GameObject go)
        {
            if (go != null && !go.scene.IsValid())
            {
                RestorePrefabAsset(go);
            }
        }

        private static FieldInfo[] GetRestorableFields(Type type)
        {
            if (SpriteFieldCache.TryGetValue(type, out FieldInfo[] cached))
                return cached;

            var list = new List<FieldInfo>(8);
            Type cur = type;
            while (cur != null && cur != typeof(MonoBehaviour) && cur != typeof(object))
            {
                FieldInfo[] declared = cur.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                for (int i = 0; i < declared.Length; i++)
                {
                    FieldInfo fi = declared[i];
                    if (fi.IsInitOnly) continue;
                    Type ft = fi.FieldType;
                    if (ft == typeof(Sprite)
                        || ft == typeof(Sprite[])
                        || ft == typeof(List<Sprite>)
                        || ft == typeof(GameObject)
                        || ft == typeof(GameObject[])
                        || ft == typeof(List<GameObject>)
                        || typeof(Component).IsAssignableFrom(ft)
                        || (ft.IsArray && typeof(Component).IsAssignableFrom(ft.GetElementType())))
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

        private static void SwapSprite(ref Sprite target)
        {
            if (TryGetReplacement(target, out var replacement))
            {
                target = replacement;
            }
        }

        private static void DisposeStream()
        {
            if (_stream != null)
            {
                _stream.Dispose();
                _stream = null;
            }
        }
    }
}
