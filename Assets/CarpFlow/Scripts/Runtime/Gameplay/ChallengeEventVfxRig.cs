using System.Collections;
using System.Collections.Generic;
using CarpFlow.Core;
using DG.Tweening;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Prewarmed zero-GC VFX &amp; shader rig for the 4 Challenge Surprise Events.
    /// Frost &amp; Storm overlays render using Pond (1)'s exact wavy Sprite mask so edges match pixel-perfectly.
    /// </summary>
    public sealed class ChallengeEventVfxRig : MonoBehaviour
    {
        private const int MaxShards = 28;
        private const int MaxRings = 6;
        private const float OverlayZ = -1.8f;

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
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");
        private static readonly int CoreGlowId = Shader.PropertyToID("_CoreGlow");
        private static readonly int StormProgressId = Shader.PropertyToID("_StormProgress");
        private static readonly int CrackGlowId = Shader.PropertyToID("_CrackGlow");
        private static readonly int FlowSignId = Shader.PropertyToID("_FlowSign");

        // Shared procedural sprite cache (resource sprites live in ChallengeEventAssetCache)
        private static Mesh s_quadMesh;
        private static Sprite s_softDiscSprite;
        private static Sprite s_ringSprite;
        private static Sprite s_shardSprite;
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
        private Vector2 _frostOriginUv = new Vector2(0.5f, 0.5f);

        // Whirlpool Vortex Quad
        private MeshRenderer _vortexMr;
        private Material _vortexMat;
        private MaterialPropertyBlock _vortexMpb;
        private Transform _vortexRoot;
        private readonly SpriteRenderer[] _vortexPips = new SpriteRenderer[3];
        private float _vortexAlpha;
        private float _vortexHitFlash;
        private float _vortexCoreGlow = 0.55f;

        // Storm Rim matched to Pond (1) SpriteRenderer
        private SpriteRenderer _stormSr;
        private Material _stormMat;
        private MaterialPropertyBlock _stormMpb;
        private Vector4 _stormBounds = new Vector4(-5f, -5f, 10f, 10f);
        private float _stormAlpha;
        private float _stormTargetAlpha;
        private float _stormProgress;
        private float _stormCrackGlow;
        private float _stormFlowSign = 1f;

        // Reverse Gate & Tailwind Swipe Visuals
        private Transform _gateSealRoot;
        private SpriteRenderer _gateSealRingSr;
        private SpriteRenderer _gateSealOrbSr;
        private SpriteRenderer _swipeHintArcSr;
        private bool _usingFigmaReverseOrb;
        private float _swipeArcTime;

        // Pools
        private ShardItem[] _shards;
        private int _shardCursor;
        private RingItem[] _rings;
        private int _ringCursor;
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

            _frostFreeze = _frostTargetFreeze = _frostFlash = 0f;
            _iceSec0 = _iceSec1 = _iceSec2 = Vector4.zero;
            if (_frostSr != null) _frostSr.enabled = false;

            _vortexAlpha = _vortexHitFlash = 0f;
            if (_vortexRoot != null) _vortexRoot.gameObject.SetActive(false);

            _stormAlpha = _stormTargetAlpha = _stormProgress = _stormCrackGlow = 0f;
            if (_stormSr != null) _stormSr.enabled = false;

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
            if (_rings != null)
            {
                for (int i = 0; i < _rings.Length; i++)
                {
                    _rings[i].Active = false;
                    if (_rings[i].Sr != null) _rings[i].Sr.enabled = false;
                }
            }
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
                    if (_frostSr != null) _frostSr.enabled = true;
                    SpawnBurstShards(PondCenterWorld(), 10, s_shardSprite, new Color(0.84f, 0.97f, 1f, 0.92f), 1.4f, 3.2f, 0.14f, 0.45f, 1.2f);
                    break;

                case ChallengeEventKind.WhirlpoolSeal:
                    ShowVortex(anchorPos);
                    SpawnRing(anchorPos, new Color(0.32f, 0.92f, 1f, 0.90f), 0.25f, 1.8f, 0.35f);
                    break;

                case ChallengeEventKind.ShrinkingPond:
                    SyncSpriteMaskToPond(_stormSr, sortingOffset: 1, out _stormBounds);
                    _stormFlowSign = dirHint >= 0 ? 1f : -1f;
                    _stormAlpha = 0f;
                    _stormTargetAlpha = 1f;
                    _stormProgress = 0f;
                    _stormCrackGlow = 0.28f;
                    if (_stormSr != null) _stormSr.enabled = true;
                    ShowSwipeGuideArc(dirHint, new Color(0.82f, 0.66f, 1f, 0.88f));
                    SpawnRing(PondCenterWorld(), new Color(0.68f, 0.40f, 1f, 0.78f), 3.2f, 1.8f, 0.45f);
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

            SpawnBurstShards(hitWorldPos, 6, s_shardSprite, new Color(0.88f, 0.99f, 1f, 1f), 1.8f, 4.4f, 0.13f, 0.38f, 4.5f);
            SpawnRing(hitWorldPos, new Color(0.68f, 0.96f, 1f, 0.88f), 0.18f, 1.35f, 0.26f);
        }

        public void OnEventProgress(ChallengeEventKind kind, int step, int maxSteps, Vector3 worldPos)
        {
            if (!_initialized) return;
            float norm = maxSteps > 0 ? Mathf.Clamp01(step / (float)maxSteps) : 1f;

            switch (kind)
            {
                case ChallengeEventKind.WhirlpoolSeal:
                    _vortexHitFlash = 1.0f;
                    _vortexCoreGlow = Mathf.Lerp(0.55f, 1.0f, norm);
                    if (_vortexRoot != null)
                    {
                        float targetS = Mathf.Lerp(1.0f, 0.68f, norm * 0.85f);
                        _vortexRoot.DOKill();
                        _vortexRoot.localScale = Vector3.one * (targetS * 1.26f);
                        _vortexRoot.DOScale(targetS, 0.22f).SetEase(Ease.OutBack);
                    }
                    UpdateVortexPips(step);
                    Vector3 vPos = _vortexRoot != null ? _vortexRoot.position : worldPos;
                    SpawnBurstShards(vPos, 7, s_dropletSprite, new Color(0.50f, 0.96f, 1f, 0.95f), 1.8f, 4.0f, 0.13f, 0.38f, 3.0f);
                    SpawnRing(vPos, new Color(1f, 0.88f, 0.35f, 0.88f), 0.25f, 1.35f, 0.26f);
                    break;

                case ChallengeEventKind.ShrinkingPond:
                    _stormProgress = norm;
                    _stormCrackGlow = 1.0f;
                    SpawnBurstShards(worldPos, 7, s_shardSprite, new Color(1f, 0.88f, 0.38f, 0.95f), 1.8f, 4.2f, 0.12f, 0.36f, 1.8f);
                    SpawnRing(worldPos, new Color(1f, 0.88f, 0.38f, 0.88f), 0.22f, 1.65f, 0.28f);
                    break;
            }
        }

        public void OnGateBounce(Vector3 portalPos)
        {
            if (!_initialized) return;
            SpawnRing(portalPos, new Color(1f, 0.28f, 0.36f, 0.90f), 0.24f, 1.55f, 0.28f);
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
                    if (resolvedEarly)
                    {
                        Vector3 gp = _ctrl != null && _ctrl.Gate != null ? _ctrl.Gate.PortalPosition : anchorPos;
                        SpawnBurstShards(gp, 14, s_shardSprite, new Color(0.18f, 0.92f, 0.82f, 1f), 2.2f, 5.2f, 0.16f, 0.50f, 2.2f);
                        SpawnRing(gp, new Color(0.22f, 0.96f, 0.86f, 0.95f), 0.35f, 3.0f, 0.42f);
                        SpawnRing(PondCenterWorld(), new Color(0.22f, 0.96f, 0.86f, 0.65f), 0.8f, 3.6f, 0.48f);
                    }
                    if (_gateSealRoot != null) _gateSealRoot.gameObject.SetActive(false);
                    if (_swipeHintArcSr != null) _swipeHintArcSr.gameObject.SetActive(false);
                    break;

                case ChallengeEventKind.FrostCurrent:
                    _frostTargetFreeze = 0f;
                    if (resolvedEarly)
                    {
                        TriggerMicroHitstop(0.032f);
                        Vector3 pc = PondCenterWorld();
                        _frostFlash = 1.0f;
                        SpawnBurstShards(pc, 22, s_shardSprite, new Color(0.84f, 0.98f, 1f, 1f), 2.4f, 6.2f, 0.20f, 0.58f, 5.8f);
                        SpawnRing(pc, new Color(0.60f, 0.96f, 1f, 0.95f), 0.5f, 4.0f, 0.45f);
                        SpawnRing(pc, Color.white, 0.3f, 3.0f, 0.34f);
                    }
                    break;

                case ChallengeEventKind.WhirlpoolSeal:
                    if (resolvedEarly && _vortexRoot != null)
                    {
                        Vector3 vp = _vortexRoot.position;
                        _vortexRoot.DOKill();
                        _vortexRoot.DOScale(0.18f, 0.07f).SetEase(Ease.InQuad).OnComplete(() =>
                        {
                            if (_vortexRoot != null) _vortexRoot.gameObject.SetActive(false);
                            SpawnBurstShards(vp, 14, s_dropletSprite, new Color(0.55f, 0.96f, 1f, 1f), 2.0f, 5.0f, 0.16f, 0.46f, 3.5f);
                            SpawnRing(vp, new Color(0.45f, 0.96f, 1f, 0.95f), 0.2f, 2.2f, 0.36f);
                        });
                    }
                    else if (_vortexRoot != null)
                    {
                        _vortexRoot.gameObject.SetActive(false);
                    }
                    break;

                case ChallengeEventKind.ShrinkingPond:
                    _stormTargetAlpha = 0f;
                    if (_swipeHintArcSr != null) _swipeHintArcSr.gameObject.SetActive(false);
                    if (resolvedEarly)
                    {
                        Vector3 pc = PondCenterWorld();
                        SpawnBurstShards(pc, 16, s_shardSprite, new Color(1f, 0.88f, 0.38f, 1f), 2.4f, 5.6f, 0.16f, 0.50f, 2.0f);
                        SpawnRing(pc, new Color(1f, 0.88f, 0.35f, 0.95f), 1.2f, 4.4f, 0.48f);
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
        }

        private void UpdateFrostOverlay(float dt)
        {
            if (_frostSr == null || !_frostSr.enabled) return;

            _frostFreeze = Mathf.MoveTowards(_frostFreeze, _frostTargetFreeze, dt * (_frostTargetFreeze > _frostFreeze ? 2.6f : 6.0f));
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

            _vortexMpb ??= new MaterialPropertyBlock();
            _vortexMpb.SetFloat(AlphaId, _vortexAlpha);
            _vortexMpb.SetFloat(SwirlSpeedId, 6.5f + _vortexCoreGlow * 3.5f);
            _vortexMpb.SetFloat(HitFlashId, _vortexHitFlash);
            _vortexMpb.SetFloat(CoreGlowId, _vortexCoreGlow);
            _vortexMr.SetPropertyBlock(_vortexMpb);
        }

        private void UpdateStormOverlay(float dt)
        {
            if (_stormSr == null || !_stormSr.enabled) return;
            _stormAlpha = Mathf.MoveTowards(_stormAlpha, _stormTargetAlpha, dt * (_stormTargetAlpha > _stormAlpha ? 2.8f : 4.2f));
            _stormCrackGlow = Mathf.MoveTowards(_stormCrackGlow, 0f, dt * 3.4f);

            if (_stormAlpha <= 0.001f && _stormTargetAlpha <= 0.001f)
            {
                _stormSr.enabled = false;
                return;
            }

            _stormMpb ??= new MaterialPropertyBlock();
            _stormSr.GetPropertyBlock(_stormMpb);
            _stormMpb.SetVector(LocalBoundsId, _stormBounds);
            _stormMpb.SetFloat(AlphaId, _stormAlpha);
            _stormMpb.SetFloat(StormProgressId, _stormProgress);
            _stormMpb.SetFloat(CrackGlowId, _stormCrackGlow);
            _stormMpb.SetFloat(FlowSignId, _stormFlowSign);
            _stormSr.SetPropertyBlock(_stormMpb);
        }

        private void UpdateGateAndArc(float dt)
        {
            _swipeArcTime += dt;
            if (_gateSealRoot != null && _gateSealRoot.gameObject.activeSelf && _gateSealRingSr != null)
            {
                _gateSealRingSr.transform.Rotate(0f, 0f, -68f * dt);
            }
            if (_swipeHintArcSr != null && _swipeHintArcSr.gameObject.activeSelf)
            {
                Color c = _swipeHintArcSr.color;
                c.a = 0.55f + 0.35f * Mathf.Sin(_swipeArcTime * 4.5f);
                _swipeHintArcSr.color = c;
            }
        }

        private void UpdateShards(float dt)
        {
            if (_shards == null) return;
            for (int i = 0; i < _shards.Length; i++)
            {
                ref var s = ref _shards[i];
                if (!s.Active) continue;

                s.Age += dt;
                float u = s.Age / s.Lifetime;
                if (u >= 1f)
                {
                    s.Active = false;
                    s.Sr.enabled = false;
                    continue;
                }

                float damp = Mathf.Exp(-s.Drag * dt);
                s.Vel.x *= damp;
                s.Vel.y = s.Vel.y * damp - s.Gravity * dt;
                s.Tr.position += s.Vel * dt;
                s.Tr.Rotate(0f, 0f, s.RotSpeed * dt);

                float sc = s.StartScale * (u < 0.15f ? Mathf.Lerp(0.4f, 1.1f, u / 0.15f) : Mathf.Lerp(1.1f, 0.05f, (u - 0.15f) / 0.85f));
                s.Tr.localScale = new Vector3(sc, sc, 1f);

                Color c = s.BaseColor;
                c.a = s.BaseColor.a * (1f - u * u);
                s.Sr.color = c;
            }
        }

        private void UpdateRings(float dt)
        {
            if (_rings == null) return;
            for (int i = 0; i < _rings.Length; i++)
            {
                ref var r = ref _rings[i];
                if (!r.Active) continue;

                r.Age += dt;
                float u = r.Age / r.Duration;
                if (u >= 1f)
                {
                    r.Active = false;
                    r.Sr.enabled = false;
                    continue;
                }

                float ease = 1f - Mathf.Pow(1f - u, 3f);
                float sc = Mathf.Lerp(r.StartScale, r.EndScale, ease);
                r.Tr.localScale = new Vector3(sc, sc, 1f);

                Color c = r.BaseColor;
                c.a = r.BaseColor.a * (1f - u) * (1f - u);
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
                quad.transform.localScale = new Vector3(1.65f, 1.65f, 1f);
                quad.GetComponent<MeshFilter>().sharedMesh = s_quadMesh;
                _vortexMat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                _vortexMr = quad.GetComponent<MeshRenderer>();
                _vortexMr.sharedMaterial = _vortexMat;
                _vortexMr.sortingOrder = SortOrder.PondFish + 3;
            }

            Sprite pipOff = LoadChallengeSprite("evt_pip_off", Vector4.zero) ?? s_softDiscSprite;
            for (int i = 0; i < 3; i++)
            {
                var pipGo = new GameObject($"VortexPip_{i}", typeof(SpriteRenderer));
                pipGo.transform.SetParent(_vortexRoot, false);
                pipGo.transform.localPosition = new Vector3((i - 1) * 0.28f, -0.78f, 0f);
                pipGo.transform.localScale = Vector3.one * (pipOff == s_softDiscSprite ? 0.22f : 0.62f);
                var sr = pipGo.GetComponent<SpriteRenderer>();
                sr.sprite = pipOff;
                sr.sortingOrder = SortOrder.Highlight;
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

            var ringGo = new GameObject("SealRing", typeof(SpriteRenderer));
            ringGo.transform.SetParent(_gateSealRoot, false);
            ringGo.transform.localScale = new Vector3(1.85f, 1.35f, 1f);
            _gateSealRingSr = ringGo.GetComponent<SpriteRenderer>();
            _gateSealRingSr.sprite = s_ringSprite;
            _gateSealRingSr.color = new Color(1f, 0.32f, 0.38f, 0.85f);
            _gateSealRingSr.sortingOrder = SortOrder.Gate + 1;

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
            _gateSealRoot.localScale = Vector3.zero;
            _gateSealRoot.gameObject.SetActive(true);
            _gateSealRoot.DOKill();
            _gateSealRoot.DOScale(1f, 0.32f).SetEase(Ease.OutBack);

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
            _vortexHitFlash = 0.45f;
            _vortexCoreGlow = 0.55f;
            _vortexRoot.position = new Vector3(headWorldPos.x, headWorldPos.y, Mathf.Min(headWorldPos.z, OverlayZ));
            _vortexRoot.localScale = Vector3.zero;
            _vortexRoot.gameObject.SetActive(true);
            _vortexRoot.DOKill();
            _vortexRoot.DOScale(1f, 0.34f).SetEase(Ease.OutBack);
            UpdateVortexPips(0);
        }

        private void UpdateVortexPips(int hitCount)
        {
            Sprite pipOn = LoadChallengeSprite("evt_pip_gold", Vector4.zero);
            Sprite pipOff = LoadChallengeSprite("evt_pip_off", Vector4.zero);
            for (int i = 0; i < _vortexPips.Length; i++)
            {
                if (_vortexPips[i] == null) continue;
                bool filled = i < hitCount;
                if (pipOn != null && pipOff != null)
                {
                    _vortexPips[i].sprite = filled ? pipOn : pipOff;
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

        private void SpawnBurstShards(Vector3 pos, int count, Sprite sprite, Color col, float minSpd, float maxSpd, float startScale, float life, float gravity)
        {
            if (_shards == null) return;
            for (int n = 0; n < count; n++)
            {
                ref var s = ref _shards[_shardCursor];
                _shardCursor = (_shardCursor + 1) % _shards.Length;

                float ang = (n / (float)Mathf.Max(1, count)) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.25f, 0.25f);
                float spd = UnityEngine.Random.Range(minSpd, maxSpd);

                s.Active = true;
                s.Age = 0f;
                s.Lifetime = life * UnityEngine.Random.Range(0.85f, 1.18f);
                s.StartScale = startScale * UnityEngine.Random.Range(0.75f, 1.28f);
                s.Gravity = gravity;
                s.Drag = 2.4f;
                s.RotSpeed = UnityEngine.Random.Range(-320f, 320f);
                s.Vel = new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd + 0.6f, 0f);
                s.BaseColor = col;

                s.Sr.sprite = sprite;
                s.Sr.color = col;
                s.Sr.enabled = true;
                s.Tr.position = new Vector3(pos.x, pos.y, Mathf.Min(pos.z, OverlayZ)) + new Vector3(UnityEngine.Random.Range(-0.18f, 0.18f), UnityEngine.Random.Range(-0.15f, 0.15f), 0f);
                s.Tr.rotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
                s.Tr.localScale = Vector3.one * s.StartScale;
            }
        }

        private void SpawnRing(Vector3 pos, Color col, float startScale, float endScale, float duration)
        {
            if (_rings == null) return;
            ref var r = ref _rings[_ringCursor];
            _ringCursor = (_ringCursor + 1) % _rings.Length;

            r.Active = true;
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
            if (s_ringSprite == null) s_ringSprite = CreateRingSprite(96);
            if (s_shardSprite == null) s_shardSprite = CreatePolygonShardSprite(48);
            if (s_dropletSprite == null) s_dropletSprite = CreateDropletSprite(48);
            if (s_gemSprite == null) s_gemSprite = CreateGemSprite(48);
            if (s_reverseGlyphSprite == null) s_reverseGlyphSprite = CreateReverseGlyphSprite(64);
            if (s_swipeArcFallbackSprite == null) s_swipeArcFallbackSprite = CreateSwipeArcSprite(128, 48);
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
                    float a = 1f - Mathf.SmoothStep(0.84f, 0.98f, r);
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
                    float a = (1f - Mathf.SmoothStep(0.84f, 0.98f, r)) * Mathf.SmoothStep(0.62f, 0.80f, r);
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
                    float a = 1f - Mathf.SmoothStep(0.72f, 0.94f, diamond);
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
                    float a = 1f - Mathf.SmoothStep(0.68f, 0.90f, d);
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
                    float a = 1f - Mathf.SmoothStep(0.76f, 0.92f, d);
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
                    float body = (nx > -0.82f && nx < 0.78f) ? (1f - Mathf.SmoothStep(0.10f, 0.24f, dist)) : 0f;
                    float fadeLeft = Mathf.SmoothStep(-0.82f, -0.25f, nx);
                    float arrowHead = (nx > 0.55f && nx < 0.94f && Mathf.Abs(ny - curveY) < (0.94f - nx) * 1.15f) ? 1f : 0f;
                    float a = Mathf.Clamp01(Mathf.Max(body * fadeLeft, arrowHead));
                    px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            return MakeSprite(tex, "Proc_ChallengeSwipeArc");
        }

        private void OnDestroy()
        {
            if (_frostMat != null) Destroy(_frostMat);
            if (_vortexMat != null) Destroy(_vortexMat);
            if (_stormMat != null) Destroy(_stormMat);
        }
    }
}
