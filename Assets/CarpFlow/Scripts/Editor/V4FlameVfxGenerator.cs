using System;
using System.IO;
using CarpFlow.UI;
using Coffee.UIExtensions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CarpFlow.EditorTools
{
    /// <summary>
    /// Generates V4 animated flame flipbook, core glow, ember textures, materials, prefab,
    /// and patches FlameVfxRoot in CarpFlow_Main_V4 directly from v4_icon_flame.png.
    /// </summary>
    public static class V4FlameVfxGenerator
    {
        private const string SourceFlamePngPath = "Assets/CarpFlow/Art/UI_V4/Icons/v4_icon_flame.png";
        private const string VfxDir = "Assets/CarpFlow/Art/UI_V4/VFX";
        private const string SheetPngPath = VfxDir + "/v4_flame_sheet.png";
        private const string CorePngPath = VfxDir + "/v4_flame_core.png";
        private const string EmberPngPath = VfxDir + "/v4_flame_ember.png";
        private const string SheetMatPath = VfxDir + "/v4_flame_sheet_AB.mat";
        private const string CoreMatPath = VfxDir + "/v4_flame_core_AB.mat";
        private const string EmberMatPath = VfxDir + "/v4_flame_ember_AB.mat";
        private const string PrefabPath = "Assets/CarpFlow/Prefabs/UI/V4_FlameVFX.prefab";
        private const string V4MainScenePath = "Assets/CarpFlow/Scenes/CarpFlow_Main_V4.unity";
        private const string FlameRootHierarchyPath = "Canvas/HomeScreen/HomeContent/WinStreakBar/Track/FlameVfxRoot";

        private const int CellSize = 256;
        private const int SheetCols = 4;
        private const int SheetRows = 2;
        private const float CellFlameScale = 0.78f;
        private static readonly Vector2 CellFlameCenter = new Vector2(0.50f, 0.45f);

        [MenuItem("CarpFlow/Generate V4 Flame VFX (from v4_icon_flame)")]
        public static void GenerateAndApply()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("V4 Flame VFX", "Exit Play Mode before generating Flame VFX.", "OK");
                return;
            }

            if (!File.Exists(SourceFlamePngPath))
                throw new FileNotFoundException("Missing source flame icon", SourceFlamePngPath);

            EnsureFolder("Assets/CarpFlow/Art/UI_V4/VFX");
            EnsureFolder("Assets/CarpFlow/Prefabs/UI");

            Texture2D srcTex = LoadRawPng(SourceFlamePngPath);
            try
            {
                int sw = srcTex.width;
                int sh = srcTex.height;
                Color[] srcPixels = srcTex.GetPixels();
                Vector4[] srcPremul = ToPremultiplied(srcPixels);

                GenerateFlameSheetPng(srcPremul, sw, sh, SheetPngPath);
                GenerateFlameCorePng(srcPremul, sw, sh, CorePngPath);
                GenerateFlameEmberPng(EmberPngPath);
            }
            finally
            {
                Object.DestroyImmediate(srcTex);
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            ConfigureVfxTextureImporter(SheetPngPath, 2048);
            ConfigureVfxTextureImporter(CorePngPath, 512);
            ConfigureVfxTextureImporter(EmberPngPath, 256);

            Texture2D sheetTex = AssetDatabase.LoadAssetAtPath<Texture2D>(SheetPngPath);
            Texture2D coreTex = AssetDatabase.LoadAssetAtPath<Texture2D>(CorePngPath);
            Texture2D emberTex = AssetDatabase.LoadAssetAtPath<Texture2D>(EmberPngPath);
            if (sheetTex == null || coreTex == null || emberTex == null)
                throw new Exception($"[V4FlameVfx] Failed to load imported VFX textures (sheet={sheetTex != null}, core={coreTex != null}, ember={emberTex != null})");

            Material sheetMat = CreateOrUpdateUiMaterial(SheetMatPath, sheetTex);
            Material coreMat = CreateOrUpdateUiMaterial(CoreMatPath, coreTex);
            Material emberMat = CreateOrUpdateUiMaterial(EmberMatPath, emberTex);

            ApplyToActiveSceneAndSavePrefab(sheetMat, coreMat, emberMat);
        }

        private static Texture2D LoadRawPng(string assetPath)
        {
            byte[] bytes = File.ReadAllBytes(assetPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes, markNonReadable: false))
                throw new Exception($"[V4FlameVfx] Failed to decode PNG: {assetPath}");
            tex.hideFlags = HideFlags.HideAndDontSave;
            return tex;
        }

        private static Vector4[] ToPremultiplied(Color[] pixels)
        {
            var res = new Vector4[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                Color c = pixels[i];
                res[i] = new Vector4(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
            }
            return res;
        }

        private static void GenerateFlameSheetPng(Vector4[] srcPremul, int sw, int sh, string outPath)
        {
            int width = CellSize * SheetCols;
            int height = CellSize * SheetRows;
            Color[] outPixels = new Color[width * height];

            // Measured flame axis from bottom base (0.375, 0.088) to upper tip (0.729, 0.932) in bottom-up UV
            Vector2 basePt = new Vector2(0.375f, 0.088f);
            Vector2 tipPt = new Vector2(0.729f, 0.932f);
            Vector2 axisRaw = tipPt - basePt;
            float axisLen = axisRaw.magnitude;
            Vector2 axisDir = axisRaw / axisLen;
            Vector2 perpDir = new Vector2(axisDir.y, -axisDir.x);

            int totalFrames = SheetCols * SheetRows;
            for (int frame = 0; frame < totalFrames; frame++)
            {
                int col = frame % SheetCols;
                int rowFromTop = frame / SheetCols;
                int x0 = col * CellSize;
                int y0 = (SheetRows - 1 - rowFromTop) * CellSize;
                float phase = 2f * Mathf.PI * frame / totalFrames;

                for (int ly = 0; ly < CellSize; ly++)
                {
                    float cy = (ly + 0.5f) / CellSize;
                    float sv0 = 0.50f + (cy - CellFlameCenter.y) / CellFlameScale;
                    int dstRowOffset = (y0 + ly) * width + x0;

                    for (int lx = 0; lx < CellSize; lx++)
                    {
                        float cx = (lx + 0.5f) / CellSize;
                        float su0 = 0.50f + (cx - CellFlameCenter.x) / CellFlameScale;
                        Vector2 p = new Vector2(su0, sv0);

                        Vector2 rel = p - basePt;
                        float u = Vector2.Dot(rel, axisDir) / axisLen;
                        float v = Vector2.Dot(rel, perpDir) / axisLen;
                        float uClamped = Mathf.Clamp01(u);

                        float anchor = SmoothStep(0.08f, 0.92f, uClamped);
                        float tipW = Mathf.Pow(SmoothStep(0.45f, 0.98f, uClamped), 1.4f);

                        // Traveling lateral flame waves + tip curl
                        float w1 = Mathf.Sin(uClamped * 5.4f - phase + v * 2.2f);
                        float w2 = Mathf.Sin(uClamped * 9.5f - 2f * phase - v * 3.0f);
                        float perpWave = (0.048f * Mathf.Pow(uClamped, 1.45f) * w1
                                        + 0.018f * Mathf.Pow(uClamped, 1.60f) * w2) * anchor;
                        float tipCurl = uClamped > 0.55f
                            ? 0.024f * Mathf.Pow((uClamped - 0.55f) / 0.45f, 2.0f) * Mathf.Cos(phase - uClamped * 3.8f)
                            : 0f;

                        // Independent tongue licking along flame axis (left, center, right)
                        float wLeft = SmoothStep(-0.08f, -0.26f, v);
                        float wRight = SmoothStep(0.08f, 0.26f, v);
                        float wCenter = Mathf.Clamp01(1f - SmoothStep(0.10f, 0.26f, Mathf.Abs(v)));
                        float tongueStretch = anchor * (
                            wLeft * 0.072f * Mathf.Sin(phase + 1.9f) +
                            wRight * 0.072f * Mathf.Sin(phase - 2.1f) +
                            wCenter * (0.078f * Mathf.Pow(uClamped, 1.15f) * Mathf.Sin(phase) +
                                       0.024f * tipW * Mathf.Sin(2f * phase + 0.6f)));

                        // Subtle base-anchored breathing squash & stretch
                        float breath = Mathf.Sin(phase);
                        float axisBreath = 0.032f * breath * uClamped * anchor;
                        float perpBreath = -0.022f * breath * v * anchor;

                        Vector2 sampleUv = p
                            - perpDir * (perpWave + tipCurl + perpBreath)
                            - axisDir * (tongueStretch + axisBreath);

                        Color sampled = SampleBicubicPremul(srcPremul, sw, sh, sampleUv.x, sampleUv.y);

                        // Subtle inner-core warmth shimmer without altering silhouette
                        if (sampled.a > 0.2f && sampled.r > 0.85f && sampled.g > 0.72f && sampled.b > 0.12f)
                        {
                            float shimmer = 1f + 0.05f * Mathf.Cos(phase);
                            sampled.r = Mathf.Clamp01(sampled.r * shimmer);
                            sampled.g = Mathf.Clamp01(sampled.g * shimmer);
                            sampled.b = Mathf.Clamp01(sampled.b * shimmer);
                        }

                        outPixels[dstRowOffset + lx] = sampled;
                    }
                }
            }

            WritePng(outPixels, width, height, outPath);
        }

        private static void GenerateFlameCorePng(Vector4[] srcPremul, int sw, int sh, string outPath)
        {
            const int size = CellSize;
            Vector4[] corePremul = new Vector4[size * size];

            for (int y = 0; y < size; y++)
            {
                float cy = (y + 0.5f) / size;
                float sv = 0.50f + (cy - CellFlameCenter.y) / CellFlameScale;
                for (int x = 0; x < size; x++)
                {
                    float cx = (x + 0.5f) / size;
                    float su = 0.50f + (cx - CellFlameCenter.x) / CellFlameScale;
                    Color c = SampleBicubicPremul(srcPremul, sw, sh, su, sv);
                    if (c.a <= 0.01f) continue;

                    // Isolate bright creamy-yellow inner core
                    float yellowCore = SmoothStep(0.68f, 0.94f, c.g) * SmoothStep(0.10f, 0.45f, c.b + 0.15f);
                    float distHeart = Vector2.Distance(new Vector2(cx, cy), new Vector2(0.51f, 0.36f));
                    float radial = 1f - SmoothStep(0.06f, 0.30f, distHeart);
                    float mask = Mathf.Clamp01(c.a * Mathf.Max(yellowCore * 0.95f, radial * 0.45f * SmoothStep(0.5f, 0.85f, c.g)));

                    Color glowCol = new Color(1.00f, 0.96f, 0.62f, mask * 0.72f);
                    corePremul[y * size + x] = new Vector4(glowCol.r * glowCol.a, glowCol.g * glowCol.a, glowCol.b * glowCol.a, glowCol.a);
                }
            }

            // Soft 2-pass box blur in premultiplied space for smooth inner glow
            Vector4[] blurred = BoxBlurPremul(corePremul, size, size, 4);
            blurred = BoxBlurPremul(blurred, size, size, 3);

            Color[] outPixels = new Color[size * size];
            for (int i = 0; i < blurred.Length; i++)
            {
                Vector4 p = blurred[i];
                float a = Mathf.Clamp01(p.w);
                outPixels[i] = a > 1e-4f
                    ? new Color(Mathf.Clamp01(p.x / a), Mathf.Clamp01(p.y / a), Mathf.Clamp01(p.z / a), a)
                    : Color.clear;
            }

            WritePng(outPixels, size, size, outPath);
        }

        private static void GenerateFlameEmberPng(string outPath)
        {
            const int size = 128;
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f; // -1 bottom .. +1 top
                float t = (ny + 0.72f) / 1.48f;        // 0 base .. 1 tip
                if (t <= 0f || t >= 1f) continue;

                float spineX = 0.08f * Mathf.Pow(t, 1.35f) + 0.06f * Mathf.Sin(t * Mathf.PI);
                float halfW = 0.44f * Mathf.Sqrt(t) * Mathf.Pow(1f - t, 0.72f) * 2.1f;
                float endAa = SmoothStep(0f, 0.035f, t) * SmoothStep(1f, 0.94f, t);

                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float dx = Mathf.Abs(nx - spineX);
                    float pxOutside = (dx - halfW) * (size * 0.5f);
                    float alpha = (1f - SmoothStep(-1.5f, 1.5f, pxOutside)) * endAa;
                    if (alpha <= 0.002f) continue;

                    float normX = dx / Mathf.Max(0.015f, halfW);
                    float radial = Mathf.Clamp01(Mathf.Sqrt(normX * normX * 0.75f + Mathf.Pow((t - 0.34f) / 0.66f, 2f) * 0.35f));

                    // Gradient matched to v4_icon_flame: #FFF9B2 core -> #FFCE22 mid -> #FF6800 rim
                    Color rim = new Color32(255, 104, 0, 255);
                    Color mid = new Color32(255, 206, 34, 255);
                    Color core = new Color32(255, 249, 178, 255);

                    float coreFactor = 1f - SmoothStep(0.0f, 0.95f, radial);
                    Color col = Color.Lerp(rim, mid, SmoothStep(0.0f, 0.55f, coreFactor));
                    col = Color.Lerp(col, core, SmoothStep(0.45f, 0.92f, coreFactor));
                    col.a = alpha;
                    pixels[y * size + x] = col;
                }
            }

            WritePng(pixels, size, size, outPath);
        }

        private static Color SampleBicubicPremul(Vector4[] premul, int w, int h, float u, float v)
        {
            if (u < -0.02f || u > 1.02f || v < -0.02f || v > 1.02f)
                return Color.clear;

            float x = u * w - 0.5f;
            float y = v * h - 0.5f;
            int ix = Mathf.FloorToInt(x);
            int iy = Mathf.FloorToInt(y);
            float fx = x - ix;
            float fy = y - iy;

            Vector4 sum = Vector4.zero;
            for (int j = -1; j <= 2; j++)
            {
                float wy = CatmullRomWeight(fy - j);
                int sy = iy + j;
                if (sy < 0 || sy >= h) continue;
                int rowBase = sy * w;

                for (int i = -1; i <= 2; i++)
                {
                    int sx = ix + i;
                    if (sx < 0 || sx >= w) continue;
                    float weight = CatmullRomWeight(fx - i) * wy;
                    sum += premul[rowBase + sx] * weight;
                }
            }

            float a = Mathf.Clamp01(sum.w);
            if (a <= 1e-4f) return Color.clear;
            return new Color(
                Mathf.Clamp01(sum.x / a),
                Mathf.Clamp01(sum.y / a),
                Mathf.Clamp01(sum.z / a),
                a);
        }

        private static float CatmullRomWeight(float d)
        {
            d = Mathf.Abs(d);
            if (d < 1f) return 1.5f * d * d * d - 2.5f * d * d + 1f;
            if (d < 2f) return -0.5f * d * d * d + 2.5f * d * d - 4f * d + 2f;
            return 0f;
        }

        private static Vector4[] BoxBlurPremul(Vector4[] src, int w, int h, int radius)
        {
            Vector4[] temp = new Vector4[w * h];
            Vector4[] dst = new Vector4[w * h];
            float inv = 1f / (radius * 2 + 1);

            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    Vector4 acc = Vector4.zero;
                    for (int k = -radius; k <= radius; k++)
                    {
                        int sx = Mathf.Clamp(x + k, 0, w - 1);
                        acc += src[row + sx];
                    }
                    temp[row + x] = acc * inv;
                }
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector4 acc = Vector4.zero;
                    for (int k = -radius; k <= radius; k++)
                    {
                        int sy = Mathf.Clamp(y + k, 0, h - 1);
                        acc += temp[sy * w + x];
                    }
                    dst[y * w + x] = acc * inv;
                }
            }

            return dst;
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static void WritePng(Color[] pixels, int w, int h, string assetPath)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            File.WriteAllBytes(assetPath, png);
        }

        private static void ConfigureVfxTextureImporter(string assetPath, int maxSize)
        {
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp == null) throw new Exception($"[V4FlameVfx] TextureImporter missing for {assetPath}");
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.maxTextureSize = maxSize;
            imp.textureCompression = TextureImporterCompression.Compressed;
            imp.SaveAndReimport();
        }

        private static Material CreateOrUpdateUiMaterial(string matPath, Texture2D mainTex)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("UI/Default");
                if (shader == null) throw new Exception("[V4FlameVfx] Shader 'UI/Default' not found");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            mat.mainTexture = mainTex;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_StencilComp")) mat.SetFloat("_StencilComp", 8f);
            if (mat.HasProperty("_Stencil")) mat.SetFloat("_Stencil", 0f);
            if (mat.HasProperty("_StencilOp")) mat.SetFloat("_StencilOp", 0f);
            if (mat.HasProperty("_StencilWriteMask")) mat.SetFloat("_StencilWriteMask", 255f);
            if (mat.HasProperty("_StencilReadMask")) mat.SetFloat("_StencilReadMask", 255f);
            if (mat.HasProperty("_ColorMask")) mat.SetFloat("_ColorMask", 15f);
            if (mat.HasProperty("_UseUIAlphaClip")) mat.SetFloat("_UseUIAlphaClip", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ApplyToActiveSceneAndSavePrefab(Material sheetMat, Material coreMat, Material emberMat)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid())
                throw new Exception("[V4FlameVfx] No active scene open.");

            GameObject rootObj = null;
            foreach (GameObject rootGo in scene.GetRootGameObjects())
            {
                Transform found = rootGo.name == "Canvas"
                    ? rootGo.transform.Find("HomeScreen/HomeContent/WinStreakBar/Track/FlameVfxRoot")
                    : null;
                if (found != null)
                {
                    rootObj = found.gameObject;
                    break;
                }
            }

            if (rootObj == null)
                throw new Exception($"[V4FlameVfx] Could not find '{FlameRootHierarchyPath}' in active scene '{scene.path}'.");

            // 1. FlameBodyVFX (8-frame v4_icon_flame flipbook)
            Transform bodyTr = rootObj.transform.Find("FlameBodyVFX");
            if (bodyTr != null)
            {
                var ps = bodyTr.GetComponent<ParticleSystem>();
                var psr = bodyTr.GetComponent<ParticleSystemRenderer>();
                if (ps != null)
                {
                    var main = ps.main;
                    main.loop = true;
                    main.prewarm = true;
                    main.useUnscaledTime = true;
                    main.maxParticles = 1;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 4f);
                    main.startSize = new ParticleSystem.MinMaxCurve(1f, 1f);
                    main.startColor = Color.white;

                    var tsa = ps.textureSheetAnimation;
                    tsa.enabled = true;
                    tsa.mode = ParticleSystemAnimationMode.Grid;
                    tsa.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
                    tsa.numTilesX = SheetCols;
                    tsa.numTilesY = SheetRows;
                    tsa.cycleCount = 8;
                    tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
                    EditorUtility.SetDirty(ps);
                }
                if (psr != null)
                {
                    psr.sharedMaterial = sheetMat;
                    EditorUtility.SetDirty(psr);
                }
                RefreshUiParticle(bodyTr);
            }

            // 2. FlameCoreVFX (soft pulsing yellow-white heart)
            Transform coreTr = rootObj.transform.Find("FlameCoreVFX");
            if (coreTr != null)
            {
                var ps = coreTr.GetComponent<ParticleSystem>();
                var psr = coreTr.GetComponent<ParticleSystemRenderer>();
                if (ps != null)
                {
                    var main = ps.main;
                    main.loop = true;
                    main.prewarm = true;
                    main.useUnscaledTime = true;
                    main.maxParticles = 2;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.92f, 1.04f);
                    EditorUtility.SetDirty(ps);
                }
                if (psr != null)
                {
                    psr.sharedMaterial = coreMat;
                    EditorUtility.SetDirty(psr);
                }
                RefreshUiParticle(coreTr);
            }

            // 3. FlameEmbersVFX (rising cartoon flame wisps matching ~22 deg lean)
            Transform emberTr = rootObj.transform.Find("FlameEmbersVFX");
            if (emberTr != null)
            {
                var ps = emberTr.GetComponent<ParticleSystem>();
                var psr = emberTr.GetComponent<ParticleSystemRenderer>();
                if (ps != null)
                {
                    var vel = ps.velocityOverLifetime;
                    vel.enabled = true;
                    vel.space = ParticleSystemSimulationSpace.Local;
                    vel.x = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
                    vel.y = new ParticleSystem.MinMaxCurve(0.28f, 0.48f);
                    vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                    EditorUtility.SetDirty(ps);
                }
                if (psr != null)
                {
                    psr.sharedMaterial = emberMat;
                    EditorUtility.SetDirty(psr);
                }
                RefreshUiParticle(emberTr);
            }

            // 4. FlameSparksVFX (keep sparkle_ADD, align upward-right drift with v4_icon_flame lean)
            Transform sparksTr = rootObj.transform.Find("FlameSparksVFX");
            if (sparksTr != null)
            {
                var ps = sparksTr.GetComponent<ParticleSystem>();
                if (ps != null)
                {
                    var vel = ps.velocityOverLifetime;
                    vel.enabled = true;
                    vel.space = ParticleSystemSimulationSpace.Local;
                    vel.x = new ParticleSystem.MinMaxCurve(0.05f, 0.18f);
                    vel.y = new ParticleSystem.MinMaxCurve(0.24f, 0.45f);
                    vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                    EditorUtility.SetDirty(ps);
                }
                RefreshUiParticle(sparksTr);
            }

            EditorUtility.SetDirty(rootObj);

            // Save reusable prefab cleanly from temporary clone (keep UIParticle child renderers intact so OnDisable doesn't see destroyed renderers)
            GameObject clone = Object.Instantiate(rootObj);
            clone.name = "V4_FlameVFX";
            try
            {
                var crt = clone.transform as RectTransform;
                if (crt != null)
                {
                    crt.anchorMin = new Vector2(0.5f, 0.5f);
                    crt.anchorMax = new Vector2(0.5f, 0.5f);
                    crt.anchoredPosition = Vector2.zero;
                    crt.localScale = Vector3.one;
                }
                PrefabUtility.SaveAsPrefabAsset(clone, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(clone);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[V4FlameVfx] Generated sheet/core/ember textures, materials, prefab '{PrefabPath}', and patched + saved '{scene.path}' (isDirty={scene.isDirty}).");
        }

        private static void RefreshUiParticle(Transform t)
        {
            var uip = t.GetComponent<UIParticle>();
            if (uip != null)
            {
                uip.RefreshParticles();
                EditorUtility.SetDirty(uip);
            }
        }

        private static void EnsureFolder(string folderPath)
        {
            string norm = folderPath.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(norm)) return;
            string[] parts = norm.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        public static void CaptureV4FlameVerification(string outputDir = null)
        {
            string outDir = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetTempPath(), "carpflow_v4_captures")
                : outputDir;
            Directory.CreateDirectory(outDir);

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !string.Equals(scene.path, V4MainScenePath, StringComparison.OrdinalIgnoreCase))
                scene = EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);

            try
            {
                Transform canvasTr = null;
                foreach (GameObject rootGo in scene.GetRootGameObjects())
                {
                    if (rootGo.name == "Canvas")
                    {
                        canvasTr = rootGo.transform;
                        break;
                    }
                }
                if (canvasTr == null) throw new Exception("[V4FlameVfx] Canvas not found");

                Canvas mainCanvas = canvasTr.GetComponent<Canvas>();
                Transform homeTr = canvasTr.Find("HomeScreen");
                Transform flameRoot = canvasTr.Find("HomeScreen/HomeContent/WinStreakBar/Track/FlameVfxRoot");
                if (homeTr == null || flameRoot == null)
                    throw new Exception("[V4FlameVfx] HomeScreen or FlameVfxRoot not found");

                foreach (UIView v in canvasTr.GetComponentsInChildren<UIView>(true))
                    v.gameObject.SetActive(false);
                homeTr.gameObject.SetActive(true);
                CanvasGroup cg = homeTr.GetComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 1f;

                // Ensure particle systems are simulated cleanly at two distinct animation phases
                ParticleSystem[] systems = flameRoot.GetComponentsInChildren<ParticleSystem>(true);
                foreach (ParticleSystem ps in systems)
                {
                    ps.Simulate(1.50f, false, true, false);
                }
                foreach (UIParticle uip in flameRoot.GetComponentsInChildren<UIParticle>(true))
                    uip.RefreshParticles();

                string shot0 = Path.Combine(outDir, "v4_flame_home_t0.png");
                CaptureCanvas(mainCanvas, shot0, uiOnly: true, 856, 1852);

                foreach (ParticleSystem ps in systems)
                {
                    ps.Simulate(0.25f, false, false, false);
                }
                foreach (UIParticle uip in flameRoot.GetComponentsInChildren<UIParticle>(true))
                    uip.RefreshParticles();

                string shot1 = Path.Combine(outDir, "v4_flame_home_t1.png");
                CaptureCanvas(mainCanvas, shot1, uiOnly: true, 856, 1852);

                Debug.Log($"[V4FlameVfx] Captured Home Flame VFX frames cleanly: {shot0}, {shot1}");
            }
            finally
            {
                Scene reloaded = EditorSceneManager.OpenScene(V4MainScenePath, OpenSceneMode.Single);
                Debug.Log($"[V4FlameVfx] Reloaded {reloaded.path} cleanly (isDirty={reloaded.isDirty})");
            }
        }

        private static void CaptureCanvas(Canvas canvas, string pngPath, bool uiOnly, int width, int height)
        {
            if (canvas == null) return;
            var prevMode = canvas.renderMode;
            var prevCam = canvas.worldCamera;
            var prevDist = canvas.planeDistance;
            var scaler = canvas.GetComponent<CanvasScaler>();
            float prevMatch = scaler != null ? scaler.matchWidthOrHeight : 0.5f;

            var cam = Camera.main;
            bool createdTemp = false;
            if (cam == null)
            {
                var camGo = new GameObject("__TempV4FlameCam");
                cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5f;
                createdTemp = true;
            }

            var prevFlags = cam.clearFlags;
            var prevBg = cam.backgroundColor;
            var prevMask = cam.cullingMask;
            var prevRt = cam.targetTexture;

            if (uiOnly)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color32(10, 22, 46, 255);
                cam.cullingMask = (1 << canvas.gameObject.layer) | LayerMask.GetMask("UI");
            }

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            cam.targetTexture = rt;

            try
            {
                if (scaler != null && height > 0)
                {
                    float aspect = (float)width / height;
                    float refAspect = scaler.referenceResolution.x / scaler.referenceResolution.y;
                    scaler.matchWidthOrHeight = aspect > refAspect ? 1f : 0f;
                }

                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 5f;

                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(canvas.transform as RectTransform);
                cam.Render();
                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(canvas.transform as RectTransform);
                cam.Render();

                var prevActive = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(pngPath, tex.EncodeToPNG());
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(tex);
            }
            finally
            {
                if (scaler != null) scaler.matchWidthOrHeight = prevMatch;
                cam.targetTexture = prevRt;
                cam.clearFlags = prevFlags;
                cam.backgroundColor = prevBg;
                cam.cullingMask = prevMask;
                canvas.renderMode = prevMode;
                canvas.worldCamera = prevCam;
                canvas.planeDistance = prevDist;
                rt.Release();
                Object.DestroyImmediate(rt);
                if (createdTemp) Object.DestroyImmediate(cam.gameObject);
            }
        }
    }
}
