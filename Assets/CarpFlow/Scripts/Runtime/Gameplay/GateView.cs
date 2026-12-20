using System.Collections.Generic;
using CarpFlow.Core;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Serialization;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Cloud Gate visuals: 3D animated guardian dragon / 2D sprite fallback + "koi becomes dragon" ascension effect.
    /// Uses a 64-segment Serpentine Spine Ribbon Mesh so the Dragon's body fluidly uncoils from the portal,
    /// bends organically around a 360-degree coiling loop, and slithers skyward off-screen.
    /// </summary>
    public class GateView : MonoBehaviour
    {
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int MainTexTexelSizeId = Shader.PropertyToID("_MainTex_TexelSize");
        private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
        private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int RainbowId = Shader.PropertyToID("_Rainbow");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private static readonly int PathBendId = Shader.PropertyToID("_PathBend");
        private static readonly int AscendGlowId = Shader.PropertyToID("_AscendGlow");

        private const int SpineSegments = 36;
        private const int SpineStations = SpineSegments + 1;
        private const int SamplesPerSplineSeg = 16;
        private const float PulseThrottleSec = 0.10f;

        [Header("2D Visuals")]
        [SerializeField] private SpriteRenderer gate;
        [SerializeField] private SpriteRenderer guardianDragon;
        [SerializeField] private Transform portal;
        [SerializeField] private int maxConcurrentDragons = 3;
        [SerializeField] private bool drawDebugSpline;

        [Header("Dragon Visuals & Prefab")]
        [SerializeField] private GameObject guardianDragon3D;
        [FormerlySerializedAs("ascendingDragon3DPrefab")]
        [SerializeField] private GameObject ascendingDragonPrefab;
        [Tooltip("Cấu hình chi tiết chuyển động Hóa Rồng (mặc định tự lấy từ Dragon.prefab nếu để trống).")]
        [SerializeField] private DragonAscensionConfig dragonConfig;

        [Header("Dragon Flight Settings (Fallback khi không có DragonAscensionConfig)")]
        [Tooltip("Thời gian rồng bay lượn lên trời.")]
        [SerializeField] private float ascensionDuration = 2.45f;
        [Tooltip("Biên độ uốn lượn ngang của đường bay.")]
        [SerializeField] private float swayAmplitude = 1.80f;

        private KoiPalette _palette;
        private Sprite _dragonSprite;
        private Texture2D _cachedDragonTex;
        private Material _cachedDragonMat;
        private int _active;
        private int _lastPatternIndex = -1;
        private bool _hasBaseColors;
        private float _lastPulseTime = -10f;
        private Color _gateBaseColor = Color.white;
        private Color _guardianBaseColor = Color.white;

        private enum AscensionPattern
        {
            HaloCoil360 = 0,        // Kiểu 1: Lượn vòng tròn 360 độ ôm quanh cổng Vũ Môn rồi vút chữ S lên trời
            FigureEightInfinity = 1,// Kiểu 2: Lượn vòng số 8 (vô cực) đan chéo qua tâm cổng mây rồi bay thẳng lên đỉnh
            CorkscrewSkyBlitz = 2,  // Kiểu 3: Xoắn ốc liên hoàn chữ S bứt tốc mạnh mẽ vút thẳng lên tầng mây
            LowPondSwoopAscent = 3, // Kiểu 4: Vọt qua mái cổng rồi lượn cung rộng sà xuống mặt hồ lấy đà vút cao
        }

        private sealed class RibbonDragonInstance
        {
            public GameObject Root;
            public MeshFilter MeshFilter;
            public MeshRenderer MeshRenderer;
            public Mesh Mesh;
            public MaterialPropertyBlock Mpb;
            public Vector3[] Vertices;
            public Vector2[] Uvs;
            public Color32[] Colors;
            public Vector3[] SpineWorldPts;
            public Vector3[] SmoothSpineTans;
            public float[] SpineAngles;
            public float[] SpineAngleScratch;
            public Vector3[] SplineSamplePts;
            public Vector3[] SplineSampleTans;
            public float[] SplineArcLengths;
            public float[] SplineCurvatures;
            public AscensionPattern Pattern;
            public float WaveFreq;
            public float WaveSpeed;
            public float WaveAmpMul;
            public float CoilAnchorArcLength;
            public float LastT;
            public float AccumulatedWaveTime;
            public float LastFlash = -1f;
        }

        private readonly Queue<RibbonDragonInstance> _dragonPool = new();

        public Vector3 PortalPosition => portal != null ? portal.position : transform.position;

        private DragonAscensionConfig GetActiveDragonConfig()
        {
            if (dragonConfig != null) return dragonConfig;
            if (ascendingDragonPrefab != null && ascendingDragonPrefab.TryGetComponent<DragonAscensionConfig>(out var cfg))
            {
                dragonConfig = cfg;
                return cfg;
            }
            return null;
        }

        public void Init(KoiPalette palette, Sprite dragonSprite)
        {
            _palette = palette;
            _dragonSprite = dragonSprite;
            CacheBaseColors();

            // 2D sprite floating animation
            if (guardianDragon != null && guardianDragon.gameObject.scene.IsValid() &&
                (guardianDragon3D == null || !guardianDragon3D.activeSelf))
            {
                var t = guardianDragon.transform;
                t.DOKill();
                t.DOLocalMoveY(t.localPosition.y + 0.18f, 1.8f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
                t.DOLocalRotate(new Vector3(0, 0, 3f), 2.4f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
            }

            // 3D Dragon floating animation / idle
            if (guardianDragon3D != null && guardianDragon3D.scene.IsValid())
            {
                var t3 = guardianDragon3D.transform;
                t3.DOKill();
                t3.DOLocalMoveY(t3.localPosition.y + 0.15f, 2.0f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo);
            }

            // Prewarm serpentine dragon ribbon pool to avoid Instantiate hitch on first combo
            int prewarmTarget = Mathf.Clamp(maxConcurrentDragons, 1, 3);
            while (_dragonPool.Count < prewarmTarget)
            {
                var inst = CreateRibbonDragonInstance();
                if (inst == null || inst.Root == null) break;
                inst.Root.SetActive(false);
                _dragonPool.Enqueue(inst);
            }
        }

        private void CacheBaseColors()
        {
            if (_hasBaseColors) return;
            _hasBaseColors = true;
            if (gate != null) _gateBaseColor = gate.color;
            if (guardianDragon != null) _guardianBaseColor = guardianDragon.color;
        }

        public void PulsePortal(int comboCount = 1)
        {
            float now = Time.unscaledTime;
            if (now - _lastPulseTime < PulseThrottleSec) return;
            _lastPulseTime = now;

            CacheBaseColors();
            float amp = Mathf.Min(0.055f + Mathf.Max(0, comboCount - 1) * 0.012f, 0.13f);

            if (gate != null)
            {
                gate.transform.DOKill(true);
                gate.transform.DOPunchScale(Vector3.one * amp, 0.28f, 6);

                if (comboCount >= 3)
                {
                    float flashStrength = Mathf.Clamp01(0.25f + (comboCount - 3) * 0.12f);
                    Color flashColor = Color.Lerp(_gateBaseColor, new Color(1f, 0.97f, 0.78f, _gateBaseColor.a), flashStrength);
                    DOTween.Kill(gate);
                    gate.color = flashColor;
                    gate.DOColor(_gateBaseColor, 0.28f).SetEase(Ease.OutQuad).SetTarget(gate);
                }
            }

            if (comboCount >= 3)
            {
                if (guardianDragon != null && guardianDragon.gameObject.scene.IsValid())
                {
                    DOTween.Kill(guardianDragon);
                    float gFlash = Mathf.Clamp01(0.30f + (comboCount - 3) * 0.12f);
                    guardianDragon.color = Color.Lerp(_guardianBaseColor, new Color(1f, 0.95f, 0.65f, _guardianBaseColor.a), gFlash);
                    guardianDragon.DOColor(_guardianBaseColor, 0.30f).SetEase(Ease.OutQuad).SetTarget(guardianDragon);
                }
                if (guardianDragon3D != null && guardianDragon3D.scene.IsValid())
                {
                    DOTween.Kill("GateGuardianPulse", true);
                    guardianDragon3D.transform.DOPunchScale(Vector3.one * (amp * 0.75f), 0.28f, 5)
                        .SetId("GateGuardianPulse");
                }
            }
        }

        public void PlayAscension(KoiColor color, bool isRainbow = false, Vector3 entryDir = default)
        {
            PulsePortal();
            Vfx.Spawn(VfxId.GateBurst, PortalPosition, 0.85f);
            if (_active >= maxConcurrentDragons) return;
            _active++;

            SpawnAscension(color, isRainbow, entryDir);
        }

        private void SpawnAscension(KoiColor color, bool isRainbow, Vector3 entryDir)
        {
            RibbonDragonInstance inst = GetOrCreateRibbonDragon();
            if (inst == null || inst.Root == null)
            {
                _active--;
                return;
            }

            GameObject go = inst.Root;
            go.SetActive(true);
            go.transform.DOKill();

            Vector3 p0 = PortalPosition + new Vector3(0f, 0f, -0.2f);
            go.transform.position = p0;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            // 1. Áp dụng bảng màu KoiTint / DragonTint cho MeshRenderer của dải rồng uốn lượn
            var mpb = inst.Mpb ??= new MaterialPropertyBlock();
            ApplyRibbonDragonColor(inst, mpb, color, isRainbow);

            // 2. Chọn kiểu bay hóa rồng đa dạng dựa theo cấu hình trên Dragon.prefab (DragonAscensionConfig)
            DragonAscensionConfig cfg = GetActiveDragonConfig();
            AscensionPattern pattern = PickNextAscensionPattern(cfg);
            inst.Pattern = pattern;
            inst.LastT = 0f;
            inst.AccumulatedWaveTime = 0f;
            inst.LastFlash = 0.75f;

            float side;
            Vector3 initDir;
            if (entryDir.sqrMagnitude > 0.001f)
            {
                side = entryDir.x >= 0f ? 1f : -1f;
                initDir = new Vector3(entryDir.x, Mathf.Max(0.55f, entryDir.y), 0f).normalized;
            }
            else
            {
                side = Random.value < 0.5f ? -1f : 1f;
                initDir = new Vector3(side * 0.55f, 0.83f, 0f).normalized;
            }

            float baseLoopR = cfg != null ? cfg.coilLoopRadius : swayAmplitude;
            float loopR = Mathf.Clamp(baseLoopR, 0.8f, 3.5f);
            float skyH = cfg != null ? cfg.skyTargetHeight : 20.5f;
            float baseWaveFreq = cfg != null ? cfg.waveFrequency : 1.45f;
            float baseWaveSpeed = cfg != null ? cfg.waveSpeed : 14.0f;
            float baseWaveAmp = cfg != null ? cfg.waveAmplitudeMultiplier : 1.0f;

            System.Span<Vector3> waypoints = stackalloc Vector3[12];
            waypoints[0] = p0 - initDir * 4.8f; // Điểm neo trước cổng 1
            waypoints[1] = p0 - initDir * 2.4f; // Điểm neo trong cổng (s < 0)
            waypoints[2] = p0;                  // Tâm cổng Vũ Môn (s = 0)

            // Cấu trúc quỹ đạo:
            // - waypoints[2]..waypoints[7]: Giai đoạn 1 & 2 (Cuộn quanh cổng Vũ Môn -> Chậm dần -> Gần dừng hẳn tại waypoints[7] với đầu ngóc thẳng lên trời).
            // - waypoints[7]..waypoints[11]: Giai đoạn 3 (Phóng 1 mạch vút thẳng lên trời).
            float durationMul = 1.0f;
            switch (pattern)
            {
                case AscensionPattern.HaloCoil360:
                    // Kiểu 1: Cuộn vòng tròn rộng 360 độ ôm quanh cổng Vũ Môn -> dừng nhẹ ngóc đầu -> phóng 1 mạch lên trời
                    inst.WaveFreq = baseWaveFreq;
                    inst.WaveSpeed = baseWaveSpeed;
                    inst.WaveAmpMul = baseWaveAmp;
                    durationMul = 1.0f;
                    waypoints[3]  = p0 + new Vector3(side * loopR * 1.15f, 1.45f, 0f);
                    waypoints[4]  = p0 + new Vector3(0f, 3.10f, 0f);
                    waypoints[5]  = p0 + new Vector3(-side * loopR * 1.15f, 1.45f, 0f);
                    waypoints[6]  = p0 + new Vector3(0f, -0.15f, 0f);
                    waypoints[7]  = p0 + new Vector3(side * loopR * 0.95f, 1.85f, 0f);
                    waypoints[8]  = p0 + new Vector3(side * loopR * 0.65f, skyH * 0.36f, 0f);
                    waypoints[9]  = p0 + new Vector3(side * loopR * 0.25f, skyH * 0.68f, 0f);
                    waypoints[10] = p0 + new Vector3(0f, skyH, 0f);
                    waypoints[11] = p0 + new Vector3(0f, skyH + 5.0f, 0f);
                    break;

                case AscensionPattern.FigureEightInfinity:
                    // Kiểu 2: Lượn vòng chữ S rộng qua đỉnh cổng Vũ Môn (không gập góc) -> dừng nhẹ ngóc đầu -> phóng 1 mạch lên trời
                    inst.WaveFreq = baseWaveFreq * 1.10f;
                    inst.WaveSpeed = baseWaveSpeed * 1.08f;
                    inst.WaveAmpMul = baseWaveAmp * 1.05f;
                    durationMul = 1.05f;
                    waypoints[3]  = p0 + new Vector3(side * loopR * 1.10f, 1.40f, 0f);
                    waypoints[4]  = p0 + new Vector3(side * loopR * 0.45f, 2.75f, 0f);
                    waypoints[5]  = p0 + new Vector3(-side * loopR * 0.85f, 3.15f, 0f);
                    waypoints[6]  = p0 + new Vector3(-side * loopR * 1.25f, 4.35f, 0f);
                    waypoints[7]  = p0 + new Vector3(-side * loopR * 0.45f, 5.65f, 0f);
                    waypoints[8]  = p0 + new Vector3(side * loopR * 0.25f, skyH * 0.44f, 0f);
                    waypoints[9]  = p0 + new Vector3(0f, skyH * 0.72f, 0f);
                    waypoints[10] = p0 + new Vector3(0f, skyH, 0f);
                    waypoints[11] = p0 + new Vector3(0f, skyH + 5.0f, 0f);
                    break;

                case AscensionPattern.CorkscrewSkyBlitz:
                    // Kiểu 3: Uốn xoắn ốc chữ S đi lên liên tục (Y tăng đều, không gập ngược) -> dừng nhẹ -> phóng vút lên trời
                    inst.WaveFreq = baseWaveFreq * 1.18f;
                    inst.WaveSpeed = baseWaveSpeed * 1.18f;
                    inst.WaveAmpMul = baseWaveAmp * 1.10f;
                    durationMul = 0.95f;
                    waypoints[3]  = p0 + new Vector3(side * loopR * 1.00f, 1.35f, 0f);
                    waypoints[4]  = p0 + new Vector3(side * loopR * 0.15f, 2.65f, 0f);
                    waypoints[5]  = p0 + new Vector3(-side * loopR * 0.90f, 3.85f, 0f);
                    waypoints[6]  = p0 + new Vector3(-side * loopR * 0.25f, 5.10f, 0f);
                    waypoints[7]  = p0 + new Vector3(side * loopR * 0.35f, 6.35f, 0f);
                    waypoints[8]  = p0 + new Vector3(-side * loopR * 0.45f, skyH * 0.48f, 0f);
                    waypoints[9]  = p0 + new Vector3(side * loopR * 0.32f, skyH * 0.74f, 0f);
                    waypoints[10] = p0 + new Vector3(0f, skyH, 0f);
                    waypoints[11] = p0 + new Vector3(0f, skyH + 5.0f, 0f);
                    break;

                case AscensionPattern.LowPondSwoopAscent:
                default:
                    // Kiểu 4: Vọt qua mái cổng, lượn cung tròn rộng sà xuống mặt hồ -> dừng nhẹ ngóc đầu -> phóng 1 mạch lên trời
                    inst.WaveFreq = baseWaveFreq * 1.05f;
                    inst.WaveSpeed = baseWaveSpeed * 1.05f;
                    inst.WaveAmpMul = baseWaveAmp * 1.04f;
                    durationMul = 1.05f;
                    waypoints[3]  = p0 + new Vector3(side * loopR * 0.95f, 1.75f, 0f);
                    waypoints[4]  = p0 + new Vector3(-side * loopR * 0.45f, 2.35f, 0f);
                    waypoints[5]  = p0 + new Vector3(-side * loopR * 1.30f, 0.55f, 0f);
                    waypoints[6]  = p0 + new Vector3(-side * loopR * 0.05f, -0.75f, 0f);
                    waypoints[7]  = p0 + new Vector3(side * loopR * 1.05f, 1.15f, 0f);
                    waypoints[8]  = p0 + new Vector3(side * loopR * 0.72f, skyH * 0.36f, 0f);
                    waypoints[9]  = p0 + new Vector3(side * loopR * 0.25f, skyH * 0.68f, 0f);
                    waypoints[10] = p0 + new Vector3(0f, skyH, 0f);
                    waypoints[11] = p0 + new Vector3(0f, skyH + 5.0f, 0f);
                    break;
            }

            BuildArcLengthSpline(inst, waypoints, out float maxArcLength);

#if UNITY_EDITOR
            if (drawDebugSpline)
            {
                for (int i = 1; i < inst.SplineSamplePts.Length; i++)
                {
                    Debug.DrawLine(inst.SplineSamplePts[i - 1], inst.SplineSamplePts[i], Color.cyan, 2.5f);
                }
            }
#endif

            float baseDur = cfg != null ? cfg.totalDuration : ascensionDuration;
            float duration = Mathf.Max(1.0f, baseDur * durationMul);
            float waveSeed = Random.value * 3.14f;

            // Cập nhật hình dáng dải lưới đốt sống ở frame đầu tiên (t = 0)
            UpdateRibbonMesh(inst, mpb, 0f, duration, maxArcLength, waveSeed);

            DOVirtual.Float(0f, 1f, duration, t =>
            {
                if (inst == null || inst.Root == null) return;
                UpdateRibbonMesh(inst, mpb, t, duration, maxArcLength, waveSeed);
            })
            .SetEase(Ease.Linear)
            .SetTarget(go)
            .OnComplete(() =>
            {
                _active--;
                if (inst != null && inst.Root != null)
                {
                    inst.Root.SetActive(false);
                    _dragonPool.Enqueue(inst);
                }
            });

            EventBus<DragonAscensionSpawnedEvent>.Raise(new DragonAscensionSpawnedEvent
            {
                color = color,
                isRainbow = isRainbow,
            });
        }

        private RibbonDragonInstance GetOrCreateRibbonDragon()
        {
            while (_dragonPool.Count > 0)
            {
                var pooled = _dragonPool.Dequeue();
                if (pooled != null && pooled.Root != null)
                    return pooled;
            }
            return CreateRibbonDragonInstance();
        }

        private RibbonDragonInstance CreateRibbonDragonInstance()
        {

            // Trích xuất Material (DragonTint) và Texture (Dragon.png) ưu tiên từ ascendingDragonPrefab trước
            GameObject go;
            if (ascendingDragonPrefab != null)
            {
                go = Instantiate(ascendingDragonPrefab, transform);
                var anims = go.GetComponentsInChildren<Animator>(true);
                for (int i = 0; i < anims.Length; i++)
                {
                    if (anims[i] != null) anims[i].enabled = false;
                }
                var srs = go.GetComponentsInChildren<SpriteRenderer>(true);
                for (int i = 0; i < srs.Length; i++)
                {
                    var sr = srs[i];
                    if (sr == null) continue;
                    if (sr.sharedMaterial != null)
                        _cachedDragonMat = sr.sharedMaterial;
                    if (sr.sprite != null)
                        _cachedDragonTex = sr.sprite.texture;
                    sr.enabled = false;
                }
                if (go.TryGetComponent<TrailRenderer>(out var oldTrail))
                {
                    Destroy(oldTrail);
                }
            }
            else if (_dragonSprite != null)
            {
                go = new GameObject("AscendingDragonRibbon");
                go.transform.SetParent(transform, false);
            }
            else
            {
                return null;
            }

            if (_cachedDragonTex == null && _dragonSprite != null)
                _cachedDragonTex = _dragonSprite.texture;

            var mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = go.AddComponent<MeshFilter>();
            var mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = go.AddComponent<MeshRenderer>();

            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sortingOrder = SortOrder.FlyingFish;
            if (gate != null) mr.sortingLayerID = gate.sortingLayerID;
            if (_cachedDragonMat != null) mr.sharedMaterial = _cachedDragonMat;

            var mesh = new Mesh { name = "SerpentineDragonRibbon64" };
            mesh.MarkDynamic();

            int vertCount = SpineStations * 2;
            var verts = new Vector3[vertCount];
            var uvs = new Vector2[vertCount];
            var colors = new Color32[vertCount];
            var tris = new int[SpineSegments * 6];

            for (int i = 0; i < SpineStations; i++)
            {
                float u = i / (float)SpineSegments;
                float uTex = Mathf.Lerp(0.06f, 0.93f, u);
                uvs[2 * i]     = new Vector2(uTex, 0.25f);
                uvs[2 * i + 1] = new Vector2(uTex, 0.75f);
                colors[2 * i]     = new Color32(255, 255, 255, 255);
                colors[2 * i + 1] = new Color32(255, 255, 255, 255);
            }

            for (int i = 0; i < SpineSegments; i++)
            {
                int v0 = 2 * i;
                int v1 = v0 + 1;
                int v2 = v0 + 2;
                int v3 = v0 + 3;
                int ti = i * 6;
                tris[ti + 0] = v0;
                tris[ti + 1] = v1;
                tris[ti + 2] = v2;
                tris[ti + 3] = v2;
                tris[ti + 4] = v1;
                tris[ti + 5] = v3;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors32 = colors;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(30f, 40f, 10f));
            mf.sharedMesh = mesh;

            int totalSplineSamples = 9 * SamplesPerSplineSeg + 1;
            return new RibbonDragonInstance
            {
                Root = go,
                MeshFilter = mf,
                MeshRenderer = mr,
                Mesh = mesh,
                Mpb = new MaterialPropertyBlock(),
                Vertices = verts,
                Uvs = uvs,
                Colors = colors,
                SpineWorldPts = new Vector3[SpineStations],
                SmoothSpineTans = new Vector3[SpineStations],
                SpineAngles = new float[SpineSegments],
                SpineAngleScratch = new float[SpineSegments],
                SplineSamplePts = new Vector3[totalSplineSamples],
                SplineSampleTans = new Vector3[totalSplineSamples],
                SplineArcLengths = new float[totalSplineSamples],
                SplineCurvatures = new float[totalSplineSamples],
            };
        }

        private void ApplyRibbonDragonColor(RibbonDragonInstance inst, MaterialPropertyBlock mpb, KoiColor color, bool isRainbow)
        {
            var colA = _palette != null ? _palette.Get(color.a) : Color.white;
            var colB = _palette != null ? _palette.Get(color.b) : Color.white;

            var mr = inst.MeshRenderer;
            if (mr == null) return;

            mr.GetPropertyBlock(mpb);
            if (_cachedDragonTex != null)
            {
                mpb.SetTexture(MainTexId, _cachedDragonTex);
                mpb.SetVector(MainTexTexelSizeId, new Vector4(
                    1f / _cachedDragonTex.width,
                    1f / _cachedDragonTex.height,
                    _cachedDragonTex.width,
                    _cachedDragonTex.height));
            }
            mpb.SetColor(ColorAId, colA);
            mpb.SetColor(ColorBId, colB);
            mpb.SetFloat(SeedId, color.PatternSeed);
            mpb.SetFloat(RainbowId, isRainbow ? 1f : 0f);
            mpb.SetFloat(FlashId, 0.75f);
            mpb.SetFloat(PathBendId, 0f);
            mpb.SetFloat(AscendGlowId, 0.85f);
            mr.SetPropertyBlock(mpb);
        }

        private AscensionPattern PickNextAscensionPattern(DragonAscensionConfig cfg)
        {
            System.Span<int> allowed = stackalloc int[4];
            int count = 0;
            if (cfg == null || cfg.allowHaloCoil360)    allowed[count++] = (int)AscensionPattern.HaloCoil360;
            if (cfg == null || cfg.allowFigureEight)    allowed[count++] = (int)AscensionPattern.FigureEightInfinity;
            if (cfg == null || cfg.allowCorkscrewBlitz) allowed[count++] = (int)AscensionPattern.CorkscrewSkyBlitz;
            if (cfg == null || cfg.allowLowPondSwoop)   allowed[count++] = (int)AscensionPattern.LowPondSwoopAscent;

            if (count == 0)
            {
                _lastPatternIndex = 0;
                return AscensionPattern.HaloCoil360;
            }
            if (count == 1)
            {
                _lastPatternIndex = allowed[0];
                return (AscensionPattern)allowed[0];
            }

            int pickIdx = Random.Range(0, count);
            int next = allowed[pickIdx];
            if (next == _lastPatternIndex)
            {
                next = allowed[(pickIdx + Random.Range(1, count)) % count];
            }
            _lastPatternIndex = next;
            return (AscensionPattern)next;
        }

        private void UpdateRibbonMesh(
            RibbonDragonInstance inst,
            MaterialPropertyBlock mpb,
            float t,
            float duration,
            float maxArcLength,
            float waveSeed)
        {
            DragonAscensionConfig cfg = GetActiveDragonConfig();

            float t1 = cfg != null ? Mathf.Clamp(cfg.coilPhaseRatio, 0.15f, 0.70f) : 0.42f;
            float hoverRatio = cfg != null ? Mathf.Clamp(cfg.hoverPhaseRatio, 0f, 0.45f) : 0.20f;
            float t2 = Mathf.Clamp(t1 + hoverRatio, t1, 0.90f);

            float decelPow = cfg != null ? Mathf.Max(1.1f, cfg.coilDecelPower) : 2.6f;
            float creepDist = cfg != null ? Mathf.Max(0f, cfg.hoverCreepDistance) : 0.42f;
            float launchPow = cfg != null ? Mathf.Max(1.0f, cfg.launchAccelPower) : 2.35f;
            float chargeCompress = cfg != null ? Mathf.Clamp(cfg.chargeCoilCompression, 0f, 0.35f) : 0.12f;
            float chargeGlowMax = cfg != null ? Mathf.Clamp01(cfg.chargeGlowIntensity) : 0.32f;

            float hoverWaveMul = cfg != null ? cfg.hoverWaveSpeedMultiplier : 0.22f;
            float launchWaveMul = cfg != null ? cfg.launchWaveSpeedMultiplier : 1.85f;

            const float sStart = 0.55f;
            float sCoilEnd = Mathf.Clamp(inst.CoilAnchorArcLength, sStart + 2.0f, maxArcLength * 0.65f);
            float sHoverEnd = Mathf.Min(maxArcLength - 1.5f, sCoilEnd + creepDist);

            float sHead;
            float bodyLengthScale = 1.0f;
            float chargeGlow = 0f;
            float instWaveSpeedMul;

            if (cfg != null && cfg.useCustomDistanceCurve && cfg.customDistanceCurve != null && cfg.customDistanceCurve.length >= 2)
            {
                float normDist = Mathf.Clamp01(cfg.customDistanceCurve.Evaluate(t));
                sHead = Mathf.Lerp(sStart, maxArcLength, normDist);
                instWaveSpeedMul = t < t1 ? 0.9f : (t < t2 ? hoverWaveMul : launchWaveMul);
            }
            else if (t <= t1)
            {
                // Giai đoạn 1 (0 -> t1): Rồng vọt ra từ cổng theo đà nhảy của cá rồi CHẬM DẦN khi cuộn quanh cổng Vũ Môn
                float u1 = t1 > 0.001f ? Mathf.Clamp01(t / t1) : 1f;
                float decelEase = 1f - Mathf.Pow(1f - u1, decelPow);
                sHead = Mathf.Lerp(sStart, sCoilEnd, decelEase);

                // Cuối giai đoạn chậm dần, thân rồng bắt đầu co nhẹ tích lực
                float preCompress = Smoothstep01(0.65f, 1.0f, u1);
                bodyLengthScale = 1.0f - chargeCompress * 0.5f * preCompress;
                instWaveSpeedMul = Mathf.Lerp(1.15f, hoverWaveMul, Smoothstep01(0.25f, 1.0f, u1));
            }
            else if (t <= t2)
            {
                // Giai đoạn 2 (t1 -> t2): Rồng GẦN DỪNG HẲN (treo lơ lửng, đầu ngóc thẳng lên trời tích tụ linh khí chuẩn bị phóng)
                float u2 = (t2 - t1) > 0.001f ? Mathf.Clamp01((t - t1) / (t2 - t1)) : 1f;
                float creepEase = u2 * u2 * (3f - 2f * u2);
                sHead = Mathf.Lerp(sCoilEnd, sHoverEnd, creepEase);

                // Thân rồng cuộn nén chặt nhất ở cuối nhịp dừng và tỏa ánh sáng linh khí chuẩn bị bứt tốc
                bodyLengthScale = 1.0f - chargeCompress * Mathf.Lerp(0.5f, 1.0f, u2);
                chargeGlow = chargeGlowMax * Smoothstep01(0.0f, 0.9f, u2);
                instWaveSpeedMul = hoverWaveMul;
            }
            else
            {
                // Giai đoạn 3 (t2 -> 1.0): Rồng PHÓNG 1 MẠCH VÚT THẲNG LÊN TRỜI với tốc độ cao
                float u3 = (1f - t2) > 0.001f ? Mathf.Clamp01((t - t2) / (1f - t2)) : 1f;
                float launchEase = 0.06f * u3 + 0.94f * Mathf.Pow(u3, launchPow);
                sHead = Mathf.Lerp(sHoverEnd, maxArcLength, launchEase);

                // Bung người vươn dài mạnh mẽ khi phóng vút lên tầng mây
                float stretchT = Smoothstep01(0.0f, 0.28f, u3);
                bodyLengthScale = Mathf.Lerp(1.0f - chargeCompress, 1.0f + chargeCompress * 0.65f, stretchT);
                chargeGlow = chargeGlowMax * Mathf.Pow(1f - Mathf.Clamp01(u3 / 0.22f), 1.5f);
                instWaveSpeedMul = Mathf.Lerp(hoverWaveMul, launchWaveMul, Smoothstep01(0.0f, 0.25f, u3));
            }

            // Tích phân thời gian sóng uốn lượn liên tục theo vận tốc từng giai đoạn để không bị giật pha
            float dtNorm = Mathf.Max(0f, t - inst.LastT);
            inst.LastT = t;
            inst.AccumulatedWaveTime += dtNorm * duration * instWaveSpeedMul;

            // Chiều dài & bề rộng cơ thể rồng lấy trực tiếp từ DragonAscensionConfig trên Dragon.prefab
            float baseDragonLen = cfg != null ? cfg.dragonLength : 4.25f;
            float widthRatio = cfg != null ? cfg.dragonWidthRatio : (720f / 1280f);
            float emergeStartW = cfg != null ? cfg.emergeStartWidthScale : 0.65f;

            float dragonLen = baseDragonLen * bodyLengthScale;
            // Khớp đúng tỷ lệ bề rộng theo vùng UV đã cắt gọn viền trong suốt ([0.06..0.93] x [0.25..0.75])
            float baseHalfWidth = (baseDragonLen * widthRatio * (0.50f / 0.87f)) * 0.5f;

            Vector3[] spinePts = inst.SpineWorldPts;
            Vector3[] smoothTans = inst.SmoothSpineTans;
            float waveFreq = inst.WaveFreq > 0.1f ? inst.WaveFreq : 1.45f;
            float waveSpeed = inst.WaveSpeed > 0.1f ? inst.WaveSpeed : 14.0f;
            float waveAmpMul = inst.WaveAmpMul > 0.01f ? inst.WaveAmpMul : 1.0f;

            // Khi sà thấp qua mặt hồ (LowPondSwoopAscent), phóng nhẹ 14% tạo hiệu ứng chiều sâu sà gần ống kính
            float swoopSwell = inst.Pattern == AscensionPattern.LowPondSwoopAscent
                ? (1.0f + 0.14f * Mathf.Sin(Mathf.Clamp01(t * 1.6f) * Mathf.PI))
                : 1.0f;

            float hwMax = Mathf.Max(0.18f, baseHalfWidth * swoopSwell);
            float maxSafeKappa = 0.68f / hwMax;
            float waveK = Mathf.PI * 2f * waveFreq / Mathf.Max(1.0f, dragonLen);
            float safeWaveAmpCap = (maxSafeKappa * 0.65f) / Mathf.Max(0.25f, waveK * waveK);

            // Bước 1: Tính vị trí các đốt sống dọc theo đường cong + sóng bơi giảm chấn theo độ cong spline
            for (int i = 0; i < SpineStations; i++)
            {
                float u = i / (float)SpineSegments; // 0 (tail) -> 1 (head)
                float sStation = sHead - dragonLen * (1f - u);

                SampleSplineAtArcLength(inst, sStation, out Vector3 basePos, out Vector3 baseTan, out float absSplineKappa);
                Vector3 baseNorm = new Vector3(-baseTan.y, baseTan.x, 0f);
                if (baseNorm.sqrMagnitude > 0.00001f) baseNorm.Normalize();
                else baseNorm = Vector3.left;

                float splineLoad = Mathf.Clamp01(absSplineKappa / maxSafeKappa);
                float curvatureWaveMask = Mathf.Lerp(1.0f, 0.22f, splineLoad * splineLoad);

                // Biên độ uốn lượn sóng sin: tăng dần từ đầu xuống thân và đuôi,
                // đồng thời tắt nhẹ ngay miệng cổng (sStation <= 0) để đầu/thân rồng chui ra chính tâm cổng
                float portalWaveMask = Smoothstep01(-0.05f, 0.75f, sStation);
                float tailFactor = 1f - u;
                float rawWaveAmp = (0.05f + 0.16f * tailFactor + 0.08f * tailFactor * tailFactor) * waveAmpMul;
                float waveAmp = Mathf.Min(rawWaveAmp, safeWaveAmpCap) * curvatureWaveMask * portalWaveMask;

                // Sóng truyền liên tục từ đầu (u=1) về đuôi (u=0)
                float phase = tailFactor * Mathf.PI * 2f * waveFreq - inst.AccumulatedWaveTime * waveSpeed + waveSeed;
                float lateralWave = waveAmp * Mathf.Sin(phase);

                spinePts[i] = basePos + baseNorm * lateralWave;
            }

            // Bước 1b: Tái dựng xương sống bằng góc hướng liên tục có giới hạn độ cong (curvature-bounded heading-angle reconstruction)
            float[] angles = inst.SpineAngles ??= new float[SpineSegments];
            float[] angleScratch = inst.SpineAngleScratch ??= new float[SpineSegments];

            Vector3 firstSeg = spinePts[1] - spinePts[0];
            angles[0] = firstSeg.sqrMagnitude > 0.000001f ? Mathf.Atan2(firstSeg.y, firstSeg.x) : Mathf.PI * 0.5f;
            for (int i = 1; i < SpineSegments; i++)
            {
                Vector3 d = spinePts[i + 1] - spinePts[i];
                float raw = d.sqrMagnitude > 0.000001f ? Mathf.Atan2(d.y, d.x) : angles[i - 1];
                angles[i] = angles[i - 1] + Mathf.DeltaAngle(angles[i - 1] * Mathf.Rad2Deg, raw * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            }

            float ds = dragonLen / SpineSegments;
            float maxStepRad = maxSafeKappa * ds;

            angleScratch[0] = angles[0];
            angleScratch[SpineSegments - 1] = angles[SpineSegments - 1];
            for (int i = 1; i < SpineSegments - 1; i++)
            {
                angleScratch[i] = 0.25f * (angles[i - 1] + 2f * angles[i] + angles[i + 1]);
            }
            for (int i = 0; i < SpineSegments; i++) angles[i] = angleScratch[i];

            for (int p = 0; p < 3; p++)
            {
                for (int i = 0; i < SpineSegments; i++) angleScratch[i] = angles[i];
                for (int i = 1; i < SpineSegments; i++)
                {
                    float diff = angles[i] - angles[i - 1];
                    float absDiff = Mathf.Abs(diff);
                    if (absDiff > maxStepRad)
                    {
                        float excess = (absDiff - maxStepRad) * Mathf.Sign(diff);
                        float shift = 0.45f * excess;
                        if (i - 1 > 0) angleScratch[i - 1] += shift;
                        if (i < SpineSegments - 1) angleScratch[i] -= shift;
                    }
                }
                for (int i = 0; i < SpineSegments; i++) angles[i] = angleScratch[i];
            }

            for (int i = SpineSegments - 2; i >= 0; i--)
            {
                float diff = angles[i] - angles[i + 1];
                if (diff > maxStepRad) angles[i] = angles[i + 1] + maxStepRad;
                else if (diff < -maxStepRad) angles[i] = angles[i + 1] - maxStepRad;
            }

            for (int i = SpineSegments - 1; i >= 0; i--)
            {
                float a = angles[i];
                spinePts[i] = spinePts[i + 1] - new Vector3(Mathf.Cos(a) * ds, Mathf.Sin(a) * ds, 0f);
            }

            // Bước 2: Dựng cặp đỉnh Trái/Phải vuông góc tuyệt đối 100% bề rộng (loại bỏ gấp khúc/móp lưới)
            Matrix4x4 worldToLocal = inst.Root.transform.worldToLocalMatrix;
            Vector3[] verts = inst.Vertices;
            Color32[] cols = inst.Colors;
            float skyFade = t > 0.88f ? Mathf.Clamp01((1f - t) / 0.12f) : 1f;

            for (int i = 0; i < SpineStations; i++)
            {
                float u = i / (float)SpineSegments;
                float sStation = sHead - dragonLen * (1f - u);

                float a = i == 0
                    ? angles[0]
                    : (i == SpineSegments ? angles[SpineSegments - 1] : 0.5f * (angles[i - 1] + angles[i]));
                Vector3 spineTan = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Vector3 spineNorm = new Vector3(-spineTan.y, spineTan.x, 0f);

                // Khi từng đốt sống vừa chui ra khỏi tâm cổng (sStation ~ 0), nở nhẹ chiều ngang từ emergeStartW -> 1.0
                float emergeWidthScale = Mathf.Lerp(emergeStartW, 1.0f, Smoothstep01(-0.15f, 0.75f, sStation)) * swoopSwell;
                float hw = baseHalfWidth * emergeWidthScale;

                Vector3 wBottom = spinePts[i] - spineNorm * hw;
                Vector3 wTop    = spinePts[i] + spineNorm * hw;

                verts[2 * i]     = worldToLocal.MultiplyPoint3x4(wBottom);
                verts[2 * i + 1] = worldToLocal.MultiplyPoint3x4(wTop);

                // Phần thân rồng còn nằm trong cổng (sStation < -0.18) có alpha = 0, hiện mượt 100% (alpha = 255) khi phóng ra khỏi cổng (sStation >= 0.22)
                float portalAlpha = Smoothstep01(-0.18f, 0.22f, sStation);
                byte aByte = (byte)Mathf.RoundToInt(Mathf.Clamp01(portalAlpha * skyFade) * 255f);
                Color32 vc = new Color32(255, 255, 255, aByte);
                cols[2 * i]     = vc;
                cols[2 * i + 1] = vc;
            }

            inst.Mesh.vertices = verts;
            inst.Mesh.colors32 = cols;

            // Bước 3: Hiệu ứng ánh chớp hóa rồng (_Flash) lúc chui ra từ cổng + lóe sáng tích tụ linh khí ngay trước cú phóng lên trời
            var mr = inst.MeshRenderer;
            if (mr != null)
            {
                float entryFlash = t < 0.14f ? Mathf.Pow(1f - (t / 0.14f), 1.6f) * 0.75f : 0f;
                float flash = Mathf.Max(entryFlash, chargeGlow);
                if (Mathf.Abs(flash - inst.LastFlash) > 0.01f)
                {
                    inst.LastFlash = flash;
                    mpb.SetFloat(FlashId, flash);
                    mr.SetPropertyBlock(mpb);
                }
            }
        }

        private static void BuildArcLengthSpline(RibbonDragonInstance inst, System.ReadOnlySpan<Vector3> wp, out float maxArcLen)
        {
            Vector3[] pts = inst.SplineSamplePts;
            Vector3[] tans = inst.SplineSampleTans;
            float[] arcs = inst.SplineArcLengths;
            float[] curvs = inst.SplineCurvatures ??= new float[pts.Length];

            const int numSegs = 9; // wp[1]..wp[10]
            int idx = 0;
            for (int seg = 0; seg < numSegs; seg++)
            {
                Vector3 p0 = wp[seg];
                Vector3 p1 = wp[seg + 1];
                Vector3 p2 = wp[seg + 2];
                Vector3 p3 = wp[seg + 3];

                int steps = seg == numSegs - 1 ? SamplesPerSplineSeg : SamplesPerSplineSeg;
                for (int s = 0; s < steps; s++)
                {
                    float u = s / (float)SamplesPerSplineSeg;
                    EvalCatmullRom(p0, p1, p2, p3, u, out pts[idx], out tans[idx]);
                    idx++;
                }
            }
            // Điểm cuối cùng của segment cuối
            EvalCatmullRom(wp[numSegs - 1], wp[numSegs], wp[numSegs + 1], wp[numSegs + 2], 1f, out pts[idx], out tans[idx]);

            // Mốc s = 0 nằm chính xác tại đầu Segment 1 (wp[2] = PortalPosition, ứng với portalIdx = SamplesPerSplineSeg)
            int portalIdx = SamplesPerSplineSeg;
            arcs[portalIdx] = 0f;
            for (int i = portalIdx + 1; i < pts.Length; i++)
            {
                arcs[i] = arcs[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);
            }
            for (int i = portalIdx - 1; i >= 0; i--)
            {
                arcs[i] = arcs[i + 1] - Vector3.Distance(pts[i], pts[i + 1]);
            }

            // Precompute curvature along spline samples once per flight
            int lastIdx = pts.Length - 1;
            for (int i = 0; i <= lastIdx; i++)
            {
                int iPrev = i > 0 ? i - 1 : 0;
                int iNext = i < lastIdx ? i + 1 : lastIdx;
                float ds = Mathf.Max(0.02f, arcs[iNext] - arcs[iPrev]);
                curvs[i] = (Vector3.Angle(tans[iPrev], tans[iNext]) * Mathf.Deg2Rad) / ds;
            }

            // Điểm neo kết thúc vòng cuộn quanh cổng (wp[7], ứng với đầu Segment 6 = 6 * SamplesPerSplineSeg)
            int coilAnchorIdx = Mathf.Clamp(6 * SamplesPerSplineSeg, portalIdx + 1, pts.Length - 2);
            inst.CoilAnchorArcLength = arcs[coilAnchorIdx];

            maxArcLen = arcs[pts.Length - 1];
        }

        private static void SampleSplineAtArcLength(RibbonDragonInstance inst, float s, out Vector3 pos, out Vector3 tan, out float curvature)
        {
            float[] arcs = inst.SplineArcLengths;
            Vector3[] pts = inst.SplineSamplePts;
            Vector3[] tans = inst.SplineSampleTans;
            float[] curvs = inst.SplineCurvatures;
            int n = arcs.Length;

            if (s <= arcs[0])
            {
                pos = pts[0] + tans[0] * (s - arcs[0]);
                tan = tans[0];
                curvature = curvs != null ? curvs[0] : 0f;
                return;
            }
            if (s >= arcs[n - 1])
            {
                pos = pts[n - 1] + tans[n - 1] * (s - arcs[n - 1]);
                tan = tans[n - 1];
                curvature = curvs != null ? curvs[n - 1] : 0f;
                return;
            }

            int lo = 0;
            int hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (arcs[mid] <= s) lo = mid;
                else hi = mid;
            }

            float segLen = Mathf.Max(0.0001f, arcs[hi] - arcs[lo]);
            float t = (s - arcs[lo]) / segLen;
            pos = Vector3.Lerp(pts[lo], pts[hi], t);
            Vector3 lerpedTan = Vector3.Lerp(tans[lo], tans[hi], t);
            tan = lerpedTan.sqrMagnitude > 0.0001f ? lerpedTan.normalized : tans[lo];
            curvature = curvs != null ? Mathf.Lerp(curvs[lo], curvs[hi], t) : 0f;
        }

        private static void EvalCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t, out Vector3 pos, out Vector3 tan)
        {
            float t2 = t * t;
            float t3 = t2 * t;

            pos = 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );

            Vector3 deriv = 0.5f * (
                (-p0 + p2) +
                2f * (2f * p0 - 5f * p1 + 4f * p2 - p3) * t +
                3f * (-p0 + 3f * p1 - 3f * p2 + p3) * t2
            );
            tan = deriv.sqrMagnitude > 0.00001f ? deriv.normalized : Vector3.up;
        }

        private static float Smoothstep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(0.0001f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }
    }
}
