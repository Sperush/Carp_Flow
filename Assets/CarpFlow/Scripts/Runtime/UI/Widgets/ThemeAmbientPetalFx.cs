using CarpFlow.Core;
using CarpFlow.Gameplay;
using UnityEngine;

namespace CarpFlow.UI
{
    /// <summary>
    /// Native Shuriken ParticleSystem ambient overlay for festive themes on HomeScreen.
    /// Zero Update() overhead, zero UGUI Canvas rebuilds, minimal draw calls via Main Camera.
    /// Supports both a scene-placed Inspector-configured ParticleSystem and a lazy fallback instance,
    /// plus layered Halloween spooky VFX (painted autumn leaves, flapping midnight bats, rising wisps/ghosts).
    /// </summary>
    public class ThemeAmbientPetalFx : MonoBehaviour
    {
        [Header("Scene VFX References")]
        [SerializeField] private ParticleSystem petalParticles;
        [SerializeField] private bool autoAlignToCamera = true;
        [SerializeField] private bool overrideThemeColors = true;

        private ParticleSystem _ps;
        private ParticleSystemRenderer _renderer;
        private ParticleSystem _halloweenBatPs;
        private ParticleSystemRenderer _halloweenBatRenderer;
        private ParticleSystem _halloweenWispPs;
        private ParticleSystemRenderer _halloweenWispRenderer;

        private Texture2D _petalTex;
        private Texture2D _snowflakeTex;
        private Texture2D _wispTex;
        private Material _petalMat;
        private Material _sceneRuntimeMat;
        private Material _batMat;
        private Material _wispMat;

        private bool _initialized;
        private bool _isProceduralFallback;
        private bool _hasBaseSnapshot;
        private ParticleSystem.MinMaxCurve _baseStartSize;
        private int _baseMaxParticles;
        private ParticleSystem.MinMaxCurve _baseRateOverTime;

        private bool _hasAppliedColors;
        private Color _lastPrimary;
        private Color _lastSecondary;
        private AmbientParticleStyle _lastStyle = (AmbientParticleStyle)(-1);
        private Texture2D _activeMainSheet;
        private Texture2D _activeBatSheet;
        private Texture2D _activeWispSheet;

        private void Awake()
        {
            if (petalParticles == null) petalParticles = GetComponent<ParticleSystem>();
            Services.Get<ThemeService>()?.RegisterAmbientPetalFx(this);
        }

        private void OnDestroy()
        {
            if (_sceneRuntimeMat != null) Destroy(_sceneRuntimeMat);
            if (_petalMat != null) Destroy(_petalMat);
            if (_batMat != null) Destroy(_batMat);
            if (_wispMat != null) Destroy(_wispMat);
            if (_petalTex != null) Destroy(_petalTex);
            if (_snowflakeTex != null) Destroy(_snowflakeTex);
            if (_wispTex != null) Destroy(_wispTex);
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _ps = petalParticles != null ? petalParticles : GetComponent<ParticleSystem>();
            if (_ps != null)
            {
                _renderer = _ps.GetComponent<ParticleSystemRenderer>();
                _isProceduralFallback = false;
                CaptureBaseSettings(_ps);
                return;
            }

            _isProceduralFallback = true;
            gameObject.layer = 0;

            _ps = gameObject.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            petalParticles = _ps;

            _renderer = GetComponent<ParticleSystemRenderer>();

            var main = _ps.main;
            main.duration = 20f;
            main.loop = true;
            main.prewarm = true;
            main.useUnscaledTime = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.playOnAwake = false;
            main.startSpeed = 0f;
            main.gravityModifier = 0f;
            main.maxParticles = 24;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(14f, 22f);

            var emission = _ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 1.6f;

            var shape = _ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;

            var vel = _ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;

            var noise = _ps.noise;
            noise.enabled = true;
            noise.separateAxes = true;
            noise.strengthX = 0.42f;
            noise.strengthY = 0.06f;
            noise.strengthZ = 0f;
            noise.frequency = 0.35f;
            noise.octaveCount = 1;
            noise.scrollSpeed = 0.15f;

            var rot = _ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-95f * Mathf.Deg2Rad, 95f * Mathf.Deg2Rad);

            var colLife = _ps.colorOverLifetime;
            colLife.enabled = true;
            var fadeGrad = new Gradient();
            fadeGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.06f),
                    new GradientAlphaKey(1f, 0.88f),
                    new GradientAlphaKey(0f, 1f)
                });
            colLife.color = new ParticleSystem.MinMaxGradient(fadeGrad);

            _petalTex = CreatePetalTexture();
            var shader = Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _petalMat = new Material(shader)
                {
                    mainTexture = _petalTex,
                    name = "ThemeAmbientPetalMat"
                };
            }

            if (_renderer != null)
            {
                _renderer.renderMode = ParticleSystemRenderMode.Billboard;
                if (_petalMat != null) _renderer.sharedMaterial = _petalMat;
                _renderer.sortingOrder = 90;
                _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
                _renderer.allowOcclusionWhenDynamic = false;
            }

            CaptureBaseSettings(_ps);
        }

        private void CaptureBaseSettings(ParticleSystem ps)
        {
            if (_hasBaseSnapshot || ps == null) return;
            _hasBaseSnapshot = true;
            _baseStartSize = ps.main.startSize;
            _baseMaxParticles = ps.main.maxParticles;
            _baseRateOverTime = ps.emission.rateOverTime;
        }

        public void AlignToCamera()
        {
            if (!autoAlignToCamera) return;
            if (_ps == null) _ps = petalParticles != null ? petalParticles : GetComponent<ParticleSystem>();
            if (_ps == null) return;

            var cam = Services.Get<GameController>()?.WorldCamera ?? Camera.main;
            if (cam == null) return;

            float halfH = cam.orthographic ? cam.orthographicSize : 9.26f;
            float halfW = halfH * Mathf.Max(0.25f, cam.aspect);
            float viewH = halfH * 2f;

            transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y + halfH + 0.6f, cam.transform.position.z + 10f);

            var shape = _ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            Vector3 s = shape.scale;
            shape.scale = new Vector3(halfW * 2.2f, s.y > 0f ? s.y : 0.4f, s.z > 0f ? s.z : 0.05f);

            if (_isProceduralFallback && _lastStyle != AmbientParticleStyle.Wisp)
            {
                var main = _ps.main;
                main.startSize = new ParticleSystem.MinMaxCurve(viewH * 0.0085f, viewH * 0.017f);

                var vel = _ps.velocityOverLifetime;
                vel.x = new ParticleSystem.MinMaxCurve(-viewH * 0.025f, -viewH * 0.008f);
                vel.y = new ParticleSystem.MinMaxCurve(-viewH * 0.085f, -viewH * 0.045f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            }

            if (_lastStyle == AmbientParticleStyle.Wisp)
            {
                var main = _ps.main;
                main.startSize = new ParticleSystem.MinMaxCurve(viewH * 0.024f, viewH * 0.040f);
                if (_isProceduralFallback)
                {
                    var vel = _ps.velocityOverLifetime;
                    vel.x = new ParticleSystem.MinMaxCurve(-viewH * 0.022f, -viewH * 0.006f);
                    vel.y = new ParticleSystem.MinMaxCurve(-viewH * 0.075f, -viewH * 0.042f);
                    vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                }

                if (_halloweenBatPs != null)
                {
                    _halloweenBatPs.transform.localPosition = new Vector3(-halfW - 0.6f, -halfH * 0.78f, 0f);
                    var bMain = _halloweenBatPs.main;
                    bMain.startSize = new ParticleSystem.MinMaxCurve(viewH * 0.042f, viewH * 0.062f);
                    var bShape = _halloweenBatPs.shape;
                    bShape.scale = new Vector3(0.4f, halfH * 0.90f, 0.05f);
                    var bVel = _halloweenBatPs.velocityOverLifetime;
                    bVel.x = new ParticleSystem.MinMaxCurve(viewH * 0.065f, viewH * 0.105f);
                    bVel.y = new ParticleSystem.MinMaxCurve(-viewH * 0.008f, viewH * 0.010f);
                    bVel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                }

                if (_halloweenWispPs != null)
                {
                    _halloweenWispPs.transform.localPosition = new Vector3(0f, -halfH * 1.85f, 0f);
                    var wMain = _halloweenWispPs.main;
                    wMain.startSize = new ParticleSystem.MinMaxCurve(viewH * 0.022f, viewH * 0.038f);
                    var wShape = _halloweenWispPs.shape;
                    wShape.scale = new Vector3(halfW * 2.0f, halfH * 0.60f, 0.05f);
                    var wVel = _halloweenWispPs.velocityOverLifetime;
                    wVel.x = new ParticleSystem.MinMaxCurve(-viewH * 0.012f, viewH * 0.012f);
                    wVel.y = new ParticleSystem.MinMaxCurve(viewH * 0.032f, viewH * 0.060f);
                    wVel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                }
            }
        }

        public void Configure(bool enabled, Color primaryColor, Color secondaryColor)
        {
            Configure(enabled, primaryColor, secondaryColor, AmbientParticleStyle.Petal);
        }

        public void Configure(bool enabled, Color primaryColor, Color secondaryColor, AmbientParticleStyle style)
        {
            Configure(enabled, primaryColor, secondaryColor, style, null, null, null);
        }

        public void Configure(
            bool enabled,
            Color primaryColor,
            Color secondaryColor,
            AmbientParticleStyle style,
            Texture2D mainSheet = null,
            Texture2D batSheet = null,
            Texture2D wispSheet = null)
        {
            if (!enabled)
            {
                if (_ps == null) _ps = petalParticles != null ? petalParticles : GetComponent<ParticleSystem>();
                if (_ps != null) _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                SetHalloweenLayersActive(false);
                gameObject.SetActive(false);
                return;
            }

            EnsureInitialized();
            if (_ps == null) return;

            bool sheetsChanged = _activeMainSheet != mainSheet || _activeBatSheet != batSheet || _activeWispSheet != wispSheet;
            bool styleChanged = _lastStyle != style || sheetsChanged;
            if (styleChanged)
            {
                _activeMainSheet = mainSheet;
                _activeBatSheet = batSheet;
                _activeWispSheet = wispSheet;
                ApplyParticleStyle(style);
                _lastStyle = style;
            }

            bool colorsChanged = false;
            bool useLeafPaintedColors = style == AmbientParticleStyle.Wisp && _activeMainSheet != null;
            if (overrideThemeColors || useLeafPaintedColors)
            {
                Color pCol = useLeafPaintedColors ? new Color(1f, 1f, 1f, 0.92f) : primaryColor;
                Color sCol = useLeafPaintedColors ? new Color(1f, 0.96f, 0.92f, 1f) : secondaryColor;

                colorsChanged = !_hasAppliedColors || _lastPrimary != pCol || _lastSecondary != sCol;
                if (colorsChanged)
                {
                    var grad = new Gradient { mode = GradientMode.Fixed };
                    grad.SetKeys(
                        new[]
                        {
                            new GradientColorKey(pCol, 0.5f),
                            new GradientColorKey(sCol, 1f)
                        },
                        new[]
                        {
                            new GradientAlphaKey(pCol.a, 0.5f),
                            new GradientAlphaKey(sCol.a, 1f)
                        });
                    var main = _ps.main;
                    main.startColor = new ParticleSystem.MinMaxGradient(grad)
                    {
                        mode = ParticleSystemGradientMode.RandomColor
                    };
                    _lastPrimary = pCol;
                    _lastSecondary = sCol;
                    _hasAppliedColors = true;
                }
            }

            AlignToCamera();
            gameObject.SetActive(true);

            if (style == AmbientParticleStyle.Wisp)
            {
                SetHalloweenLayersActive(true);
            }
            else
            {
                SetHalloweenLayersActive(false);
            }

            if (!_ps.isPlaying)
            {
                _ps.Play(true);
            }
            else if (colorsChanged || styleChanged)
            {
                _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _ps.Play(true);
            }
        }

        private void SetHalloweenLayersActive(bool active)
        {
            if (_halloweenBatPs != null)
            {
                _halloweenBatPs.gameObject.SetActive(active);
                if (active)
                {
                    if (!_halloweenBatPs.isPlaying) _halloweenBatPs.Play(true);
                }
                else
                {
                    _halloweenBatPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }

            if (_halloweenWispPs != null)
            {
                _halloweenWispPs.gameObject.SetActive(active);
                if (active)
                {
                    if (!_halloweenWispPs.isPlaying) _halloweenWispPs.Play(true);
                }
                else
                {
                    _halloweenWispPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }

        private Texture2D GetStyleTexture(AmbientParticleStyle style)
        {
            if (style == AmbientParticleStyle.Wisp && _activeMainSheet != null)
                return _activeMainSheet;

            return style switch
            {
                AmbientParticleStyle.Snowflake => _snowflakeTex ??= CreateSnowflakeTexture(),
                AmbientParticleStyle.Wisp => _wispTex ??= CreateWispTexture(),
                _ => _petalTex ??= CreatePetalTexture()
            };
        }

        private void SetMainMaterialTexture(Texture2D tex)
        {
            if (_petalMat != null)
            {
                _petalMat.mainTexture = tex;
            }
            else if (_renderer != null)
            {
                if (_sceneRuntimeMat == null && _renderer.sharedMaterial != null)
                {
                    _sceneRuntimeMat = new Material(_renderer.sharedMaterial)
                    {
                        name = "ThemeAmbientRuntimeMat"
                    };
                    _renderer.sharedMaterial = _sceneRuntimeMat;
                }
                if (_sceneRuntimeMat != null)
                {
                    _sceneRuntimeMat.mainTexture = tex;
                }
            }
        }

        private void ApplyParticleStyle(AmbientParticleStyle style)
        {
            Texture2D tex = GetStyleTexture(style);
            SetMainMaterialTexture(tex);

            if (_ps == null) return;

            var main = _ps.main;
            var emission = _ps.emission;
            var sheet = _ps.textureSheetAnimation;
            var rot = _ps.rotationOverLifetime;

            if (style == AmbientParticleStyle.Wisp)
            {
                if (_activeMainSheet != null)
                {
                    sheet.enabled = true;
                    sheet.mode = ParticleSystemAnimationMode.Grid;
                    sheet.numTilesX = 2;
                    sheet.numTilesY = 2;
                    sheet.animation = ParticleSystemAnimationType.WholeSheet;
                    sheet.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
                    sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                    sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.9999f);
                    rot.enabled = true;
                    rot.z = new ParticleSystem.MinMaxCurve(-85f * Mathf.Deg2Rad, 85f * Mathf.Deg2Rad);
                }
                else
                {
                    sheet.enabled = false;
                    rot.enabled = false;
                }

                main.maxParticles = 10;
                emission.rateOverTime = 0.75f;
                EnsureHalloweenLayers();
            }
            else
            {
                sheet.enabled = false;
                rot.enabled = true;
                if (_hasBaseSnapshot)
                {
                    main.startSize = _baseStartSize;
                    main.maxParticles = _baseMaxParticles;
                    emission.rateOverTime = _baseRateOverTime;
                }
            }
        }

        private void EnsureHalloweenLayers()
        {
            var shader = Shader.Find("Sprites/Default");

            // Layer 2: Flapping Silhouette Midnight Bats gliding across the pond
            if (_halloweenBatPs == null && _activeBatSheet != null)
            {
                var batGo = new GameObject("[HalloweenBats]");
                batGo.layer = gameObject.layer;
                batGo.transform.SetParent(transform, false);

                _halloweenBatPs = batGo.AddComponent<ParticleSystem>();
                _halloweenBatPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _halloweenBatRenderer = batGo.GetComponent<ParticleSystemRenderer>();

                var main = _halloweenBatPs.main;
                main.duration = 16f;
                main.loop = true;
                main.prewarm = true;
                main.useUnscaledTime = true;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.playOnAwake = false;
                main.startSpeed = 0f;
                main.gravityModifier = 0f;
                main.maxParticles = 3;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5.5f, 8.0f);
                main.startRotation = new ParticleSystem.MinMaxCurve(-12f * Mathf.Deg2Rad, 12f * Mathf.Deg2Rad);
                main.startColor = Color.white;

                var emission = _halloweenBatPs.emission;
                emission.enabled = true;
                emission.rateOverTime = 0.30f;

                var shape = _halloweenBatPs.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;

                var vel = _halloweenBatPs.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;

                var noise = _halloweenBatPs.noise;
                noise.enabled = true;
                noise.separateAxes = true;
                noise.strengthX = 0.15f;
                noise.strengthY = 0.65f;
                noise.strengthZ = 0f;
                noise.frequency = 0.45f;
                noise.octaveCount = 1;
                noise.scrollSpeed = 0.3f;

                var rot = _halloweenBatPs.rotationOverLifetime;
                rot.enabled = false;

                var colLife = _halloweenBatPs.colorOverLifetime;
                colLife.enabled = true;
                var batGrad = new Gradient();
                batGrad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[]
                    {
                        new GradientAlphaKey(0f, 0f),
                        new GradientAlphaKey(0.95f, 0.10f),
                        new GradientAlphaKey(0.95f, 0.88f),
                        new GradientAlphaKey(0f, 1f)
                    });
                colLife.color = new ParticleSystem.MinMaxGradient(batGrad);

                var sheet = _halloweenBatPs.textureSheetAnimation;
                sheet.enabled = true;
                sheet.mode = ParticleSystemAnimationMode.Grid;
                sheet.numTilesX = 4;
                sheet.numTilesY = 1;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.timeMode = ParticleSystemAnimationTimeMode.FPS;
                sheet.fps = 8.5f;
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);

                if (shader != null)
                {
                    _batMat = new Material(shader) { name = "ThemeHalloweenBatMat", mainTexture = _activeBatSheet };
                }
                if (_halloweenBatRenderer != null)
                {
                    _halloweenBatRenderer.renderMode = ParticleSystemRenderMode.Billboard;
                    if (_batMat != null) _halloweenBatRenderer.sharedMaterial = _batMat;
                    _halloweenBatRenderer.sortingOrder = 91;
                    _halloweenBatRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _halloweenBatRenderer.receiveShadows = false;
                    _halloweenBatRenderer.allowOcclusionWhenDynamic = false;
                }
            }
            else if (_batMat != null && _activeBatSheet != null && _batMat.mainTexture != _activeBatSheet)
            {
                _batMat.mainTexture = _activeBatSheet;
            }

            // Layer 3: Rising Ghostly Wisps, Lantern Embers & Cute Mini Ghosts
            Texture2D wispTex = _activeWispSheet != null ? _activeWispSheet : (_wispTex ??= CreateWispTexture());
            if (_halloweenWispPs == null)
            {
                var wispGo = new GameObject("[HalloweenWisps]");
                wispGo.layer = gameObject.layer;
                wispGo.transform.SetParent(transform, false);

                _halloweenWispPs = wispGo.AddComponent<ParticleSystem>();
                _halloweenWispPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                _halloweenWispRenderer = wispGo.GetComponent<ParticleSystemRenderer>();

                var main = _halloweenWispPs.main;
                main.duration = 16f;
                main.loop = true;
                main.prewarm = true;
                main.useUnscaledTime = true;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.playOnAwake = false;
                main.startSpeed = 0f;
                main.gravityModifier = 0f;
                main.maxParticles = 8;
                main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 13f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f);
                main.startColor = Color.white;

                var emission = _halloweenWispPs.emission;
                emission.enabled = true;
                emission.rateOverTime = 0.65f;

                var shape = _halloweenWispPs.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Box;

                var vel = _halloweenWispPs.velocityOverLifetime;
                vel.enabled = true;
                vel.space = ParticleSystemSimulationSpace.Local;

                var noise = _halloweenWispPs.noise;
                noise.enabled = true;
                noise.separateAxes = true;
                noise.strengthX = 0.50f;
                noise.strengthY = 0.12f;
                noise.strengthZ = 0f;
                noise.frequency = 0.42f;
                noise.octaveCount = 1;
                noise.scrollSpeed = 0.2f;

                var rot = _halloweenWispPs.rotationOverLifetime;
                rot.enabled = false;

                var colLife = _halloweenWispPs.colorOverLifetime;
                colLife.enabled = true;
                var wispGrad = new Gradient();
                wispGrad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[]
                    {
                        new GradientAlphaKey(0f, 0f),
                        new GradientAlphaKey(0.92f, 0.15f),
                        new GradientAlphaKey(0.65f, 0.48f),
                        new GradientAlphaKey(0.95f, 0.72f),
                        new GradientAlphaKey(0f, 1f)
                    });
                colLife.color = new ParticleSystem.MinMaxGradient(wispGrad);

                if (shader != null)
                {
                    _wispMat = new Material(shader) { name = "ThemeHalloweenWispMat", mainTexture = wispTex };
                }
                if (_halloweenWispRenderer != null)
                {
                    _halloweenWispRenderer.renderMode = ParticleSystemRenderMode.Billboard;
                    if (_wispMat != null) _halloweenWispRenderer.sharedMaterial = _wispMat;
                    _halloweenWispRenderer.sortingOrder = 92;
                    _halloweenWispRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    _halloweenWispRenderer.receiveShadows = false;
                    _halloweenWispRenderer.allowOcclusionWhenDynamic = false;
                }
            }
            else if (_wispMat != null && _wispMat.mainTexture != wispTex)
            {
                _wispMat.mainTexture = wispTex;
            }

            if (_halloweenWispPs != null)
            {
                var wSheet = _halloweenWispPs.textureSheetAnimation;
                if (_activeWispSheet != null)
                {
                    wSheet.enabled = true;
                    wSheet.mode = ParticleSystemAnimationMode.Grid;
                    wSheet.numTilesX = 2;
                    wSheet.numTilesY = 2;
                    wSheet.animation = ParticleSystemAnimationType.WholeSheet;
                    wSheet.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
                    wSheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
                    wSheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.9999f);
                }
                else
                {
                    wSheet.enabled = false;
                }
            }
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private Texture2D CreateSnowflakeTexture()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "ThemeAmbientSnowflake"
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);
                    float rays = Mathf.Abs(Mathf.Cos(ang * 3f));
                    float crystal = Mathf.Clamp01(Mathf.Pow(rays, 6f) * (1f - SmoothStep01(0.35f, 0.92f, r)));
                    float core = 1f - SmoothStep01(0.15f, 0.58f, r);
                    float edgeMask = 1f - SmoothStep01(0.75f, 0.95f, r);
                    float alpha = Mathf.Clamp01(Mathf.Max(crystal * 0.92f, core * 0.95f)) * edgeMask;
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private Texture2D CreateWispTexture()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "ThemeAmbientWisp"
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float halo = Mathf.Exp(-r * r * 5.5f) * (1f - SmoothStep01(0.55f, 0.95f, r));
                    float core = 1f - SmoothStep01(0.08f, 0.36f, r);
                    float edgeMask = 1f - SmoothStep01(0.75f, 0.95f, r);
                    float alpha = Mathf.Clamp01(Mathf.Max(halo * 0.85f, core)) * edgeMask;
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private Texture2D CreatePetalTexture()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "ThemeAmbientPetal"
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float taper = Mathf.Lerp(0.55f, 1.15f, Mathf.Clamp01((ny + 1f) * 0.5f));
                    float dx = nx / Mathf.Max(0.25f, taper * 0.72f);
                    float dy = (ny + 0.05f) / 0.85f;
                    float notch = ny > 0.45f ? Mathf.Exp(-nx * nx * 18f) * 0.22f : 0f;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) + notch;

                    float alpha = Mathf.Clamp01((0.92f - dist) / 0.14f);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    byte shade = (byte)Mathf.RoundToInt(Mathf.Lerp(230f, 255f, Mathf.Clamp01(1f - dist)));
                    pixels[y * size + x] = new Color32(shade, shade, shade, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
