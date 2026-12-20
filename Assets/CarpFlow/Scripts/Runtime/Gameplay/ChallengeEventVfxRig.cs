using System.Collections;
using System.Collections.Generic;
using CarpFlow.Core;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Prewarmed zero-GC VFX &amp; shader rig for the 4 Challenge Surprise Events.
    /// Frost &amp; Storm overlays render using Pond (1)'s exact wavy Sprite mask so edges match pixel-perfectly.
    /// </summary>
    public sealed class ChallengeEventVfxRig : MonoBehaviour
    {
        private const int MaxShards = 96;
        private const int MaxRings = 10;
        private const float OverlayZ = -1.8f;
        private static readonly Vector3 GateFogBaseScale = new Vector3(4.20f, 3.10f, 1f);

        private struct ShardItem
        {
            public bool Active;
            public SpriteRenderer Sr;
            public Transform Tr;
            public Vector3 Vel;
            public float Gravity;
            public float Drag;
            public float RotSpeed;
            public float StartScale;
            public float EndScaleRatio;
            public float TumblingPhase;
            public float TumblingSpeed;
            public bool UseTumble;
            public float FadeStartU;
            public bool UseSpiralSuction;
            public bool UseStormOrbit;
            public float OrbitRadiusX;
            public float OrbitRadiusY;
            public Vector3 SpiralCenter;
            public float SpiralRadius;
            public float SpiralAngle;
            public float SpiralAngularSpeed;
            public float SpiralInwardSpeed;
            public float Age;
            public float Lifetime;
            public Color BaseColor;
        }

        private struct RingItem
        {
            public bool Active;
            public SpriteRenderer Sr;
            public Transform Tr;
            public float StartScale;
            public float EndScale;
            public float Age;
            public float Duration;
            public Color BaseColor;
        }

        // Shader property IDs
        private static readonly int CausticsTexId = Shader.PropertyToID("_CausticsTex");
        private static readonly int LocalBoundsId = Shader.PropertyToID("_LocalBounds");
        private static readonly int FreezeProgressId = Shader.PropertyToID("_FreezeProgress");
        private static readonly int CrackFlashId = Shader.PropertyToID("_CrackFlash");
        private static readonly int CrackOriginId = Shader.PropertyToID("_CrackOrigin");
        private static readonly int IceSectors0Id = Shader.PropertyToID("_IceSectors0");
        private static readonly int IceSectors1Id = Shader.PropertyToID("_IceSectors1");
        private static readonly int IceSectors2Id = Shader.PropertyToID("_IceSectors2");

        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int SwirlSpeedId = Shader.PropertyToID("_SwirlSpeed");
        private static readonly int SwirlPhaseId = Shader.PropertyToID("_SwirlPhase");
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");
        private static readonly int CoreGlowId = Shader.PropertyToID("_CoreGlow");
        private static readonly int StormProgressId = Shader.PropertyToID("_StormProgress");
        private static readonly int StormPhaseId = Shader.PropertyToID("_StormPhase");
        private static readonly int CrackGlowId = Shader.PropertyToID("_CrackGlow");
        private static readonly int FlowSignId = Shader.PropertyToID("_FlowSign");
        private static readonly int FlowDirId = Shader.PropertyToID("_FlowDir");
        private static readonly int BounceFlashId = Shader.PropertyToID("_BounceFlash");

        // Shared procedural sprite cache (resource sprites live in ChallengeEventAssetCache)
        private static Mesh s_quadMesh;
        private static Sprite s_softDiscSprite;
        private static Sprite s_ringSprite;
        private static Sprite s_shardSprite;
        private static Sprite[] s_iceChunkSprites;
        private static Sprite s_frostGlintSprite;
        private static Sprite s_fogPuffSprite;
        private static Sprite s_windStreakSprite;
        private static Sprite s_dropletSprite;
        private static Sprite s_gemSprite;
        private static Sprite s_reverseGlyphSprite;
        private static Sprite s_swipeArcFallbackSprite;

        private GameController _ctrl;
        private bool _initialized;
        private bool _visualsVisible = true;
        private Transform _root;

        // Frost overlay matched to Pond (1) SpriteRenderer
        private SpriteRenderer _frostSr;
        private Material _frostMat;
        private MaterialPropertyBlock _frostMpb;
        private Vector4 _frostBounds = new Vector4(-5f, -5f, 10f, 10f);
        private Vector4 _iceSec0;
        private Vector4 _iceSec1;
        private Vector4 _iceSec2;
        private float _frostFreeze;
        private float _frostTargetFreeze;
        private float _frostFlash;
        private bool _frostShattered;
        private Vector2 _frostOriginUv = new Vector2(0.5f, 0.5f);

        // Zero-drift camera micro-shake state
        private Camera _cachedCamera;
        private Vector3 _appliedCamShakeOffset;
        private float _shakeTimeRemaining;
        private float _shakeDuration;
        private float _shakeAmplitude;
        private float _shakeFreq = 32f;
        private float _shakeSeed;
        private float _rumbleTargetAmp;
        private float _rumbleCurrentAmp;
        private float _rumbleTargetFreq = 18f;
        private float _rumbleCurrentFreq = 18f;
        private float _rumblePhase;

        // Whirlpool Vortex Quad
        private MeshRenderer _vortexMr;
        private Material _vortexMat;
        private MaterialPropertyBlock _vortexMpb;
        private Transform _vortexRoot;
        private readonly SpriteRenderer[] _vortexPips = new SpriteRenderer[3];
        private Sprite _cachedPipOn;
        private Sprite _cachedPipOff;
        private float _vortexAlpha;
        private float _vortexHitFlash;
        private float _vortexCoreGlow = 0.55f;
        private float _vortexProgress;
        private float _vortexProgressDisplay;
        private float _vortexSwirlPhase;
        private float _vortexEmitAccum;
        private float _vortexWobblePhase;

        // Storm Rim matched to Pond (1) SpriteRenderer
        private SpriteRenderer _stormSr;
        private Material _stormMat;
        private MaterialPropertyBlock _stormMpb;
        private Vector4 _stormBounds = new Vector4(-5f, -5f, 10f, 10f);
        private float _stormAlpha;
        private float _stormTargetAlpha;
        private float _stormProgress;
        private float _stormProgressDisplay;
        private float _stormPhase;
        private float _stormCrackGlow;
        private float _stormFlowSign = 1f;
        private float _stormEmitAccum;

        // Reverse Gate Mystic Fog & Tailwind Swipe Visuals
        private Transform _gateSealRoot;
        private MeshRenderer _gateFogMr;
        private Material _gateFogMat;
        private MaterialPropertyBlock _gateFogMpb;
        private float _gateFogAlpha;
        private float _gateFogTargetAlpha;
        private float _gateFogBounceFlash;
        private float _gateFogFlowDir = 1f;
        private float _gateFogEmitAccum;
        private SpriteRenderer _gateSealOrbSr;
        private SpriteRenderer _swipeHintArcSr;
        private bool _usingFigmaReverseOrb;
        private float _swipeArcTime;

        // Pools
        private ShardItem[] _shards;
        private int _shardCursor;
        private int _activeShardCount;
        private RingItem[] _rings;
        private int _ringCursor;
        private int _activeRingCount;
        private SpriteRenderer[] _pearlFlyOrbs;

        private Coroutine _hitstopRoutine;

        public void Init(GameController ctrl)
        {
            _ctrl = ctrl;
            if (_initialized) return;
            _initialized = true;

            EnsureProceduralAssets();

            var rootGo = new GameObject("ChallengeEventVfxRig");
            rootGo.transform.SetParent(transform, false);
            _root = rootGo.transform;

            BuildFrostSpriteOverlay();
            BuildVortexRig();
            BuildStormSpriteOverlay();
            BuildGateSealRig();
            BuildPools();

            HideAllImmediate();
        }

        private void OnEnable()
        {
            EventBus<ChallengeEventStartedEvent>.Subscribe(OnStartedEvent);
            EventBus<ChallengeEventProgressEvent>.Subscribe(OnProgressEvent);
            EventBus<ChallengeEventEndedEvent>.Subscribe(OnEndedEvent);
            EventBus<ChallengeGateBounceEvent>.Subscribe(OnGateBounceEvent);
            EventBus<ChallengeFrostSectorsUpdatedEvent>.Subscribe(OnFrostSectorsEvent);
        }

        private void OnDisable()
        {
            EventBus<ChallengeEventStartedEvent>.Unsubscribe(OnStartedEvent);
            EventBus<ChallengeEventProgressEvent>.Unsubscribe(OnProgressEvent);
            EventBus<ChallengeEventEndedEvent>.Unsubscribe(OnEndedEvent);
            EventBus<ChallengeGateBounceEvent>.Unsubscribe(OnGateBounceEvent);
            EventBus<ChallengeFrostSectorsUpdatedEvent>.Unsubscribe(OnFrostSectorsEvent);
            ResetCameraShakeImmediate();
        }

        private void OnStartedEvent(ChallengeEventStartedEvent e)
            => OnEventStarted(e.kind, e.worldPos, e.requiredSwimDirection);

        private void OnProgressEvent(ChallengeEventProgressEvent e)
        {
            if (e.isStepChange)
                OnEventProgress(e.kind, e.currentStep, e.targetSteps, e.worldPos);
        }

        private void OnEndedEvent(ChallengeEventEndedEvent e)
        {
            if (e.kind == ChallengeEventKind.None)
                HideAllImmediate();
            else
                OnEventEnded(e.kind, e.resolvedEarly, e.worldPos);
        }

        private void OnGateBounceEvent(ChallengeGateBounceEvent e)
            => OnGateBounce(e.worldPos);

        private void OnFrostSectorsEvent(ChallengeFrostSectorsUpdatedEvent e)
            => UpdateFrostSectors(e.sectors, e.worldPos);

        public void SetVisualsActive(bool active)
        {
            _visualsVisible = active;
            if (_root != null) _root.gameObject.SetActive(active);
        }

        /// <summary>Appends active world VFX transforms so tutorial spotlighting lifts them cleanly above DarkPanel.</summary>
        public void CollectHighlightTargets(ChallengeEventKind kind, List<Transform> outTargets)
        {
            if (outTargets == null) return;
            if (_frostSr != null && _frostSr.enabled) outTargets.Add(_frostSr.transform);
            if (_stormSr != null && _stormSr.enabled) outTargets.Add(_stormSr.transform);
            if (_gateSealRoot != null && _gateSealRoot.gameObject.activeSelf) outTargets.Add(_gateSealRoot);
            if (_swipeHintArcSr != null && _swipeHintArcSr.gameObject.activeSelf) outTargets.Add(_swipeHintArcSr.transform);
            if (_vortexRoot != null && _vortexRoot.gameObject.activeSelf) outTargets.Add(_vortexRoot);
        }

        public void HideAllImmediate()
        {
            if (_hitstopRoutine != null)
            {
                StopCoroutine(_hitstopRoutine);
                _hitstopRoutine = null;
                RestoreControllerTimeScale();
            }

            ResetCameraShakeImmediate();
            _frostFreeze = _frostTargetFreeze = _frostFlash = 0f;
            _frostShattered = false;
            _iceSec0 = _iceSec1 = _iceSec2 = Vector4.zero;
            if (_frostSr != null) _frostSr.enabled = false;

            _vortexAlpha = _vortexHitFlash = 0f;
            _vortexProgress = _vortexProgressDisplay = _vortexWobblePhase = 0f;
            _vortexSwirlPhase = 0f;
            _vortexEmitAccum = 0f;
            if (_vortexMr != null)
                _vortexMr.transform.localPosition = Vector3.zero;
            if (_vortexRoot != null)
            {
                _vortexRoot.DOKill();
                _vortexRoot.gameObject.SetActive(false);
            }

            _stormAlpha = _stormTargetAlpha = _stormProgress = _stormProgressDisplay = _stormPhase = _stormCrackGlow = 0f;
            _stormEmitAccum = 0f;
            if (_stormSr != null) _stormSr.enabled = false;

            _gateFogAlpha = _gateFogTargetAlpha = _gateFogBounceFlash = 0f;
            _gateFogEmitAccum = 0f;
            if (_gateFogMr != null)
            {
                _gateFogMr.transform.DOKill();
                _gateFogMr.transform.localScale = GateFogBaseScale;
            }
            if (_gateSealRoot != null)
            {
                _gateSealRoot.DOKill();
                _gateSealRoot.gameObject.SetActive(false);
            }
            if (_swipeHintArcSr != null)
            {
                _swipeHintArcSr.DOKill();
                _swipeHintArcSr.gameObject.SetActive(false);
            }

            if (_shards != null)
            {
                for (int i = 0; i < _shards.Length; i++)
                {
                    _shards[i].Active = false;
                    if (_shards[i].Sr != null) _shards[i].Sr.enabled = false;
                }
            }
            _activeShardCount = 0;
            if (_rings != null)
            {
                for (int i = 0; i < _rings.Length; i++)
                {
                    _rings[i].Active = false;
                    if (_rings[i].Sr != null) _rings[i].Sr.enabled = false;
                }
            }
            _activeRingCount = 0;
            if (_pearlFlyOrbs != null)
            {
                for (int i = 0; i < _pearlFlyOrbs.Length; i++)
                {
                    if (_pearlFlyOrbs[i] != null)
                    {
                        _pearlFlyOrbs[i].transform.DOKill();
                        _pearlFlyOrbs[i].enabled = false;
                    }
                }
            }
        }

        // ------------------------------------------------------------------ Event Choreography

        public void OnEventStarted(ChallengeEventKind kind, Vector3 anchorPos, int dirHint)
        {
            if (!_initialized) return;

            switch (kind)
            {
                case ChallengeEventKind.ReverseGate:
                    ShowGateSeal(anchorPos, dirHint);
                    SpawnRing(anchorPos, new Color(1f, 0.30f, 0.38f, 0.92f), 0.35f, 2.4f, 0.40f);
                    break;

                case ChallengeEventKind.FrostCurrent:
                    SyncSpriteMaskToPond(_frostSr, sortingOffset: 1, out _frostBounds);
                    _frostOriginUv = new Vector2(0.5f, 0.5f);
                    _iceSec0 = _iceSec1 = _iceSec2 = Vector4.zero;
                    _frostFreeze = 0.08f;
                    _frostTargetFreeze = 1.0f;
                    _frostFlash = 0.35f;
                    _frostShattered = false;
                    if (_frostSr != null) _frostSr.enabled = true;
                    SpawnBurstShards(PondCenterWorld(), 10, s_shardSprite, new Color(0.84f, 0.92f, 0.97f, 0.88f), 1.4f, 3.2f, 0.14f, 0.45f, 1.2f);
                    break;

                case ChallengeEventKind.WhirlpoolSeal:
                    ShowVortex(anchorPos);
                    TriggerCameraShake(0.06f, 0.14f, 24f);
                    SetAmbientRumble(0.012f, 18f);
                    SpawnRing(anchorPos, new Color(0.28f, 0.90f, 1f, 0.92f), 2.9f, 0.4f, 0.34f);
                    for (int k = 0; k < 9; k++)
                        SpawnVortexSuctionParticle(anchorPos, (k / 9f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.18f, 0.18f));
                    break;

                case ChallengeEventKind.ShrinkingPond:
                    SyncSpriteMaskToPond(_stormSr, sortingOffset: 1, out _stormBounds);
                    _stormFlowSign = dirHint >= 0 ? 1f : -1f;
                    _stormAlpha = 0f;
                    _stormTargetAlpha = 1f;
                    _stormProgress = 0f;
                    _stormProgressDisplay = 0f;
                    _stormPhase = 0f;
                    _stormCrackGlow = 0.18f;
                    _stormEmitAccum = 0f;
                    if (_stormSr != null) _stormSr.enabled = true;
                    ShowSwipeGuideArc(dirHint, new Color(0.82f, 0.66f, 1f, 0.88f));
                    TriggerCameraShake(0.05f, 0.14f, 22f);
                    SetAmbientRumble(0.010f, 16f);
                    for (int k = 0; k < 9; k++)
                        SpawnStormWindGust((k / 9f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.18f, 0.18f), 1.15f, 0.05f, 1.14f);
                    SpawnRing(PondCenterWorld(), new Color(0.68f, 0.40f, 1f, 0.82f), 4.2f, 1.8f, 0.42f);
                    break;
            }
        }

        public void UpdateFrostSectors(float[] sectors, Vector3 hitWorldPos)
        {
            if (!_initialized || sectors == null || sectors.Length < 12) return;
            _iceSec0 = new Vector4(sectors[0], sectors[1], sectors[2], sectors[3]);
            _iceSec1 = new Vector4(sectors[4], sectors[5], sectors[6], sectors[7]);
            _iceSec2 = new Vector4(sectors[8], sectors[9], sectors[10], sectors[11]);
            _frostFlash = 0.90f;
            _frostOriginUv = WorldToSpriteLocalUv(_frostSr != null ? _frostSr.transform : null, _frostBounds, hitWorldPos);

            TriggerCameraShake(0.085f, 0.11f, 34f);
            SpawnIceShatterBurst(hitWorldPos, 0.42f, 0.42f, bigSlabCount: 2, chunkCount: 5, splinterCount: 6, dustCount: 3, speedScale: 0.85f, radialFromCenter: false);
            SpawnRing(hitWorldPos, new Color(0.88f, 0.95f, 0.99f, 0.88f), 0.35f, 2.2f, 0.26f);
        }

        public void OnEventProgress(ChallengeEventKind kind, int step, int maxSteps, Vector3 worldPos)
        {
            if (!_initialized) return;
            float norm = maxSteps > 0 ? Mathf.Clamp01(step / (float)maxSteps) : 1f;

            switch (kind)
            {
                case ChallengeEventKind.WhirlpoolSeal:
                    _vortexProgress = norm;
                    _vortexHitFlash = 1.0f;
                    _vortexCoreGlow = Mathf.Lerp(0.55f, 1.0f, norm);
                    TriggerCameraShake(
                        Mathf.Lerp(0.07f, 0.17f, norm),
                        Mathf.Lerp(0.13f, 0.19f, norm),
                        Mathf.Lerp(26f, 38f, norm));
                    SetAmbientRumble(
                        Mathf.Lerp(0.012f, 0.055f, norm),
                        Mathf.Lerp(18f, 34f, norm));
                    if (_vortexRoot != null)
                    {
                        float targetS = Mathf.Lerp(1.0f, 0.78f, norm * 0.8f);
                        _vortexRoot.DOKill();
                        _vortexRoot.localScale = Vector3.one * (targetS * 1.24f);
                        _vortexRoot.DOScale(targetS, 0.22f).SetEase(Ease.OutBack);
                    }
                    UpdateVortexPips(step);
                    Vector3 vPos = _vortexRoot != null ? _vortexRoot.position : worldPos;
                    SpawnBurstShards(vPos, 14, s_dropletSprite, new Color(0.72f, 0.95f, 1f, 0.96f), 3.5f, 9.5f, 0.56f, 0.48f, 11.0f);
                    SpawnBurstShards(vPos, 6, s_frostGlintSprite, new Color(1f, 0.92f, 0.55f, 0.96f), 2.8f, 6.8f, 0.36f, 0.36f, 2.5f);
                    SpawnRing(vPos, new Color(0.45f, 0.95f, 1f, 0.92f), 0.35f, 2.4f, 0.28f);
                    SpawnRing(vPos, new Color(1f, 0.88f, 0.38f, 0.90f), 0.25f, 1.9f, 0.24f);
                    break;

                case ChallengeEventKind.ShrinkingPond:
                    _stormProgress = norm;
                    _stormCrackGlow = 0.42f;
                    TriggerCameraShake(
                        Mathf.Lerp(0.055f, 0.15f, norm),
                        Mathf.Lerp(0.13f, 0.19f, norm),
                        Mathf.Lerp(22f, 34f, norm));
                    SetAmbientRumble(
                        Mathf.Lerp(0.010f, 0.048f, norm),
                        Mathf.Lerp(16f, 32f, norm));
                    float gMix = Mathf.Lerp(0.35f, 0.90f, norm);
                    for (int k = 0; k < 7; k++)
                        SpawnStormWindGust((k / 7f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.20f, 0.20f), 1.45f + norm * 0.45f, gMix, 1.22f);
                    SpawnBurstShards(worldPos, 6, s_frostGlintSprite, new Color(1f, 0.94f, 0.64f, 0.65f), 2.2f, 5.2f, 0.30f, 0.36f, 1.8f);
                    Color ringCol = Color.Lerp(new Color(0.84f, 0.72f, 1f, 0.50f), new Color(1f, 0.90f, 0.56f, 0.56f), norm);
                    SpawnRing(worldPos, ringCol, 0.35f, 2.2f, 0.28f);
                    break;
            }
        }

        public void OnGateBounce(Vector3 portalPos)
        {
            if (!_initialized) return;
            _gateFogBounceFlash = 1.0f;
            TriggerCameraShake(0.08f, 0.12f, 32f);
            SpawnRing(portalPos, new Color(1f, 0.36f, 0.42f, 0.90f), 0.30f, 2.2f, 0.28f);
            for (int k = 0; k < 6; k++)
            {
                float a = (k / 6f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.28f, 0.28f);
                SpawnFogPuff(
                    portalPos + new Vector3(Mathf.Cos(a) * 0.45f, Mathf.Sin(a) * 0.30f, 0f),
                    new Vector3(Mathf.Cos(a) * UnityEngine.Random.Range(1.2f, 2.6f), Mathf.Sin(a) * UnityEngine.Random.Range(0.8f, 2.2f) + 0.5f, 0f),
                    new Color(0.96f, 0.38f, 0.44f, 0.62f),
                    UnityEngine.Random.Range(0.75f, 1.25f),
                    1.55f,
                    UnityEngine.Random.Range(0.45f, 0.72f));
            }
            if (_gateSealOrbSr != null)
            {
                _gateSealOrbSr.transform.DOKill(true);
                _gateSealOrbSr.transform.DOPunchRotation(new Vector3(0f, 0f, 16f), 0.22f, 8);
            }
        }

        public void OnEventEnded(ChallengeEventKind kind, bool resolvedEarly, Vector3 anchorPos)
        {
            if (!_initialized) return;

            switch (kind)
            {
                case ChallengeEventKind.ReverseGate:
                    _gateFogTargetAlpha = 0f;
                    if (_gateFogMr != null)
                    {
                        _gateFogMr.transform.DOKill();
                        _gateFogMr.transform.DOScale(new Vector3(GateFogBaseScale.x * 1.48f, GateFogBaseScale.y * 1.48f, 1f), 0.32f).SetEase(Ease.OutQuad);
                    }
                    if (resolvedEarly)
                    {
                        Vector3 gp = _ctrl != null && _ctrl.Gate != null ? _ctrl.Gate.PortalPosition : anchorPos;
                        TriggerCameraShake(0.13f, 0.20f, 30f);
                        for (int k = 0; k < 10; k++)
                        {
                            float a = (k / 10f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.22f, 0.22f);
                            Color puffCol = (k % 2 == 0)
                                ? new Color(0.45f, 0.96f, 0.90f, 0.62f)
                                : new Color(0.92f, 0.42f, 0.48f, 0.54f);
                            SpawnFogPuff(
                                gp + new Vector3(Mathf.Cos(a) * UnityEngine.Random.Range(0.25f, 0.85f), Mathf.Sin(a) * UnityEngine.Random.Range(0.15f, 0.55f), 0f),
                                new Vector3(Mathf.Cos(a) * UnityEngine.Random.Range(2.0f, 4.4f), Mathf.Sin(a) * UnityEngine.Random.Range(1.4f, 3.2f) + 0.6f, 0f),
                                puffCol,
                                UnityEngine.Random.Range(1.05f, 1.95f),
                                1.65f,
                                UnityEngine.Random.Range(0.50f, 0.85f));
                        }
                        SpawnBurstShards(gp, 14, s_shardSprite, new Color(0.26f, 0.95f, 0.86f, 1f), 2.8f, 6.4f, 0.28f, 0.52f, 2.2f);
                        SpawnRing(gp, new Color(0.24f, 0.96f, 0.86f, 0.95f), 0.45f, 3.6f, 0.42f);
                        SpawnRing(PondCenterWorld(), new Color(0.24f, 0.96f, 0.86f, 0.60f), 1.0f, 4.8f, 0.48f);
                    }
                    if (_swipeHintArcSr != null) _swipeHintArcSr.gameObject.SetActive(false);
                    break;

                case ChallengeEventKind.FrostCurrent:
                    _frostTargetFreeze = 0f;
                    _frostShattered = resolvedEarly;
                    if (resolvedEarly)
                    {
                        TriggerMicroHitstop(0.036f);
                        TriggerCameraShake(0.22f, 0.28f, 30f);
                        Vector3 pc = PondCenterWorld();
                        float rx = _ctrl != null && _ctrl.Layout != null ? _ctrl.Layout.ringRadius.x * 1.15f : 1.7f;
                        float ry = _ctrl != null && _ctrl.Layout != null ? _ctrl.Layout.ringRadius.y * 1.15f : 1.7f;
                        _frostFlash = 1.0f;
                        SpawnIceShatterBurst(pc, rx, ry, bigSlabCount: 12, chunkCount: 14, splinterCount: 18, dustCount: 12, speedScale: 1.05f, radialFromCenter: true);
                        SpawnRing(pc, new Color(0.96f, 0.98f, 1.00f, 0.95f), 0.8f, 5.6f, 0.30f);
                        SpawnRing(pc, new Color(0.82f, 0.92f, 0.97f, 0.88f), 1.2f, 7.4f, 0.44f);
                        SpawnRing(pc, new Color(0.90f, 0.95f, 0.98f, 0.50f), 1.8f, 8.8f, 0.54f);
                    }
                    break;

                case ChallengeEventKind.WhirlpoolSeal:
                    SetAmbientRumble(0f, 18f);
                    if (resolvedEarly && _vortexRoot != null)
                    {
                        TriggerMicroHitstop(0.036f);
                        TriggerCameraShake(0.24f, 0.30f, 36f);
                        Vector3 vp = _vortexRoot.position;
                        _vortexRoot.DOKill();
                        _vortexRoot.DOScale(0.15f, 0.075f).SetEase(Ease.InQuad).OnComplete(() =>
                        {
                            if (_vortexRoot != null) _vortexRoot.gameObject.SetActive(false);
                            // Explosive geyser of varied water droplets, foam chunks & golden-aqua seal glints!
                            SpawnBurstShards(vp, 14, s_dropletSprite, new Color(0.84f, 0.97f, 1f, 0.98f), 4.5f, 13.5f, 1.02f, 0.62f, 13.0f);
                            SpawnBurstShards(vp, 8, s_dropletSprite, new Color(0.32f, 0.88f, 1f, 0.94f), 3.6f, 9.8f, 0.62f, 0.52f, 11.5f);
                            SpawnBurstShards(vp, 10, s_frostGlintSprite, new Color(1f, 0.93f, 0.56f, 0.96f), 3.4f, 9.2f, 0.52f, 0.48f, 3.2f);
                            SpawnRing(vp, new Color(0.95f, 0.99f, 1f, 0.96f), 0.45f, 4.2f, 0.30f);
                            SpawnRing(vp, new Color(0.36f, 0.92f, 1f, 0.92f), 0.75f, 5.6f, 0.44f);
                            SpawnRing(vp, new Color(0.16f, 0.68f, 0.92f, 0.65f), 1.1f, 6.8f, 0.52f);
                        });
                    }
                    else if (_vortexRoot != null)
                    {
                        _vortexRoot.gameObject.SetActive(false);
                    }
                    break;

                case ChallengeEventKind.ShrinkingPond:
                    SetAmbientRumble(0f, 16f);
                    _stormTargetAlpha = 0f;
                    if (_swipeHintArcSr != null) _swipeHintArcSr.gameObject.SetActive(false);
                    if (resolvedEarly)
                    {
                        TriggerMicroHitstop(0.032f);
                        TriggerCameraShake(0.22f, 0.28f, 34f);
                        Vector3 pc = PondCenterWorld();
                        for (int k = 0; k < 16; k++)
                            SpawnStormWindGust((k / 16f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.16f, 0.16f), 2.0f, 1.0f, 1.35f);
                        SpawnBurstShards(pc, 16, s_shardSprite, new Color(1f, 0.90f, 0.42f, 1f), 3.6f, 8.8f, 0.38f, 0.52f, 2.4f);
                        SpawnRing(pc, new Color(1f, 0.90f, 0.40f, 0.95f), 1.2f, 6.8f, 0.40f);
                        SpawnRing(pc, new Color(1f, 0.97f, 0.78f, 0.68f), 1.8f, 8.4f, 0.52f);
                        LaunchDragonPearlRewards();
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ Per-Frame Update

        private void Update()
        {
            if (!_initialized || !_visualsVisible) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            if (dt > 0.05f) dt = 0.05f;

            UpdateFrostOverlay(dt);
            UpdateVortexQuad(dt);
            UpdateStormOverlay(dt);
            UpdateGateAndArc(dt);
            UpdateShards(dt);
            UpdateRings(dt);
            UpdateCameraShake(dt);
        }

        private void UpdateFrostOverlay(float dt)
        {
            if (_frostSr == null || !_frostSr.enabled) return;

            float clearSpeed = (_frostShattered && _frostTargetFreeze <= 0f) ? 14.0f : 6.0f;
            _frostFreeze = Mathf.MoveTowards(_frostFreeze, _frostTargetFreeze, dt * (_frostTargetFreeze > _frostFreeze ? 2.6f : clearSpeed));
            _frostFlash = Mathf.MoveTowards(_frostFlash, 0f, dt * 4.2f);

            if (_frostFreeze <= 0.001f && _frostTargetFreeze <= 0.001f)
            {
                _frostSr.enabled = false;
                return;
            }

            _frostMpb ??= new MaterialPropertyBlock();
            _frostSr.GetPropertyBlock(_frostMpb);
            _frostMpb.SetVector(LocalBoundsId, _frostBounds);
            _frostMpb.SetFloat(FreezeProgressId, _frostFreeze);
            _frostMpb.SetFloat(CrackFlashId, _frostFlash);
            _frostMpb.SetVector(CrackOriginId, new Vector4(_frostOriginUv.x, _frostOriginUv.y, 0f, 0f));
            _frostMpb.SetVector(IceSectors0Id, _iceSec0);
            _frostMpb.SetVector(IceSectors1Id, _iceSec1);
            _frostMpb.SetVector(IceSectors2Id, _iceSec2);
            _frostSr.SetPropertyBlock(_frostMpb);
        }

        private void UpdateVortexQuad(float dt)
        {
            if (_vortexRoot == null || !_vortexRoot.gameObject.activeSelf || _vortexMr == null) return;
            _vortexAlpha = Mathf.MoveTowards(_vortexAlpha, 1f, dt * 4.5f);
            _vortexHitFlash = Mathf.MoveTowards(_vortexHitFlash, 0f, dt * 5.0f);
            _vortexProgressDisplay = Mathf.MoveTowards(_vortexProgressDisplay, _vortexProgress, dt * 2.2f);
            _vortexWobblePhase += dt * Mathf.Lerp(12f, 26f, _vortexProgressDisplay);

            // Escalating local tremor & straining wobble so force visibly builds per hit
            float wobbleAmp = Mathf.Lerp(0.025f, 0.065f, _vortexProgressDisplay);
            float wobble = 1f + Mathf.Sin(_vortexWobblePhase) * wobbleAmp;
            float baseQuad = 2.85f * wobble;
            _vortexMr.transform.localScale = new Vector3(baseQuad, baseQuad, 1f);

            float jitterAmp = Mathf.Lerp(0.012f, 0.055f, _vortexProgressDisplay);
            _vortexMr.transform.localPosition = new Vector3(
                Mathf.Sin(_vortexWobblePhase * 1.37f) * jitterAmp,
                Mathf.Cos(_vortexWobblePhase * 1.63f) * jitterAmp,
                0f);

            float swirlSpeed = 8.5f + _vortexCoreGlow * 6.5f + _vortexHitFlash * 5.0f;
            _vortexSwirlPhase += dt * swirlSpeed;

            _vortexMpb ??= new MaterialPropertyBlock();
            _vortexMpb.SetFloat(AlphaId, _vortexAlpha);
            _vortexMpb.SetFloat(SwirlSpeedId, swirlSpeed);
            _vortexMpb.SetFloat(SwirlPhaseId, _vortexSwirlPhase);
            _vortexMpb.SetFloat(HitFlashId, _vortexHitFlash);
            _vortexMpb.SetFloat(CoreGlowId, _vortexCoreGlow);
            _vortexMr.SetPropertyBlock(_vortexMpb);

            // Continuous inward-spiraling suction water streaks & foam spray (zero-GC, mobile-tuned)
            _vortexEmitAccum += dt * (13f + _vortexCoreGlow * 4f);
            while (_vortexEmitAccum >= 1f)
            {
                _vortexEmitAccum -= 1f;
                SpawnVortexSuctionParticle(_vortexRoot.position, UnityEngine.Random.Range(0f, Mathf.PI * 2f));
            }
        }

        private void UpdateStormOverlay(float dt)
        {
            if (_stormSr == null || !_stormSr.enabled) return;
            _stormAlpha = Mathf.MoveTowards(_stormAlpha, _stormTargetAlpha, dt * (_stormTargetAlpha > _stormAlpha ? 2.8f : 4.2f));
            _stormProgressDisplay = Mathf.MoveTowards(_stormProgressDisplay, _stormProgress, dt * 1.6f);
            _stormCrackGlow = Mathf.MoveTowards(_stormCrackGlow, 0f, dt * 2.0f);

            if (_stormAlpha <= 0.001f && _stormTargetAlpha <= 0.001f)
            {
                _stormSr.enabled = false;
                return;
            }

            _stormPhase += dt * (0.45f + _stormProgressDisplay * 0.28f + _stormCrackGlow * 0.16f);

            _stormMpb ??= new MaterialPropertyBlock();
            _stormSr.GetPropertyBlock(_stormMpb);
            _stormMpb.SetVector(LocalBoundsId, _stormBounds);
            _stormMpb.SetFloat(AlphaId, _stormAlpha);
            _stormMpb.SetFloat(StormProgressId, _stormProgressDisplay);
            _stormMpb.SetFloat(StormPhaseId, _stormPhase);
            _stormMpb.SetFloat(CrackGlowId, _stormCrackGlow);
            _stormMpb.SetFloat(FlowSignId, _stormFlowSign);
            _stormSr.SetPropertyBlock(_stormMpb);

            if (_stormTargetAlpha > 0.01f && _stormAlpha > 0.15f)
            {
                _stormEmitAccum += dt * (11f + _stormProgress * 6f);
                while (_stormEmitAccum >= 1f)
                {
                    _stormEmitAccum -= 1f;
                    SpawnStormWindGust(
                        UnityEngine.Random.Range(0f, Mathf.PI * 2f),
                        1f + _stormProgress * 0.65f,
                        Mathf.Clamp01(_stormProgress * 0.75f + _stormCrackGlow * 0.4f),
                        1f);
                }
            }
        }

        private void UpdateGateAndArc(float dt)
        {
            if (_gateSealRoot != null && _gateSealRoot.gameObject.activeSelf)
            {
                float rampSpeed = _gateFogTargetAlpha > _gateFogAlpha ? 3.2f : 4.5f;
                _gateFogAlpha = Mathf.MoveTowards(_gateFogAlpha, _gateFogTargetAlpha, dt * rampSpeed);
                _gateFogBounceFlash = Mathf.MoveTowards(_gateFogBounceFlash, 0f, dt * 3.6f);

                if (_gateFogMr != null)
                {
                    _gateFogMpb ??= new MaterialPropertyBlock();
                    _gateFogMpb.SetFloat(AlphaId, _gateFogAlpha);
                    _gateFogMpb.SetFloat(FlowDirId, _gateFogFlowDir);
                    _gateFogMpb.SetFloat(BounceFlashId, _gateFogBounceFlash);
                    _gateFogMr.SetPropertyBlock(_gateFogMpb);
                }

                // Rich drifting mystic crimson-plum fog wisps around the gate (lower count for mobile overdraw)
                if (_gateFogTargetAlpha > 0.01f && _gateFogAlpha > 0.25f)
                {
                    _gateFogEmitAccum += dt * 2.8f;
                    while (_gateFogEmitAccum >= 1f)
                    {
                        _gateFogEmitAccum -= 1f;
                        Vector3 gp = _gateSealRoot.position;
                        float side = UnityEngine.Random.Range(-1.40f, 1.40f);
                        float lift = UnityEngine.Random.Range(-0.48f, 0.60f);
                        Color wispCol = (UnityEngine.Random.value < 0.45f)
                            ? new Color(0.95f, 0.42f, 0.48f, 0.46f)
                            : new Color(0.56f, 0.13f, 0.27f, 0.50f);
                        SpawnFogPuff(
                            gp + new Vector3(side, lift, 0f),
                            new Vector3(_gateFogFlowDir * UnityEngine.Random.Range(0.28f, 0.72f), UnityEngine.Random.Range(0.25f, 0.65f), 0f),
                            wispCol,
                            UnityEngine.Random.Range(1.05f, 1.65f),
                            1.38f,
                            UnityEngine.Random.Range(0.85f, 1.35f));
                    }
                }

                if (_gateFogAlpha <= 0.001f && _gateFogTargetAlpha <= 0.001f)
                {
                    _gateSealRoot.gameObject.SetActive(false);
                }
            }
            if (_swipeHintArcSr != null && _swipeHintArcSr.gameObject.activeSelf)
            {
                _swipeArcTime += dt;
                Color c = _swipeHintArcSr.color;
                c.a = 0.55f + 0.35f * Mathf.Sin(_swipeArcTime * 4.5f);
                _swipeHintArcSr.color = c;
            }
        }

        private void UpdateShards(float dt)
        {
            if (_shards == null || _activeShardCount <= 0) return;
            int remaining = _activeShardCount;
            for (int i = 0; i < _shards.Length && remaining > 0; i++)
            {
                ref var s = ref _shards[i];
                if (!s.Active) continue;
                remaining--;

                s.Age += dt;
                float u = s.Age / s.Lifetime;
                if (u >= 1f)
                {
                    s.Active = false;
                    s.Sr.enabled = false;
                    _activeShardCount = Mathf.Max(0, _activeShardCount - 1);
                    continue;
                }

                if (s.UseSpiralSuction)
                {
                    s.SpiralRadius -= s.SpiralInwardSpeed * dt;
                    if (s.SpiralRadius <= 0.10f)
                    {
                        s.Active = false;
                        s.Sr.enabled = false;
                        _activeShardCount = Mathf.Max(0, _activeShardCount - 1);
                        continue;
                    }
                    float angVel = s.SpiralAngularSpeed * (1.25f / Mathf.Max(0.24f, s.SpiralRadius));
                    s.SpiralAngle += angVel * dt;
                    float ca = Mathf.Cos(s.SpiralAngle);
                    float sa = Mathf.Sin(s.SpiralAngle);
                    s.Tr.position = new Vector3(
                        s.SpiralCenter.x + ca * s.SpiralRadius,
                        s.SpiralCenter.y + sa * s.SpiralRadius,
                        s.SpiralCenter.z);

                    // Tangent direction stretched like rushing suction water streak
                    float tanDeg = Mathf.Atan2(ca * angVel - sa * s.SpiralInwardSpeed, -sa * angVel - ca * s.SpiralInwardSpeed) * Mathf.Rad2Deg;
                    s.Tr.rotation = Quaternion.Euler(0f, 0f, tanDeg);

                    float sc = s.StartScale * Mathf.Lerp(1.0f, s.EndScaleRatio, u);
                    s.Tr.localScale = new Vector3(sc * 1.65f, sc * 0.52f, 1f);
                }
                else if (s.UseStormOrbit)
                {
                    s.SpiralAngle += s.SpiralAngularSpeed * dt;
                    float flutter = Mathf.Sin(s.Age * 9.5f + s.TumblingPhase) * 0.09f;
                    float rx = s.OrbitRadiusX + flutter;
                    float ry = s.OrbitRadiusY + flutter;
                    float ca = Mathf.Cos(s.SpiralAngle);
                    float sa = Mathf.Sin(s.SpiralAngle);
                    s.Tr.position = new Vector3(
                        s.SpiralCenter.x + ca * rx,
                        s.SpiralCenter.y + sa * ry,
                        s.SpiralCenter.z);

                    float sign = s.SpiralAngularSpeed >= 0f ? 1f : -1f;
                    float tx = -sa * rx * sign;
                    float ty = ca * ry * sign;
                    s.Tr.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(ty, tx) * Mathf.Rad2Deg);

                    float sc = s.StartScale * Mathf.Lerp(1.0f, s.EndScaleRatio, u);
                    s.Tr.localScale = new Vector3(sc * 1.85f, sc * 0.55f, 1f);
                }
                else
                {
                    float damp = 1f / (1f + s.Drag * dt);
                    s.Vel.x *= damp;
                    s.Vel.y = s.Vel.y * damp - s.Gravity * dt;
                    s.Tr.position += s.Vel * dt;
                    s.Tr.Rotate(0f, 0f, s.RotSpeed * dt);

                    float sc = s.StartScale * (u < 0.14f
                        ? Mathf.Lerp(0.45f, 1.12f, u / 0.14f)
                        : Mathf.Lerp(1.12f, s.EndScaleRatio, (u - 0.14f) / 0.86f));
                    float scaleY = sc;
                    if (s.UseTumble)
                    {
                        s.TumblingPhase += s.TumblingSpeed * dt;
                        scaleY = sc * Mathf.Lerp(0.32f, 1.0f, Mathf.Abs(Mathf.Cos(s.TumblingPhase)));
                    }
                    s.Tr.localScale = new Vector3(sc, scaleY, 1f);
                }

                float alphaMul;
                if (s.UseStormOrbit)
                {
                    float fadeIn = SmoothStep01(0f, 0.15f, u);
                    float fadeOut = u <= s.FadeStartU ? 1f : 1f - SmoothStep01(s.FadeStartU, 1f, u);
                    alphaMul = fadeIn * fadeOut;
                }
                else if (s.FadeStartU > 0.01f)
                {
                    alphaMul = u <= s.FadeStartU ? 1f : 1f - SmoothStep01(s.FadeStartU, 1f, u);
                }
                else
                {
                    alphaMul = 1f - u * u;
                }
                Color c = s.BaseColor;
                c.a = s.BaseColor.a * alphaMul;
                s.Sr.color = c;
            }
        }

        private void UpdateRings(float dt)
        {
            if (_rings == null || _activeRingCount <= 0) return;
            int remaining = _activeRingCount;
            for (int i = 0; i < _rings.Length && remaining > 0; i++)
            {
                ref var r = ref _rings[i];
                if (!r.Active) continue;
                remaining--;

                r.Age += dt;
                float u = r.Age / r.Duration;
                if (u >= 1f)
                {
                    r.Active = false;
                    r.Sr.enabled = false;
                    _activeRingCount = Mathf.Max(0, _activeRingCount - 1);
                    continue;
                }

                float omt = 1f - u;
                float ease = 1f - omt * omt * omt;
                float sc = Mathf.Lerp(r.StartScale, r.EndScale, ease);
                r.Tr.localScale = new Vector3(sc, sc, 1f);

                Color c = r.BaseColor;
                c.a = r.BaseColor.a * omt * omt;
                r.Sr.color = c;
            }
        }

        // ------------------------------------------------------------------ Setup Helpers

        private void BuildFrostSpriteOverlay()
        {
            var shader = Resources.Load<Shader>("Shaders/S_Pond_FrostOverlay");
            if (shader == null) return;

            var go = new GameObject("FrostSpriteMaskOverlay", typeof(SpriteRenderer));
            go.transform.SetParent(_root, false);
            _frostMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            TryCopyCausticsLut(_frostMat);

            _frostSr = go.GetComponent<SpriteRenderer>();
            _frostSr.sharedMaterial = _frostMat;
            _frostSr.sprite = s_softDiscSprite;
            _frostSr.sortingOrder = SortOrder.PondFish + 1;
            _frostSr.enabled = false;
        }

        private void BuildVortexRig()
        {
            var shader = Resources.Load<Shader>("Shaders/S_Vortex_Swirl");
            _vortexRoot = new GameObject("WhirlpoolVortexRig").transform;
            _vortexRoot.SetParent(_root, false);

            if (shader != null)
            {
                var quad = new GameObject("VortexQuad", typeof(MeshFilter), typeof(MeshRenderer));
                quad.transform.SetParent(_vortexRoot, false);
                quad.transform.localScale = new Vector3(2.85f, 2.85f, 1f);
                quad.GetComponent<MeshFilter>().sharedMesh = s_quadMesh;
                _vortexMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                _vortexMr = quad.GetComponent<MeshRenderer>();
                _vortexMr.sharedMaterial = _vortexMat;
                _vortexMr.sortingOrder = SortOrder.PondFish + 3;
                StripUnusedMeshRendererFeatures(_vortexMr);
            }

            _cachedPipOn = LoadChallengeSprite("evt_pip_gold", Vector4.zero);
            _cachedPipOff = LoadChallengeSprite("evt_pip_off", Vector4.zero);
            Sprite pipOff = _cachedPipOff ?? s_softDiscSprite;
            for (int i = 0; i < 3; i++)
            {
                var pipGo = new GameObject($"VortexPip_{i}", typeof(SpriteRenderer));
                pipGo.transform.SetParent(_vortexRoot, false);
                pipGo.transform.localPosition = new Vector3((i - 1) * 0.30f, -1.16f, 0f);
                pipGo.transform.localScale = Vector3.one * (pipOff == s_softDiscSprite ? 0.24f : 0.66f);
                var sr = pipGo.GetComponent<SpriteRenderer>();
                sr.sprite = pipOff;
                sr.sortingOrder = SortOrder.Highlight + 3;
                _vortexPips[i] = sr;
            }
            _vortexRoot.gameObject.SetActive(false);
        }

        private void BuildStormSpriteOverlay()
        {
            var shader = Resources.Load<Shader>("Shaders/S_Pond_StormRim");
            if (shader == null) return;

            var go = new GameObject("StormRimSpriteOverlay", typeof(SpriteRenderer));
            go.transform.SetParent(_root, false);
            _stormMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };

            _stormSr = go.GetComponent<SpriteRenderer>();
            _stormSr.sharedMaterial = _stormMat;
            _stormSr.sprite = s_softDiscSprite;
            _stormSr.sortingOrder = SortOrder.PondFish + 1;
            _stormSr.enabled = false;
        }

        private void BuildGateSealRig()
        {
            _gateSealRoot = new GameObject("ReverseGateSealRig").transform;
            _gateSealRoot.SetParent(_root, false);

            var fogShader = Resources.Load<Shader>("Shaders/S_Gate_SealFog");
            if (fogShader != null)
            {
                var fogGo = new GameObject("SealFogQuad", typeof(MeshFilter), typeof(MeshRenderer));
                fogGo.transform.SetParent(_gateSealRoot, false);
                fogGo.transform.localPosition = new Vector3(0f, 0.15f, 0f);
                fogGo.transform.localScale = GateFogBaseScale;
                fogGo.GetComponent<MeshFilter>().sharedMesh = s_quadMesh;
                _gateFogMat = new Material(fogShader) { hideFlags = HideFlags.HideAndDontSave };
                _gateFogMr = fogGo.GetComponent<MeshRenderer>();
                _gateFogMr.sharedMaterial = _gateFogMat;
                _gateFogMr.sortingOrder = SortOrder.Gate + 1;
                StripUnusedMeshRendererFeatures(_gateFogMr);
            }

            Sprite figmaOrb = LoadChallengeSprite("evt_orb_reverse", Vector4.zero);
            _usingFigmaReverseOrb = figmaOrb != null;

            var orbGo = new GameObject("SealOrb", typeof(SpriteRenderer));
            orbGo.transform.SetParent(_gateSealRoot, false);
            orbGo.transform.localPosition = new Vector3(0f, 1.02f, 0f);
            var orbSr = orbGo.GetComponent<SpriteRenderer>();
            if (_usingFigmaReverseOrb)
            {
                orbGo.transform.localScale = Vector3.one * 0.78f;
                orbSr.sprite = figmaOrb;
                orbSr.color = Color.white;
                orbSr.sortingOrder = SortOrder.Gate + 2;
                _gateSealOrbSr = orbSr;
            }
            else
            {
                orbGo.transform.localScale = new Vector3(0.62f, 0.62f, 1f);
                orbSr.sprite = s_softDiscSprite;
                orbSr.color = new Color(0.95f, 0.22f, 0.30f, 0.98f);
                orbSr.sortingOrder = SortOrder.Gate + 2;

                var glyphGo = new GameObject("ReverseGlyph", typeof(SpriteRenderer));
                glyphGo.transform.SetParent(orbGo.transform, false);
                glyphGo.transform.localScale = Vector3.one * 0.72f;
                _gateSealOrbSr = glyphGo.GetComponent<SpriteRenderer>();
                _gateSealOrbSr.sprite = s_reverseGlyphSprite;
                _gateSealOrbSr.color = new Color(1f, 0.92f, 0.45f, 1f);
                _gateSealOrbSr.sortingOrder = SortOrder.Gate + 3;
            }

            Sprite arcSprite = LoadChallengeSprite("evt_swipe_arc", Vector4.zero) ?? s_swipeArcFallbackSprite;
            var arcGo = new GameObject("SwipeGuideArc", typeof(SpriteRenderer));
            arcGo.transform.SetParent(_root, false);
            _swipeHintArcSr = arcGo.GetComponent<SpriteRenderer>();
            _swipeHintArcSr.sprite = arcSprite;
            _swipeHintArcSr.sortingOrder = SortOrder.PondFish + 2;
            arcGo.SetActive(false);

            _gateSealRoot.gameObject.SetActive(false);
        }

        private void BuildPools()
        {
            _shards = new ShardItem[MaxShards];
            for (int i = 0; i < MaxShards; i++)
            {
                var go = new GameObject($"EvtShard_{i}", typeof(SpriteRenderer));
                go.transform.SetParent(_root, false);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sortingOrder = SortOrder.Highlight;
                sr.enabled = false;
                _shards[i] = new ShardItem { Sr = sr, Tr = go.transform };
            }

            _rings = new RingItem[MaxRings];
            for (int i = 0; i < MaxRings; i++)
            {
                var go = new GameObject($"EvtRing_{i}", typeof(SpriteRenderer));
                go.transform.SetParent(_root, false);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = s_ringSprite;
                sr.sortingOrder = SortOrder.Highlight;
                sr.enabled = false;
                _rings[i] = new RingItem { Sr = sr, Tr = go.transform };
            }

            _pearlFlyOrbs = new SpriteRenderer[2];
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject($"EvtPearlOrb_{i}", typeof(SpriteRenderer));
                go.transform.SetParent(_root, false);
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = s_gemSprite;
                sr.color = new Color(1f, 0.88f, 0.35f, 1f);
                sr.sortingOrder = SortOrder.Highlight + 5;
                sr.enabled = false;
                _pearlFlyOrbs[i] = sr;
            }
        }

        private void TryCopyCausticsLut(Material mat)
        {
            if (mat == null || _ctrl == null || _ctrl.Pond == null || _ctrl.Pond.WaterRenderer == null) return;
            var waterMat = _ctrl.Pond.WaterRenderer.sharedMaterial;
            if (waterMat != null && waterMat.HasProperty(CausticsTexId))
            {
                var lut = waterMat.GetTexture(CausticsTexId);
                if (lut != null) mat.SetTexture(CausticsTexId, lut);
            }
        }

        private void SyncSpriteMaskToPond(SpriteRenderer targetSr, int sortingOffset, out Vector4 boundsVec)
        {
            boundsVec = new Vector4(-5f, -5f, 10f, 10f);
            if (targetSr == null) return;

            if (_ctrl != null && _ctrl.Pond != null && _ctrl.Pond.WaterRenderer is SpriteRenderer waterSr && waterSr.sprite != null)
            {
                targetSr.sprite = waterSr.sprite;
                targetSr.sortingLayerID = waterSr.sortingLayerID;
                targetSr.sortingOrder = SortOrder.PondFish + sortingOffset;
                var wp = waterSr.transform.position;
                targetSr.transform.position = new Vector3(wp.x, wp.y, Mathf.Min(wp.z, OverlayZ));
                targetSr.transform.rotation = waterSr.transform.rotation;
                targetSr.transform.localScale = waterSr.transform.lossyScale;

                Bounds b = waterSr.sprite.bounds;
                boundsVec = new Vector4(b.min.x, b.min.y, b.size.x, b.size.y);
            }
            else if (_ctrl != null && _ctrl.Layout != null)
            {
                var l = _ctrl.Layout;
                targetSr.sprite = s_softDiscSprite;
                targetSr.transform.position = new Vector3(l.pondCenter.x, l.pondCenter.y, OverlayZ);
                targetSr.transform.rotation = Quaternion.identity;
                targetSr.transform.localScale = new Vector3(l.ringRadius.x * 3.8f, l.ringRadius.y * 3.8f, 1f);
                Bounds b = s_softDiscSprite.bounds;
                boundsVec = new Vector4(b.min.x, b.min.y, b.size.x, b.size.y);
            }
        }

        private void ShowGateSeal(Vector3 portalPos, int requiredDir)
        {
            if (_gateSealRoot == null) return;
            _gateSealRoot.position = new Vector3(portalPos.x, portalPos.y, Mathf.Min(portalPos.z, OverlayZ));
            _gateSealRoot.localScale = Vector3.one * 0.86f;
            _gateSealRoot.gameObject.SetActive(true);
            _gateSealRoot.DOKill();
            _gateSealRoot.DOScale(1f, 0.36f).SetEase(Ease.OutQuad);

            _gateFogAlpha = 0f;
            _gateFogTargetAlpha = 1f;
            _gateFogFlowDir = requiredDir >= 0 ? 1f : -1f;
            _gateFogBounceFlash = 0.45f;
            _gateFogEmitAccum = 0f;
            if (_gateFogMr != null)
            {
                _gateFogMr.transform.DOKill();
                _gateFogMr.transform.localScale = GateFogBaseScale;
            }

            if (_gateSealOrbSr != null && !_usingFigmaReverseOrb)
            {
                _gateSealOrbSr.flipX = requiredDir > 0;
            }
            ShowSwipeGuideArc(requiredDir, new Color(0.24f, 0.96f, 0.86f, 0.88f));
        }

        private void ShowSwipeGuideArc(int flowDir, Color tint)
        {
            if (_swipeHintArcSr == null || _ctrl == null || _ctrl.Layout == null) return;
            _swipeArcTime = 0f;
            var l = _ctrl.Layout;
            _swipeHintArcSr.transform.position = new Vector3(l.pondCenter.x, l.pondCenter.y - l.ringRadius.y * 1.05f, OverlayZ);
            float baseScale = _swipeHintArcSr.sprite == s_swipeArcFallbackSprite ? 1.55f : 0.84f;
            float baseY = _swipeHintArcSr.sprite == s_swipeArcFallbackSprite ? 0.75f : 0.84f;
            _swipeHintArcSr.transform.localScale = new Vector3(flowDir >= 0 ? baseScale : -baseScale, baseY, 1f);
            _swipeHintArcSr.color = tint;
            _swipeHintArcSr.gameObject.SetActive(true);
        }

        private void ShowVortex(Vector3 headWorldPos)
        {
            if (_vortexRoot == null) return;
            _vortexAlpha = 0f;
            _vortexHitFlash = 0.65f;
            _vortexCoreGlow = 0.55f;
            _vortexProgress = _vortexProgressDisplay = _vortexWobblePhase = 0f;
            _vortexSwirlPhase = 0f;
            _vortexEmitAccum = 0f;
            if (_vortexMr != null)
                _vortexMr.transform.localPosition = Vector3.zero;
            _vortexRoot.position = new Vector3(headWorldPos.x, headWorldPos.y, Mathf.Min(headWorldPos.z, OverlayZ));
            _vortexRoot.localScale = Vector3.zero;
            _vortexRoot.gameObject.SetActive(true);
            _vortexRoot.DOKill();
            _vortexRoot.DOScale(1f, 0.34f).SetEase(Ease.OutBack);
            UpdateVortexPips(0);
        }

        private void UpdateVortexPips(int hitCount)
        {
            for (int i = 0; i < _vortexPips.Length; i++)
            {
                if (_vortexPips[i] == null) continue;
                bool filled = i < hitCount;
                if (_cachedPipOn != null && _cachedPipOff != null)
                {
                    _vortexPips[i].sprite = filled ? _cachedPipOn : _cachedPipOff;
                    _vortexPips[i].color = Color.white;
                }
                else
                {
                    _vortexPips[i].color = filled
                        ? new Color(1f, 0.88f, 0.35f, 1f)
                        : new Color(0.18f, 0.30f, 0.52f, 0.90f);
                }
            }
        }

        private void LaunchDragonPearlRewards()
        {
            if (_pearlFlyOrbs == null || _ctrl == null || _ctrl.Layout == null) return;
            Vector3 startCenter = PondCenterWorld();
            Vector3 target = startCenter + new Vector3(0f, 3.2f, 0f);

            for (int i = 0; i < _pearlFlyOrbs.Length; i++)
            {
                var sr = _pearlFlyOrbs[i];
                if (sr == null) continue;
                Vector3 p0 = startCenter + new Vector3((i == 0 ? -1f : 1f) * 1.4f, -0.3f, OverlayZ);
                sr.transform.DOKill();
                sr.transform.position = p0;
                sr.transform.localScale = Vector3.one * 0.48f;
                sr.color = new Color(1f, 0.88f, 0.35f, 1f);
                sr.enabled = true;

                Vector3 ctrlPt = (p0 + target) * 0.5f + new Vector3((i == 0 ? -1f : 1f) * 1.2f, 0.5f, 0f);
                DOVirtual.Float(0f, 1f, 0.52f, u =>
                {
                    if (sr == null) return;
                    float omt = 1f - u;
                    sr.transform.position = (omt * omt) * p0 + (2f * omt * u) * ctrlPt + (u * u) * target;
                    sr.transform.localScale = Vector3.one * Mathf.Lerp(0.48f, 0.22f, u);
                })
                .SetDelay(i * 0.08f)
                .SetEase(Ease.InQuad)
                .SetUpdate(true)
                .OnComplete(() =>
                {
                    if (sr != null) sr.enabled = false;
                });
            }
        }

        private static void StripUnusedMeshRendererFeatures(MeshRenderer mr)
        {
            if (mr == null) return;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        private ref ShardItem AcquireShard()
        {
            ref var s = ref _shards[_shardCursor];
            _shardCursor = (_shardCursor + 1) % _shards.Length;
            if (!s.Active) _activeShardCount++;
            s.Active = true;
            return ref s;
        }

        private ref RingItem AcquireRing()
        {
            ref var r = ref _rings[_ringCursor];
            _ringCursor = (_ringCursor + 1) % _rings.Length;
            if (!r.Active) _activeRingCount++;
            r.Active = true;
            return ref r;
        }

        private void SpawnBurstShards(Vector3 pos, int count, Sprite sprite, Color col, float minSpd, float maxSpd, float startScale, float life, float gravity)
        {
            if (_shards == null) return;
            for (int n = 0; n < count; n++)
            {
                ref var s = ref AcquireShard();

                float ang = (n / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.25f, 0.25f);
                float spd = UnityEngine.Random.Range(minSpd, maxSpd);

                s.Age = 0f;
                s.Lifetime = life * UnityEngine.Random.Range(0.85f, 1.18f);
                s.StartScale = startScale * UnityEngine.Random.Range(0.75f, 1.28f);
                s.Gravity = gravity;
                s.Drag = 2.4f;
                s.RotSpeed = UnityEngine.Random.Range(-320f, 320f);
                s.EndScaleRatio = 0.05f;
                s.UseTumble = false;
                s.UseSpiralSuction = false;
                s.UseStormOrbit = false;
                s.FadeStartU = 0f;
                s.Vel = new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd + 0.6f, 0f);
                s.BaseColor = col;

                s.Sr.sprite = sprite;
                s.Sr.sortingOrder = SortOrder.Highlight;
                s.Sr.color = col;
                s.Sr.enabled = true;
                s.Tr.position = new Vector3(pos.x, pos.y, Mathf.Min(pos.z, OverlayZ)) + new Vector3(UnityEngine.Random.Range(-0.18f, 0.18f), UnityEngine.Random.Range(-0.15f, 0.15f), 0f);
                s.Tr.rotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
                s.Tr.localScale = Vector3.one * s.StartScale;
            }
        }

        private static readonly Color[] IceChunkPalette =
        {
            new Color(0.96f, 0.98f, 1.00f, 0.96f), // frosted ice white
            new Color(0.84f, 0.92f, 0.97f, 0.92f), // natural pale lake ice
            new Color(0.73f, 0.85f, 0.92f, 0.88f), // cool deep glacial ice
        };

        private static readonly int[] ChunkShapeIndices = { 0, 2, 3 };

        private void SpawnIceShatterBurst(
            Vector3 center,
            float radiusX,
            float radiusY,
            int bigSlabCount,
            int chunkCount,
            int splinterCount,
            int dustCount,
            float speedScale,
            bool radialFromCenter)
        {
            if (_shards == null) return;
            if (s_iceChunkSprites == null) EnsureProceduralAssets();
            float z = Mathf.Min(center.z, OverlayZ - 0.15f);

            // 1) Big broken ice slabs (~1.4-2.3 world units wide on final pond shatter!)
            for (int n = 0; n < bigSlabCount; n++)
            {
                Vector3 spawnPos;
                float ang;
                if (radialFromCenter)
                {
                    float baseAng = (n / (float)Mathf.Max(1, bigSlabCount)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.20f, 0.20f);
                    float r = Mathf.Sqrt(UnityEngine.Random.Range(0.08f, 0.92f));
                    spawnPos = new Vector3(
                        center.x + Mathf.Cos(baseAng) * radiusX * r,
                        center.y + Mathf.Sin(baseAng) * radiusY * r,
                        z);
                    ang = baseAng + UnityEngine.Random.Range(-0.28f, 0.28f);
                }
                else
                {
                    ang = (n / (float)Mathf.Max(1, bigSlabCount)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.45f, 0.45f);
                    spawnPos = new Vector3(
                        center.x + UnityEngine.Random.Range(-radiusX * 0.8f, radiusX * 0.8f),
                        center.y + UnityEngine.Random.Range(-radiusY * 0.8f, radiusY * 0.8f),
                        z);
                }

                float spd = (radialFromCenter ? UnityEngine.Random.Range(4.6f, 9.2f) : UnityEngine.Random.Range(3.8f, 7.2f)) * speedScale;
                float scale = radialFromCenter
                    ? UnityEngine.Random.Range(1.25f, 2.05f)
                    : UnityEngine.Random.Range(0.65f, 1.05f);
                Sprite spr = s_iceChunkSprites[ChunkShapeIndices[UnityEngine.Random.Range(0, ChunkShapeIndices.Length)]];
                Color col = IceChunkPalette[UnityEngine.Random.Range(0, IceChunkPalette.Length)];
                col.a = 0.92f;

                SpawnAdvancedShard(
                    spawnPos,
                    spr,
                    col,
                    new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd + UnityEngine.Random.Range(2.0f, 4.4f), 0f),
                    gravity: UnityEngine.Random.Range(14.5f, 18.5f),
                    drag: 0.9f,
                    rotSpeed: (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(220f, 440f),
                    startScale: scale,
                    endScaleRatio: 0.55f,
                    useTumble: true,
                    tumbleSpeed: UnityEngine.Random.Range(6f, 11f),
                    fadeStartU: 0.58f,
                    lifetime: radialFromCenter ? UnityEngine.Random.Range(0.68f, 0.96f) : UnityEngine.Random.Range(0.46f, 0.66f));
            }

            // 2) Medium faceted crystal ice chunks with lively 3D-like plate tumbling
            for (int n = 0; n < chunkCount; n++)
            {
                Vector3 spawnPos;
                float ang;
                if (radialFromCenter)
                {
                    float baseAng = (n / (float)Mathf.Max(1, chunkCount)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.22f, 0.22f);
                    float r = Mathf.Sqrt(UnityEngine.Random.Range(0.06f, 1.0f));
                    spawnPos = new Vector3(
                        center.x + Mathf.Cos(baseAng) * radiusX * r,
                        center.y + Mathf.Sin(baseAng) * radiusY * r,
                        z);
                    ang = baseAng + UnityEngine.Random.Range(-0.35f, 0.35f);
                }
                else
                {
                    ang = (n / (float)Mathf.Max(1, chunkCount)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.4f, 0.4f);
                    spawnPos = new Vector3(
                        center.x + UnityEngine.Random.Range(-radiusX, radiusX),
                        center.y + UnityEngine.Random.Range(-radiusY, radiusY),
                        z);
                }

                float spd = UnityEngine.Random.Range(6.2f, 12.2f) * speedScale;
                float scale = radialFromCenter
                    ? UnityEngine.Random.Range(0.65f, 1.15f)
                    : UnityEngine.Random.Range(0.40f, 0.68f);
                Sprite spr = s_iceChunkSprites[ChunkShapeIndices[UnityEngine.Random.Range(0, ChunkShapeIndices.Length)]];
                Color col = IceChunkPalette[UnityEngine.Random.Range(0, IceChunkPalette.Length)];

                SpawnAdvancedShard(
                    spawnPos,
                    spr,
                    col,
                    new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd + UnityEngine.Random.Range(1.6f, 3.8f), 0f),
                    gravity: UnityEngine.Random.Range(13.0f, 17.0f),
                    drag: 1.1f,
                    rotSpeed: (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(420f, 760f),
                    startScale: scale,
                    endScaleRatio: 0.42f,
                    useTumble: true,
                    tumbleSpeed: UnityEngine.Random.Range(10f, 16f),
                    fadeStartU: 0.56f,
                    lifetime: radialFromCenter ? UnityEngine.Random.Range(0.56f, 0.82f) : UnityEngine.Random.Range(0.40f, 0.58f));
            }

            // 3) Small fast razor ice splinters flying outward
            for (int n = 0; n < splinterCount; n++)
            {
                Vector3 spawnPos;
                float ang;
                if (radialFromCenter)
                {
                    float baseAng = (n / (float)Mathf.Max(1, splinterCount)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.28f, 0.28f);
                    float r = Mathf.Sqrt(UnityEngine.Random.Range(0.04f, 0.95f));
                    spawnPos = new Vector3(
                        center.x + Mathf.Cos(baseAng) * radiusX * r,
                        center.y + Mathf.Sin(baseAng) * radiusY * r,
                        z);
                    ang = baseAng + UnityEngine.Random.Range(-0.30f, 0.30f);
                }
                else
                {
                    ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    spawnPos = new Vector3(
                        center.x + UnityEngine.Random.Range(-radiusX, radiusX),
                        center.y + UnityEngine.Random.Range(-radiusY, radiusY),
                        z);
                }

                float spd = UnityEngine.Random.Range(8.5f, 17.0f) * speedScale;
                Color col = IceChunkPalette[UnityEngine.Random.Range(0, IceChunkPalette.Length)];

                SpawnAdvancedShard(
                    spawnPos,
                    s_iceChunkSprites[1],
                    col,
                    new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd + UnityEngine.Random.Range(1.0f, 3.0f), 0f),
                    gravity: 9.5f,
                    drag: 1.4f,
                    rotSpeed: (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(600f, 980f),
                    startScale: radialFromCenter ? UnityEngine.Random.Range(0.35f, 0.68f) : UnityEngine.Random.Range(0.25f, 0.48f),
                    endScaleRatio: 0.18f,
                    useTumble: false,
                    tumbleSpeed: 0f,
                    fadeStartU: 0.48f,
                    lifetime: UnityEngine.Random.Range(0.38f, 0.64f));
            }

            // 4) Sparkling frost dust / glint motes
            for (int n = 0; n < dustCount; n++)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float r = radialFromCenter ? Mathf.Sqrt(UnityEngine.Random.Range(0.05f, 1.05f)) : UnityEngine.Random.Range(0f, 0.7f);
                Vector3 spawnPos = new Vector3(
                    center.x + Mathf.Cos(ang) * radiusX * r,
                    center.y + Mathf.Sin(ang) * radiusY * r,
                    z);
                float spd = UnityEngine.Random.Range(2.6f, 6.8f) * speedScale;

                SpawnAdvancedShard(
                    spawnPos,
                    s_frostGlintSprite,
                    new Color(0.94f, 0.98f, 1.00f, 0.92f),
                    new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd + UnityEngine.Random.Range(0.5f, 1.8f), 0f),
                    gravity: 1.8f,
                    drag: 3.0f,
                    rotSpeed: UnityEngine.Random.Range(-140f, 140f),
                    startScale: radialFromCenter ? UnityEngine.Random.Range(0.28f, 0.55f) : UnityEngine.Random.Range(0.22f, 0.42f),
                    endScaleRatio: 0.08f,
                    useTumble: false,
                    tumbleSpeed: 0f,
                    fadeStartU: 0.35f,
                    lifetime: UnityEngine.Random.Range(0.50f, 0.86f));
            }
        }

        private void SpawnAdvancedShard(
            Vector3 spawnPos,
            Sprite sprite,
            Color col,
            Vector3 vel,
            float gravity,
            float drag,
            float rotSpeed,
            float startScale,
            float endScaleRatio,
            bool useTumble,
            float tumbleSpeed,
            float fadeStartU,
            float lifetime)
        {
            ref var s = ref AcquireShard();

            s.Age = 0f;
            s.Lifetime = Mathf.Max(0.12f, lifetime);
            s.StartScale = startScale;
            s.EndScaleRatio = endScaleRatio;
            s.UseTumble = useTumble;
            s.UseSpiralSuction = false;
            s.UseStormOrbit = false;
            s.TumblingPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            s.TumblingSpeed = tumbleSpeed;
            s.FadeStartU = fadeStartU;
            s.Gravity = gravity;
            s.Drag = drag;
            s.RotSpeed = rotSpeed;
            s.Vel = vel;
            s.BaseColor = col;

            s.Sr.sprite = sprite;
            s.Sr.sortingOrder = SortOrder.Highlight + 2;
            s.Sr.color = col;
            s.Sr.enabled = true;
            s.Tr.position = spawnPos;
            s.Tr.rotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            s.Tr.localScale = Vector3.one * s.StartScale;
        }

        private void SpawnVortexSuctionParticle(Vector3 center, float startAngle)
        {
            if (_shards == null) return;
            ref var s = ref AcquireShard();

            float radius = UnityEngine.Random.Range(1.05f, 1.65f);
            bool isWhiteFoam = UnityEngine.Random.value < 0.52f;
            Color col = isWhiteFoam
                ? new Color(0.92f, 0.99f, 1.00f, 0.90f)
                : new Color(0.28f, 0.88f, 1.00f, 0.86f);

            s.Age = 0f;
            s.Lifetime = UnityEngine.Random.Range(0.45f, 0.72f);
            s.StartScale = UnityEngine.Random.Range(0.34f, 0.58f);
            s.EndScaleRatio = 0.25f;
            s.UseTumble = false;
            s.UseSpiralSuction = true;
            s.UseStormOrbit = false;
            s.SpiralCenter = new Vector3(center.x, center.y, Mathf.Min(center.z, OverlayZ - 0.1f));
            s.SpiralRadius = radius;
            s.SpiralAngle = startAngle;
            s.SpiralAngularSpeed = UnityEngine.Random.Range(4.2f, 7.5f);
            s.SpiralInwardSpeed = UnityEngine.Random.Range(1.9f, 3.2f);
            s.FadeStartU = 0.45f;
            s.Gravity = 0f;
            s.Drag = 0f;
            s.RotSpeed = 0f;
            s.Vel = Vector3.zero;
            s.BaseColor = col;

            s.Sr.sprite = s_dropletSprite;
            s.Sr.sortingOrder = SortOrder.PondFish + 4;
            s.Sr.color = col;
            s.Sr.enabled = true;
            s.Tr.position = new Vector3(center.x + Mathf.Cos(startAngle) * radius, center.y + Mathf.Sin(startAngle) * radius, s.SpiralCenter.z);
            s.Tr.localScale = new Vector3(s.StartScale * 1.65f, s.StartScale * 0.52f, 1f);
        }

        private void SpawnFogPuff(Vector3 spawnPos, Vector3 vel, Color col, float startScale, float endScaleRatio, float lifetime)
        {
            if (_shards == null) return;
            if (s_fogPuffSprite == null) EnsureProceduralAssets();
            ref var s = ref AcquireShard();

            s.Age = 0f;
            s.Lifetime = Mathf.Max(0.2f, lifetime);
            s.StartScale = startScale;
            s.EndScaleRatio = endScaleRatio;
            s.UseTumble = false;
            s.UseSpiralSuction = false;
            s.UseStormOrbit = false;
            s.FadeStartU = 0.30f;
            s.Gravity = 0f;
            s.Drag = 1.6f;
            s.RotSpeed = UnityEngine.Random.Range(-32f, 32f);
            s.Vel = vel;
            s.BaseColor = col;

            s.Sr.sprite = s_fogPuffSprite;
            s.Sr.sortingOrder = SortOrder.Gate + 1;
            s.Sr.color = col;
            s.Sr.enabled = true;
            s.Tr.position = new Vector3(spawnPos.x, spawnPos.y, Mathf.Min(spawnPos.z, OverlayZ - 0.05f));
            s.Tr.rotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            s.Tr.localScale = Vector3.one * startScale;
        }

        private void SpawnStormWindGust(float startAngle, float speedBoost, float goldenMix, float scaleMul = 1f)
        {
            if (_shards == null) return;
            if (s_windStreakSprite == null) EnsureProceduralAssets();
            ref var s = ref AcquireShard();

            Vector3 pc = PondCenterWorld();
            float baseRx = _ctrl != null && _ctrl.Layout != null ? _ctrl.Layout.ringRadius.x : 2.95f;
            float baseRy = _ctrl != null && _ctrl.Layout != null ? _ctrl.Layout.ringRadius.y : 2.80f;
            float rMul = UnityEngine.Random.Range(0.68f, 1.32f);
            float rx = baseRx * rMul;
            float ry = baseRy * rMul;

            Color stormCol = UnityEngine.Random.value < 0.55f
                ? new Color(0.86f, 0.78f, 1.00f, 1f)
                : new Color(0.62f, 0.42f, 0.98f, 1f);
            Color goldCol = new Color(1.00f, 0.93f, 0.56f, 1f);
            Color col = Color.Lerp(stormCol, goldCol, Mathf.Clamp01(goldenMix));
            col.a = UnityEngine.Random.Range(0.72f, 0.92f);

            float angSpd = UnityEngine.Random.Range(2.5f, 4.4f) * speedBoost * (_stormFlowSign >= 0f ? 1f : -1f);

            s.Age = 0f;
            s.Lifetime = UnityEngine.Random.Range(0.38f, 0.68f);
            s.StartScale = UnityEngine.Random.Range(0.86f, 1.48f) * scaleMul;
            s.EndScaleRatio = 0.85f;
            s.UseTumble = false;
            s.UseSpiralSuction = false;
            s.UseStormOrbit = true;
            s.SpiralCenter = new Vector3(pc.x, pc.y, Mathf.Min(pc.z, OverlayZ - 0.1f));
            s.OrbitRadiusX = rx;
            s.OrbitRadiusY = ry;
            s.SpiralAngle = startAngle;
            s.SpiralAngularSpeed = angSpd;
            s.TumblingPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            s.FadeStartU = 0.52f;
            s.Gravity = 0f;
            s.Drag = 0f;
            s.RotSpeed = 0f;
            s.Vel = Vector3.zero;
            s.BaseColor = col;

            s.Sr.sprite = s_windStreakSprite;
            s.Sr.sortingOrder = SortOrder.PondFish + 3;
            s.Sr.color = col;
            s.Sr.enabled = true;

            float ca = Mathf.Cos(startAngle);
            float sa = Mathf.Sin(startAngle);
            s.Tr.position = new Vector3(pc.x + ca * rx, pc.y + sa * ry, s.SpiralCenter.z);
            float sign = angSpd >= 0f ? 1f : -1f;
            float tanDeg = Mathf.Atan2(ca * ry * sign, -sa * rx * sign) * Mathf.Rad2Deg;
            s.Tr.rotation = Quaternion.Euler(0f, 0f, tanDeg);
            s.Tr.localScale = new Vector3(s.StartScale * 1.85f, s.StartScale * 0.55f, 1f);
        }

        // ------------------------------------------------------------------ Zero-Drift Camera Micro-Shake

        private void SetAmbientRumble(float amplitude, float frequency)
        {
            _rumbleTargetAmp = Mathf.Max(0f, amplitude);
            _rumbleTargetFreq = Mathf.Max(1f, frequency);
        }

        private void TriggerCameraShake(float amplitude, float duration, float frequency = 32f)
        {
            float currentEffectiveAmp = 0f;
            if (_shakeTimeRemaining > 0f && _shakeDuration > 0.001f)
            {
                float remFrac = _shakeTimeRemaining / _shakeDuration;
                currentEffectiveAmp = _shakeAmplitude * remFrac * remFrac;
            }
            if (amplitude < currentEffectiveAmp) return;

            _shakeAmplitude = amplitude;
            _shakeDuration = Mathf.Max(0.05f, duration);
            _shakeTimeRemaining = _shakeDuration;
            _shakeFreq = frequency;
            _shakeSeed = UnityEngine.Random.Range(0f, 100f);
        }

        private Camera GetWorldCamera()
        {
            if (_ctrl != null && _ctrl.WorldCamera != null) return _ctrl.WorldCamera;
            if (_cachedCamera == null) _cachedCamera = Camera.main;
            return _cachedCamera;
        }

        private void UpdateCameraShake(float dt)
        {
            bool allowRumble = _ctrl == null || _ctrl.State == GameState.Playing;
            float effectiveTargetRumble = allowRumble ? _rumbleTargetAmp : 0f;

            if (_shakeTimeRemaining <= 0f && _rumbleCurrentAmp <= 0.0001f && effectiveTargetRumble <= 0.0001f && _appliedCamShakeOffset.sqrMagnitude <= 0f)
                return;

            Camera cam = GetWorldCamera();
            if (cam == null) return;

            if (_appliedCamShakeOffset.sqrMagnitude > 0f)
            {
                cam.transform.position -= _appliedCamShakeOffset;
                _appliedCamShakeOffset = Vector3.zero;
            }

            float rampRate = effectiveTargetRumble > _rumbleCurrentAmp ? 0.14f : 0.35f;
            _rumbleCurrentAmp = Mathf.MoveTowards(_rumbleCurrentAmp, effectiveTargetRumble, dt * rampRate);
            _rumbleCurrentFreq = Mathf.MoveTowards(_rumbleCurrentFreq, _rumbleTargetFreq, dt * 18f);
            if (_rumbleCurrentAmp > 0.0001f)
                _rumblePhase += dt * _rumbleCurrentFreq;

            Vector3 offset = Vector3.zero;
            float maxBound = 0f;

            if (_shakeTimeRemaining > 0f)
            {
                _shakeTimeRemaining = Mathf.Max(0f, _shakeTimeRemaining - dt);
                float f = _shakeTimeRemaining / Mathf.Max(0.001f, _shakeDuration);
                float amp = _shakeAmplitude * f * f;
                float t = (_shakeDuration - _shakeTimeRemaining) * _shakeFreq + _shakeSeed;
                offset.x += (Mathf.Sin(t * 1.13f) * 0.65f + Mathf.Cos(t * 2.37f) * 0.35f) * amp;
                offset.y += (Mathf.Cos(t * 1.29f) * 0.65f + Mathf.Sin(t * 2.71f) * 0.35f) * amp;
                maxBound += _shakeAmplitude;
            }

            if (_rumbleCurrentAmp > 0.0001f)
            {
                float rAmp = _rumbleCurrentAmp;
                offset.x += (Mathf.Sin(_rumblePhase * 1.17f) * 0.62f + Mathf.Cos(_rumblePhase * 2.11f) * 0.38f) * rAmp;
                offset.y += (Mathf.Cos(_rumblePhase * 1.31f) * 0.62f + Mathf.Sin(_rumblePhase * 2.43f) * 0.38f) * rAmp;
                maxBound += rAmp;
            }

            if (offset.sqrMagnitude > 0f)
            {
                if (maxBound > 0f && offset.magnitude > maxBound)
                    offset = offset.normalized * maxBound;
                cam.transform.position += offset;
                _appliedCamShakeOffset = offset;
            }
        }

        private void ResetCameraShakeImmediate()
        {
            if (_appliedCamShakeOffset.sqrMagnitude > 0f)
            {
                Camera cam = GetWorldCamera();
                if (cam != null)
                    cam.transform.position -= _appliedCamShakeOffset;
                _appliedCamShakeOffset = Vector3.zero;
            }
            _shakeTimeRemaining = 0f;
            _rumbleTargetAmp = 0f;
            _rumbleCurrentAmp = 0f;
        }

        private void SpawnRing(Vector3 pos, Color col, float startScale, float endScale, float duration)
        {
            if (_rings == null) return;
            ref var r = ref AcquireRing();

            r.Age = 0f;
            r.Duration = Mathf.Max(0.12f, duration);
            r.StartScale = startScale;
            r.EndScale = endScale;
            r.BaseColor = col;

            r.Sr.color = col;
            r.Sr.enabled = true;
            r.Tr.position = new Vector3(pos.x, pos.y, Mathf.Min(pos.z, OverlayZ));
            r.Tr.localScale = Vector3.one * startScale;
        }

        private Vector3 PondCenterWorld()
        {
            return _ctrl != null && _ctrl.Layout != null
                ? new Vector3(_ctrl.Layout.pondCenter.x, _ctrl.Layout.pondCenter.y, 0f)
                : Vector3.zero;
        }

        private static Vector2 WorldToSpriteLocalUv(Transform spriteTr, Vector4 localBounds, Vector3 worldPos)
        {
            if (spriteTr == null) return new Vector2(0.5f, 0.5f);
            Vector3 local = spriteTr.InverseTransformPoint(worldPos);
            float u = (local.x - localBounds.x) / Mathf.Max(0.001f, localBounds.z);
            float v = (local.y - localBounds.y) / Mathf.Max(0.001f, localBounds.w);
            return new Vector2(Mathf.Clamp01(u), Mathf.Clamp01(v));
        }

        private void TriggerMicroHitstop(float unscaledSec)
        {
            if (!gameObject.activeInHierarchy) return;
            if (_hitstopRoutine != null) StopCoroutine(_hitstopRoutine);
            _hitstopRoutine = StartCoroutine(CoMicroHitstop(unscaledSec));
        }

        private IEnumerator CoMicroHitstop(float sec)
        {
            Time.timeScale = 0.08f;
            yield return new WaitForSecondsRealtime(sec);
            _hitstopRoutine = null;
            RestoreControllerTimeScale();
        }

        private void RestoreControllerTimeScale()
        {
            if (_ctrl == null) return;
            if (_ctrl.State is GameState.Playing or GameState.Targeting)
                Time.timeScale = _ctrl.IsFast ? 2f : 1f;
            else if (_ctrl.State == GameState.Paused)
                Time.timeScale = 0f;
            else
                Time.timeScale = 1f;
        }

        // ------------------------------------------------------------------ Resource & Procedural Sprites

        public static Sprite LoadChallengeSprite(string assetName, Vector4 border)
            => ChallengeEventAssetCache.LoadSprite(assetName, border);

        private static void EnsureProceduralAssets()
        {
            if (s_quadMesh == null)
            {
                s_quadMesh = new Mesh { name = "ChallengeQuadMesh", hideFlags = HideFlags.HideAndDontSave };
                s_quadMesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f),
                    new Vector3(-0.5f,  0.5f, 0f),
                    new Vector3( 0.5f,  0.5f, 0f),
                    new Vector3( 0.5f, -0.5f, 0f),
                };
                s_quadMesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
                s_quadMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            }

            if (s_softDiscSprite == null) s_softDiscSprite = CreateDiscSprite(64);
            if (s_ringSprite == null) s_ringSprite = CreateRingSprite(64);
            if (s_shardSprite == null) s_shardSprite = CreatePolygonShardSprite(48);
            if (s_iceChunkSprites == null || s_iceChunkSprites.Length < 4)
            {
                s_iceChunkSprites = new[]
                {
                    CreateIcePolygonSprite(96, "Proc_IceChunk_0", new[]
                    {
                        new Vector2(-0.62f, -0.34f),
                        new Vector2( 0.10f, -0.78f),
                        new Vector2( 0.72f, -0.18f),
                        new Vector2( 0.36f,  0.72f),
                        new Vector2(-0.48f,  0.54f),
                    }),
                    CreateIcePolygonSprite(96, "Proc_IceSplinter_1", new[]
                    {
                        new Vector2(-0.18f, -0.88f),
                        new Vector2( 0.28f, -0.14f),
                        new Vector2( 0.08f,  0.90f),
                        new Vector2(-0.26f,  0.10f),
                    }),
                    CreateIcePolygonSprite(96, "Proc_IceSlab_2", new[]
                    {
                        new Vector2(-0.74f, -0.18f),
                        new Vector2(-0.20f, -0.70f),
                        new Vector2( 0.66f, -0.46f),
                        new Vector2( 0.76f,  0.26f),
                        new Vector2( 0.02f,  0.68f),
                    }),
                    CreateIcePolygonSprite(96, "Proc_IceWedge_3", new[]
                    {
                        new Vector2(-0.78f, -0.42f),
                        new Vector2( 0.72f, -0.26f),
                        new Vector2( 0.12f,  0.78f),
                    }),
                };
            }
            if (s_frostGlintSprite == null) s_frostGlintSprite = CreateFrostGlintSprite(48);
            if (s_fogPuffSprite == null) s_fogPuffSprite = CreateFogPuffSprite(64);
            if (s_windStreakSprite == null) s_windStreakSprite = CreateWindStreakSprite(96, 24);
            if (s_dropletSprite == null) s_dropletSprite = CreateDropletSprite(48);
            if (s_gemSprite == null) s_gemSprite = CreateGemSprite(48);
            if (s_reverseGlyphSprite == null) s_reverseGlyphSprite = CreateReverseGlyphSprite(64);
            if (s_swipeArcFallbackSprite == null) s_swipeArcFallbackSprite = CreateSwipeArcSprite(128, 48);
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Sprite MakeSprite(Texture2D tex, string name)
        {
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.HideAndDontSave;
            return sp;
        }

        private static Sprite CreateDiscSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = 1f - SmoothStep01(0.84f, 0.98f, r);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            return MakeSprite(tex, "Proc_ChallengeDisc");
        }

        private static Sprite CreateRingSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = (1f - SmoothStep01(0.84f, 0.98f, r)) * SmoothStep01(0.62f, 0.80f, r);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            return MakeSprite(tex, "Proc_ChallengeRing");
        }

        private static Sprite CreatePolygonShardSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ay = Mathf.Abs((y - half) / half);
                for (int x = 0; x < size; x++)
                {
                    float ax = Mathf.Abs((x - half) / half);
                    float diamond = ax * 1.45f + ay * 0.82f;
                    float a = 1f - SmoothStep01(0.72f, 0.94f, diamond);
                    byte shade = (byte)Mathf.RoundToInt(Mathf.Lerp(215f, 255f, 1f - ax) * Mathf.Clamp01(a));
                    px[y * size + x] = new Color32(shade, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            return MakeSprite(tex, "Proc_ChallengeShard");
        }

        private static Sprite CreateDropletSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float squash = ny > 0f ? 1f + ny * 0.85f : 1f;
                    float d = Mathf.Sqrt(nx * nx * squash * squash + ny * ny * 0.88f);
                    float a = 1f - SmoothStep01(0.68f, 0.90f, d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            return MakeSprite(tex, "Proc_ChallengeDroplet");
        }

        private static Sprite CreateGemSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ay = Mathf.Abs((y - half) / half);
                for (int x = 0; x < size; x++)
                {
                    float ax = Mathf.Abs((x - half) / half);
                    float d = ax + ay;
                    float a = 1f - SmoothStep01(0.76f, 0.92f, d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            tex.SetPixels32(px);
            return MakeSprite(tex, "Proc_ChallengeGem");
        }

        private static Sprite CreateReverseGlyphSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    bool arc = r > 0.46f && r < 0.72f && Mathf.Abs(ny) > 0.16f;
                    bool arrowRight = nx > 0.22f && nx < 0.78f && ny > -0.10f && ny < 0.46f && (nx - ny) < 0.48f && (nx + ny) > 0.34f;
                    bool arrowLeft = nx < -0.22f && nx > -0.78f && ny < 0.10f && ny > -0.46f && (-nx + ny) < 0.48f && (-nx - ny) > 0.34f;
                    float a = (arc || arrowRight || arrowLeft) ? 1f : 0f;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            return MakeSprite(tex, "Proc_ChallengeReverse");
        }

        private static Sprite CreateSwipeArcSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float curveY = -0.35f + 0.55f * (nx * nx);
                    float dist = Mathf.Abs(ny - curveY);
                    float body = (nx > -0.82f && nx < 0.78f) ? (1f - SmoothStep01(0.10f, 0.24f, dist)) : 0f;
                    float fadeLeft = SmoothStep01(-0.82f, -0.25f, nx);
                    float arrowHead = (nx > 0.55f && nx < 0.94f && Mathf.Abs(ny - curveY) < (0.94f - nx) * 1.15f) ? 1f : 0f;
                    float a = Mathf.Clamp01(Mathf.Max(body * fadeLeft, arrowHead));
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            return MakeSprite(tex, "Proc_ChallengeSwipeArc");
        }

        private static Sprite CreateIcePolygonSprite(int size, string name, Vector2[] ccwVerts)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            int n = ccwVerts.Length;

            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    Vector2 p = new Vector2(nx, ny);

                    // Signed distance inside convex CCW polygon (positive inside)
                    float minEdgeDist = float.MaxValue;
                    for (int i = 0; i < n; i++)
                    {
                        Vector2 a = ccwVerts[i];
                        Vector2 b = ccwVerts[(i + 1) % n];
                        Vector2 e = b - a;
                        float len = e.magnitude;
                        if (len < 1e-5f) continue;
                        Vector2 innerNormal = new Vector2(-e.y / len, e.x / len);
                        float d = Vector2.Dot(p - a, innerNormal);
                        if (d < minEdgeDist) minEdgeDist = d;
                    }

                    float alpha = SmoothStep01(-0.045f, 0.035f, minEdgeDist);
                    if (alpha <= 0.002f)
                    {
                        px[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Natural translucent lake-ice facet shading matching S_Pond_FrostOverlay.shader
                    float facet = SmoothStep01(-0.08f, 0.08f, nx * 0.72f - ny * 0.68f);
                    Color baseFill = Color.Lerp(
                        new Color(0.86f, 0.93f, 0.97f),
                        new Color(0.62f, 0.77f, 0.86f),
                        facet);

                    // Diagonal crisp snow-ice specular sheen across top-left face
                    float topLeftBevel = SmoothStep01(0.02f, 0.24f, -nx * 0.65f + ny * 0.75f);
                    baseFill = Color.Lerp(baseFill, new Color(0.97f, 0.99f, 1.00f), topLeftBevel * 0.75f);

                    // Frosted chipped inner rim highlight right inside edge
                    float innerRim = Mathf.Clamp01(1f - Mathf.Abs(minEdgeDist - 0.11f) / 0.06f);
                    baseFill = Color.Lerp(baseFill, new Color(0.97f, 0.99f, 1.00f), innerRim * 0.55f);

                    // Subtle internal crystalline fracture lines so large slabs read as thick cracked ice
                    float crack1 = Mathf.Clamp01(1f - Mathf.Abs(nx * 0.85f + ny * 0.52f - 0.06f) / 0.032f);
                    float crack2 = Mathf.Clamp01(1f - Mathf.Abs(nx * -0.42f + ny * 0.91f + 0.18f) / 0.028f) * SmoothStep01(-0.1f, 0.25f, nx);
                    float crackMask = Mathf.Max(crack1 * 0.55f, crack2 * 0.42f) * SmoothStep01(0.06f, 0.18f, minEdgeDist);
                    baseFill = Color.Lerp(baseFill, new Color(0.97f, 0.99f, 1.00f), crackMask);

                    // Subtle cool deep-ice refractive outer edge (natural glass thickness, no neon cyan outline)
                    float edgeBand = 1f - SmoothStep01(0.02f, 0.10f, minEdgeDist);
                    Color rimCol = new Color(0.44f, 0.61f, 0.73f);
                    Color finalCol = Color.Lerp(baseFill, rimCol, edgeBand * 0.62f);

                    // Realistic glassy translucency: clear interior ~0.66-0.78, frosted cracks/rims ~0.94-1.0
                    float bodyOpacity = Mathf.Clamp01(0.66f + topLeftBevel * 0.14f + innerRim * 0.26f + crackMask * 0.30f + edgeBand * 0.28f);
                    float finalAlpha = alpha * bodyOpacity;

                    px[y * size + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(finalCol.r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(finalCol.g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(finalCol.b) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(finalAlpha) * 255f));
                }
            }
            tex.SetPixels32(px);
            return MakeSprite(tex, name);
        }

        private static Sprite CreateFrostGlintSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float ax = Mathf.Abs(nx);
                    float ay = Mathf.Abs(ny);
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float spikeH = Mathf.Exp(-ay * 10.5f) * (1f - SmoothStep01(0.25f, 0.96f, ax));
                    float spikeV = Mathf.Exp(-ax * 10.5f) * (1f - SmoothStep01(0.25f, 0.96f, ay));
                    float core = 1f - SmoothStep01(0.04f, 0.42f, r);
                    float a = Mathf.Clamp01(Mathf.Max(core, Mathf.Max(spikeH, spikeV)));
                    byte rv = (byte)Mathf.RoundToInt(Mathf.Lerp(230f, 255f, core));
                    byte gv = (byte)Mathf.RoundToInt(Mathf.Lerp(242f, 255f, core));
                    px[y * size + x] = new Color32(rv, gv, 252, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            return MakeSprite(tex, "Proc_FrostGlint");
        }

        private static Sprite CreateFogPuffSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            Vector2[] lobes =
            {
                new Vector2( 0.00f,  0.02f),
                new Vector2(-0.30f, -0.06f),
                new Vector2( 0.30f, -0.04f),
                new Vector2(-0.14f,  0.24f),
                new Vector2( 0.16f,  0.22f),
            };
            float[] radii = { 0.56f, 0.42f, 0.42f, 0.38f, 0.38f };

            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float density = 0f;
                    for (int k = 0; k < lobes.Length; k++)
                    {
                        float d = Vector2.Distance(new Vector2(nx, ny), lobes[k]) / radii[k];
                        density += (1f - SmoothStep01(0.08f, 1.0f, d)) * (k == 0 ? 0.65f : 0.40f);
                    }
                    float a = Mathf.Clamp01(density * 0.85f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            return MakeSprite(tex, "Proc_GateFogPuff");
        }

        private static Sprite CreateWindStreakSprite(int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                float ay = Mathf.Abs(ny);
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1); // 0 = wispy tail (-X), 1 = bright leading tip (+X)
                    float along = SmoothStep01(0.0f, 0.72f, u) * (1f - SmoothStep01(0.84f, 1.0f, u));
                    float halfThick = Mathf.Lerp(0.10f, 0.62f, SmoothStep01(0.0f, 0.80f, u)) * (1f - SmoothStep01(0.86f, 1.0f, u) * 0.85f);
                    float cross = 1f - SmoothStep01(halfThick * 0.35f, Mathf.Max(0.05f, halfThick), ay);
                    float core = Mathf.Exp(-(ay * ay) / Mathf.Max(0.01f, halfThick * halfThick * 0.32f));
                    float a = Mathf.Clamp01(along * Mathf.Max(cross * 0.90f, core));
                    byte bright = (byte)Mathf.RoundToInt(Mathf.Lerp(215f, 255f, SmoothStep01(0.45f, 0.95f, u) * core));
                    px[y * w + x] = new Color32(bright, bright, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            tex.SetPixels32(px);
            return MakeSprite(tex, "Proc_StormWindStreak");
        }

        private void OnDestroy()
        {
            ResetCameraShakeImmediate();
            if (_frostMat != null) Destroy(_frostMat);
            if (_vortexMat != null) Destroy(_vortexMat);
            if (_stormMat != null) Destroy(_stormMat);
            if (_gateFogMat != null) Destroy(_gateFogMat);
        }
    }
}
