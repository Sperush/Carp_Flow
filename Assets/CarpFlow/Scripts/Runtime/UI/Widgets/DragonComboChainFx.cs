using System;
using CarpFlow.Core;
using CarpFlow.Gameplay;
using CarpFlow.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Block Blast-inspired Dragon Ascension Combo Chain &amp; Juicy Text FX.
    /// Orchestrates zero-GC per-character bouncing typography, 4-vertex tier gradients,
    /// prismatic rainbow shimmer at high streaks, portal shockwaves, spark bursts,
    /// floating +1 pops, combo fuse bar, and zero-drift camera micro-shake.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DragonComboChainFx : MonoBehaviour
    {
        private const int MaxCachedComboText = 64;
        private const int MaxRingWaves = 5;
        private const int MaxSparks = 24;
        private const int MaxFloatingPops = 5;
        private const float MinVfxBurstInterval = 0.08f;

        [Header("Combo Window & Pacing")]
        [Tooltip("Thời gian (giây thực) để nối tiếp chuỗi hóa rồng trước khi reset.")]
        [Range(1.5f, 6.0f)]
        [SerializeField] private float comboWindowSec = 3.2f;

        [Tooltip("Độ cao nảy sóng từng ký tự (canvas units).")]
        [SerializeField] private float charHopHeight = 32f;

        [Tooltip("Độ trễ sóng giữa các ký tự liên tiếp (giây).")]
        [SerializeField] private float charWaveStagger = 0.032f;

        [Tooltip("Bật rung camera nhẹ khi đạt chuỗi cao.")]
        [SerializeField] private bool enableCameraShake = true;

        [Header("Banner Position & Motion")]
        [Tooltip("Tự động đặt banner phía trên cổng Rồng. Tắt nếu muốn cố định vị trí banner bạn đã kéo trong Scene.")]
        [SerializeField] private bool autoPositionAbovePortal = true;
        [SerializeField] private float bannerOffsetAbovePortalY = 340f;
        [SerializeField] private float bannerMinSkyY = 290f;
        [SerializeField] private float bannerTopSafeMargin = 280f;

        [Header("Optional Sprite Overrides (Auto-generated if null)")]
        [SerializeField] private Sprite ringSpriteOverride;
        [SerializeField] private Sprite glowSpriteOverride;
        [SerializeField] private Sprite sparkSpriteOverride;

        [Header("Scene UI Rig (Auto-Bound / Editable in Hierarchy)")]
        [SerializeField] private RectTransform _particlesLayerRt;
        [SerializeField] private RectTransform _bannerRt;
        [SerializeField] private CanvasGroup _bannerCg;
        [SerializeField] private Image _bannerGlowImg;
        [SerializeField] private TMP_Text _calloutLabel;
        [SerializeField] private TMP_Text _comboLabel;
        [SerializeField] private RectTransform _fuseBgRt;
        [SerializeField] private Image _fuseBgImg;
        [SerializeField] private RectTransform _fuseFillRt;
        [SerializeField] private Image _fuseFillImg;
        [SerializeField] private Image _fuseHeadGlowImg;

        [Header("Combo Tier Themes (Tier 0 = x1 ... Tier 6 = x8+)")]
        [SerializeField] private TierTheme[] tierThemes;

        // Cached procedural sprites (shared across scenes, never leaked)
        private static Sprite s_ringSprite;
        private static Sprite s_glowSprite;
        private static Sprite s_sparkSprite;
        private static Sprite s_pillSprite;

        // Pre-cached text tables for zero string allocations in hot loops
        private string[] _cachedComboTexts;
        private string[] _cachedPlusTexts;
        private string[] _cachedChainPopTexts;

        // UI Rig runtime root
        private RectTransform _fxRoot;
        private Canvas _parentCanvas;
        private Canvas _particlesCanvas;
        private RectTransform _fuseHeadGlowRt;

        // TMP vertex animation caches (zero runtime GC)
        private Vector3[][] _comboBaseVerts = Array.Empty<Vector3[]>();
        private int _comboMeshCount;
        private int _comboVisibleCount;
        private int _comboMultiplierVisibleStart;

        private Vector3[][] _calloutBaseVerts = Array.Empty<Vector3[]>();
        private int _calloutMeshCount;
        private int _calloutVisibleCount;

        // Particle & Floating Pop Pools (flat struct arrays)
        private struct RingWaveState
        {
            public bool Active;
            public RectTransform Rt;
            public Image Img;
            public CanvasRenderer Cr;
            public float Age;
            public float Delay;
            public float Duration;
            public float StartScale;
            public float EndScale;
            public Color Color;
        }

        private struct SparkState
        {
            public bool Active;
            public RectTransform Rt;
            public Image Img;
            public CanvasRenderer Cr;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Gravity;
            public float Drag;
            public float StartScale;
            public float RotSpeed;
            public float Age;
            public float Lifetime;
            public Color Color;
        }

        private struct FloatingPopState
        {
            public bool Active;
            public RectTransform Rt;
            public TMP_Text Label;
            public Vector2 StartPos;
            public Vector2 Drift;
            public float JumpHeight;
            public float Age;
            public float Lifetime;
            public Color Color;
        }

        private RingWaveState[] _rings;
        private SparkState[] _sparks;
        private FloatingPopState[] _floatingPops;
        private int _ringCursor;
        private int _sparkCursor;
        private int _popCursor;
        private int _activeRingCount;
        private int _activeSparkCount;
        private int _activePopCount;

        // Combo state
        private int _comboCount;
        private int _currentTier;
        private float _fuseRemaining;
        private float _inFlightGraceUntil;
        private bool _bannerVisible;
        private float _bannerAnimTime;
        private float _bannerFadeAlpha;
        private float _charWaveElapsed;
        private float _bannerTiltSign = 1f;
        private float _bannerImpactTilt;
        private float _bannerBaseTilt;
        private float _bannerXPos;
        private float _bannerYPos = 420f;
        private float _fuseFlash;
        private bool _isFeverActive;
        private string _lastCalloutText;
        private bool _comboMeshDirty;
        private bool _calloutMeshDirty;
        private float _textWaveAccumDt;
        private float _lastVfxBurstTime = -10f;

        // Deduplication between DragonAscensionSpawnedEvent & FishAscendedEvent
        private int _pendingDragonSpawnedCount;

        // Camera zero-drift shake state
        private Camera _shakeCam;
        private Vector3 _appliedShakeOffset;
        private float _shakeAmp;
        private float _shakeTime;
        private float _shakeDuration;
        private float _shakeSeed;

        private bool _initialized;

        // Tier visual theme palette (editable in Inspector)
        [Serializable]
        public struct TierTheme
        {
            public string Name;
            public Color TopColor;
            public Color BottomColor;
            public Color CalloutColor;
            public Color GlowColor;
            public string CalloutKey;
            public string FallbackEn;
            public string FallbackVi;
            public float ShakeAmp;
            public int SparkCount;
            public int RingCount;
            public bool RainbowSweep;
            public bool FullPrismatic;
        }

        private static readonly TierTheme[] DefaultThemes =
        {
            // Tier 0: Combo x1 (Portal pulse + spark + +1 pop only)
            new()
            {
                Name = "Tier 0: x1 Portal Burst",
                TopColor = new Color(1f, 0.98f, 0.85f, 1f),
                BottomColor = new Color(1f, 0.76f, 0.25f, 1f),
                CalloutColor = Color.white,
                GlowColor = new Color(1f, 0.90f, 0.45f, 0.55f),
                ShakeAmp = 0f,
                SparkCount = 6,
                RingCount = 1,
            },
            // Tier 1: Combo x2 - Emerald Jade
            new()
            {
                Name = "Tier 1: x2 GOOD",
                TopColor = HexColor(0xA8, 0xFF, 0x78),
                BottomColor = HexColor(0x18, 0xC9, 0x64),
                CalloutColor = HexColor(0xDC, 0xFF, 0xE6),
                GlowColor = new Color(0.24f, 0.95f, 0.55f, 0.55f),
                CalloutKey = "ui.combo.good",
                FallbackEn = "GOOD!",
                FallbackVi = "TUYỆT VỜI!",
                ShakeAmp = 0.014f,
                SparkCount = 8,
                RingCount = 1,
            },
            // Tier 2: Combo x3 - Imperial Gold
            new()
            {
                Name = "Tier 2: x3 GREAT",
                TopColor = HexColor(0xFF, 0xF2, 0x75),
                BottomColor = HexColor(0xFF, 0x8C, 0x00),
                CalloutColor = HexColor(0xFF, 0xF6, 0xB8),
                GlowColor = new Color(1.00f, 0.78f, 0.16f, 0.65f),
                CalloutKey = "ui.combo.great",
                FallbackEn = "GREAT!",
                FallbackVi = "QUÁ ĐỈNH!",
                ShakeAmp = 0.030f,
                SparkCount = 10,
                RingCount = 1,
            },
            // Tier 3: Combo x4 - Crimson Fire Dragon
            new()
            {
                Name = "Tier 3: x4 AMAZING",
                TopColor = HexColor(0xFF, 0x9E, 0x44),
                BottomColor = HexColor(0xFF, 0x1E, 0x56),
                CalloutColor = HexColor(0xFF, 0xE0, 0xCC),
                GlowColor = new Color(1.00f, 0.34f, 0.26f, 0.72f),
                CalloutKey = "ui.combo.amazing",
                FallbackEn = "AMAZING!",
                FallbackVi = "XUẤT SẮC!",
                ShakeAmp = 0.045f,
                SparkCount = 12,
                RingCount = 2,
            },
            // Tier 4: Combo x5 - Neon Violet Lightning
            new()
            {
                Name = "Tier 4: x5 EXCELLENT",
                TopColor = HexColor(0xFF, 0x77, 0xFF),
                BottomColor = HexColor(0x7B, 0x2C, 0xBF),
                CalloutColor = HexColor(0xF6, 0xD6, 0xFF),
                GlowColor = new Color(0.86f, 0.32f, 1.00f, 0.78f),
                CalloutKey = "ui.combo.excellent",
                FallbackEn = "EXCELLENT!",
                FallbackVi = "SIÊU PHÀM!",
                ShakeAmp = 0.060f,
                SparkCount = 14,
                RingCount = 2,
            },
            // Tier 5: Combo x6-7 - Blazing Solar Dragon
            new()
            {
                Name = "Tier 5: x6-7 UNBELIEVABLE",
                TopColor = HexColor(0xFF, 0xF9, 0xA6),
                BottomColor = HexColor(0xFF, 0x2A, 0x00),
                CalloutColor = HexColor(0xFF, 0xF2, 0x9E),
                GlowColor = new Color(1.00f, 0.56f, 0.12f, 0.85f),
                CalloutKey = "ui.combo.unbelievable",
                FallbackEn = "UNBELIEVABLE!",
                FallbackVi = "THẦN SẦU!",
                ShakeAmp = 0.075f,
                SparkCount = 16,
                RingCount = 2,
                RainbowSweep = true,
            },
            // Tier 6: Combo x8+ - Prismatic Dragon Legend
            new()
            {
                Name = "Tier 6: x8+ DRAGON LEGEND",
                TopColor = HexColor(0xFF, 0xFF, 0xD0),
                BottomColor = HexColor(0xFF, 0x3D, 0xB8),
                CalloutColor = Color.white,
                GlowColor = new Color(1.00f, 0.88f, 0.35f, 0.92f),
                CalloutKey = "ui.combo.legendary",
                FallbackEn = "DRAGON LEGEND!",
                FallbackVi = "HÓA LONG TUYỆT ĐỈNH!",
                ShakeAmp = 0.095f,
                SparkCount = 18,
                RingCount = 2,
                RainbowSweep = true,
                FullPrismatic = true,
            },
        };

        private ref readonly TierTheme GetTheme(int tier)
        {
            EnsureDefaultTierThemes();
            int idx = Mathf.Clamp(tier, 0, tierThemes.Length - 1);
            return ref tierThemes[idx];
        }

        private void EnsureDefaultTierThemes()
        {
            if (tierThemes != null && tierThemes.Length == DefaultThemes.Length) return;
            tierThemes = new TierTheme[DefaultThemes.Length];
            Array.Copy(DefaultThemes, tierThemes, DefaultThemes.Length);
        }

        private void Reset()
        {
            ResetDefaultTierThemes();
            RebuildAndBindSceneRig();
        }

        private void OnValidate()
        {
            EnsureDefaultTierThemes();
        }

        private static Color HexColor(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        private void Awake()
        {
            EnsureInitialized();
        }

        private void OnEnable()
        {
            EnsureInitialized();
            EventBus<DragonAscensionSpawnedEvent>.Subscribe(OnDragonAscensionSpawned);
            EventBus<FishAscendedEvent>.Subscribe(OnFishAscended);
            EventBus<FishSentToGateEvent>.Subscribe(OnFishSentToGate);
            EventBus<FeverModeChangedEvent>.Subscribe(OnFeverModeChanged);
            EventBus<LevelStartedEvent>.Subscribe(OnLevelStarted);
            EventBus<GameStateChangedEvent>.Subscribe(OnGameStateChanged);
            EventBus<LanguageChangedEvent>.Subscribe(OnLanguageChanged);
        }

        private void OnDisable()
        {
            EventBus<DragonAscensionSpawnedEvent>.Unsubscribe(OnDragonAscensionSpawned);
            EventBus<FishAscendedEvent>.Unsubscribe(OnFishAscended);
            EventBus<FishSentToGateEvent>.Unsubscribe(OnFishSentToGate);
            EventBus<FeverModeChangedEvent>.Unsubscribe(OnFeverModeChanged);
            EventBus<LevelStartedEvent>.Unsubscribe(OnLevelStarted);
            EventBus<GameStateChangedEvent>.Unsubscribe(OnGameStateChanged);
            EventBus<LanguageChangedEvent>.Unsubscribe(OnLanguageChanged);

            ResetAllImmediate();
        }

        private void OnDestroy()
        {
            RestoreCameraShake();
        }

        public void EnsureInitialized()
        {
            EnsureDefaultTierThemes();
            if (_initialized) return;
            _initialized = true;

            _parentCanvas = GetComponentInParent<Canvas>();
            BuildStringTables();
            EnsureProceduralSprites();
            EnsureSceneHierarchy(hideBanner: true);
            ApplyRuntimeSpritesIfMissing();
            BuildPools();
            ApplyFontsAndMaterials();
            ResetAllImmediate();
        }

        private void BuildStringTables()
        {
            _cachedComboTexts = new string[MaxCachedComboText + 1];
            _cachedPlusTexts = new string[MaxCachedComboText + 1];
            _cachedChainPopTexts = new string[MaxCachedComboText + 1];

            for (int i = 0; i <= MaxCachedComboText; i++)
            {
                _cachedComboTexts[i] = $"COMBO <size=132%>x{i}</size>";
                _cachedPlusTexts[i] = $"+{i}";
                _cachedChainPopTexts[i] = $"x{i}!";
            }
        }

        private void EnsureProceduralSprites()
        {
            if (ringSpriteOverride != null) s_ringSprite = ringSpriteOverride;
            else if (s_ringSprite == null) s_ringSprite = CreateRingSprite(128);

            if (glowSpriteOverride != null) s_glowSprite = glowSpriteOverride;
            else if (s_glowSprite == null) s_glowSprite = CreateGlowSprite(128);

            if (sparkSpriteOverride != null) s_sparkSprite = sparkSpriteOverride;
            else if (s_sparkSprite == null) s_sparkSprite = CreateStarSparkSprite(64);

            if (s_pillSprite == null) s_pillSprite = CreatePillSprite(64, 24);
        }

        public void EnsureSceneHierarchy(bool hideBanner = true)
        {
            _fxRoot = transform as RectTransform;
            if (_fxRoot == null) return;

            _fxRoot.anchorMin = Vector2.zero;
            _fxRoot.anchorMax = Vector2.one;
            _fxRoot.offsetMin = Vector2.zero;
            _fxRoot.offsetMax = Vector2.zero;
            _fxRoot.localScale = Vector3.one;

            // 0. Particles Layer behind ComboBanner
            if (_particlesLayerRt == null)
            {
                var particlesGo = FindOrCreateChild(_fxRoot, "ParticlesLayer", out bool particlesCreated, typeof(RectTransform));
                _particlesLayerRt = (RectTransform)particlesGo.transform;
                if (particlesCreated)
                {
                    _particlesLayerRt.anchorMin = Vector2.zero;
                    _particlesLayerRt.anchorMax = Vector2.one;
                    _particlesLayerRt.offsetMin = Vector2.zero;
                    _particlesLayerRt.offsetMax = Vector2.zero;
                }
            }
            _particlesLayerRt.SetAsFirstSibling();
            if (Application.isPlaying)
            {
                _particlesCanvas = UIView.EnsureSubCanvas(_particlesLayerRt.gameObject, interactive: false);
                if (_particlesCanvas != null)
                {
                    _particlesCanvas.enabled = _activeRingCount > 0 || _activeSparkCount > 0;
                }
            }

            // 1. Combo Banner Container
            if (_bannerRt == null)
            {
                var bannerGo = FindOrCreateChild(_fxRoot, "ComboBanner", out bool bannerCreated, typeof(RectTransform), typeof(CanvasGroup));
                _bannerRt = (RectTransform)bannerGo.transform;
                if (bannerCreated)
                {
                    _bannerRt.anchorMin = new Vector2(0.5f, 0.5f);
                    _bannerRt.anchorMax = new Vector2(0.5f, 0.5f);
                    _bannerRt.pivot = new Vector2(0.5f, 0.5f);
                    _bannerRt.sizeDelta = new Vector2(680f, 220f);
                    _bannerRt.anchoredPosition = new Vector2(_bannerXPos, _bannerYPos);
                }
            }
            if (_bannerCg == null && !_bannerRt.TryGetComponent(out _bannerCg))
            {
                _bannerCg = _bannerRt.gameObject.AddComponent<CanvasGroup>();
            }
            _bannerCg.blocksRaycasts = false;
            _bannerCg.interactable = false;

            // Back radial aura glow behind text
            if (_bannerGlowImg == null)
            {
                var glowGo = FindOrCreateChild(_bannerRt, "BannerAuraGlow", out bool glowCreated, typeof(RectTransform), typeof(Image));
                var glowRt = (RectTransform)glowGo.transform;
                _bannerGlowImg = glowGo.GetComponent<Image>();
                if (glowCreated)
                {
                    glowRt.anchorMin = new Vector2(0.5f, 0.5f);
                    glowRt.anchorMax = new Vector2(0.5f, 0.5f);
                    glowRt.sizeDelta = new Vector2(620f, 240f);
                    glowRt.anchoredPosition = new Vector2(0f, 6f);
                    _bannerGlowImg.color = new Color(1f, 0.85f, 0.3f, 0.5f);
                }
            }
            _bannerGlowImg.raycastTarget = false;
            if (glowSpriteOverride != null) _bannerGlowImg.sprite = glowSpriteOverride;

            // Callout label above main COMBO xN ("GOOD!", "GREAT!", etc.)
            if (_calloutLabel == null)
            {
                var calloutGo = FindOrCreateChild(_bannerRt, "CalloutLabel", out bool calloutCreated, typeof(RectTransform), typeof(TextMeshProUGUI));
                var calloutRt = (RectTransform)calloutGo.transform;
                _calloutLabel = calloutGo.GetComponent<TextMeshProUGUI>();
                if (calloutCreated)
                {
                    calloutRt.anchorMin = new Vector2(0.5f, 0.5f);
                    calloutRt.anchorMax = new Vector2(0.5f, 0.5f);
                    calloutRt.sizeDelta = new Vector2(700f, 70f);
                    calloutRt.anchoredPosition = new Vector2(0f, 68f);
                    _calloutLabel.alignment = TextAlignmentOptions.Center;
                    _calloutLabel.fontSize = 38f;
                    _calloutLabel.fontStyle = FontStyles.Bold;
                    _calloutLabel.textWrappingMode = TextWrappingModes.NoWrap;
                    _calloutLabel.overflowMode = TextOverflowModes.Overflow;
                    _calloutLabel.color = Color.white;
                    _calloutLabel.text = "TUYỆT VỜI!";
                }
            }
            _calloutLabel.raycastTarget = false;

            // Main COMBO xN label
            if (_comboLabel == null)
            {
                var comboGo = FindOrCreateChild(_bannerRt, "ComboLabel", out bool comboCreated, typeof(RectTransform), typeof(TextMeshProUGUI));
                var comboRt = (RectTransform)comboGo.transform;
                _comboLabel = comboGo.GetComponent<TextMeshProUGUI>();
                if (comboCreated)
                {
                    comboRt.anchorMin = new Vector2(0.5f, 0.5f);
                    comboRt.anchorMax = new Vector2(0.5f, 0.5f);
                    comboRt.sizeDelta = new Vector2(740f, 110f);
                    comboRt.anchoredPosition = new Vector2(0f, 6f);
                    _comboLabel.alignment = TextAlignmentOptions.Center;
                    _comboLabel.fontSize = 64f;
                    _comboLabel.fontStyle = FontStyles.Bold;
                    _comboLabel.textWrappingMode = TextWrappingModes.NoWrap;
                    _comboLabel.overflowMode = TextOverflowModes.Overflow;
                    _comboLabel.color = Color.white;
                    _comboLabel.text = "COMBO <size=132%>x2</size>";
                }
            }
            _comboLabel.raycastTarget = false;

            // Combo Streak Fuse Bar below COMBO xN
            if (_fuseBgRt == null)
            {
                var fuseBgGo = FindOrCreateChild(_bannerRt, "ComboFuseBg", out bool fuseBgCreated, typeof(RectTransform), typeof(Image));
                _fuseBgRt = (RectTransform)fuseBgGo.transform;
                _fuseBgImg = fuseBgGo.GetComponent<Image>();
                if (fuseBgCreated)
                {
                    _fuseBgRt.anchorMin = new Vector2(0.5f, 0.5f);
                    _fuseBgRt.anchorMax = new Vector2(0.5f, 0.5f);
                    _fuseBgRt.pivot = new Vector2(0.5f, 0.5f);
                    _fuseBgRt.sizeDelta = new Vector2(280f, 14f);
                    _fuseBgRt.anchoredPosition = new Vector2(0f, -54f);
                    _fuseBgImg.type = Image.Type.Sliced;
                    _fuseBgImg.color = new Color(0.05f, 0.08f, 0.14f, 0.72f);
                }
            }
            if (_fuseBgImg == null) _fuseBgImg = _fuseBgRt.GetComponent<Image>();
            if (_fuseBgImg != null) _fuseBgImg.raycastTarget = false;

            if (_fuseFillRt == null)
            {
                var fuseFillGo = FindOrCreateChild(_fuseBgRt, "ComboFuseFill", out bool fuseFillCreated, typeof(RectTransform), typeof(Image));
                _fuseFillRt = (RectTransform)fuseFillGo.transform;
                _fuseFillImg = fuseFillGo.GetComponent<Image>();
                if (fuseFillCreated)
                {
                    _fuseFillRt.anchorMin = new Vector2(0f, 0f);
                    _fuseFillRt.anchorMax = new Vector2(1f, 1f);
                    _fuseFillRt.pivot = new Vector2(0f, 0.5f);
                    _fuseFillRt.offsetMin = new Vector2(3f, 2.5f);
                    _fuseFillRt.offsetMax = new Vector2(-3f, -2.5f);
                    _fuseFillImg.type = Image.Type.Sliced;
                    _fuseFillImg.color = Color.white;
                }
            }
            if (_fuseFillImg == null) _fuseFillImg = _fuseFillRt.GetComponent<Image>();
            if (_fuseFillImg != null) _fuseFillImg.raycastTarget = false;

            if (_fuseHeadGlowImg == null)
            {
                var fuseHeadGo = FindOrCreateChild(_fuseFillRt, "ComboFuseHeadGlow", out bool fuseHeadCreated, typeof(RectTransform), typeof(Image));
                var fuseHeadRt = (RectTransform)fuseHeadGo.transform;
                _fuseHeadGlowImg = fuseHeadGo.GetComponent<Image>();
                if (fuseHeadCreated)
                {
                    fuseHeadRt.anchorMin = new Vector2(1f, 0.5f);
                    fuseHeadRt.anchorMax = new Vector2(1f, 0.5f);
                    fuseHeadRt.sizeDelta = new Vector2(34f, 34f);
                    fuseHeadRt.anchoredPosition = Vector2.zero;
                    _fuseHeadGlowImg.color = new Color(1f, 1f, 0.85f, 0.9f);
                }
            }
            _fuseHeadGlowImg.raycastTarget = false;
            _fuseHeadGlowRt = _fuseHeadGlowImg.rectTransform;
            if (glowSpriteOverride != null) _fuseHeadGlowImg.sprite = glowSpriteOverride;

            if (hideBanner)
            {
                _bannerCg.alpha = 0f;
                _bannerRt.gameObject.SetActive(false);
            }
        }

        private void ApplyRuntimeSpritesIfMissing()
        {
            if (_bannerGlowImg != null && _bannerGlowImg.sprite == null)
            {
                _bannerGlowImg.sprite = glowSpriteOverride != null ? glowSpriteOverride : s_glowSprite;
                _bannerGlowImg.enabled = _bannerGlowImg.sprite != null;
            }
            if (_fuseBgImg != null && _fuseBgImg.sprite == null)
            {
                _fuseBgImg.sprite = s_pillSprite;
            }
            if (_fuseFillImg != null && _fuseFillImg.sprite == null)
            {
                _fuseFillImg.sprite = s_pillSprite;
            }
            if (_fuseHeadGlowImg != null && _fuseHeadGlowImg.sprite == null)
            {
                _fuseHeadGlowImg.sprite = glowSpriteOverride != null ? glowSpriteOverride : s_glowSprite;
                _fuseHeadGlowImg.enabled = _fuseHeadGlowImg.sprite != null;
            }
        }

        private static GameObject FindOrCreateChild(Transform parent, string name, out bool created, params Type[] requiredTypes)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                created = false;
                for (int i = 0; i < requiredTypes.Length; i++)
                {
                    var reqType = requiredTypes[i];
                    if (reqType != typeof(RectTransform) && !existing.TryGetComponent(reqType, out _))
                    {
                        existing.gameObject.AddComponent(reqType);
                    }
                }
                return existing.gameObject;
            }

            created = true;
            var go = new GameObject(name, requiredTypes);
            go.transform.SetParent(parent, false);
            return go;
        }

        private void BuildPools()
        {
            Transform fxLayerRt = _particlesLayerRt != null ? _particlesLayerRt : _fxRoot;
            fxLayerRt.SetAsFirstSibling();

            _rings = new RingWaveState[MaxRingWaves];
            for (int i = 0; i < MaxRingWaves; i++)
            {
                var go = new GameObject($"ShockRing_{i}", typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(fxLayerRt, false);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(180f, 180f);
                rt.localScale = Vector3.zero;
                var img = go.GetComponent<Image>();
                img.sprite = s_ringSprite;
                img.raycastTarget = false;
                var cr = img.canvasRenderer;
                cr.cull = true;
                go.SetActive(true);
                _rings[i] = new RingWaveState { Rt = rt, Img = img, Cr = cr };
            }

            _sparks = new SparkState[MaxSparks];
            for (int i = 0; i < MaxSparks; i++)
            {
                var go = new GameObject($"Spark_{i}", typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(fxLayerRt, false);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(44f, 44f);
                rt.localScale = Vector3.zero;
                var img = go.GetComponent<Image>();
                img.sprite = s_sparkSprite;
                img.raycastTarget = false;
                var cr = img.canvasRenderer;
                cr.cull = true;
                go.SetActive(true);
                _sparks[i] = new SparkState { Rt = rt, Img = img, Cr = cr };
            }

            _floatingPops = new FloatingPopState[MaxFloatingPops];
            for (int i = 0; i < MaxFloatingPops; i++)
            {
                var go = new GameObject($"FloatingPop_{i}", typeof(RectTransform), typeof(TextMeshProUGUI));
                var rt = (RectTransform)go.transform;
                rt.SetParent(_fxRoot, false);
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(200f, 68f);
                var tmp = go.GetComponent<TextMeshProUGUI>();
                tmp.raycastTarget = false;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = 42f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Overflow;
                go.SetActive(false);
                _floatingPops[i] = new FloatingPopState { Rt = rt, Label = tmp };
            }
        }

        private void ApplyFontsAndMaterials()
        {
            var loc = LocalizationManager.Instance;
            if (loc != null)
            {
                loc.ApplyNumericFontAndMaterial(_comboLabel, true);
                loc.ApplyFontAndMaterial(_calloutLabel, true);
                if (_floatingPops != null)
                {
                    for (int i = 0; i < _floatingPops.Length; i++)
                    {
                        if (_floatingPops[i].Label != null)
                            loc.ApplyNumericFontAndMaterial(_floatingPops[i].Label, true);
                    }
                }
            }
            else
            {
                TMP_FontAsset fallbackFont = GameServices.Config != null ? GameServices.Config.font : null;
#if UNITY_EDITOR
                if (fallbackFont == null)
                {
                    string[] cfgGuids = UnityEditor.AssetDatabase.FindAssets("t:GameConfig");
                    if (cfgGuids != null && cfgGuids.Length > 0)
                    {
                        var cfg = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfig>(
                            UnityEditor.AssetDatabase.GUIDToAssetPath(cfgGuids[0]));
                        if (cfg != null) fallbackFont = cfg.font;
                    }
                }
#endif
                if (fallbackFont != null)
                {
                    if (_comboLabel != null) _comboLabel.font = fallbackFont;
                    if (_calloutLabel != null) _calloutLabel.font = fallbackFont;
                    if (_floatingPops != null)
                    {
                        for (int i = 0; i < _floatingPops.Length; i++)
                        {
                            if (_floatingPops[i].Label != null)
                                _floatingPops[i].Label.font = fallbackFont;
                        }
                    }
                }
            }

            if (_comboLabel != null && _comboLabel.gameObject.activeInHierarchy)
                CacheTextBaseVertices(_comboLabel, ref _comboBaseVerts, ref _comboMeshCount, ref _comboVisibleCount, out _comboMultiplierVisibleStart);
            if (_calloutLabel != null && _calloutLabel.gameObject.activeInHierarchy)
                CacheTextBaseVertices(_calloutLabel, ref _calloutBaseVerts, ref _calloutMeshCount, ref _calloutVisibleCount, out _);
        }

        // ------------------------------------------------------------------ Event Handlers

        private void OnLanguageChanged(LanguageChangedEvent e)
        {
            _lastCalloutText = null;
            var loc = LocalizationManager.Instance;
            if (loc != null && _calloutLabel != null)
            {
                loc.ApplyFontAndMaterial(_calloutLabel, true);
            }
            if (_bannerVisible && _currentTier >= 1)
            {
                ref readonly var theme = ref GetTheme(Mathf.Max(1, _currentTier));
                SetCalloutText(theme);
            }
        }

        private void OnLevelStarted(LevelStartedEvent e) => ResetAllImmediate();

        private void OnGameStateChanged(GameStateChangedEvent e)
        {
            if (e.state is GameState.Idle or GameState.Won or GameState.Lost)
            {
                ResetAllImmediate();
            }
            else if (e.state == GameState.Paused)
            {
                RestoreCameraShake();
            }
        }

        private void OnFishSentToGate(FishSentToGateEvent e)
        {
            // Keep the fuse alive while a matching fish is actively flying to the portal
            _inFlightGraceUntil = Mathf.Max(_inFlightGraceUntil, Time.unscaledTime + 0.65f);
            if (_comboCount >= 1)
            {
                _fuseRemaining = Mathf.Max(_fuseRemaining, comboWindowSec * 0.45f);
                _fuseFlash = 0.85f;
            }
        }

        private void OnDragonAscensionSpawned(DragonAscensionSpawnedEvent e)
        {
            _pendingDragonSpawnedCount++;
            TriggerAscensionCombo(e.color, e.isRainbow);
        }

        private void OnFishAscended(FishAscendedEvent e)
        {
            // GateView skips SpawnAscension when active ribbon dragons >= maxConcurrentDragons (4).
            // Catch every single ascension here so streaks 5, 6, 8+ always keep escalating!
            if (_pendingDragonSpawnedCount > 0)
            {
                _pendingDragonSpawnedCount--;
                return;
            }
            TriggerAscensionCombo(e.color, false);
        }

        private void OnFeverModeChanged(FeverModeChangedEvent e)
        {
            bool wasFever = _isFeverActive;
            _isFeverActive = e.active;
            if (e.active && !wasFever)
            {
                Vector3 portalWorld = ResolvePortalWorldPos();
                Vector2 portalLocal = WorldToLayerLocal(portalWorld);
                SpawnRingWave(portalLocal, new Color(1f, 0.88f, 0.28f, 0.95f), 0.35f, 4.4f, 0.55f, 0f);
                SpawnRingWave(portalLocal, new Color(1f, 0.98f, 0.72f, 0.90f), 0.22f, 3.3f, 0.45f, 0.08f);
                SpawnSparks(portalLocal, 18, new Color(1f, 0.90f, 0.30f, 1f), true, 260f, 580f);
                TriggerCameraShake(0.065f, 0.30f);

                if (_bannerVisible && _calloutLabel != null)
                {
                    var loc = LocalizationManager.Instance;
                    bool isVi = loc != null && loc.CurrentLanguageCode.Equals("vi", StringComparison.OrdinalIgnoreCase);
                    string fallback = isVi ? "LONG CHÂU BÙNG NỔ!" : "FEVER OVERDRIVE!";
                    _calloutLabel.text = loc != null ? loc.GetWithFallback("ui.combo.fever", fallback) : fallback;
                    _calloutMeshDirty = true;
                    _charWaveElapsed = 0f;
                    _textWaveAccumDt = 1f;
                }
            }
        }

        // ------------------------------------------------------------------ Core Combo Logic

        private void TriggerAscensionCombo(KoiColor color, bool isRainbow)
        {
            var ctrl = Services.Get<GameController>();
            if (ctrl != null && ctrl.State is GameState.Won or GameState.Lost or GameState.Idle) return;

            bool chainAlive = _comboCount > 0 && (_fuseRemaining > 0f || (ctrl != null && ctrl.InFlightToGate > 0));
            int prevTier = _currentTier;
            _comboCount = chainAlive ? _comboCount + 1 : 1;
            _fuseRemaining = comboWindowSec;
            _fuseFlash = 1f;
            _currentTier = ResolveTier(_comboCount);

            Vector3 portalWorld = ResolvePortalWorldPos();
            Vector2 portalLocal = WorldToLayerLocal(portalWorld);
            Color fishCol = ResolveFishColor(color, isRainbow);

            // Scale up GateView portal pulse with combo escalation (throttled internally in GateView)
            ctrl?.Gate?.PulsePortal(_comboCount);

            ref readonly var theme = ref GetTheme(_currentTier);

            float now = Time.unscaledTime;
            bool tierUpgraded = !chainAlive || _currentTier > prevTier || _comboCount == 1;
            bool allowBurst = tierUpgraded || (now - _lastVfxBurstTime) >= MinVfxBurstInterval;
            if (allowBurst)
            {
                _lastVfxBurstTime = now;

                // 1. Portal Shockwave(s)
                Color ringCol = _currentTier == 0 ? fishCol : Color.Lerp(fishCol, theme.TopColor, 0.55f);
                for (int r = 0; r < theme.RingCount; r++)
                {
                    float delay = r * 0.07f;
                    float endScale = 2.6f + _currentTier * 0.42f + r * 0.65f;
                    Color c = r == 0 ? ringCol : theme.TopColor;
                    c.a = 0.92f;
                    SpawnRingWave(portalLocal, c, 0.25f, endScale, 0.42f + r * 0.08f, delay);
                }

                // 2. Portal Spark Burst (tinted with ascending fish color + tier gold/neon)
                SpawnSparks(portalLocal, theme.SparkCount, fishCol, isRainbow || theme.RainbowSweep, 190f, 440f + _currentTier * 36f);

                // 3. Floating +1 / xN! Pop at Portal
                string popStr = _comboCount >= 4 && (_comboCount % 2 == 0)
                    ? GetCachedChainPopText(_comboCount)
                    : GetCachedPlusText(1);
                Color popCol = _comboCount >= 2 ? Color.Lerp(fishCol, theme.TopColor, 0.6f) : Color.Lerp(fishCol, Color.white, 0.45f);
                SpawnFloatingPop(portalLocal + new Vector2(UnityEngine.Random.Range(-28f, 28f), 26f), popStr, popCol);
            }

            // 4. Escalated Banner (Combo x2+)
            if (_comboCount >= 2)
            {
                PositionBannerAbovePortal(portalLocal);
                ShowOrUpgradeBanner(in theme);
                if (allowBurst)
                {
                    SpawnSparks(_bannerRt.anchoredPosition, Mathf.Min(12, 4 + _currentTier * 2), theme.TopColor, theme.RainbowSweep, 220f, 520f);
                }
            }

            // 5. Micro Camera Shake (zero drift)
            if (enableCameraShake && theme.ShakeAmp > 0.001f)
            {
                TriggerCameraShake(theme.ShakeAmp, 0.22f + _currentTier * 0.025f);
            }

            // 6. Raise semantic event for any audio/meta/analytics listeners
            EventBus<DragonComboChainEvent>.Raise(new DragonComboChainEvent
            {
                comboCount = _comboCount,
                tier = _currentTier,
                color = color,
                isRainbow = isRainbow,
                portalWorldPos = portalWorld,
                windowDuration = comboWindowSec,
            });
        }

        private static int ResolveTier(int combo)
        {
            if (combo <= 1) return 0;
            if (combo == 2) return 1;
            if (combo == 3) return 2;
            if (combo == 4) return 3;
            if (combo == 5) return 4;
            if (combo <= 7) return 5;
            return 6;
        }

        private void ShowOrUpgradeBanner(in TierTheme theme)
        {
            _bannerVisible = true;
            _bannerAnimTime = 0f;
            _charWaveElapsed = 0f;
            _bannerFadeAlpha = 1f;

            // Alternate impact tilt on every combo upgrade like Block Blast
            _bannerTiltSign = -_bannerTiltSign;
            float baseTiltAmp = Mathf.Min(1.5f + _currentTier * 0.45f, 3.6f);
            _bannerBaseTilt = _bannerTiltSign * baseTiltAmp;
            _bannerImpactTilt = _bannerTiltSign * (baseTiltAmp + 3.2f);

            if (_bannerRt != null && !_bannerRt.gameObject.activeSelf)
            {
                _bannerRt.gameObject.SetActive(true);
            }

            if (_bannerGlowImg != null)
            {
                _bannerGlowImg.color = theme.GlowColor;
                _bannerGlowImg.enabled = _bannerGlowImg.sprite != null;
            }

            if (_comboLabel != null)
            {
                _comboLabel.enableVertexGradient = false;
                _comboLabel.text = GetCachedComboText(_comboCount);
                _comboMeshDirty = true;
                _textWaveAccumDt = 1f;
            }

            if (_calloutLabel != null)
            {
                _calloutLabel.enableVertexGradient = false;
            }
            SetCalloutText(in theme);

            if (_fuseFillRt != null)
            {
                _fuseFillRt.anchorMax = Vector2.one;
            }

            if (_fuseFillImg != null)
            {
                _fuseFillImg.color = theme.TopColor;
            }
            if (_fuseHeadGlowImg != null)
            {
                _fuseHeadGlowImg.color = Color.Lerp(theme.TopColor, Color.white, 0.65f);
                _fuseHeadGlowImg.enabled = _fuseHeadGlowImg.sprite != null;
            }
        }

        private void SetCalloutText(in TierTheme theme)
        {
            if (_calloutLabel == null) return;
            var loc = LocalizationManager.Instance;
            bool isVi = loc != null && loc.CurrentLanguageCode.Equals("vi", StringComparison.OrdinalIgnoreCase);
            string fallback = _isFeverActive
                ? (isVi ? "LONG CHÂU BÙNG NỔ!" : "FEVER OVERDRIVE!")
                : (isVi ? theme.FallbackVi : theme.FallbackEn);
            string key = _isFeverActive ? "ui.combo.fever" : theme.CalloutKey;

            string targetText = loc != null ? loc.GetWithFallback(key, fallback) : fallback;
            if (_lastCalloutText != targetText || _calloutVisibleCount == 0)
            {
                _lastCalloutText = targetText;
                _calloutLabel.text = targetText;
                loc?.ApplyFontAndMaterial(_calloutLabel, true);
                _calloutMeshDirty = true;
                _textWaveAccumDt = 1f;
            }
        }

        private void PositionBannerAbovePortal(Vector2 portalLocal)
        {
            if (_bannerRt == null || _fxRoot == null) return;
            _bannerXPos = _bannerRt.anchoredPosition.x;
            if (!autoPositionAbovePortal)
            {
                _bannerYPos = _bannerRt.anchoredPosition.y;
                return;
            }
            float halfH = _fxRoot.rect.height * 0.5f;
            float topSafeLimit = halfH > 100f ? halfH - bannerTopSafeMargin : 560f;
            _bannerYPos = Mathf.Clamp(portalLocal.y + bannerOffsetAbovePortalY, bannerMinSkyY, Mathf.Max(bannerMinSkyY, topSafeLimit));
            _bannerRt.anchoredPosition = new Vector2(_bannerXPos, _bannerYPos);
        }

        // ------------------------------------------------------------------ Update Loop (Zero-GC)

        private void LateUpdate()
        {
            _pendingDragonSpawnedCount = 0;

            if (_comboCount <= 0
                && !_bannerVisible
                && (_bannerRt == null || !_bannerRt.gameObject.activeSelf)
                && _activeRingCount <= 0
                && _activeSparkCount <= 0
                && _activePopCount <= 0
                && _shakeAmp <= 0.0001f
                && _appliedShakeOffset == Vector3.zero)
            {
                return;
            }

            var ctrl = Services.Get<GameController>();
            if (ctrl != null && ctrl.State == GameState.Paused) return;

            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            if (dt > 0.05f) dt = 0.05f;

            UpdateComboTimer(dt, ctrl);
            UpdateBannerAnimation(dt);
            UpdateRings(dt);
            UpdateSparks(dt);
            UpdateFloatingPops(dt);
            UpdateCameraShake(dt);

            if (_particlesCanvas != null && _activeRingCount <= 0 && _activeSparkCount <= 0 && _particlesCanvas.enabled)
            {
                _particlesCanvas.enabled = false;
            }
        }

        private void UpdateComboTimer(float dt, GameController ctrl)
        {
            if (_comboCount <= 0) return;

            bool freezeTimer = (ctrl != null && ctrl.InFlightToGate > 0) || Time.unscaledTime < _inFlightGraceUntil;
            if (!freezeTimer)
            {
                _fuseRemaining -= dt;
                if (_fuseRemaining <= 0f)
                {
                    _fuseRemaining = 0f;
                    _comboCount = 0;
                    _bannerVisible = false;
                }
            }
            else if (_fuseRemaining < comboWindowSec * 0.25f)
            {
                _fuseRemaining = comboWindowSec * 0.25f;
            }
        }

        private void UpdateBannerAnimation(float dt)
        {
            if (_bannerRt == null || !_bannerRt.gameObject.activeSelf) return;

            if (!_bannerVisible)
            {
                _bannerFadeAlpha = Mathf.MoveTowards(_bannerFadeAlpha, 0f, dt * 5.5f);
                _bannerCg.alpha = _bannerFadeAlpha;
                _bannerRt.localScale = Vector3.Lerp(_bannerRt.localScale, Vector3.one * 0.85f, dt * 12f);
                if (_bannerFadeAlpha <= 0.01f)
                {
                    _bannerRt.gameObject.SetActive(false);
                    return;
                }
            }
            else
            {
                _bannerFadeAlpha = Mathf.MoveTowards(_bannerFadeAlpha, 1f, dt * 14f);
                _bannerCg.alpha = _bannerFadeAlpha;
            }

            _bannerAnimTime += dt;
            _charWaveElapsed += dt;

            float tierScaleBonus = 1f + Mathf.Min(Mathf.Max(0, _currentTier - 1), 5) * 0.055f;

            // Elastic Squash & Stretch entrance / upgrade choreography
            float sx, sy;
            if (_bannerAnimTime < 0.075f)
            {
                float p = _bannerAnimTime / 0.075f;
                float s = SmoothOutCubic(p);
                sx = Mathf.Lerp(1.26f, 1.15f, s);
                sy = Mathf.Lerp(0.74f, 1.20f, s);
            }
            else if (_bannerAnimTime < 0.22f)
            {
                float p = (_bannerAnimTime - 0.075f) / 0.145f;
                float s = SmoothInOutSine(p);
                sx = Mathf.Lerp(1.15f, 0.96f, s);
                sy = Mathf.Lerp(1.20f, 1.04f, s);
            }
            else if (_bannerAnimTime < 0.36f)
            {
                float p = (_bannerAnimTime - 0.22f) / 0.14f;
                float s = SmoothOutQuad(p);
                sx = Mathf.Lerp(0.96f, 1.0f, s);
                sy = Mathf.Lerp(1.04f, 1.0f, s);
            }
            else
            {
                float breathe = 1f + Mathf.Sin((_bannerAnimTime - 0.36f) * 5.2f) * 0.022f;
                sx = breathe;
                sy = breathe;
            }

            _bannerRt.localScale = new Vector3(sx * tierScaleBonus, sy * tierScaleBonus, 1f);

            // Settle tilt + gentle floating hover
            float tiltT = SmoothOutCubic(Mathf.Clamp01(_bannerAnimTime / 0.32f));
            float tilt = Mathf.Lerp(_bannerImpactTilt, _bannerBaseTilt, tiltT);
            _bannerRt.localRotation = Quaternion.Euler(0f, 0f, tilt);

            float floatY = Mathf.Sin(Time.unscaledTime * 3.4f) * 5.5f;
            _bannerRt.anchoredPosition = new Vector2(_bannerXPos, _bannerYPos + floatY);

            // Aura glow pulse
            if (_bannerGlowImg != null)
            {
                ref readonly var theme = ref GetTheme(_currentTier);
                float glowPulse = 0.80f + 0.20f * Mathf.Sin(Time.unscaledTime * 6.5f);
                Color gc = theme.GlowColor;
                if (theme.FullPrismatic)
                {
                    Color prism = Color.HSVToRGB(Mathf.Repeat(Time.unscaledTime * 0.55f, 1f), 0.72f, 1f);
                    gc = Color.Lerp(gc, prism, 0.55f);
                }
                gc.a = theme.GlowColor.a * glowPulse;
                _bannerGlowImg.color = gc;
            }

            // Fuse bar update + low-time urgent pulse (scale-only to avoid RectTransform layout rebuilds)
            if (_fuseFillRt != null && _fuseFillImg != null)
            {
                float norm = comboWindowSec > 0.01f ? Mathf.Clamp01(_fuseRemaining / comboWindowSec) : 0f;
                _fuseFillRt.localScale = new Vector3(norm, 1f, 1f);

                _fuseFlash = Mathf.MoveTowards(_fuseFlash, 0f, dt * 4.5f);
                ref readonly var theme = ref GetTheme(_currentTier);
                Color barCol = Color.Lerp(theme.TopColor, Color.white, _fuseFlash * 0.75f);
                if (_bannerVisible && norm < 0.28f)
                {
                    float warn = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 22f);
                    barCol = Color.Lerp(barCol, new Color(1f, 0.35f, 0.25f, 1f), warn * 0.65f);
                }
                _fuseFillImg.color = barCol;

                if (_fuseHeadGlowImg != null)
                {
                    var headCol = _fuseHeadGlowImg.color;
                    headCol.a = norm > 0.02f ? 0.9f : 0f;
                    _fuseHeadGlowImg.color = headCol;
                    if (_fuseHeadGlowRt != null)
                    {
                        float invX = norm > 0.02f ? 1f / Mathf.Max(norm, 0.08f) : 1f;
                        _fuseHeadGlowRt.localScale = new Vector3(invX, 1f, 1f);
                    }
                }
            }

            // Flush coalesced TMP ForceMeshUpdate once per frame
            if (_comboMeshDirty)
            {
                _comboMeshDirty = false;
                CacheTextBaseVertices(_comboLabel, ref _comboBaseVerts, ref _comboMeshCount, ref _comboVisibleCount, out _comboMultiplierVisibleStart);
            }
            if (_calloutMeshDirty)
            {
                _calloutMeshDirty = false;
                CacheTextBaseVertices(_calloutLabel, ref _calloutBaseVerts, ref _calloutMeshCount, ref _calloutVisibleCount, out _);
            }

            // Per-character TMP mesh animation: full rate during initial hop wave, ~30Hz once idling
            _textWaveAccumDt += dt;
            if (_charWaveElapsed >= 0.70f && _textWaveAccumDt < 0.033f)
            {
                return;
            }
            _textWaveAccumDt = 0f;

            ref readonly var activeTheme = ref GetTheme(_currentTier);
            AnimatePerCharWave(
                _comboLabel,
                _comboBaseVerts,
                _comboMeshCount,
                _comboVisibleCount,
                _comboMultiplierVisibleStart,
                _charWaveElapsed,
                charHopHeight,
                activeTheme.TopColor,
                activeTheme.BottomColor,
                activeTheme.RainbowSweep,
                activeTheme.FullPrismatic);

            Color calloutBot = Color.Lerp(activeTheme.CalloutColor, activeTheme.TopColor, 0.45f);
            AnimatePerCharWave(
                _calloutLabel,
                _calloutBaseVerts,
                _calloutMeshCount,
                _calloutVisibleCount,
                _calloutVisibleCount, // no multiplier suffix
                Mathf.Max(0f, _charWaveElapsed - 0.04f),
                charHopHeight * 0.62f,
                Color.white,
                calloutBot,
                activeTheme.RainbowSweep,
                activeTheme.FullPrismatic);
        }

        private void AnimatePerCharWave(
            TMP_Text tmp,
            Vector3[][] baseVerts,
            int cachedMeshCount,
            int visibleCount,
            int multiplierStartVisibleIdx,
            float elapsed,
            float hopHeight,
            Color topColor,
            Color bottomColor,
            bool rainbowSweep,
            bool fullPrismatic)
        {
            if (tmp == null || cachedMeshCount <= 0 || visibleCount <= 0) return;

            var textInfo = tmp.textInfo;
            int charCount = textInfo.characterCount;
            if (charCount <= 0) return;

            const float hopDuration = 0.34f;
            float timeNow = Time.unscaledTime;
            int visibleIdx = 0;

            for (int i = 0; i < charCount; i++)
            {
                ref var charInfo = ref textInfo.characterInfo[i];
                if (!charInfo.isVisible) continue;

                int matIdx = charInfo.materialReferenceIndex;
                int vIdx = charInfo.vertexIndex;
                if (matIdx < 0 || matIdx >= cachedMeshCount || matIdx >= textInfo.meshInfo.Length) { visibleIdx++; continue; }

                Vector3[] srcVerts = baseVerts[matIdx];
                Vector3[] dstVerts = textInfo.meshInfo[matIdx].vertices;
                Color32[] dstCols = textInfo.meshInfo[matIdx].colors32;
                if (srcVerts == null || dstVerts == null || dstCols == null || vIdx + 3 >= srcVerts.Length || vIdx + 3 >= dstVerts.Length)
                {
                    visibleIdx++;
                    continue;
                }

                bool isMultiplier = visibleIdx >= multiplierStartVisibleIdx;
                float charDelay = visibleIdx * charWaveStagger;
                float localT = (elapsed - charDelay) / hopDuration;

                float yOffset;
                float scale;
                float angleRad;
                float whiteFlash;

                if (localT <= 0f)
                {
                    yOffset = -8f;
                    scale = 0.85f;
                    angleRad = 0f;
                    whiteFlash = 0f;
                }
                else if (localT < 1f)
                {
                    float sinArc = Mathf.Sin(localT * Mathf.PI);
                    float boost = isMultiplier ? 1.35f : 1.0f;
                    yOffset = sinArc * hopHeight * boost;
                    scale = 1f + sinArc * (isMultiplier ? 0.36f : 0.26f);
                    float tiltDir = (visibleIdx & 1) == 0 ? 1f : -1f;
                    angleRad = tiltDir * (7.5f * Mathf.Deg2Rad) * sinArc;
                    whiteFlash = sinArc * 0.55f;
                }
                else
                {
                    float idleAmp = fullPrismatic ? 4.8f : (rainbowSweep ? 3.5f : 2.2f);
                    yOffset = Mathf.Sin(timeNow * 6.4f - visibleIdx * 0.55f) * idleAmp;
                    scale = isMultiplier ? 1f + 0.04f * Mathf.Sin(timeNow * 7.2f) : 1f;
                    angleRad = 0f;
                    whiteFlash = 0f;
                }

                Vector3 v0 = srcVerts[vIdx];
                Vector3 v1 = srcVerts[vIdx + 1];
                Vector3 v2 = srcVerts[vIdx + 2];
                Vector3 v3 = srcVerts[vIdx + 3];
                Vector3 center = (v0 + v2) * 0.5f;

                float cos = Mathf.Cos(angleRad) * scale;
                float sin = Mathf.Sin(angleRad) * scale;
                Vector3 upOffset = new Vector3(0f, yOffset, 0f);

                dstVerts[vIdx + 0] = TransformVertex(v0 - center, cos, sin) + center + upOffset;
                dstVerts[vIdx + 1] = TransformVertex(v1 - center, cos, sin) + center + upOffset;
                dstVerts[vIdx + 2] = TransformVertex(v2 - center, cos, sin) + center + upOffset;
                dstVerts[vIdx + 3] = TransformVertex(v3 - center, cos, sin) + center + upOffset;

                Color cTop = topColor;
                Color cBot = bottomColor;
                if (fullPrismatic)
                {
                    float hue = Mathf.Repeat(timeNow * 0.95f - visibleIdx * 0.085f, 1f);
                    cTop = Color.HSVToRGB(hue, 0.62f, 1f);
                    cBot = Color.HSVToRGB(Mathf.Repeat(hue + 0.08f, 1f), 0.92f, 0.92f);
                }
                else if (rainbowSweep)
                {
                    float sweep = Mathf.Clamp01(Mathf.Sin(timeNow * 5.2f - visibleIdx * 0.65f));
                    if (sweep > 0.25f)
                    {
                        float hue = Mathf.Repeat(timeNow * 0.75f - visibleIdx * 0.08f, 1f);
                        Color prism = Color.HSVToRGB(hue, 0.72f, 1f);
                        cTop = Color.Lerp(cTop, prism, sweep * 0.75f);
                        cBot = Color.Lerp(cBot, prism, sweep * 0.45f);
                    }
                }

                if (whiteFlash > 0.001f)
                {
                    cTop = Color.Lerp(cTop, Color.white, whiteFlash);
                    cBot = Color.Lerp(cBot, Color.white, whiteFlash * 0.65f);
                }

                Color32 top32 = cTop;
                Color32 bot32 = cBot;
                dstCols[vIdx + 0] = bot32; // bottom-left
                dstCols[vIdx + 1] = top32; // top-left
                dstCols[vIdx + 2] = top32; // top-right
                dstCols[vIdx + 3] = bot32; // bottom-right

                visibleIdx++;
            }

            tmp.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }

        private static Vector3 TransformVertex(Vector3 p, float cos, float sin) =>
            new(p.x * cos - p.y * sin, p.x * sin + p.y * cos, p.z);

        private void CacheTextBaseVertices(
            TMP_Text tmp,
            ref Vector3[][] buffer,
            ref int meshCount,
            ref int visibleCount,
            out int multiplierStartVisibleIdx)
        {
            multiplierStartVisibleIdx = int.MaxValue;
            if (tmp == null)
            {
                meshCount = 0;
                visibleCount = 0;
                return;
            }

            tmp.ForceMeshUpdate(false, false);
            var textInfo = tmp.textInfo;
            meshCount = textInfo.meshInfo.Length;

            if (buffer.Length < meshCount)
                Array.Resize(ref buffer, meshCount);

            for (int m = 0; m < meshCount; m++)
            {
                var src = textInfo.meshInfo[m].vertices;
                if (src == null) continue;
                if (buffer[m] == null || buffer[m].Length < src.Length)
                    buffer[m] = new Vector3[src.Length];
                Array.Copy(src, buffer[m], src.Length);
            }

            int vis = 0;
            for (int i = 0; i < textInfo.characterCount; i++)
            {
                ref var ci = ref textInfo.characterInfo[i];
                if (!ci.isVisible) continue;
                if (multiplierStartVisibleIdx == int.MaxValue && (ci.character == 'x' || ci.character == 'X'))
                {
                    multiplierStartVisibleIdx = vis;
                }
                vis++;
            }
            visibleCount = vis;
            if (multiplierStartVisibleIdx == int.MaxValue) multiplierStartVisibleIdx = vis;
        }

        // ------------------------------------------------------------------ Pooled Particles & Pops

        private void SpawnRingWave(Vector2 localPos, Color color, float startScale, float endScale, float duration, float delay)
        {
            if (_rings == null || _rings.Length == 0) return;
            ref var r = ref _rings[_ringCursor];
            _ringCursor = (_ringCursor + 1) % _rings.Length;

            if (!r.Active)
            {
                r.Active = true;
                _activeRingCount++;
            }
            r.Age = 0f;
            r.Delay = delay;
            r.Duration = Mathf.Max(0.1f, duration);
            r.StartScale = startScale;
            r.EndScale = endScale;
            r.Color = color;
            r.Rt.anchoredPosition = localPos;
            r.Rt.localScale = delay > 0f ? Vector3.zero : Vector3.one * startScale;
            color.a = delay > 0f ? 0f : color.a;
            r.Img.color = color;
            if (r.Cr != null) r.Cr.cull = delay > 0f;
            if (_particlesCanvas != null && !_particlesCanvas.enabled) _particlesCanvas.enabled = true;
        }

        private void UpdateRings(float dt)
        {
            if (_rings == null) return;
            for (int i = 0; i < _rings.Length; i++)
            {
                ref var r = ref _rings[i];
                if (!r.Active) continue;

                if (r.Delay > 0f)
                {
                    r.Delay -= dt;
                    if (r.Delay <= 0f && r.Cr != null && r.Cr.cull)
                    {
                        r.Cr.cull = false;
                    }
                    continue;
                }

                r.Age += dt;
                float u = r.Age / r.Duration;
                if (u >= 1f)
                {
                    r.Active = false;
                    _activeRingCount = Mathf.Max(0, _activeRingCount - 1);
                    r.Rt.localScale = Vector3.zero;
                    if (r.Cr != null) r.Cr.cull = true;
                    continue;
                }

                if (r.Cr != null && r.Cr.cull) r.Cr.cull = false;

                float ease = SmoothOutCubic(u);
                float sc = Mathf.Lerp(r.StartScale, r.EndScale, ease);
                r.Rt.localScale = new Vector3(sc, sc, 1f);

                Color c = r.Color;
                c.a = r.Color.a * (1f - u) * (1f - u);
                r.Img.color = c;
            }
        }

        private void SpawnSparks(Vector2 localOrigin, int count, Color baseColor, bool rainbowMix, float minSpeed, float maxSpeed)
        {
            if (_sparks == null || _sparks.Length == 0 || count <= 0) return;
            for (int n = 0; n < count; n++)
            {
                ref var s = ref _sparks[_sparkCursor];
                _sparkCursor = (_sparkCursor + 1) % _sparks.Length;

                float baseAngle = (n / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.22f, 0.22f);
                float speed = UnityEngine.Random.Range(minSpeed, maxSpeed);

                Color col = rainbowMix
                    ? Color.HSVToRGB(UnityEngine.Random.value, 0.72f, 1f)
                    : Color.Lerp(baseColor, Color.white, UnityEngine.Random.Range(0.15f, 0.65f));
                col.a = 1f;

                if (!s.Active)
                {
                    s.Active = true;
                    _activeSparkCount++;
                }
                s.Pos = localOrigin + new Vector2(UnityEngine.Random.Range(-18f, 18f), UnityEngine.Random.Range(-14f, 14f));
                s.Vel = new Vector2(Mathf.Cos(baseAngle) * speed, Mathf.Sin(baseAngle) * speed + 70f);
                s.Gravity = 420f;
                s.Drag = 2.6f;
                s.StartScale = UnityEngine.Random.Range(0.55f, 1.25f);
                s.RotSpeed = UnityEngine.Random.Range(-360f, 360f);
                s.Age = 0f;
                s.Lifetime = UnityEngine.Random.Range(0.36f, 0.62f);
                s.Color = col;

                s.Rt.anchoredPosition = s.Pos;
                s.Rt.localScale = Vector3.one * s.StartScale;
                s.Rt.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
                s.Img.color = col;
                if (s.Cr != null) s.Cr.cull = false;
            }
            if (_particlesCanvas != null && !_particlesCanvas.enabled) _particlesCanvas.enabled = true;
        }

        private void UpdateSparks(float dt)
        {
            if (_sparks == null) return;
            for (int i = 0; i < _sparks.Length; i++)
            {
                ref var s = ref _sparks[i];
                if (!s.Active) continue;

                s.Age += dt;
                float u = s.Age / s.Lifetime;
                if (u >= 1f)
                {
                    s.Active = false;
                    _activeSparkCount = Mathf.Max(0, _activeSparkCount - 1);
                    s.Rt.localScale = Vector3.zero;
                    if (s.Cr != null) s.Cr.cull = true;
                    continue;
                }

                float damp = Mathf.Exp(-s.Drag * dt);
                s.Vel.x *= damp;
                s.Vel.y = s.Vel.y * damp - s.Gravity * dt;
                s.Pos += s.Vel * dt;

                s.Rt.anchoredPosition = s.Pos;
                s.Rt.Rotate(0f, 0f, s.RotSpeed * dt);

                float scaleT = u < 0.2f ? Mathf.Lerp(0.4f, 1.1f, u / 0.2f) : Mathf.Lerp(1.1f, 0f, (u - 0.2f) / 0.8f);
                float sc = s.StartScale * scaleT;
                s.Rt.localScale = new Vector3(sc, sc, 1f);

                Color c = s.Color;
                c.a = 1f - u * u;
                s.Img.color = c;
            }
        }

        private void SpawnFloatingPop(Vector2 localPos, string text, Color color)
        {
            if (_floatingPops == null || _floatingPops.Length == 0) return;
            ref var p = ref _floatingPops[_popCursor];
            _popCursor = (_popCursor + 1) % _floatingPops.Length;

            if (!p.Active)
            {
                p.Active = true;
                _activePopCount++;
            }
            p.StartPos = localPos;
            p.Drift = new Vector2(UnityEngine.Random.Range(-42f, 42f), UnityEngine.Random.Range(95f, 145f));
            p.JumpHeight = 46f;
            p.Age = 0f;
            p.Lifetime = 0.68f;
            p.Color = color;

            p.Label.text = text;
            p.Label.color = color;
            p.Rt.anchoredPosition = localPos;
            p.Rt.localScale = Vector3.one * 0.4f;
            p.Rt.gameObject.SetActive(true);
        }

        private void UpdateFloatingPops(float dt)
        {
            if (_floatingPops == null) return;
            for (int i = 0; i < _floatingPops.Length; i++)
            {
                ref var p = ref _floatingPops[i];
                if (!p.Active) continue;

                p.Age += dt;
                float u = p.Age / p.Lifetime;
                if (u >= 1f)
                {
                    p.Active = false;
                    _activePopCount = Mathf.Max(0, _activePopCount - 1);
                    p.Rt.gameObject.SetActive(false);
                    continue;
                }

                float ease = SmoothOutCubic(u);
                float arc = Mathf.Sin(u * Mathf.PI) * p.JumpHeight;
                p.Rt.anchoredPosition = p.StartPos + p.Drift * ease + new Vector2(0f, arc);

                float sc = u < 0.18f
                    ? Mathf.Lerp(0.4f, 1.24f, SmoothOutCubic(u / 0.18f))
                    : (u < 0.40f ? Mathf.Lerp(1.24f, 1.0f, (u - 0.18f) / 0.22f) : 1.0f);
                p.Rt.localScale = new Vector3(sc, sc, 1f);

                Color c = p.Color;
                c.a = u < 0.55f ? 1f : Mathf.Clamp01(1f - (u - 0.55f) / 0.45f);
                p.Label.color = c;
            }
        }

        // ------------------------------------------------------------------ Camera Micro-Shake (Zero Drift)

        private void TriggerCameraShake(float amplitude, float duration)
        {
            var ctrl = Services.Get<GameController>();
            Camera cam = ctrl != null && ctrl.WorldCamera != null ? ctrl.WorldCamera : Camera.main;
            if (cam == null) return;

            if (_shakeCam != cam)
            {
                RestoreCameraShake();
                _shakeCam = cam;
            }

            _shakeAmp = Mathf.Max(_shakeAmp, amplitude);
            _shakeTime = 0f;
            _shakeDuration = Mathf.Max(_shakeDuration, duration);
            _shakeSeed = UnityEngine.Random.Range(0f, 100f);
        }

        private void UpdateCameraShake(float dt)
        {
            if (_shakeCam == null) return;

            // Remove previous frame's shake offset before computing the new one (zero-drift guarantee)
            if (_appliedShakeOffset != Vector3.zero)
            {
                _shakeCam.transform.position -= _appliedShakeOffset;
                _appliedShakeOffset = Vector3.zero;
            }

            if (_shakeAmp <= 0.0001f || _shakeTime >= _shakeDuration)
            {
                _shakeAmp = 0f;
                return;
            }

            _shakeTime += dt;
            float decay = Mathf.Exp(-8.5f * (_shakeTime / Mathf.Max(0.05f, _shakeDuration)));
            float curAmp = _shakeAmp * decay;
            if (curAmp <= 0.0005f)
            {
                _shakeAmp = 0f;
                return;
            }

            float phase = _shakeTime * 58f + _shakeSeed;
            float ox = Mathf.Sin(phase) * curAmp;
            float oy = Mathf.Cos(phase * 1.37f) * curAmp * 0.85f;
            _appliedShakeOffset = new Vector3(ox, oy, 0f);
            _shakeCam.transform.position += _appliedShakeOffset;
        }

        private void RestoreCameraShake()
        {
            if (_shakeCam != null && _appliedShakeOffset != Vector3.zero)
            {
                _shakeCam.transform.position -= _appliedShakeOffset;
            }
            _appliedShakeOffset = Vector3.zero;
            _shakeAmp = 0f;
            _shakeTime = 0f;
        }

        // ------------------------------------------------------------------ Helpers

        private void ResetAllImmediate()
        {
            RestoreCameraShake();
            _comboCount = 0;
            _currentTier = 0;
            _fuseRemaining = 0f;
            _inFlightGraceUntil = 0f;
            _pendingDragonSpawnedCount = 0;
            _bannerVisible = false;
            _bannerFadeAlpha = 0f;
            _isFeverActive = false;
            _lastCalloutText = null;
            _comboMeshDirty = false;
            _calloutMeshDirty = false;
            _textWaveAccumDt = 0f;
            _activeRingCount = 0;
            _activeSparkCount = 0;
            _activePopCount = 0;

            if (_bannerRt != null)
            {
                _bannerRt.gameObject.SetActive(false);
                if (_bannerCg != null) _bannerCg.alpha = 0f;
            }
            if (_rings != null)
            {
                for (int i = 0; i < _rings.Length; i++)
                {
                    _rings[i].Active = false;
                    if (_rings[i].Rt != null) _rings[i].Rt.localScale = Vector3.zero;
                    if (_rings[i].Cr != null) _rings[i].Cr.cull = true;
                }
            }
            if (_sparks != null)
            {
                for (int i = 0; i < _sparks.Length; i++)
                {
                    _sparks[i].Active = false;
                    if (_sparks[i].Rt != null) _sparks[i].Rt.localScale = Vector3.zero;
                    if (_sparks[i].Cr != null) _sparks[i].Cr.cull = true;
                }
            }
            if (_particlesCanvas != null) _particlesCanvas.enabled = false;
            if (_floatingPops != null)
            {
                for (int i = 0; i < _floatingPops.Length; i++)
                {
                    _floatingPops[i].Active = false;
                    if (_floatingPops[i].Rt != null) _floatingPops[i].Rt.gameObject.SetActive(false);
                }
            }
        }

        private string GetCachedComboText(int combo)
        {
            if (combo >= 0 && combo < _cachedComboTexts.Length) return _cachedComboTexts[combo];
            return $"COMBO <size=132%>x{combo}</size>";
        }

        private string GetCachedPlusText(int val)
        {
            if (val >= 0 && val < _cachedPlusTexts.Length) return _cachedPlusTexts[val];
            return $"+{val}";
        }

        private string GetCachedChainPopText(int combo)
        {
            if (combo >= 0 && combo < _cachedChainPopTexts.Length) return _cachedChainPopTexts[combo];
            return $"x{combo}!";
        }

        private Vector3 ResolvePortalWorldPos()
        {
            var ctrl = Services.Get<GameController>();
            if (ctrl != null && ctrl.Gate != null) return ctrl.Gate.PortalPosition;
            if (ctrl != null && ctrl.Ctx?.Layout != null) return ctrl.Ctx.Layout.gatePortal;
            return new Vector3(0f, 1.3f, 0f);
        }

        private Vector2 WorldToLayerLocal(Vector3 worldPos)
        {
            var ctrl = Services.Get<GameController>();
            Camera worldCam = ctrl != null && ctrl.WorldCamera != null ? ctrl.WorldCamera : Camera.main;
            if (worldCam == null || _fxRoot == null) return Vector2.zero;

            // Exclude active shake offset when projecting world portal to stationary HUD canvas
            Vector3 unshakenWorld = worldPos;
            if (_shakeCam == worldCam && _appliedShakeOffset != Vector3.zero)
            {
                unshakenWorld -= _appliedShakeOffset;
            }

            Vector2 screenPt = worldCam.WorldToScreenPoint(unshakenWorld);
            Camera uiCam = (_parentCanvas != null && _parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? (_parentCanvas.worldCamera != null ? _parentCanvas.worldCamera : worldCam)
                : null;

            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_fxRoot, screenPt, uiCam, out Vector2 localPt)
                ? localPt
                : Vector2.zero;
        }

        private static Color ResolveFishColor(KoiColor color, bool isRainbow)
        {
            if (isRainbow) return new Color(1f, 0.88f, 0.35f, 1f);
            var palette = GameServices.Config?.palette;
            if (palette == null) return new Color(1f, 0.78f, 0.25f, 1f);
            Color c = palette.Get(color.a);
            return Color.Lerp(c, Color.white, 0.18f);
        }

        private static float SmoothOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        private static float SmoothOutQuad(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            return 1f - u * u;
        }

        private static float SmoothInOutSine(float t)
        {
            t = Mathf.Clamp01(t);
            return -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;
        }

        // ------------------------------------------------------------------ Procedural Texture Generators

        private static Sprite CreateRingSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Proc_ComboRing",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };

            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) * invHalf;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * invHalf;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Crisp luminous ring band around r = 0.80 with soft inner trail
                    float outerEdge = 1f - Mathf.SmoothStep(0.86f, 0.98f, r);
                    float innerEdge = Mathf.SmoothStep(0.56f, 0.82f, r);
                    float a = outerEdge * innerEdge;
                    byte ab = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, ab);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static Sprite CreateGlowSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Proc_ComboGlow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };

            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) * invHalf;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * invHalf;
                    float r = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    float falloff = 1f - r;
                    float a = falloff * falloff * (1f - 0.35f * r);
                    byte ab = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, ab);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static Sprite CreateStarSparkSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Proc_ComboStarSpark",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };

            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float ay = Mathf.Abs((y - half) * invHalf);
                for (int x = 0; x < size; x++)
                {
                    float ax = Mathf.Abs((x - half) * invHalf);
                    // 4-point star + bright core
                    float starDist = Mathf.Pow(ax, 0.58f) + Mathf.Pow(ay, 0.58f);
                    float star = 1f - Mathf.SmoothStep(0.35f, 1.0f, starDist);
                    float core = 1f - Mathf.SmoothStep(0.0f, 0.42f, Mathf.Sqrt(ax * ax + ay * ay));
                    float a = Mathf.Clamp01(Mathf.Max(star, core));
                    byte ab = (byte)Mathf.RoundToInt(a * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, ab);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static Sprite CreatePillSprite(int width, int height)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Proc_ComboPill",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };

            float radius = (height - 2) * 0.5f;
            var pixels = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                float py = y - (height - 1) * 0.5f;
                for (int x = 0; x < width; x++)
                {
                    float px = x - (width - 1) * 0.5f;
                    float dx = Mathf.Max(0f, Mathf.Abs(px) - ((width - 2) * 0.5f - radius));
                    float dist = Mathf.Sqrt(dx * dx + py * py);
                    float a = 1f - Mathf.SmoothStep(radius - 1.2f, radius, dist);
                    byte ab = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                    pixels[y * width + x] = new Color32(255, 255, 255, ab);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            float border = radius + 1f;
            var sp = Sprite.Create(
                tex,
                new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, 0f, border, 0f));
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        // ------------------------------------------------------------------ Inspector / Scene Management Helpers

        [ContextMenu("Rebuild / Bind Scene UI Rig")]
        public void RebuildAndBindSceneRig()
        {
            EnsureDefaultTierThemes();
            EnsureSceneHierarchy(hideBanner: _bannerRt == null || !_bannerRt.gameObject.activeSelf);
            ApplyFontsAndMaterials();
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorUtility.SetDirty(this);
                if (_bannerRt != null) UnityEditor.EditorUtility.SetDirty(_bannerRt);
            }
#endif
        }

        [ContextMenu("Reset Default Tier Themes")]
        public void ResetDefaultTierThemes()
        {
            tierThemes = new TierTheme[DefaultThemes.Length];
            Array.Copy(DefaultThemes, tierThemes, DefaultThemes.Length);
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

        [ContextMenu("Preview Tier 1 (x2 GOOD) In Scene")]
        public void PreviewTier1InScene() => PreviewTierInScene(2);

        [ContextMenu("Preview Tier 3 (x4 AMAZING) In Scene")]
        public void PreviewTier3InScene() => PreviewTierInScene(4);

        [ContextMenu("Preview Tier 6 (x8 LEGEND) In Scene")]
        public void PreviewTier6InScene() => PreviewTierInScene(8);

        [ContextMenu("Hide Scene Preview")]
        public void HideScenePreview()
        {
            EnsureSceneHierarchy(hideBanner: true);
            if (_bannerRt != null) _bannerRt.gameObject.SetActive(false);
            if (_bannerCg != null) _bannerCg.alpha = 0f;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                UnityEditor.EditorUtility.SetDirty(this);
                if (_bannerRt != null) UnityEditor.EditorUtility.SetDirty(_bannerRt.gameObject);
            }
#endif
        }

        private void PreviewTierInScene(int comboCount)
        {
            EnsureDefaultTierThemes();
            EnsureSceneHierarchy(hideBanner: false);
            ApplyFontsAndMaterials();

            int tier = ResolveTier(comboCount);
            ref readonly var theme = ref GetTheme(tier);

            if (_bannerRt != null)
            {
                _bannerRt.gameObject.SetActive(true);
                _bannerRt.localScale = Vector3.one;
                _bannerRt.localRotation = Quaternion.identity;
            }
            if (_bannerCg != null) _bannerCg.alpha = 1f;
            if (_bannerGlowImg != null)
            {
                _bannerGlowImg.color = theme.GlowColor;
                _bannerGlowImg.enabled = _bannerGlowImg.sprite != null;
            }
            if (_fuseFillRt != null)
            {
                _fuseFillRt.anchorMax = Vector2.one;
                _fuseFillRt.localScale = new Vector3(0.85f, 1f, 1f);
            }
            if (_fuseFillImg != null) _fuseFillImg.color = theme.TopColor;
            if (_fuseHeadGlowImg != null) _fuseHeadGlowImg.enabled = _fuseHeadGlowImg.sprite != null;

            if (_comboLabel != null)
            {
                _comboLabel.text = $"COMBO <size=132%>x{comboCount}</size>";
                _comboLabel.enableVertexGradient = true;
                _comboLabel.colorGradient = new VertexGradient(theme.TopColor, theme.TopColor, theme.BottomColor, theme.BottomColor);
                _comboLabel.color = Color.white;
            }
            if (_calloutLabel != null)
            {
                _calloutLabel.text = string.IsNullOrEmpty(theme.FallbackVi) ? theme.FallbackEn : theme.FallbackVi;
                _calloutLabel.enableVertexGradient = false;
                _calloutLabel.color = theme.CalloutColor;
            }

#if UNITY_EDITOR
            if (!Application.isPlaying && _bannerRt != null)
            {
                UnityEditor.EditorUtility.SetDirty(_bannerRt.gameObject);
                UnityEditor.EditorUtility.SetDirty(this);
            }
#endif
        }
    }
}
