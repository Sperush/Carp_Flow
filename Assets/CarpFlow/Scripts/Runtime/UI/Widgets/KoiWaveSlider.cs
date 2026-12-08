using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Animated Figma "Progress / Koi Wave Slider" widget:
    /// - Drives the SDF water-wave shader (back wave, gradient front wave, foam crest, underwater bubbles, ahead pond ripples)
    /// - Animates the riding Koi with buoyant bobbing, pitch oscillation, tail squash-stretch, and bow splash droplets
    /// - Spawns zero-GC wake spray droplets when progress surges forward
    /// </summary>
    public class KoiWaveSlider : MonoBehaviour
    {
        private static readonly int FillAmountId = Shader.PropertyToID("_FillAmount");
        private static readonly int WavePhaseId = Shader.PropertyToID("_WavePhase");
        private static readonly int SurgeBoostId = Shader.PropertyToID("_SurgeBoost");
        private static readonly int RectSizeId = Shader.PropertyToID("_RectSize");
        private static readonly int PadPxId = Shader.PropertyToID("_PadPx");
        private static readonly int TrackColorId = Shader.PropertyToID("_TrackColor");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private static readonly int BackWaveColorId = Shader.PropertyToID("_BackWaveColor");
        private static readonly int WaveColor0Id = Shader.PropertyToID("_WaveColor0");
        private static readonly int WaveColor1Id = Shader.PropertyToID("_WaveColor1");
        private static readonly int WaveColor2Id = Shader.PropertyToID("_WaveColor2");
        private static readonly int FoamColorId = Shader.PropertyToID("_FoamColor");
        private static readonly int AheadRippleColorId = Shader.PropertyToID("_AheadRippleColor");

        private struct WakeParticle
        {
            public bool Active;
            public float Age;
            public float Lifetime;
            public Vector2 Pos;
            public Vector2 Vel;
            public float BaseScale;
        }

        [Header("Core References")]
        [SerializeField] private Image waveCanvasImage;
        [SerializeField] private RectTransform koiRider;
        [SerializeField] private RectTransform splashCrestRoot;
        [SerializeField] private Image splashCrestWhiteArc;
        [SerializeField] private Image splashCrestAccentArc;
        [SerializeField] private Image[] splashDrops;
        [SerializeField] private Image[] wakeParticles;
        [SerializeField] private TMP_Text percentText;

        [Header("Track Geometry (Slider 694x145 Local Space)")]
        [SerializeField] private float trackLeftX = 17.56f;
        [SerializeField] private float trackWidth = 658.35f;
        [SerializeField] private float trackHeight = 70.22f;
        [SerializeField] private float padPx = 14f;
        [SerializeField] private float koiBaseY = 75.07f;
        [SerializeField] private float koiBaseRotZ = 7f;
        [SerializeField] private Vector2 crestOffsetFromKoi = new Vector2(23.70f, -2.65f);
        [SerializeField] private float percentBaseY = 57.06f;

        [Header("Baseline Drop Positions (Inside 184.3x118.5 SplashCrest)")]
        [SerializeField] private Vector2[] defaultDropPositions =
        {
            new Vector2(147.03f, 98.75f),
            new Vector2(168.98f, 89.97f),
            new Vector2(175.56f, 72.42f),
            new Vector2(125.09f, 96.56f),
            new Vector2(164.59f, 43.89f),
        };

        private Material _runtimeMat;
        private float _targetProgress = 0.78f;
        private float _visualProgress = 0.78f;
        private float _wavePhase;
        private float _velocityBoost;
        private float _spawnAccumulator;
        private int _wakeCursor;
        private WakeParticle[] _wakePool;
        private bool _hasCelebrated100;

        private Color _dropWhiteColor = Color.white;
        private Color _dropAccentColor = new Color32(111, 244, 255, 255);
        private Color _percentOutlineColor = new Color32(3, 24, 44, 255);
        private Material _percentMatInstance;

        public float Progress => _targetProgress;

        private void Awake()
        {
            EnsureMaterialInstance();
            EnsureWakePool();
            HideWakeParticles();
        }

        private void OnDestroy()
        {
            if (_runtimeMat != null)
            {
                if (Application.isPlaying) Destroy(_runtimeMat);
                else DestroyImmediate(_runtimeMat);
                _runtimeMat = null;
            }
            if (_percentMatInstance != null)
            {
                if (Application.isPlaying) Destroy(_percentMatInstance);
                else DestroyImmediate(_percentMatInstance);
                _percentMatInstance = null;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float prevVisual = _visualProgress;
            float smoothSpeed = Mathf.Max(0.85f, Mathf.Abs(_targetProgress - _visualProgress) * 6.5f);
            _visualProgress = Mathf.MoveTowards(_visualProgress, _targetProgress, smoothSpeed * dt);

            float deltaP = Mathf.Max(0f, _visualProgress - prevVisual);
            float instVel = dt > 0.0001f ? deltaP / dt : 0f;
            float desiredBoost = Mathf.Clamp01(instVel * 1.35f);
            if (_targetProgress >= 0.999f && !_hasCelebrated100)
            {
                _hasCelebrated100 = true;
                desiredBoost = 1f;
                EmitWakeBurst(3);
            }
            _velocityBoost = Mathf.MoveTowards(_velocityBoost, desiredBoost, (desiredBoost > _velocityBoost ? 10f : 2.8f) * dt);

            _wavePhase += dt * (4.4f + _velocityBoost * 3.8f);

            // Spawn energetic spray droplets when swimming forward
            if (instVel > 0.08f && _visualProgress > 0.04f && _visualProgress < 0.98f)
            {
                _spawnAccumulator += dt * (7.5f + _velocityBoost * 11f);
                while (_spawnAccumulator >= 1f)
                {
                    _spawnAccumulator -= 1f;
                    EmitWakeParticle(isFrontSplash: (_wakeCursor % 2) == 0);
                }
            }

            TickWakeParticles(dt);
            ApplyVisuals(_visualProgress, _wavePhase, animateDrops: true);
        }

        public void SetProgress(float normalized, bool instant = false)
        {
            float clamped = Mathf.Clamp01(normalized);
            _targetProgress = clamped;
            if (instant || !Application.isPlaying)
            {
                _visualProgress = clamped;
                if (clamped < 0.95f) _hasCelebrated100 = false;
                ApplyVisuals(_visualProgress, _wavePhase, animateDrops: Application.isPlaying);
            }
        }

        /// <summary>Deterministic preview helper for Edit-Mode builds and visual regression captures.</summary>
        public void SetPreviewState(float normalized, float phase)
        {
            _targetProgress = Mathf.Clamp01(normalized);
            _visualProgress = _targetProgress;
            _wavePhase = phase;
            _velocityBoost = phase > 0.01f ? 0.35f : 0f;
            EnsureWakePool();
            HideWakeParticles();
            ApplyVisuals(_visualProgress, _wavePhase, animateDrops: phase > 0.01f);
        }

        public void ApplyTheme(ThemeDefinition theme)
        {
            if (theme == null) return;
            EnsureMaterialInstance();

            Material mat = Application.isPlaying ? _runtimeMat : (waveCanvasImage != null ? waveCanvasImage.material : null);
            if (mat != null)
            {
                mat.SetVector(RectSizeId, new Vector4(trackWidth, trackHeight, 0f, 0f));
                mat.SetFloat(PadPxId, padPx);
                mat.SetColor(TrackColorId, theme.splashTrackBgColor);
                mat.SetColor(RimColorId, theme.splashTrackRimColor);
                mat.SetColor(BackWaveColorId, theme.splashWaveBackColor);
                mat.SetColor(WaveColor0Id, theme.splashWaveColor0);
                mat.SetColor(WaveColor1Id, theme.splashWaveColor1);
                mat.SetColor(WaveColor2Id, theme.splashWaveColor2);
                mat.SetColor(FoamColorId, theme.splashWaveFoamColor);
                Color aheadCol = theme.splashAccentColor;
                aheadCol.a = 0.25f;
                mat.SetColor(AheadRippleColorId, aheadCol);
            }

            _dropWhiteColor = theme.splashDropWhiteColor;
            _dropAccentColor = theme.splashAccentColor;
            _percentOutlineColor = theme.splashPercentOutlineColor;

            if (splashCrestWhiteArc != null) splashCrestWhiteArc.color = new Color(_dropWhiteColor.r, _dropWhiteColor.g, _dropWhiteColor.b, 0.92f);
            if (splashCrestAccentArc != null) splashCrestAccentArc.color = new Color(_dropAccentColor.r, _dropAccentColor.g, _dropAccentColor.b, 0.90f);

            if (splashDrops != null)
            {
                for (int i = 0; i < splashDrops.Length; i++)
                {
                    if (splashDrops[i] == null) continue;
                    bool useWhite = (i == 0 || i == 2 || i == 4);
                    Color c = useWhite ? _dropWhiteColor : _dropAccentColor;
                    c.a = i == 0 ? 0.95f : (i == 1 ? 0.92f : (i == 2 ? 0.90f : (i == 3 ? 0.88f : 0.82f)));
                    splashDrops[i].color = c;
                }
            }

            if (percentText != null)
            {
                percentText.color = Color.white;
                ApplyPercentOutlineColor();
            }
        }

        private void ApplyPercentOutlineColor()
        {
            if (percentText == null) return;
            if (Application.isPlaying)
            {
                if (_percentMatInstance == null && percentText.fontSharedMaterial != null)
                {
                    _percentMatInstance = new Material(percentText.fontSharedMaterial);
                    percentText.fontMaterial = _percentMatInstance;
                }
                if (_percentMatInstance != null)
                {
                    if (_percentMatInstance.HasProperty(ShaderUtilities.ID_OutlineColor))
                        _percentMatInstance.SetColor(ShaderUtilities.ID_OutlineColor, _percentOutlineColor);
                    if (_percentMatInstance.HasProperty(ShaderUtilities.ID_UnderlayColor))
                        _percentMatInstance.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(_percentOutlineColor.r, _percentOutlineColor.g, _percentOutlineColor.b, 0.85f));
                }
            }
            else if (percentText.fontSharedMaterial != null)
            {
                // Avoid mutating shared font atlas assets in Edit Mode; vertex color stays white
                percentText.color = Color.white;
            }
        }

        private void EnsureMaterialInstance()
        {
            if (waveCanvasImage == null) return;
            if (Application.isPlaying)
            {
                if (_runtimeMat == null && waveCanvasImage.material != null)
                {
                    _runtimeMat = new Material(waveCanvasImage.material);
                    waveCanvasImage.material = _runtimeMat;
                }
            }
        }

        private void EnsureWakePool()
        {
            int count = wakeParticles != null ? wakeParticles.Length : 0;
            if (_wakePool == null || _wakePool.Length != count)
            {
                _wakePool = new WakeParticle[count];
            }
        }

        private void HideWakeParticles()
        {
            if (wakeParticles == null) return;
            for (int i = 0; i < wakeParticles.Length; i++)
            {
                if (wakeParticles[i] == null) continue;
                var c = wakeParticles[i].color;
                c.a = 0f;
                wakeParticles[i].color = c;
            }
        }

        private void EmitWakeBurst(int count)
        {
            for (int i = 0; i < count; i++) EmitWakeParticle(isFrontSplash: i % 2 == 0);
        }

        private void EmitWakeParticle(bool isFrontSplash)
        {
            EnsureWakePool();
            if (_wakePool.Length == 0 || koiRider == null) return;
            int idx = _wakeCursor % _wakePool.Length;
            _wakeCursor++;

            float seed = (_wakeCursor * 0.6180339f) % 1f;
            Vector2 koiPos = koiRider.anchoredPosition;
            Vector2 origin = isFrontSplash
                ? koiPos + new Vector2(46f + seed * 14f, 6f + seed * 10f)
                : koiPos + new Vector2(-54f - seed * 16f, -4f + seed * 8f);
            Vector2 vel = isFrontSplash
                ? new Vector2(28f + seed * 36f, 62f + seed * 42f)
                : new Vector2(-42f - seed * 35f, 38f + seed * 34f);

            _wakePool[idx] = new WakeParticle
            {
                Active = true,
                Age = 0f,
                Lifetime = 0.42f + seed * 0.22f,
                Pos = origin,
                Vel = vel,
                BaseScale = isFrontSplash ? (0.75f + seed * 0.45f) : (0.55f + seed * 0.35f)
            };
        }

        private void TickWakeParticles(float dt)
        {
            if (_wakePool == null || wakeParticles == null) return;
            for (int i = 0; i < _wakePool.Length; i++)
            {
                if (wakeParticles[i] == null) continue;
                ref WakeParticle p = ref _wakePool[i];
                if (!p.Active)
                {
                    var ca = wakeParticles[i].color;
                    if (ca.a > 0f)
                    {
                        ca.a = 0f;
                        wakeParticles[i].color = ca;
                    }
                    continue;
                }

                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    p.Active = false;
                    var ca = wakeParticles[i].color;
                    ca.a = 0f;
                    wakeParticles[i].color = ca;
                    continue;
                }

                p.Vel.y -= 210f * dt;
                p.Pos += p.Vel * dt;
                float u = p.Age / p.Lifetime;
                float alpha = (1f - u) * (1f - u) * 0.9f;
                RectTransform rt = wakeParticles[i].rectTransform;
                rt.anchoredPosition = p.Pos;
                rt.localScale = Vector3.one * (p.BaseScale * (1f - 0.35f * u));
                Color c = (i % 2 == 0) ? _dropAccentColor : _dropWhiteColor;
                c.a = alpha;
                wakeParticles[i].color = c;
            }
        }

        private void ApplyVisuals(float fill, float phase, bool animateDrops)
        {
            Material mat = Application.isPlaying ? _runtimeMat : (waveCanvasImage != null ? waveCanvasImage.material : null);
            if (mat != null)
            {
                mat.SetFloat(FillAmountId, fill);
                mat.SetFloat(WavePhaseId, phase);
                mat.SetFloat(SurgeBoostId, _velocityBoost);
                mat.SetVector(RectSizeId, new Vector4(trackWidth, trackHeight, 0f, 0f));
                mat.SetFloat(PadPxId, padPx);
            }

            float fillPx = fill * trackWidth;
            float naturalKoiX = trackLeftX + fillPx - 28.1f;
            float koiX = Mathf.Max(trackLeftX + 44f, Mathf.Min(trackLeftX + trackWidth - 40f, naturalKoiX));
            float waveBobY = Mathf.Sin(phase * 1.65f) * (3.8f + _velocityBoost * 3.0f);
            float celebrateY = fill >= 0.995f ? Mathf.Abs(Mathf.Sin(phase * 3.5f)) * 5f : 0f;
            float koiY = koiBaseY + (animateDrops ? waveBobY + celebrateY : 0f);
            float pitchDelta = animateDrops ? Mathf.Sin(phase * 2.5f + 0.6f) * (4.2f + _velocityBoost * 3.2f) : 0f;
            float swimSquash = animateDrops ? Mathf.Sin(phase * 4.8f) * (0.032f + _velocityBoost * 0.02f) : 0f;

            if (koiRider != null)
            {
                koiRider.anchoredPosition = new Vector2(koiX, koiY);
                koiRider.localEulerAngles = new Vector3(0f, 0f, koiBaseRotZ + pitchDelta);
                koiRider.localScale = new Vector3(1f + swimSquash, 1f - swimSquash * 0.75f, 1f);
            }

            if (splashCrestRoot != null)
            {
                Vector2 crestPos = new Vector2(koiX, koiY) + crestOffsetFromKoi;
                splashCrestRoot.anchoredPosition = crestPos;
                float crestPulse = animateDrops ? (1f + Mathf.Sin(phase * 3.1f) * (0.055f + _velocityBoost * 0.05f)) : 1f;
                splashCrestRoot.localScale = new Vector3(crestPulse, crestPulse, 1f);
                float showScale = Mathf.Clamp01(fill / 0.04f);
                if (showScale < 0.99f) splashCrestRoot.localScale *= showScale;
            }

            if (splashDrops != null && defaultDropPositions != null)
            {
                int n = Mathf.Min(splashDrops.Length, defaultDropPositions.Length);
                for (int i = 0; i < n; i++)
                {
                    if (splashDrops[i] == null) continue;
                    Vector2 basePos = defaultDropPositions[i];
                    if (animateDrops)
                    {
                        float p = phase * 3.4f + i * 1.25f;
                        float dy = Mathf.Sin(p) * (3.6f + _velocityBoost * 2.4f);
                        float dx = Mathf.Cos(p * 0.8f) * 2.2f;
                        splashDrops[i].rectTransform.anchoredPosition = basePos + new Vector2(dx, dy);
                        float sc = 0.88f + 0.24f * (0.5f + 0.5f * Mathf.Sin(p + 0.7f));
                        splashDrops[i].rectTransform.localScale = new Vector3(sc, sc, 1f);
                    }
                    else
                    {
                        splashDrops[i].rectTransform.anchoredPosition = basePos;
                        splashDrops[i].rectTransform.localScale = Vector3.one;
                    }
                }
            }

            if (percentText != null)
            {
                int pct = Mathf.RoundToInt(fill * 100f);
                percentText.text = $"{pct}%";

                float textX;
                if (fill >= 0.42f)
                {
                    float leftBound = trackLeftX + 24f;
                    float rightBound = koiX - 72f;
                    textX = Mathf.Clamp((leftBound + rightBound) * 0.5f, trackLeftX + 74f, trackLeftX + trackWidth * 0.5f);
                }
                else
                {
                    textX = Mathf.Max(koiX + 106f, trackLeftX + trackWidth * 0.5f);
                }
                percentText.rectTransform.anchoredPosition = new Vector2(textX, percentBaseY);
            }
        }
    }
}
