using System;
using System.Collections.Generic;
using CarpFlow.Core;
using DG.Tweening;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Donut pond: fish swim counter-clockwise on an elliptical ring. Crossing the checkpoint angle
    /// raises <see cref="CheckpointCrossed"/> so the controller can send matching fish into the gate.
    /// Supports plug-and-play <see cref="IPondModifier"/> modules (RippleSwipe, DragonPearlOverdrive, ColorFusion...).
    /// </summary>
    [ExecuteAlways]
    public class Pond : MonoBehaviour
    {
        private static readonly int TapRipplesId = Shader.PropertyToID("_TapRipples");
        private static readonly int SwipeSegCountId = Shader.PropertyToID("_SwipeSegCount");
        private static readonly int SwipeSegAId = Shader.PropertyToID("_SwipeSegA");
        private static readonly int SwipeSegABId = Shader.PropertyToID("_SwipeSegAB");
        private static readonly int TapBoundsId = Shader.PropertyToID("_TapBounds");
        private static readonly int TrailBoundsId = Shader.PropertyToID("_TrailBounds");
        private static readonly int WaterLutTexId = Shader.PropertyToID("_Water2DLutTex");
        private static readonly int DangerPulseId = Shader.PropertyToID("_DangerPulse");

        private static readonly int TapDurationId = Shader.PropertyToID("_TapDuration");
        private static readonly int TapRippleRadiusId = Shader.PropertyToID("_TapRippleRadius");
        private static readonly int TapRippleWidthId = Shader.PropertyToID("_TapRippleWidth");
        private static readonly int TapRippleFreqId = Shader.PropertyToID("_TapRippleFreq");
        private static readonly int TapRippleRefractionId = Shader.PropertyToID("_TapRippleRefraction");
        private static readonly int TapRippleCrestId = Shader.PropertyToID("_TapRippleCrest");

        private static readonly int TrailLifetimeId = Shader.PropertyToID("_TrailLifetime");
        private static readonly int TrailNodeSpacingId = Shader.PropertyToID("_TrailNodeSpacing");
        private static readonly int TrailWidthId = Shader.PropertyToID("_TrailWidth");
        private static readonly int TrailSpreadId = Shader.PropertyToID("_TrailSpread");
        private static readonly int TrailRefractionId = Shader.PropertyToID("_TrailRefraction");
        private static readonly int TrailCrestIntensityId = Shader.PropertyToID("_TrailCrestIntensity");
        private static readonly int TrailTroughIntensityId = Shader.PropertyToID("_TrailTroughIntensity");
        private static readonly int RippleCrestColorId = Shader.PropertyToID("_RippleCrestColor");
        private static readonly int ShallowColorId = Shader.PropertyToID("_ShallowColor");
        private static readonly int DeepColorId = Shader.PropertyToID("_DeepColor");
        private static readonly int EdgeColorId = Shader.PropertyToID("_EdgeColor");
        private static readonly int CausticColorId = Shader.PropertyToID("_CausticColor");
        private static readonly int CausticsSpeedId = Shader.PropertyToID("_CausticsSpeed");
        private static readonly int UseCausticsPhaseId = Shader.PropertyToID("_UseCausticsPhase");
        private static readonly int CausticsPhaseId = Shader.PropertyToID("_CausticsPhase");

        [Header("Spacing & Acceleration")]
        [Tooltip("Hệ số tăng tốc của cá phía trước khi cần giãn khoảng cách (mặc định 2.5x baseSpeed). Càng lớn cá vọt đi càng nhanh.")]
        [SerializeField] private float pushBoostMultiplier = 2.5f;

        [Tooltip("Khoảng cách tối thiểu theo độ để kích hoạt tăng tốc giãn cách.")]
        [SerializeField] private float pushGapDeg = 28f;

        [Tooltip("Hệ số lan truyền gia tốc tới các con cá tiếp theo ở phía trước.")]
        [SerializeField] private float pushWaveDecay = 0.85f;

        [Header("Swipe Booster & Direction (Vuốt tăng tốc & Đổi chiều bơi)")]
        [Tooltip("Hệ số nhân tốc độ bơi khi người chơi vuốt mặt nước (VD: 1.85 = nhanh hơn 85%).")]
        [Range(1.0f, 6.0f)]
        [SerializeField] private float swipeBoostMultiplier = 1.85f;

        [Tooltip("Thời gian duy trì hiệu ứng tăng tốc sau mỗi thao tác vuốt (giây).")]
        [Range(0.1f, 3.0f)]
        [SerializeField] private float swipeBoostDuration = 0.85f;

        [Tooltip("Cho phép đổi chiều bơi của đàn cá khi vuốt mặt nước theo hướng ngược lại.")]
        [SerializeField] private bool allowSwipeReverseDirection = true;

        [Tooltip("Góc vuốt tối thiểu (độ) theo chiều ngược lại để đảo hướng bơi của đàn cá.")]
        [Range(2f, 45f)]
        [SerializeField] private float reverseSwipeThreshold = 8f;

        [Tooltip("Tốc độ xoay mình của cá khi đảo chiều bơi (độ/giây).")]
        [Range(180f, 1440f)]
        [SerializeField] private float fishTurnSpeed = 720f;

        [Header("Water Renderer (chỉnh thông số sóng trực tiếp trên Material Water2D_Default)")]
        [SerializeField] private Renderer waterRenderer;
        [SerializeField] private Texture2D waterNoiseLut;

        private float _tapDuration = 0.75f;
        private float _tapRippleRadius = 1.5f;
        private float _trailLifetime = 0.55f;
        private float _trailNodeSpacing = 0.08f;
        private float _trailWidth = 0.42f;
        private float _trailSpread = 2.1f;
        private Texture2D _runtimeFallbackLut;

        private bool _hasMatSnapshot;
        private Vector4 _lastTapParamsA;
        private Vector2 _lastTapParamsB;
        private Vector4 _lastTrailParamsA;
        private Vector3 _lastTrailParamsB;
        private Color _lastCrestCol;
        private float _previewTapTimer;
        private float _previewTrailTimer;
        private double _lastEditorTime;

        private struct TrailPoint
        {
            public Vector2 pos;
            public float age;
            public bool isStrokeStart; // true nếu là điểm đầu tiên của một nét kéo mới (không nối đoạn với điểm trước đó)
        }

        private const int MaxTrailPoints = 8;
        private const int MaxTrailSegments = 7;

        private readonly List<Fish> _fish = new();
        private readonly List<Fish> _crossed = new();
        private readonly List<float> _incomingAngles = new();
        private readonly List<IPondModifier> _modifiers = new();
        private readonly Vector4[] _tapRipples = new Vector4[4];
        private readonly Vector4[] _swipePointScratch = new Vector4[MaxTrailPoints];
        private readonly Vector4[] _swipeSegA = new Vector4[MaxTrailSegments];
        private readonly Vector4[] _swipeSegAB = new Vector4[MaxTrailSegments];
        private readonly List<TrailPoint> _trailList = new(MaxTrailPoints);
        private int _nextTapRippleIndex;
        private bool _isDraggingTrail;
        private bool _hasPendingStrokeStart;
        private Vector2 _lastFingerWorldPos;
        private float _dangerPulse;
        private MaterialPropertyBlock _waterMpb;
        private bool _causticsPhaseActive;
        private float _causticsPhase;
        private float _causticsCurrentSignedSpeed = 1f;
        private float _causticsTargetSignedSpeed = 1f;
        private BoardLayout _layout;
        private int _incoming;
        private int _swimDirection = 1; // +1 = Counter-Clockwise (ngược kim đồng hồ), -1 = Clockwise (cùng kim đồng hồ)
        private const float PondFishZStep = 0.004f;
        private float[] _pushesBuffer = new float[32];
        private float[] _crowdPushesBuffer = new float[32];
        private float[] _brakesBuffer = new float[32];
        private int[] _frontIdxBuffer = new int[32];
        private float[] _frontGapBuffer = new float[32];

        private Vector3 PondRingPoint(float angle, int listIndex)
        {
            Vector3 p = _layout.RingPoint(angle);
            p.z = -(listIndex + 1) * PondFishZStep;
            return p;
        }
        private bool _hasActiveTapRipples;
        private bool _waterShaderDirty = true;
        private float _lastSentDangerPulse = -1f;

        private const string WaterTapKeyword = "_WATER_TAP_ON";
        private const string WaterTrailKeyword = "_WATER_TRAIL_ON";
        private const string WaterDangerKeyword = "_WATER_DANGER_ON";
        private static bool _waterTapKeywordActive;
        private static bool _waterTrailKeywordActive;
        private static bool _waterDangerKeywordActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetWaterRipplesKeyword()
        {
            _waterTapKeywordActive = false;
            _waterTrailKeywordActive = false;
            _waterDangerKeywordActive = false;
            Shader.DisableKeyword(WaterTapKeyword);
            Shader.DisableKeyword(WaterTrailKeyword);
            Shader.DisableKeyword(WaterDangerKeyword);
        }

        private static void SetWaterTapKeyword(bool active)
        {
            if (_waterTapKeywordActive == active) return;
            _waterTapKeywordActive = active;
            if (active) Shader.EnableKeyword(WaterTapKeyword);
            else Shader.DisableKeyword(WaterTapKeyword);
        }

        private static void SetWaterTrailKeyword(bool active)
        {
            if (_waterTrailKeywordActive == active) return;
            _waterTrailKeywordActive = active;
            if (active) Shader.EnableKeyword(WaterTrailKeyword);
            else Shader.DisableKeyword(WaterTrailKeyword);
        }

        private static void SetWaterDangerKeyword(bool active)
        {
            if (_waterDangerKeywordActive == active) return;
            _waterDangerKeywordActive = active;
            if (active) Shader.EnableKeyword(WaterDangerKeyword);
            else Shader.DisableKeyword(WaterDangerKeyword);
        }

        public bool VisualsActive { get; set; } = true;
        public bool HasPondAngleListeners { get; set; }
        public bool IsFrozen { get; set; }

        public RippleSwipeModifier RippleSwipe { get; private set; }
        public DragonPearlOverdriveModifier DragonPearl { get; private set; }
        public ColorFusionModifier ColorFusion { get; private set; }
        public IReadOnlyList<IPondModifier> Modifiers => _modifiers;

        public int Capacity { get; set; }
        public float SpeedMultiplier { get; set; } = 1f;
        /// <summary>When true (used by active pond/booster tutorials), fish keep swimming on the ring without entering the gate checkpoint.</summary>
        public bool SuppressCheckpoint { get; set; }
        public int SwimDirection => _swimDirection;
        public float SwipeBoostMultiplier { get => swipeBoostMultiplier; set => swipeBoostMultiplier = Mathf.Max(1f, value); }
        public float SwipeBoostDuration { get => swipeBoostDuration; set => swipeBoostDuration = Mathf.Max(0.05f, value); }
        public bool AllowSwipeReverseDirection { get => allowSwipeReverseDirection; set => allowSwipeReverseDirection = value; }
        public bool SuppressSwipeSpeedBoost { get; set; }
        public float ReverseSwipeThreshold { get => reverseSwipeThreshold; set => reverseSwipeThreshold = Mathf.Max(1f, value); }
        public int Count => _fish.Count + _incoming;
        public bool IsFull => Count >= Capacity;
        public IReadOnlyList<Fish> Fish => _fish;
        public Renderer WaterRenderer => waterRenderer;

        public void NotifyCapacityChanged() => Changed?.Invoke();

        public void SetWaterCausticsOverride(float speedMultiplier, float reverseFlowSign = 1f)
        {
            float signedTarget = Mathf.Max(0.05f, speedMultiplier) * (reverseFlowSign >= 0f ? 1f : -1f);
            _causticsTargetSignedSpeed = signedTarget;

            if (!_causticsPhaseActive && !Mathf.Approximately(signedTarget, 1f))
            {
                EnsureWaterRenderer();
                float baseSpeed = (waterRenderer != null && waterRenderer.sharedMaterial != null &&
                                   waterRenderer.sharedMaterial.HasProperty(CausticsSpeedId))
                    ? waterRenderer.sharedMaterial.GetFloat(CausticsSpeedId)
                    : 0.45f;
                _causticsPhase = Time.time * baseSpeed;
                _causticsCurrentSignedSpeed = 1f;
                _causticsPhaseActive = true;
            }
        }

        private void UpdateWaterCausticsPhase(float dt)
        {
            if (!_causticsPhaseActive || !Application.isPlaying || !VisualsActive) return;
            if (waterRenderer == null || waterRenderer.sharedMaterial == null) return;
            var mat = waterRenderer.sharedMaterial;
            if (!mat.HasProperty(UseCausticsPhaseId) || !mat.HasProperty(CausticsPhaseId)) return;

            if (dt > 0.05f) dt = 0.05f;
            float baseSpeed = mat.HasProperty(CausticsSpeedId) ? mat.GetFloat(CausticsSpeedId) : 0.45f;
            _causticsCurrentSignedSpeed = Mathf.MoveTowards(_causticsCurrentSignedSpeed, _causticsTargetSignedSpeed, dt * 2.4f);
            _causticsPhase += dt * baseSpeed * _causticsCurrentSignedSpeed;

            _waterMpb ??= new MaterialPropertyBlock();
            waterRenderer.GetPropertyBlock(_waterMpb);
            _waterMpb.SetFloat(UseCausticsPhaseId, 1f);
            _waterMpb.SetFloat(CausticsPhaseId, _causticsPhase);
            waterRenderer.SetPropertyBlock(_waterMpb);
        }

        public void SetSwimDirection(int direction)
        {
            int newDir = direction >= 0 ? 1 : -1;
            if (_swimDirection == newDir) return;
            _swimDirection = newDir;
            for (int i = 0; i < _fish.Count; i++)
            {
                if (_fish[i] != null)
                    _fish[i].BoostWiggle(0.35f);
            }
        }

        /// <summary>
        /// Adaptive visual scale for pond fish so that when Count == Capacity,
        /// the N fish fill the 360° ring nose-to-tail without empty gaps or tail clipping.
        /// </summary>
        public float TargetFishScale => Mathf.Clamp(11.4f / Mathf.Max(Capacity, 1), 0.80f, 1.24f);

        public event Action<Fish> CheckpointCrossed;
        public event Action Changed;
        public event Action SwipeEnded;

        public void AddModifier(IPondModifier modifier)
        {
            if (modifier != null && !_modifiers.Contains(modifier))
                _modifiers.Add(modifier);
        }

        public void RemoveModifier(IPondModifier modifier)
        {
            if (modifier != null)
                _modifiers.Remove(modifier);
        }

        private void EnsureWaterRenderer()
        {
            if (waterRenderer != null && waterRenderer.sharedMaterial != null &&
                waterRenderer.sharedMaterial.HasProperty(TrailWidthId))
                return;

            if (transform.parent != null)
            {
                var p1 = transform.parent.Find("Pond (1)");
                if (p1 != null && p1.TryGetComponent<Renderer>(out var r1))
                {
                    waterRenderer = r1;
                    return;
                }
            }
            if (waterRenderer == null) waterRenderer = GetComponent<Renderer>();
        }

        private void ReadMaterialTimingParamsOnce()
        {
            if (waterRenderer == null || waterRenderer.sharedMaterial == null) return;
            var mat = waterRenderer.sharedMaterial;
            if (mat.HasProperty(TapDurationId)) _tapDuration = mat.GetFloat(TapDurationId);
            if (mat.HasProperty(TapRippleRadiusId)) _tapRippleRadius = mat.GetFloat(TapRippleRadiusId);
            if (mat.HasProperty(TrailLifetimeId)) _trailLifetime = mat.GetFloat(TrailLifetimeId);
            if (mat.HasProperty(TrailNodeSpacingId)) _trailNodeSpacing = mat.GetFloat(TrailNodeSpacingId);
            if (mat.HasProperty(TrailWidthId)) _trailWidth = mat.GetFloat(TrailWidthId);
            if (mat.HasProperty(TrailSpreadId)) _trailSpread = mat.GetFloat(TrailSpreadId);
        }

        private void EnsureWaterNoiseLut()
        {
#if UNITY_EDITOR
            if (waterNoiseLut == null)
            {
                waterNoiseLut = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/CarpFlow/Shaders/Water2D/Water2D_NoiseLut.png");
            }
#endif
            if (waterNoiseLut == null)
            {
                if (_runtimeFallbackLut == null)
                {
                    _runtimeFallbackLut = CreateFallbackNoiseLut();
                }
                waterNoiseLut = _runtimeFallbackLut;
            }
            if (waterNoiseLut != null)
            {
                Shader.SetGlobalTexture(WaterLutTexId, waterNoiseLut);
            }
        }

        private void Awake()
        {
            EnsureWaterRenderer();
            EnsureWaterNoiseLut();
            ReadMaterialTimingParamsOnce();
            ResetShaderRipples();
            UpdateWaterShader(0f);
        }

        private void OnValidate()
        {
            EnsureWaterRenderer();
            EnsureWaterNoiseLut();
            SyncParametersFromMaterial(0f);
        }

        private void OnDestroy()
        {
            if (_runtimeFallbackLut != null)
            {
                if (Application.isPlaying) Destroy(_runtimeFallbackLut);
                else DestroyImmediate(_runtimeFallbackLut);
                _runtimeFallbackLut = null;
            }
        }

        private void ResetShaderRipples()
        {
            for (int i = 0; i < _tapRipples.Length; i++)
                _tapRipples[i] = new Vector4(0f, 0f, 10f, 0f);
            for (int i = 0; i < MaxTrailPoints; i++)
                _swipePointScratch[i] = new Vector4(0f, 0f, 10f, 0f);
            for (int i = 0; i < MaxTrailSegments; i++)
            {
                _swipeSegA[i] = Vector4.zero;
                _swipeSegAB[i] = Vector4.zero;
            }
            _trailList.Clear();
            _isDraggingTrail = false;
            _hasPendingStrokeStart = false;
            _hasActiveTapRipples = false;
            _waterShaderDirty = true;
        }

        public void Init(BoardLayout layout, int capacity)
        {
            _layout = layout;
            Capacity = capacity;
            _fish.Clear();
            _incoming = 0;
            _swimDirection = 1;
            _incomingAngles.Clear();
            _crossed.Clear();
            SpeedMultiplier = 1f;
            SuppressSwipeSpeedBoost = false;
            _dangerPulse = 0f;
            IsFrozen = false;
            Gameplay.Fish.PondFrozen = false;
            Gameplay.Fish.PondSwimAnimScale = 1f;
            SetWaterCausticsOverride(1f, 1f);

            if (_modifiers.Count == 0)
            {
                RippleSwipe = new RippleSwipeModifier();
                DragonPearl = new DragonPearlOverdriveModifier();
                ColorFusion = new ColorFusionModifier();
                _modifiers.Add(RippleSwipe);
                _modifiers.Add(DragonPearl);
                _modifiers.Add(ColorFusion);
            }
            else
            {
                RippleSwipe?.ResetSwipe();
                DragonPearl?.Reset();
            }

            EnsureWaterRenderer();
            EnsureWaterNoiseLut();
            ReadMaterialTimingParamsOnce();
            ResetShaderRipples();
            UpdateWaterShader(0f);
            Changed?.Invoke();
        }

        /// <summary>
        /// Tạo gợn sóng tròn lan tỏa khi chạm nhẹ mặt hồ hoặc khi cá nhảy xuống nước.
        /// </summary>
        public void AddTapRipple(Vector2 worldPos)
        {
            _tapRipples[_nextTapRippleIndex] = new Vector4(worldPos.x, worldPos.y, 0.01f, 1f);
            _nextTapRippleIndex = (_nextTapRippleIndex + 1) % _tapRipples.Length;
            _hasActiveTapRipples = true;
            _waterShaderDirty = true;
        }

        /// <summary>
        /// Giữ tương thích ngược cho các lời gọi tạo sóng chạm/cá đáp xuống hồ.
        /// </summary>
        public void AddShaderRipple(Vector2 worldPos, bool force = false)
        {
            AddTapRipple(worldPos);
        }

        /// <summary>
        /// Cập nhật vệt sóng kéo liền mạch (continuous polyline wake ribbon) dọc theo đường vuốt tay.
        /// Hỗ trợ cả chạm giữ lâu rồi mới kéo hoặc kéo chậm/nhanh bất kỳ.
        /// </summary>
        public void AddSwipeTrailPoint(Vector2 worldPos, bool isNewStroke = false)
        {
            _waterShaderDirty = true;
            if (isNewStroke || !_isDraggingTrail)
            {
                _isDraggingTrail = true;
                _hasPendingStrokeStart = true;
                _lastFingerWorldPos = worldPos;
                return;
            }

            bool needFreshSegment = _hasPendingStrokeStart
                || _trailList.Count < 2
                || _trailList[_trailList.Count - 1].isStrokeStart
                || _trailList[_trailList.Count - 2].age > 0.45f;

            if (needFreshSegment)
            {
                if ((worldPos - _lastFingerWorldPos).sqrMagnitude < 0.00002f)
                    return;

                while (_trailList.Count >= MaxTrailPoints)
                    _trailList.RemoveAt(0);

                _trailList.Add(new TrailPoint
                {
                    pos = _lastFingerWorldPos,
                    age = 0f,
                    isStrokeStart = true
                });
                _trailList.Add(new TrailPoint
                {
                    pos = worldPos,
                    age = 0f,
                    isStrokeStart = false
                });
                _hasPendingStrokeStart = false;
                _lastFingerWorldPos = worldPos;
                return;
            }

            int tipIdx = _trailList.Count - 1;
            int prevIdx = _trailList.Count - 2;
            TrailPoint prevNode = _trailList[prevIdx];

            if ((worldPos - _lastFingerWorldPos).sqrMagnitude > 0.00001f)
            {
                _lastFingerWorldPos = worldPos;
                // Giữ cho điểm gốc của đoạn mũi đang kéo không bị hết hạn khi kéo chậm
                prevNode.age = Mathf.Min(prevNode.age, 0.20f);
                _trailList[prevIdx] = prevNode;
            }

            // Luôn cập nhật điểm đầu mũi theo đúng vị trí ngón tay hiện tại để vệt sóng liền khít
            _trailList[tipIdx] = new TrailPoint
            {
                pos = worldPos,
                age = 0f,
                isStrokeStart = false
            };

            float minSpacing = Mathf.Max(0.18f, _trailNodeSpacing * 2f);
            if ((worldPos - prevNode.pos).sqrMagnitude >= minSpacing * minSpacing)
            {
                if (_trailList.Count >= MaxTrailPoints)
                    _trailList.RemoveAt(0);

                _trailList.Add(new TrailPoint
                {
                    pos = worldPos,
                    age = 0f,
                    isStrokeStart = false
                });
            }
        }

        public void EndSwipeTrail()
        {
            _isDraggingTrail = false;
            _hasPendingStrokeStart = false;
            _waterShaderDirty = true;
        }

        public void SetDangerPulse(float dangerPulse)
        {
            float clamped = Mathf.Clamp01(dangerPulse);
            if (!Mathf.Approximately(_dangerPulse, clamped))
            {
                _dangerPulse = clamped;
                _waterShaderDirty = true;
            }
        }

        /// <summary>Applies per-renderer water colors from a ThemeDefinition without mutating shared material assets.</summary>
        public void ApplyWaterTheme(ThemeDefinition theme)
        {
            EnsureWaterRenderer();
            bool apply = theme != null && theme.overrideWaterColors;
            Transform lanesRoot = transform.parent != null ? transform.parent.Find("Lanes") : null;

            if (!apply)
            {
                _causticsPhaseActive = false;
                _causticsCurrentSignedSpeed = 1f;
                _causticsTargetSignedSpeed = 1f;
                if (waterRenderer != null) waterRenderer.SetPropertyBlock(null);
                if (lanesRoot != null)
                {
                    var laneRenderers = lanesRoot.GetComponentsInChildren<SpriteRenderer>(true);
                    for (int i = 0; i < laneRenderers.Length; i++)
                    {
                        var lr = laneRenderers[i];
                        if (lr != null && lr.sharedMaterial != null && lr.sharedMaterial.HasProperty(ShallowColorId))
                        {
                            lr.SetPropertyBlock(null);
                        }
                    }
                }
                return;
            }

            if (_waterMpb == null) _waterMpb = new MaterialPropertyBlock();

            void ApplyToRenderer(Renderer r)
            {
                if (r == null) return;
                r.GetPropertyBlock(_waterMpb);
                _waterMpb.SetColor(ShallowColorId, theme.waterShallowColor);
                _waterMpb.SetColor(DeepColorId, theme.waterDeepColor);
                _waterMpb.SetColor(EdgeColorId, theme.waterEdgeColor);
                _waterMpb.SetColor(CausticColorId, theme.waterCausticColor);
                r.SetPropertyBlock(_waterMpb);
            }

            ApplyToRenderer(waterRenderer);
            if (lanesRoot != null)
            {
                var laneRenderers = lanesRoot.GetComponentsInChildren<SpriteRenderer>(true);
                for (int i = 0; i < laneRenderers.Length; i++)
                {
                    var lr = laneRenderers[i];
                    if (lr != null && lr.sharedMaterial != null && lr.sharedMaterial.HasProperty(ShallowColorId))
                    {
                        ApplyToRenderer(lr);
                    }
                }
            }
        }

        public void NotifyPointerSwipe(Vector2 screenPos, Vector2 delta)
        {
            if (_layout == null) return;
            var ctx = new PondContext(this, _layout, Time.deltaTime);
            for (int i = 0; i < _modifiers.Count; i++)
            {
                _modifiers[i]?.OnPointerSwipeOnPond(ctx, screenPos, delta);
            }
        }

        public void ResetPointerSwipe()
        {
            EndSwipeTrail();
            RippleSwipe?.ResetSwipe();
            SwipeEnded?.Invoke();
        }

        /// <summary>
        /// Cá luôn nhảy tới điểm gần nhất ngay trước làn nước (desiredAngle).
        /// Ghi nhận điểm sắp hạ cánh để đàn cá phía trước chủ động tăng tốc bơi lướt dọn chỗ.
        /// </summary>
        public float Reserve(float desiredAngle, float travelTime)
        {
            _incoming++;
            _incomingAngles.Add(desiredAngle);
            Changed?.Invoke();
            return desiredAngle;
        }

        public void Land(Fish f, float angle)
        {
            _incoming = Mathf.Max(0, _incoming - 1);
            int idx = -1;
            for (int i = 0; i < _incomingAngles.Count; i++)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(_incomingAngles[i], angle)) < 5f)
                {
                    idx = i;
                    break;
                }
            }
            if (idx >= 0) _incomingAngles.RemoveAt(idx);
            else if (_incomingAngles.Count > 0) _incomingAngles.RemoveAt(0);

            f.Angle = Mathf.Repeat(angle, 360f);
            f.State = FishState.Pond;
            f.SetSorting(SortOrder.PondFish);
            _fish.Add(f);

            // Đảm bảo vị trí và góc xoay chính xác tuyệt đối tại thời điểm hạ cánh (không teleport)
            var t = f.transform;
            t.position = PondRingPoint(f.Angle, _fish.Count - 1);
            t.rotation = Quaternion.Euler(0, 0, _layout.RingHeading(f.Angle, _swimDirection));
            if (!f.IsSelectable) t.localScale = Vector3.one * TargetFishScale;

            AddShaderRipple(t.position);
            Changed?.Invoke();
        }

        public void CancelReserve()
        {
            _incoming = Mathf.Max(0, _incoming - 1);
            if (_incomingAngles.Count > 0) _incomingAngles.RemoveAt(_incomingAngles.Count - 1);
            Changed?.Invoke();
        }

        public void Remove(Fish f)
        {
            if (_fish.Remove(f)) Changed?.Invoke();
        }

        public void Clear()
        {
            _fish.Clear();
            _incoming = 0;
            _incomingAngles.Clear();
            _crossed.Clear();
            SuppressCheckpoint = false;
            SuppressSwipeSpeedBoost = false;
            IsFrozen = false;
            Gameplay.Fish.PondFrozen = false;
            Gameplay.Fish.PondSwimAnimScale = 1f;
        }

        private void OnEnable()
        {
            EnsureWaterRenderer();
            EnsureWaterNoiseLut();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= OnEditorUpdate;
            UnityEditor.EditorApplication.update += OnEditorUpdate;
#endif
        }

        private void OnDisable()
        {
            SetWaterTapKeyword(false);
            SetWaterTrailKeyword(false);
            SetWaterDangerKeyword(false);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= OnEditorUpdate;
#endif
        }

#if UNITY_EDITOR
        private void OnEditorUpdate()
        {
            if (this == null)
            {
                UnityEditor.EditorApplication.update -= OnEditorUpdate;
                return;
            }
            if (Application.isPlaying) return;
            double now = UnityEditor.EditorApplication.timeSinceStartup;
            float dt = _lastEditorTime > 0 ? Mathf.Clamp((float)(now - _lastEditorTime), 0f, 0.05f) : 0.016f;
            _lastEditorTime = now;
            UpdateWaterShader(dt);
            if (_previewTapTimer > 0f || _previewTrailTimer > 0f)
            {
                UnityEditor.SceneView.RepaintAll();
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
        }
#endif

        private void SyncParametersFromMaterial(float dt)
        {
            if (waterRenderer == null || waterRenderer.sharedMaterial == null) return;
            var mat = waterRenderer.sharedMaterial;
            if (mat.HasProperty(TapDurationId)) _tapDuration = mat.GetFloat(TapDurationId);
            if (mat.HasProperty(TapRippleRadiusId)) _tapRippleRadius = mat.GetFloat(TapRippleRadiusId);
            if (mat.HasProperty(TrailLifetimeId)) _trailLifetime = mat.GetFloat(TrailLifetimeId);
            if (mat.HasProperty(TrailNodeSpacingId)) _trailNodeSpacing = mat.GetFloat(TrailNodeSpacingId);

            if (!mat.HasProperty(TrailWidthId)) return;

            _trailWidth = mat.GetFloat(TrailWidthId);
            _trailSpread = mat.GetFloat(TrailSpreadId);

            var tapA = new Vector4(
                _tapDuration,
                _tapRippleRadius,
                mat.GetFloat(TapRippleWidthId),
                mat.GetFloat(TapRippleFreqId));
            var tapB = new Vector2(
                mat.GetFloat(TapRippleRefractionId),
                mat.GetFloat(TapRippleCrestId));

            var trailA = new Vector4(
                _trailLifetime,
                _trailNodeSpacing,
                _trailWidth,
                _trailSpread);
            var trailB = new Vector3(
                mat.GetFloat(TrailRefractionId),
                mat.GetFloat(TrailCrestIntensityId),
                mat.GetFloat(TrailTroughIntensityId));
            var crestCol = mat.GetColor(RippleCrestColorId);

            if (!_hasMatSnapshot)
            {
                _hasMatSnapshot = true;
                _lastTapParamsA = tapA;
                _lastTapParamsB = tapB;
                _lastTrailParamsA = trailA;
                _lastTrailParamsB = trailB;
                _lastCrestCol = crestCol;
                return;
            }

            bool tapChanged = (tapA - _lastTapParamsA).sqrMagnitude > 1e-6f || (tapB - _lastTapParamsB).sqrMagnitude > 1e-6f;
            bool colorChanged = (Vector4)(crestCol - _lastCrestCol) != Vector4.zero && ((Vector4)(crestCol - _lastCrestCol)).sqrMagnitude > 1e-6f;
            bool trailChanged = (trailA - _lastTrailParamsA).sqrMagnitude > 1e-6f || (trailB - _lastTrailParamsB).sqrMagnitude > 1e-6f || colorChanged;

            if (tapChanged)
            {
                _lastTapParamsA = tapA;
                _lastTapParamsB = tapB;
                _previewTapTimer = 1.5f;
            }
            if (trailChanged)
            {
                _lastTrailParamsA = trailA;
                _lastTrailParamsB = trailB;
                _lastCrestCol = crestCol;
                _previewTrailTimer = 1.5f;
            }

            if (_previewTapTimer > 0f) _previewTapTimer = Mathf.Max(0f, _previewTapTimer - dt);
            if (_previewTrailTimer > 0f) _previewTrailTimer = Mathf.Max(0f, _previewTrailTimer - dt);
        }

        private void UpdateWaterShader(float dt)
        {
            EnsureWaterRenderer();
#if UNITY_EDITOR
            SyncParametersFromMaterial(dt);
#endif

            bool hasWork = _waterShaderDirty || _hasActiveTapRipples || _trailList.Count > 0 || _previewTapTimer > 0f || _previewTrailTimer > 0f;
            if (!hasWork) return;
            _waterShaderDirty = false;

            float invTapDur = 1f / Mathf.Max(0.1f, _tapDuration);
            bool anyRealTap = false;
            bool anyTapRemaining = false;
            for (int i = 0; i < _tapRipples.Length; i++)
            {
                if (_tapRipples[i].w > 0f)
                {
                    anyRealTap = true;
                    float age = _tapRipples[i].z + dt * invTapDur;
                    if (age >= 1f)
                    {
                        _tapRipples[i].z = 10f;
                        _tapRipples[i].w = 0f;
                    }
                    else
                    {
                        _tapRipples[i].z = age;
                        float rem = 1f - age;
                        _tapRipples[i].w = rem * rem;
                        anyTapRemaining = true;
                    }
                }
            }
            _hasActiveTapRipples = anyTapRemaining;

            bool tapPreviewActive = !anyRealTap && _previewTapTimer > 0f;
            // Khi kéo thanh trượt Tap Ripple trên Material Inspector -> Hiển thị sóng chạm mẫu trực tiếp trên hồ để căn chỉnh
            if (tapPreviewActive)
            {
                Vector2 center = _layout != null ? _layout.pondCenter : (Vector2)transform.position;
                Vector2 samplePos = center + new Vector2(0f, -1.65f);
                float previewAge = Mathf.Repeat(Time.realtimeSinceStartup / Mathf.Max(0.2f, _tapDuration), 1f);
                float rem = 1f - previewAge;
                float fade = Mathf.Clamp01(_previewTapTimer * 2.5f);
                _tapRipples[0] = new Vector4(samplePos.x, samplePos.y, previewAge, rem * rem * fade);
            }

            bool tapActive = anyTapRemaining || tapPreviewActive;
            float tapMinX = 1e9f, tapMinY = 1e9f, tapMaxX = -1e9f, tapMaxY = -1e9f;
            if (tapActive)
            {
                float effectiveTapRad = VisualsActive ? Mathf.Max(0.1f, _tapRippleRadius) : Mathf.Max(2.7f, _tapRippleRadius);
                for (int i = 0; i < _tapRipples.Length; i++)
                {
                    Vector4 rp = _tapRipples[i];
                    if (rp.w <= 0.001f) continue;
                    float rBound = 0.12f + rp.z * effectiveTapRad + 0.65f;
                    if (rp.x - rBound < tapMinX) tapMinX = rp.x - rBound;
                    if (rp.y - rBound < tapMinY) tapMinY = rp.y - rBound;
                    if (rp.x + rBound > tapMaxX) tapMaxX = rp.x + rBound;
                    if (rp.y + rBound > tapMaxY) tapMaxY = rp.y + rBound;
                }
            }

            float invTrailLife = 1f / Mathf.Max(0.1f, _trailLifetime);
            for (int i = _trailList.Count - 1; i >= 0; i--)
            {
                var pt = _trailList[i];
                pt.age += dt * invTrailLife;
                if (pt.age >= 1f)
                {
                    _trailList.RemoveAt(i);
                }
                else
                {
                    _trailList[i] = pt;
                }
            }

            int activeTrailCount = Mathf.Min(_trailList.Count, MaxTrailPoints);
            int activeSegCount = 0;
            float trMinX = 1e9f, trMinY = 1e9f, trMaxX = -1e9f, trMaxY = -1e9f;

            if (activeTrailCount >= 2)
            {
                int i = 0;
                while (i < activeTrailCount)
                {
                    int strokeStart = i;
                    int strokeEnd = i;
                    while (strokeEnd + 1 < activeTrailCount && !_trailList[strokeEnd + 1].isStrokeStart)
                    {
                        strokeEnd++;
                    }

                    int strokeLen = Mathf.Max(1, strokeEnd - strokeStart);
                    for (int j = strokeStart; j <= strokeEnd; j++)
                    {
                        var pt = _trailList[j];
                        float strokeT = (j - strokeStart) / (float)strokeLen;
                        float tailFade = Mathf.SmoothStep(0f, 0.38f, strokeT);
                        float rem = Mathf.Clamp01(1f - pt.age);
                        float strength = rem * rem * tailFade;
                        float signedStrength = (j == strokeStart) ? -0.001f : Mathf.Max(0.002f, strength);
                        _swipePointScratch[j] = new Vector4(pt.pos.x, pt.pos.y, pt.age, signedStrength);
                    }

                    i = strokeEnd + 1;
                }
            }
            else if (_previewTrailTimer > 0f)
            {
                // Khi kéo thanh trượt Trail trên Material Inspector -> Hiển thị vệt sóng mẫu trực tiếp trên hồ để căn chỉnh
                activeTrailCount = MaxTrailPoints;
                Vector2 center = _layout != null ? _layout.pondCenter : (Vector2)transform.position;
                Vector2 radius = _layout != null ? _layout.ringRadius : new Vector2(2.35f, 2.35f);
                float baseAngle = (float)(Time.realtimeSinceStartup * 110.0) % 360f;
                float fade = Mathf.Clamp01(_previewTrailTimer * 2.5f);
                for (int i = 0; i < MaxTrailPoints; i++)
                {
                    float norm = i / (float)(activeTrailCount - 1); // 0 = đuôi, 1 = đầu ngón tay
                    float age = (1f - norm) * 0.92f;
                    float angRad = (baseAngle - (1f - norm) * 68f) * Mathf.Deg2Rad;
                    Vector2 p = center + new Vector2(Mathf.Cos(angRad) * radius.x, Mathf.Sin(angRad) * radius.y);
                    float rem = 1f - age;
                    float tailFade = Mathf.SmoothStep(0f, 0.38f, norm);
                    float strength = rem * rem * fade * tailFade;
                    _swipePointScratch[i] = new Vector4(p.x, p.y, age, i == 0 ? -0.001f : Mathf.Max(0.002f, strength));
                }
            }
            else
            {
                activeTrailCount = 0;
            }

            if (activeTrailCount >= 2)
            {
                float activeW = VisualsActive ? Mathf.Max(0.02f, _trailWidth) : 2.0f;
                float activeS = VisualsActive ? Mathf.Max(0.05f, _trailSpread) : 2.0f;
                int segLimit = Mathf.Min(activeTrailCount - 1, MaxTrailSegments);
                bool hasLivePointList = _trailList.Count >= 2;
                for (int k = 0; k < segLimit; k++)
                {
                    Vector4 a = _swipePointScratch[k];
                    Vector4 b = _swipePointScratch[k + 1];
                    bool isStrokeBreak = (hasLivePointList && _trailList[k + 1].isStrokeStart) || b.w <= 0.001f;
                    if (isStrokeBreak)
                    {
                        _swipeSegA[k] = Vector4.zero;
                        _swipeSegAB[k] = Vector4.zero;
                        continue;
                    }

                    Vector2 aPos = new Vector2(a.x, a.y);
                    Vector2 bPos = new Vector2(b.x, b.y);
                    Vector2 ab = bPos - aPos;
                    float abLenSq = ab.sqrMagnitude;
                    float invAbLenSq = abLenSq > 1e-6f ? (1f / abLenSq) : 0f;
                    float midAge = Mathf.Clamp01(0.5f * (a.z + b.z));
                    float midStr = Mathf.Clamp01(0.5f * (Mathf.Max(0f, a.w) + b.w));
                    if (midStr <= 0.001f)
                    {
                        _swipeSegA[k] = Vector4.zero;
                        _swipeSegAB[k] = Vector4.zero;
                        continue;
                    }

                    _swipeSegA[k] = new Vector4(aPos.x, aPos.y, midAge, midStr);
                    _swipeSegAB[k] = new Vector4(ab.x, ab.y, invAbLenSq, 0f);
                    activeSegCount = k + 1;

                    float segPad = Mathf.Clamp(activeW * (0.24f + midAge * activeS), 0.08f, 1.45f) * 1.32f;
                    float minX = Mathf.Min(aPos.x, bPos.x) - segPad;
                    float minY = Mathf.Min(aPos.y, bPos.y) - segPad;
                    float maxX = Mathf.Max(aPos.x, bPos.x) + segPad;
                    float maxY = Mathf.Max(aPos.y, bPos.y) + segPad;
                    if (minX < trMinX) trMinX = minX;
                    if (minY < trMinY) trMinY = minY;
                    if (maxX > trMaxX) trMaxX = maxX;
                    if (maxY > trMaxY) trMaxY = maxY;
                }
            }

            for (int k = activeSegCount; k < MaxTrailSegments; k++)
            {
                _swipeSegA[k] = Vector4.zero;
                _swipeSegAB[k] = Vector4.zero;
            }

            bool trailActive = activeSegCount > 0;
            bool dangerActive = _dangerPulse > 0.001f;

            bool tapWasActive = _waterTapKeywordActive;
            bool trailWasActive = _waterTrailKeywordActive;

            SetWaterTapKeyword(tapActive);
            SetWaterTrailKeyword(trailActive);
            SetWaterDangerKeyword(dangerActive);

            if (tapActive || tapWasActive)
            {
                Shader.SetGlobalVectorArray(TapRipplesId, _tapRipples);
                Shader.SetGlobalVector(TapBoundsId, new Vector4(tapMinX, tapMinY, tapMaxX, tapMaxY));
            }
            if (trailActive || trailWasActive)
            {
                Shader.SetGlobalInt(SwipeSegCountId, activeSegCount);
                Shader.SetGlobalVectorArray(SwipeSegAId, _swipeSegA);
                Shader.SetGlobalVectorArray(SwipeSegABId, _swipeSegAB);
                Shader.SetGlobalVector(TrailBoundsId, new Vector4(trMinX, trMinY, trMaxX, trMaxY));
            }
            if (!Mathf.Approximately(_lastSentDangerPulse, _dangerPulse))
            {
                _lastSentDangerPulse = _dangerPulse;
                Shader.SetGlobalFloat(DangerPulseId, _dangerPulse);
            }
        }

        private void Update()
        {
            UpdateWaterShader(Time.unscaledDeltaTime);
            if (Application.isPlaying && !VisualsActive) return;
            if (!Application.isPlaying) return;
            UpdateWaterCausticsPhase(IsFrozen ? 0f : Time.deltaTime);
            if (IsFrozen) return;
            float dt = Time.deltaTime;
            if (_layout == null || _fish.Count == 0) return;

            var pondCtx = new PondContext(this, _layout, dt);
            float baseSpeed = _layout.swimSpeed * Mathf.Max(0.1f, SpeedMultiplier);
            float cp = _layout.checkpointAngle;

            // Góc chuẩn của mỗi slot theo sức chứa hiện tại của hồ (VD: 11 cá -> 32.73 độ/con)
            // Giúp khi hồ đạt N/N, đàn cá tự dàn đều khép kín vòng tròn 360 độ không bị dư khoảng trống.
            float slotArcDeg = 360f / Mathf.Max(Capacity, 1);
            float minGap = Mathf.Max(_layout.minGapDeg, Mathf.Max(pushGapDeg, slotArcDeg));
            float evenGap = 360f / Mathf.Max(_fish.Count + _incoming, 1);
            float targetScale = TargetFishScale;

            _crossed.Clear();

            int count = _fish.Count;
            if (_pushesBuffer.Length < count)
            {
                int newCap = Mathf.Max(count * 2, 32);
                _pushesBuffer = new float[newCap];
                _crowdPushesBuffer = new float[newCap];
                _brakesBuffer = new float[newCap];
                _frontIdxBuffer = new int[newCap];
                _frontGapBuffer = new float[newCap];
            }
            float[] pushes = _pushesBuffer;
            float[] crowdPushes = _crowdPushesBuffer;
            float[] brakes = _brakesBuffer;
            int[] frontIdxBuf = _frontIdxBuffer;
            float[] frontGapBuf = _frontGapBuffer;
            for (int i = 0; i < count; i++)
            {
                pushes[i] = 0f;
                crowdPushes[i] = 0f;
                brakes[i] = 0f;
                frontIdxBuf[i] = -1;
                frontGapBuf[i] = 360f;
            }

            // 1. Tính toán lực đẩy giãn cách & tự dàn đều vào vùng nước trống phía trước
            for (int i = 0; i < count; i++)
            {
                var f = _fish[i];
                float maxSpreadPush = 0f;
                float maxCrowdPush = 0f;
                float closestBackGap = 360f;
                float closestFrontGap = 360f;
                int frontIdx = -1;

                // Kiểm tra khoảng cách với các cá khác đang bơi trong hồ
                for (int j = 0; j < count; j++)
                {
                    if (i == j) continue;
                    float rawDelta = Mathf.DeltaAngle(_fish[j].Angle, f.Angle);
                    float backDelta;
                    float frontDelta;
                    if (Mathf.Abs(rawDelta) < 0.15f)
                    {
                        if (i < j)
                        {
                            backDelta = 0.01f;
                            frontDelta = 359.99f;
                        }
                        else
                        {
                            backDelta = 359.99f;
                            frontDelta = 0.01f;
                        }
                    }
                    else
                    {
                        backDelta = Mathf.Repeat(rawDelta * _swimDirection, 360f);
                        frontDelta = Mathf.Repeat(-rawDelta * _swimDirection, 360f);
                    }

                    if (backDelta > 0f && backDelta < closestBackGap) closestBackGap = backDelta;
                    if (backDelta >= 0f && backDelta < minGap)
                    {
                        float p = (minGap - backDelta) / minGap;
                        if (p > maxCrowdPush) maxCrowdPush = p;
                    }

                    if (frontDelta > 0f && frontDelta < closestFrontGap)
                    {
                        closestFrontGap = frontDelta;
                        frontIdx = j;
                    }
                }

                frontIdxBuf[i] = frontIdx;
                frontGapBuf[i] = closestFrontGap;

                // Kiểm tra khoảng cách với cá đang bay tới hồ (incoming reservations)
                for (int k = 0; k < _incomingAngles.Count; k++)
                {
                    float rawDelta = Mathf.DeltaAngle(_incomingAngles[k], f.Angle);
                    float backDelta = Mathf.Abs(rawDelta) < 6f
                        ? 0f
                        : Mathf.Repeat(rawDelta * _swimDirection, 360f);
                    if (backDelta > 0f && backDelta < closestBackGap) closestBackGap = backDelta;
                    if (backDelta >= 0f && backDelta < minGap)
                    {
                        float p = (minGap - backDelta) / minGap;
                        if (p > maxCrowdPush) maxCrowdPush = p;
                    }
                }

                // Nếu phía trước có khoảng nước trống lớn hơn phía sau, cá dẫn đầu chủ động lướt lên lấp khoảng trống
                if (count > 1 && closestFrontGap > closestBackGap + 2f)
                {
                    float spreadPush = Mathf.Clamp01((closestFrontGap - closestBackGap) / Mathf.Max(evenGap, minGap)) * 0.9f;
                    if (spreadPush > maxSpreadPush) maxSpreadPush = spreadPush;
                }

                // Chống đè đầu lên đuôi cá phía trước khi phía sau vẫn còn chỗ trống
                if (count > 1 && closestFrontGap < minGap * 0.55f && closestBackGap > closestFrontGap + 0.5f)
                {
                    brakes[i] = Mathf.Clamp01(1f - (closestFrontGap / (minGap * 0.55f))) * 0.85f;
                }
                else if (count > 1 && closestFrontGap < slotArcDeg * 0.88f && closestBackGap > closestFrontGap + 3f)
                {
                    brakes[i] = Mathf.Clamp01(1f - (closestFrontGap / (slotArcDeg * 0.88f))) * 0.45f;
                }

                crowdPushes[i] = maxCrowdPush;
                pushes[i] = maxSpreadPush;
            }

            // 2. Lan truyền sóng tăng tốc về phía trước (early-out O(N) nhờ cached frontIdxBuf/frontGapBuf từ Pass 1)
            if (count > 1)
            {
                float propRange = minGap * 1.8f;
                int maxIters = Mathf.Min(count - 1, 12);
                for (int iter = 0; iter < maxIters; iter++)
                {
                    bool changed = false;
                    for (int i = 0; i < count; i++)
                    {
                        if (pushes[i] <= 0.001f && crowdPushes[i] <= 0.001f) continue;

                        int frontIdx = frontIdxBuf[i];
                        float closestFrontGap = frontGapBuf[i];
                        if (frontIdx >= 0 && closestFrontGap < propRange)
                        {
                            float decay = Mathf.Clamp01(1f - (closestFrontGap / propRange));
                            float propagatedSpread = pushes[i] * decay * pushWaveDecay;
                            if (propagatedSpread > pushes[frontIdx])
                            {
                                pushes[frontIdx] = propagatedSpread;
                                changed = true;
                            }
                            float propagatedCrowd = crowdPushes[i] * decay * pushWaveDecay;
                            if (propagatedCrowd > crowdPushes[frontIdx])
                            {
                                crowdPushes[frontIdx] = propagatedCrowd;
                                changed = true;
                            }
                        }
                    }
                    if (!changed) break;
                }
            }

            // 3. Áp dụng vận tốc & kích thước thích ứng theo sức chứa cho từng con cá
            bool emitAngleEvents = HasPondAngleListeners;
            for (int i = 0; i < count; i++)
            {
                if (i >= _fish.Count) break;
                var f = _fish[i];
                if (f == null) continue;
                var entity = new PondFishEntity(f, i);
                float modMul = 1f;
                for (int m = 0; m < _modifiers.Count; m++)
                {
                    if (_modifiers[m] != null)
                        modMul *= _modifiers[m].EvaluateSpeedMultiplier(pondCtx, entity);
                }

                float baseAndSpread = (baseSpeed * (1f - brakes[i]) + (baseSpeed * pushes[i] * pushBoostMultiplier)) * modMul;
                float crowdModMul = modMul > 0.001f ? Mathf.Max(modMul, 0.72f) : 0f;
                float overlapSpeed = baseSpeed * crowdPushes[i] * pushBoostMultiplier * crowdModMul;
                float currentSpeed = baseAndSpread + overlapSpeed;

                float prev = f.Angle;
                float step = currentSpeed * dt;
                float next = prev + step * _swimDirection;
                if (!SuppressCheckpoint && Mathf.Repeat((cp - prev) * _swimDirection, 360f) <= step) _crossed.Add(f);
                f.Angle = Mathf.Repeat(next, 360f);
                var t = f.transform;
                t.position = PondRingPoint(f.Angle, i);
                float targetHeading = _layout.RingHeading(f.Angle, _swimDirection);
                float currHeading = t.eulerAngles.z;
                float newHeading = Mathf.MoveTowardsAngle(currHeading, targetHeading, Mathf.Max(180f, fishTurnSpeed) * dt);
                t.rotation = Quaternion.Euler(0, 0, newHeading);
                if (!f.IsSelectable && Mathf.Abs(t.localScale.x - targetScale) > 0.002f && !DOTween.IsTweening(t))
                {
                    t.localScale = Vector3.MoveTowards(t.localScale, Vector3.one * targetScale, dt * 3.5f);
                }

                for (int m = 0; m < _modifiers.Count; m++)
                {
                    _modifiers[m]?.OnFishStepAngle(pondCtx, entity, prev, f.Angle);
                }
                if (emitAngleEvents)
                {
                    GameEventBus.Raise(new PondFishPassedAngleEvent { color = f.Color, prevAngle = prev, currAngle = f.Angle });
                }
            }

            for (int i = 0; i < _crossed.Count; i++)
            {
                CheckpointCrossed?.Invoke(_crossed[i]);
            }
        }

        private static Texture2D CreateFallbackNoiseLut()
        {
            const int size = 64;
            const int period = 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "Water2D_FallbackLut",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };

            Vector2[] pts = new Vector2[period * period];
            for (int cy = 0; cy < period; cy++)
            {
                for (int cx = 0; cx < period; cx++)
                {
                    uint h = (uint)(cx * 73856093 ^ cy * 19349663 ^ 0x9E3779B9u);
                    float hx = ((h & 0xFFFFu) / 65535f);
                    float hy = (((h >> 16) & 0xFFFFu) / 65535f);
                    pts[cy * period + cx] = new Vector2(0.15f + 0.7f * hx, 0.15f + 0.7f * hy);
                }
            }

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float fy = ((y + 0.5f) / size) * period;
                int ny = Mathf.FloorToInt(fy);
                float ly = fy - ny;
                for (int x = 0; x < size; x++)
                {
                    float fx = ((x + 0.5f) / size) * period;
                    int nx = Mathf.FloorToInt(fx);
                    float lx = fx - nx;

                    float md1 = 99f, md2 = 99f;
                    Vector2 mr1 = Vector2.zero, mr2 = Vector2.zero;
                    for (int j = -1; j <= 1; j++)
                    {
                        for (int i = -1; i <= 1; i++)
                        {
                            int wx = ((nx + i) % period + period) % period;
                            int wy = ((ny + j) % period + period) % period;
                            Vector2 o = pts[wy * period + wx];
                            Vector2 r = new Vector2(i + o.x - lx, j + o.y - ly);
                            float d2 = r.sqrMagnitude;
                            if (d2 < md1) { md2 = md1; mr2 = mr1; md1 = d2; mr1 = r; }
                            else if (d2 < md2) { md2 = d2; mr2 = r; }
                        }
                    }

                    Vector2 diff = mr2 - mr1;
                    float edge = diff.sqrMagnitude > 1e-6f ? Vector2.Dot(0.5f * (mr1 + mr2), diff.normalized) : 0f;
                    float rChan = Mathf.Clamp01(edge * 4f);
                    float gChan = 0.5f + 0.25f * Mathf.Sin((fx / period) * Mathf.PI * 2f) * Mathf.Cos((fy / period) * Mathf.PI * 2f);
                    float bChan = 0.5f + 0.25f * Mathf.Cos((fx / period) * Mathf.PI * 2f + 1.1f) * Mathf.Sin((fy / period) * Mathf.PI * 2f);
                    float aChan = 0.5f + 0.5f * Mathf.Sin((fx + fy) * Mathf.PI * 2f / period);
                    pixels[y * size + x] = new Color(rChan, gChan, bChan, aChan);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
