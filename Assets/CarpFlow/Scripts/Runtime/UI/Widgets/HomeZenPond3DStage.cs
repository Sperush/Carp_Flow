using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Renders up to 7 animated 3D KoiCartoon swimmers for the Home screen Zen Pond onto a
    /// transparent RenderTexture displayed inside InteractiveZenPond, preserving UI layering.
    /// Perspective camera gives true 3D curving, banking, diving, and pitching motion.
    /// </summary>
    public class HomeZenPond3DStage : MonoBehaviour
    {
        private const int HomePondLayer = 14;
        private const float StageWorldY = -180f;

        [Header("Scene References (Optional - auto-created if missing)")]
        [SerializeField] private GameObject stageRoot;
        [SerializeField] private Camera stageCamera;
        [SerializeField] private RawImage viewImage;
        [SerializeField] private GameObject koiModelPrefab;

        [Header("Stage Settings")]
        [SerializeField] private float cameraDistance = 24f;
        [SerializeField] private float cameraFovDeg = 28f;
        [SerializeField] private int maxRenderTextureSize = 896;

        private static readonly Quaternion ModelBaseLocalRotation = new Quaternion(-0.5f, 0.5f, -0.5f, 0.5f);

        private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
        private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int RainbowId = Shader.PropertyToID("_Rainbow");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int WaterDepthStrengthId = Shader.PropertyToID("_WaterDepthStrength");
        private static readonly int BlinkRateId = Shader.PropertyToID("_BlinkRate");
        private static readonly int BlinkPhaseId = Shader.PropertyToID("_BlinkPhase");
        private static readonly int BlinkOverrideId = Shader.PropertyToID("_BlinkOverride");

        private static readonly int IsSwimmingHash = Animator.StringToHash("isSwimming");
        private static readonly int SwimStateHash = Animator.StringToHash("swim");
        private static readonly int JumbStateHash = Animator.StringToHash("jumb");

        private sealed class Swimmer3D
        {
            public int fishId = -1;
            public bool active;
            public Transform pivot;
            public GameObject modelGo;
            public Animator animator;
            public SkinnedMeshRenderer smr;
            public MaterialPropertyBlock mpb;
            public float divePhase;
            public float diveZ;
            public float diveVelZ;
            public float rollDeg;
            public float pitchDeg;
            public float blinkPhase;
            public float chompTimer;
            public float blinkOverrideTimer;
            public float lastBlinkOverride = -1f;
            public float smoothedAngVel;
            public float chompPitchTimer;
            public float prevFinalZ;
            public bool hasPrevFinalZ;
            public float headingDeg;
            public float swayPhase;
            public float swayYaw;
            public float speedXYWorld;
            public float chompPitch;
            public float collisionZBias;
            public Vector2 uiPos;
            public bool wasPushedXY;
            public bool isJumping;
        }

        private RectTransform _pondRectTransform;
        private RawImage _viewImage;
        private GameObject _stageRoot;
        private Camera _stageCamera;
        private RenderTexture _renderTexture;
        private readonly List<Swimmer3D> _swimmers = new(7);
        private int _lastRtWidth;
        private int _lastRtHeight;
        private bool _initialized;
        private bool _createdStageRootAtRuntime;

        public bool IsReady => _initialized && _stageCamera != null && _viewImage != null && _swimmers.Count > 0;

        public void Initialize(RectTransform pondContainer, int slotCount)
        {
            if (pondContainer == null) return;
            _pondRectTransform = pondContainer;

            if (_initialized)
            {
                EnsureRenderTextureSize(pondContainer.rect);
                return;
            }

            var modelTemplate = ResolveKoiModelTemplate();
            if (modelTemplate == null)
            {
                Debug.LogWarning("[HomeZenPond3DStage] Could not resolve KoiCartoon 3D model template.");
                return;
            }

            EnsureViewRawImage(pondContainer);
            CreateStageAndCamera();
            StripLayerFromMainCameras();
            EnsureRenderTextureSize(pondContainer.rect);

            int count = Mathf.Clamp(slotCount, 1, 7);
            for (int i = 0; i < count; i++)
            {
                var sw = CreateSwimmerSlot(i, modelTemplate);
                _swimmers.Add(sw);
            }

            _initialized = _swimmers.Count > 0;
        }

        private GameObject ResolveKoiModelTemplate()
        {
            if (koiModelPrefab != null)
            {
                return koiModelPrefab;
            }

            var poolPrefab = Services.Get<GameController>()?.Pool?.Prefab;
            if (poolPrefab != null && poolPrefab.Model3DObject != null)
            {
                return poolPrefab.Model3DObject;
            }

#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/CarpFlow/Models/KoiCartoon/KoiCartoon.prefab");
#else
            return null;
#endif
        }

        private void EnsureViewRawImage(RectTransform pondContainer)
        {
            if (viewImage != null)
            {
                _viewImage = viewImage;
            }
            else
            {
                var existing = pondContainer.Find("ZenPond3DView");
                GameObject go;
                if (existing != null)
                {
                    go = existing.gameObject;
                }
                else
                {
                    go = new GameObject("ZenPond3DView", typeof(RectTransform), typeof(RawImage));
                    go.layer = pondContainer.gameObject.layer;
                    go.transform.SetParent(pondContainer, false);
                }

                var rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localScale = Vector3.one;
                rt.SetSiblingIndex(0);

                _viewImage = go.GetComponent<RawImage>();
                viewImage = _viewImage;
            }

            _viewImage.raycastTarget = false;
            _viewImage.color = new Color(1f, 1f, 1f, 0.96f);
        }

        private void CreateStageAndCamera()
        {
            if (stageRoot != null)
            {
                _stageRoot = stageRoot;
                _createdStageRootAtRuntime = false;
            }
            else
            {
                var existingRoot = GameObject.Find("HomeZenPond3DStage_Root");
                if (existingRoot != null)
                {
                    _stageRoot = existingRoot;
                    _createdStageRootAtRuntime = false;
                }
                else
                {
                    _stageRoot = new GameObject("HomeZenPond3DStage_Root");
                    _stageRoot.transform.position = new Vector3(0f, StageWorldY, 0f);
                    _stageRoot.layer = HomePondLayer;
                    _createdStageRootAtRuntime = true;
                }
                stageRoot = _stageRoot;
            }

            if (stageCamera != null)
            {
                _stageCamera = stageCamera;
            }
            else
            {
                var existingCam = _stageRoot.GetComponentInChildren<Camera>(true);
                if (existingCam != null)
                {
                    _stageCamera = existingCam;
                }
                else
                {
                    var camGo = new GameObject("HomeZenPond3DCam");
                    camGo.transform.SetParent(_stageRoot.transform, false);
                    camGo.transform.localPosition = new Vector3(0f, 0f, -cameraDistance);
                    camGo.transform.localRotation = Quaternion.identity;
                    camGo.layer = HomePondLayer;

                    _stageCamera = camGo.AddComponent<Camera>();
                    _stageCamera.orthographic = false;
                    _stageCamera.fieldOfView = cameraFovDeg;
                    _stageCamera.nearClipPlane = 1f;
                    _stageCamera.farClipPlane = 60f;
                    _stageCamera.depth = -20f;
                }
                stageCamera = _stageCamera;
            }

            _stageCamera.clearFlags = CameraClearFlags.SolidColor;
            _stageCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _stageCamera.cullingMask = 1 << HomePondLayer;
            _stageCamera.allowMSAA = false;
            _stageCamera.allowHDR = false;
            _stageCamera.useOcclusionCulling = false;
        }

        private static void StripLayerFromMainCameras()
        {
            int mask = ~(1 << HomePondLayer);
            var mainCam = Camera.main;
            if (mainCam != null) mainCam.cullingMask &= mask;

            var worldCam = Services.Get<GameController>()?.WorldCamera;
            if (worldCam != null && worldCam != mainCam) worldCam.cullingMask &= mask;
        }

        private Swimmer3D CreateSwimmerSlot(int index, GameObject modelTemplate)
        {
            var pivotGo = new GameObject($"HomeKoi3D_{index}");
            pivotGo.transform.SetParent(_stageRoot.transform, false);
            pivotGo.layer = HomePondLayer;

            var modelGo = Instantiate(modelTemplate, pivotGo.transform, false);
            modelGo.name = "Model3D";
            modelGo.transform.localPosition = Vector3.zero;
            modelGo.transform.localRotation = ModelBaseLocalRotation;
            modelGo.transform.localScale = Vector3.one;
            modelGo.SetActive(true);
            SetLayerRecursively(modelGo.transform, HomePondLayer);

            var smr = modelGo.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null)
            {
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                smr.receiveShadows = false;
            }

            var animator = modelGo.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            pivotGo.SetActive(false);

            float initDivePhase = index * 1.47f + UnityEngine.Random.Range(0f, 1.2f);
            return new Swimmer3D
            {
                fishId = -1,
                active = false,
                pivot = pivotGo.transform,
                modelGo = modelGo,
                animator = animator,
                smr = smr,
                mpb = new MaterialPropertyBlock(),
                divePhase = initDivePhase,
                swayPhase = initDivePhase,
                diveZ = UnityEngine.Random.Range(-0.25f, 0.85f),
                blinkPhase = index * 2.13f + UnityEngine.Random.Range(0f, 3.0f),
            };
        }

        private static void SetLayerRecursively(Transform t, int layer)
        {
            if (t == null) return;
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursively(t.GetChild(i), layer);
            }
        }

        private void EnsureRenderTextureSize(Rect pondRect)
        {
            if (_stageCamera == null || _viewImage == null) return;

            float w = Mathf.Max(64f, pondRect.width);
            float h = Mathf.Max(64f, pondRect.height);
            float aspect = Mathf.Clamp(w / h, 0.25f, 4f);

            int rtMaxSize = Mathf.Clamp(maxRenderTextureSize, 128, 2048);
            int rtW;
            int rtH;
            if (aspect >= 1f)
            {
                rtW = rtMaxSize;
                rtH = Mathf.Max(64, Mathf.RoundToInt(rtMaxSize / aspect));
            }
            else
            {
                rtH = rtMaxSize;
                rtW = Mathf.Max(64, Mathf.RoundToInt(rtMaxSize * aspect));
            }

            if (_renderTexture != null && _lastRtWidth == rtW && _lastRtHeight == rtH) return;

            if (_renderTexture != null)
            {
                _stageCamera.targetTexture = null;
                _viewImage.texture = null;
                _renderTexture.Release();
                Destroy(_renderTexture);
            }

            _renderTexture = new RenderTexture(rtW, rtH, 16, RenderTextureFormat.ARGB32)
            {
                name = "HomeZenPond3D_RT",
                antiAliasing = 1,
                useMipMap = false,
                autoGenerateMips = false,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _renderTexture.Create();
            _lastRtWidth = rtW;
            _lastRtHeight = rtH;

            _stageCamera.targetTexture = _renderTexture;
            _stageCamera.aspect = aspect;
            _viewImage.texture = _renderTexture;
        }

        public void ConfigureSlot(int index, bool active, FishDefinition def, KoiPalette palette)
        {
            if (!_initialized || index < 0 || index >= _swimmers.Count) return;
            var sw = _swimmers[index];
            bool sameFishAlreadyActive = sw.active && active && def != null && sw.fishId == def.id;
            sw.active = active && def != null;
            sw.fishId = sw.active ? def.id : -1;
            if (!sameFishAlreadyActive)
            {
                sw.hasPrevFinalZ = false;
                sw.diveVelZ = 0f;
                sw.pitchDeg = 0f;
                sw.swayYaw = 0f;
                sw.collisionZBias = 0f;
            }

            if (sw.pivot != null)
            {
                sw.pivot.gameObject.SetActive(sw.active);
            }
            if (!sw.active) return;

            if (sw.animator != null && sw.animator.gameObject.activeInHierarchy)
            {
                sw.animator.SetBool(IsSwimmingHash, true);
                if (!sameFishAlreadyActive)
                {
                    sw.animator.Play(SwimStateHash, 0, UnityEngine.Random.value);
                }
            }

            if (sw.smr != null)
            {
                Color colA = Color.white;
                Color colB = Color.white;
                if (palette != null && palette.entries != null && palette.entries.Length > 0)
                {
                    colA = palette.Get(def.koiColor.a);
                    colB = palette.Get(def.koiColor.b);
                }

                sw.smr.GetPropertyBlock(sw.mpb);
                sw.mpb.SetColor(ColorAId, colA);
                sw.mpb.SetColor(ColorBId, colB);
                sw.mpb.SetColor(LegacyColorId, colA);
                sw.mpb.SetFloat(SeedId, def.koiColor.PatternSeed);
                sw.mpb.SetFloat(RainbowId, def.IsRainbow ? 1f : 0f);
                sw.mpb.SetFloat(FlashId, 0f);
                sw.mpb.SetFloat(HitFlashId, 0f);
                sw.mpb.SetFloat(AlphaId, 1f);
                sw.mpb.SetFloat(WaterDepthStrengthId, 0.28f);
                sw.mpb.SetFloat(BlinkRateId, 1f);
                sw.mpb.SetFloat(BlinkPhaseId, sw.blinkPhase);
                sw.mpb.SetFloat(BlinkOverrideId, 0f);
                sw.lastBlinkOverride = 0f;
                sw.smr.SetPropertyBlock(sw.mpb);
            }
        }

        public void SetRenderingActive(bool active)
        {
            bool wasActive = _stageRoot != null && _stageRoot.activeSelf;
            if (_stageRoot != null && _stageRoot.activeSelf != active)
            {
                _stageRoot.SetActive(active);
            }
            if (_stageCamera != null && _stageCamera.enabled != active)
            {
                _stageCamera.enabled = active;
            }
            if (_viewImage != null && _viewImage.gameObject.activeSelf != active)
            {
                _viewImage.gameObject.SetActive(active);
            }
            if (active && !wasActive)
            {
                for (int i = 0; i < _swimmers.Count; i++)
                {
                    var sw = _swimmers[i];
                    if (sw.active && sw.animator != null && sw.animator.gameObject.activeInHierarchy)
                    {
                        sw.isJumping = false;
                        sw.animator.SetBool(IsSwimmingHash, true);
                        sw.animator.Play(SwimStateHash, 0, UnityEngine.Random.value);
                    }
                }
            }
        }

        public void TriggerChomp(int fishId)
        {
            if (!_initialized) return;
            for (int i = 0; i < _swimmers.Count; i++)
            {
                var sw = _swimmers[i];
                if (!sw.active || sw.fishId != fishId) continue;
                sw.chompTimer = 0.28f;
                sw.chompPitchTimer = 0.28f;
                sw.blinkOverrideTimer = 0.24f;
                // Keep swimming smoothly instead of snapping into jump clip mid-turn
                if (sw.animator != null && sw.animator.gameObject.activeInHierarchy)
                {
                    sw.animator.SetBool(IsSwimmingHash, true);
                    sw.animator.speed = Mathf.Max(sw.animator.speed, 1.95f);
                }
            }
        }

        public void UpdateSwimmer(
            int index,
            Rect pondRect,
            Vector2 uiPos,
            float headingDeg,
            float angularVel,
            float currentSpeed,
            float cruiseSpeed,
            float scaleMul,
            bool surfacingForInterest,
            float dt)
        {
            if (!_initialized || index < 0 || index >= _swimmers.Count) return;
            var sw = _swimmers[index];
            if (!sw.active || sw.pivot == null) return;

            EnsureRenderTextureSize(pondRect);

            float safeDt = Mathf.Clamp(dt, 0.0001f, 0.05f);
            float t = Time.unscaledTime;

            GetStageDimensions(pondRect, out float stageW, out float stageH);

            float u = (uiPos.x - pondRect.xMin) / Mathf.Max(1f, pondRect.width);
            float v = (uiPos.y - pondRect.yMin) / Mathf.Max(1f, pondRect.height);
            float worldX = (u - 0.5f) * stageW;
            float worldY = (v - 0.5f) * stageH;
            sw.uiPos = uiPos;
            sw.wasPushedXY = false;

            // Organic 3D diving & surfacing (staggered by slot when converging on food/tap)
            sw.collisionZBias *= Mathf.Exp(-1.6f * safeDt);
            float waveDepth = Mathf.Sin(t * 0.85f + sw.divePhase) * 1.15f
                            + Mathf.Sin(t * 1.55f + sw.divePhase * 1.7f) * 0.48f;
            float interestZ = Mathf.Clamp(-0.85f + (index % 4) * 0.36f, -0.95f, 0.45f);
            float targetDiveZ = Mathf.Clamp((surfacingForInterest ? interestZ : (0.45f + waveDepth)) + sw.collisionZBias, -0.95f, 2.25f);
            float zLerp = 1f - Mathf.Exp(-(surfacingForInterest ? 5.2f : 2.1f) * safeDt);
            sw.diveZ = Mathf.Lerp(sw.diveZ, targetDiveZ, zLerp);

            // Low-pass filter angular velocity so banking & sway stay silky smooth
            sw.smoothedAngVel = Mathf.Lerp(sw.smoothedAngVel, angularVel, 1f - Mathf.Exp(-4.5f * safeDt));

            // Gentle upward nose bump on chomp instead of snapping spine into jump clip
            float chompPitch = 0f;
            if (sw.chompPitchTimer > 0f)
            {
                sw.chompPitchTimer = Mathf.Max(0f, sw.chompPitchTimer - safeDt);
                float cp = 1f - (sw.chompPitchTimer / 0.28f);
                chompPitch = Mathf.Sin(cp * Mathf.PI) * 14f;
            }

            // 3D banking / roll into curves + gentle swaying rock
            float targetRoll = Mathf.Clamp(sw.smoothedAngVel * 0.24f, -22f, 22f)
                             + Mathf.Sin(t * 1.2f + sw.divePhase) * 5.5f;
            sw.rollDeg = Mathf.Lerp(sw.rollDeg, targetRoll, 1f - Mathf.Exp(-3.5f * safeDt));

            // Subtle organic S-wave yaw sway using integrated phase accumulator (prevents t * variableFreq phase jumps!)
            float speedNorm = Mathf.Clamp01(currentSpeed / Mathf.Max(10f, cruiseSpeed * 2.2f));
            float turnCalm = 1f - Mathf.Clamp01(Mathf.Abs(sw.smoothedAngVel) / 110f) * 0.65f;
            float swayFreq = 2.0f + speedNorm * 1.0f;
            sw.swayPhase = Mathf.Repeat(sw.swayPhase + swayFreq * safeDt, Mathf.PI * 2f);
            float targetSwayYaw = Mathf.Sin(sw.swayPhase) * (2.2f + speedNorm * 1.0f) * turnCalm;
            sw.swayYaw = Mathf.Lerp(sw.swayYaw, targetSwayYaw, 1f - Mathf.Exp(-6.0f * safeDt));

            sw.headingDeg = headingDeg;
            sw.chompPitch = chompPitch;
            sw.speedXYWorld = (currentSpeed / Mathf.Max(1f, pondRect.height)) * stageH;

            sw.pivot.localPosition = new Vector3(worldX, worldY, sw.diveZ);
            // Provisional rotation for accurate capsule orientation during Resolve3DCollisions;
            // final post-collision pitch is applied at the end of Resolve3DCollisions.
            sw.pivot.localRotation = Quaternion.Euler(0f, 0f, headingDeg + sw.swayYaw)
                                   * Quaternion.Euler(sw.rollDeg, sw.pitchDeg, 0f);

            float baseScale = (195f / Mathf.Max(1f, pondRect.height)) * stageH / 1.85f;
            sw.pivot.localScale = Vector3.one * (baseScale * Mathf.Max(0.25f, scaleMul));

            // Animator speed & chomp recovery
            if (sw.animator != null && sw.animator.gameObject.activeInHierarchy)
            {
                if (sw.isJumping)
                {
                    sw.chompTimer -= safeDt;
                    if (sw.chompTimer <= 0f)
                    {
                        sw.isJumping = false;
                        sw.animator.SetBool(IsSwimmingHash, true);
                        sw.animator.CrossFadeInFixedTime(SwimStateHash, 0.12f, 0);
                    }
                }
                else
                {
                    float targetAnimSpeed = Mathf.Clamp(0.75f + (currentSpeed / Mathf.Max(10f, cruiseSpeed)) * 0.65f, 0.75f, 2.3f);
                    sw.animator.speed = Mathf.Lerp(sw.animator.speed, targetAnimSpeed, 1f - Mathf.Exp(-5f * safeDt));
                }
            }

            // Happy blink override after eating food
            if (sw.smr != null)
            {
                float blinkOvr = 0f;
                if (sw.blinkOverrideTimer > 0f)
                {
                    sw.blinkOverrideTimer = Mathf.Max(0f, sw.blinkOverrideTimer - safeDt);
                    float p = 1f - (sw.blinkOverrideTimer / 0.22f);
                    blinkOvr = Mathf.Sin(p * Mathf.PI);
                }
                if (Mathf.Abs(blinkOvr - sw.lastBlinkOverride) > 0.005f)
                {
                    sw.lastBlinkOverride = blinkOvr;
                    sw.smr.GetPropertyBlock(sw.mpb);
                    sw.mpb.SetFloat(BlinkOverrideId, blinkOvr);
                    sw.smr.SetPropertyBlock(sw.mpb);
                }
            }
        }

        private void GetStageDimensions(Rect pondRect, out float stageW, out float stageH)
        {
            float camDist = _stageCamera != null
                ? Mathf.Max(2f, Mathf.Abs(_stageCamera.transform.localPosition.z))
                : Mathf.Max(2f, cameraDistance);
            float camFov = _stageCamera != null ? _stageCamera.fieldOfView : cameraFovDeg;
            stageH = 2f * camDist * Mathf.Tan(camFov * 0.5f * Mathf.Deg2Rad);
            float aspect = _stageCamera != null
                ? _stageCamera.aspect
                : Mathf.Clamp(pondRect.width / Mathf.Max(1f, pondRect.height), 0.25f, 4f);
            stageW = stageH * aspect;
        }

        public void Resolve3DCollisions(Rect pondRect, float dt)
        {
            if (!_initialized) return;
            int count = _swimmers.Count;
            if (count == 0) return;

            const float minZ = -1.05f;
            const float maxZ = 2.65f;
            const int iterations = 2;
            float safeDt = Mathf.Clamp(dt, 0.0001f, 0.05f);
            float stepFrac = Mathf.Min(0.18f, safeDt * 6.5f);
            float maxPushXY = 0.75f * safeDt;
            float maxPushZ = 1.40f * safeDt;

            if (count >= 2)
            {
                for (int iter = 0; iter < iterations; iter++)
                {
                for (int i = 0; i < count; i++)
                {
                    var a = _swimmers[i];
                    if (!a.active || a.pivot == null) continue;

                    for (int j = i + 1; j < count; j++)
                    {
                        var b = _swimmers[j];
                        if (!b.active || b.pivot == null) continue;

                        Vector3 posA = a.pivot.localPosition;
                        Vector3 posB = b.pivot.localPosition;
                        Vector3 fwdA = a.pivot.localRotation * Vector3.right;
                        Vector3 fwdB = b.pivot.localRotation * Vector3.right;
                        float sA = a.pivot.localScale.x;
                        float sB = b.pivot.localScale.x;

                        Vector3 a0 = posA + fwdA * (0.46f * sA);
                        Vector3 a1 = posA - fwdA * (0.58f * sA);
                        Vector3 b0 = posB + fwdB * (0.46f * sB);
                        Vector3 b1 = posB - fwdB * (0.58f * sB);

                        float rA = 0.46f * sA;
                        float rB = 0.46f * sB;
                        float minDist = rA + rB;

                        ClosestPointsBetweenSegments(a0, a1, b0, b1, out Vector3 cA, out Vector3 cB);
                        Vector3 delta = cA - cB;
                        float dist = delta.magnitude;
                        if (dist >= minDist) continue;

                        float pen = minDist - dist;
                        Vector3 normal;
                        if (dist < 0.0001f)
                        {
                            normal = new Vector3(0.25f * (i < j ? 1f : -1f), 0.15f, i < j ? -1f : 1f).normalized;
                        }
                        else
                        {
                            normal = delta / dist;
                            bool canShiftZ = (posA.z > minZ + 0.05f && posA.z < maxZ - 0.05f)
                                          || (posB.z > minZ + 0.05f && posB.z < maxZ - 0.05f);
                            if (canShiftZ)
                            {
                                normal.z *= 1.8f;
                                normal.Normalize();
                            }
                        }

                        float oldXA = posA.x;
                        float oldYA = posA.y;
                        float oldZA = posA.z;
                        float oldZB = posB.z;
                        Vector3 push = normal * (pen * stepFrac);
                        push.z = Mathf.Clamp(push.z, -maxPushZ, maxPushZ);
                        Vector2 pushXY = new Vector2(push.x, push.y);
                        float pushXYMag = pushXY.magnitude;
                        if (pushXYMag > maxPushXY && pushXYMag > 1e-5f)
                        {
                            pushXY *= maxPushXY / pushXYMag;
                            push.x = pushXY.x;
                            push.y = pushXY.y;
                        }
                        posA += push;
                        posB -= push;
                        posA.z = Mathf.Clamp(posA.z, minZ, maxZ);
                        posB.z = Mathf.Clamp(posB.z, minZ, maxZ);

                        // If Z clamping left residual overlap, resolve cleanly in XY so meshes never interpenetrate
                        Vector3 newDelta = (posA + (cA - (posA - push))) - (posB + (cB - (posB + push)));
                        float dz = newDelta.z;
                        float residualSq = minDist * minDist - dz * dz;
                        if (residualSq > 0.0001f)
                        {
                            Vector2 xyDelta = new Vector2(newDelta.x, newDelta.y);
                            float curXy = xyDelta.magnitude;
                            float reqXy = Mathf.Sqrt(residualSq);
                            if (curXy < reqXy)
                            {
                                Vector2 xyDir = curXy > 0.0001f
                                    ? (xyDelta / curXy)
                                    : new Vector2(i < j ? 1f : -1f, 0f);
                                float xyPush = Mathf.Min((reqXy - curXy) * stepFrac, maxPushXY);
                                posA.x += xyDir.x * xyPush;
                                posA.y += xyDir.y * xyPush;
                                posB.x -= xyDir.x * xyPush;
                                posB.y -= xyDir.y * xyPush;
                            }
                        }

                        bool movedXY = (Mathf.Abs(posA.x - oldXA) + Mathf.Abs(posA.y - oldYA)) > 1e-5f;
                        a.pivot.localPosition = posA;
                        b.pivot.localPosition = posB;
                        a.diveZ = posA.z;
                        b.diveZ = posB.z;
                        a.collisionZBias = Mathf.Clamp(a.collisionZBias + (posA.z - oldZA) * 0.22f, -1.2f, 1.2f);
                        b.collisionZBias = Mathf.Clamp(b.collisionZBias + (posB.z - oldZB) * 0.22f, -1.2f, 1.2f);
                        if (movedXY)
                        {
                            a.wasPushedXY = true;
                            b.wasPushedXY = true;
                        }
                    }
                }
                }
            }

            // Final pass: compute true post-collision 3D Z-velocity pitch so nose always dips when diving (+Z)
            // and lifts when surfacing (-Z), including collision-induced over/under ducking.
            for (int i = 0; i < count; i++)
            {
                var sw = _swimmers[i];
                if (!sw.active || sw.pivot == null) continue;

                float curZ = sw.pivot.localPosition.z;
                float actualVelZ = sw.hasPrevFinalZ ? Mathf.Clamp((curZ - sw.prevFinalZ) / safeDt, -1.6f, 1.6f) : 0f;
                sw.prevFinalZ = curZ;
                sw.hasPrevFinalZ = true;
                sw.diveZ = curZ;
                sw.diveVelZ = Mathf.Lerp(sw.diveVelZ, actualVelZ, 1f - Mathf.Exp(-4.2f * safeDt));

                float targetPitch = Mathf.Atan2(-sw.diveVelZ * 0.85f, Mathf.Max(0.65f, sw.speedXYWorld)) * Mathf.Rad2Deg
                                  + sw.chompPitch;
                targetPitch = Mathf.Clamp(targetPitch, -24f, 24f);
                sw.pitchDeg = Mathf.Lerp(sw.pitchDeg, targetPitch, 1f - Mathf.Exp(-4.5f * safeDt));

                sw.pivot.localRotation = Quaternion.Euler(0f, 0f, sw.headingDeg + sw.swayYaw)
                                       * Quaternion.Euler(sw.rollDeg, sw.pitchDeg, 0f);
            }
        }

        public bool TryGetResolvedUiPos(int index, Rect pondRect, out Vector2 uiPos)
        {
            uiPos = default;
            if (!_initialized || index < 0 || index >= _swimmers.Count) return false;
            var sw = _swimmers[index];
            if (!sw.active || sw.pivot == null || !sw.wasPushedXY) return false;

            GetStageDimensions(pondRect, out float stageW, out float stageH);
            Vector3 p = sw.pivot.localPosition;
            float u = (p.x / Mathf.Max(0.001f, stageW)) + 0.5f;
            float v = (p.y / Mathf.Max(0.001f, stageH)) + 0.5f;
            uiPos = new Vector2(
                pondRect.xMin + u * pondRect.width,
                pondRect.yMin + v * pondRect.height);
            return true;
        }

        public void SetClampedUiPos(int index, Rect pondRect, Vector2 clampedUiPos)
        {
            if (!_initialized || index < 0 || index >= _swimmers.Count) return;
            var sw = _swimmers[index];
            if (!sw.active || sw.pivot == null) return;

            GetStageDimensions(pondRect, out float stageW, out float stageH);
            float u = (clampedUiPos.x - pondRect.xMin) / Mathf.Max(1f, pondRect.width);
            float v = (clampedUiPos.y - pondRect.yMin) / Mathf.Max(1f, pondRect.height);
            Vector3 p = sw.pivot.localPosition;
            p.x = (u - 0.5f) * stageW;
            p.y = (v - 0.5f) * stageH;
            sw.pivot.localPosition = p;
            sw.uiPos = clampedUiPos;
            sw.wasPushedXY = false;
        }

        private static void ClosestPointsBetweenSegments(
            Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2,
            out Vector3 c1, out Vector3 c2)
        {
            Vector3 d1 = q1 - p1;
            Vector3 d2 = q2 - p2;
            Vector3 r = p1 - p2;
            float a = Vector3.Dot(d1, d1);
            float e = Vector3.Dot(d2, d2);
            float f = Vector3.Dot(d2, r);
            float s, t;

            if (a <= 1e-6f && e <= 1e-6f)
            {
                c1 = p1;
                c2 = p2;
                return;
            }
            if (a <= 1e-6f)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-6f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom > 1e-6f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f)
                    {
                        t = 0f;
                        s = Mathf.Clamp01(-c / a);
                    }
                    else if (t > 1f)
                    {
                        t = 1f;
                        s = Mathf.Clamp01((b - c) / a);
                    }
                }
            }

            c1 = p1 + d1 * s;
            c2 = p2 + d2 * t;
        }

        private void OnDisable()
        {
            SetRenderingActive(false);
        }

        private void OnDestroy()
        {
            if (_stageCamera != null)
            {
                _stageCamera.targetTexture = null;
            }
            if (_viewImage != null)
            {
                _viewImage.texture = null;
            }
            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }
            if (_createdStageRootAtRuntime && _stageRoot != null)
            {
                Destroy(_stageRoot);
                _stageRoot = null;
            }
        }
    }
}
