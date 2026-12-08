using CarpFlow.Data;
using CarpFlow.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Visual component for rendering a Koi Fish in UI with custom dual-color shader
    /// and grayscale lock state, along with center lock icon and unlock level text.
    /// </summary>
    public class FishVisualUI : MonoBehaviour
    {
        private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
        private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int RainbowId = Shader.PropertyToID("_Rainbow");
        private static readonly int GrayscaleId = Shader.PropertyToID("_Grayscale");
        private static readonly int BlessingIntensityId = Shader.PropertyToID("_BlessingIntensity");
        private static readonly int BlessingFlashId = Shader.PropertyToID("_BlessingFlash");
        private static readonly int BlessingColorId = Shader.PropertyToID("_BlessingColor");
        private static readonly int TierColorId = Shader.PropertyToID("_TierColor");
        private static readonly int TierGlowId = Shader.PropertyToID("_TierGlow");
        private static readonly int TierSpeedId = Shader.PropertyToID("_TierSpeed");
        private static readonly int TierPrismaticId = Shader.PropertyToID("_TierPrismatic");
        private static readonly int SpineAId = Shader.PropertyToID("_SpineA");
        private static readonly int SpineBId = Shader.PropertyToID("_SpineB");

        [Header("Image Target")]
        [SerializeField] private Image fishImage;

        [Header("Lock Overlay Elements")]
        [SerializeField] private GameObject lockOverlay;
        [SerializeField] private Image lockIcon;
        [SerializeField] private TMP_Text levelUnlockText;

        [Header("Shader / Material")]
        [SerializeField] private Material koiUIMaterial;

        [Header("Animation Settings")]
        [Tooltip("Bật/tắt animation bơi (Slot chính bật, slot 2 bên có thể tắt để tối ưu CPU)")]
        [SerializeField] private bool isAnimated = true;
        [Tooltip("Số khung hình cập nhật mỗi giây (30 fps chuẩn mobile, mượt mà và không giật lag)")]
        [SerializeField] private float animFps = 30f;
        [Tooltip("Góc xoay hướng cá (90 độ = hướng lên trên)")]
        [SerializeField] private float rotationAngle = 90f;

        private Material _instancedMat;
        private Sprite[] _swimFrames;
        private float _animTimer;
        private int _frameIndex;
        private bool _isCustomSprite;
        private bool _isLocked;
        private Color _tierColor = new Color(0.49f, 0.91f, 1f, 1f);
        private float _tierGlow;
        private float _tierSpeed = 2f;
        private float _tierPrismatic;

        public const int SeamlessLoopStart = 45;
        public const int SeamlessLoopLength = 29;

        public bool IsLocked => _isLocked;
        public Material BaseKoiUIMaterial => koiUIMaterial;

        public float AnimFps
        {
            get => animFps;
            set => animFps = Mathf.Clamp(value, 6f, 60f);
        }

        public bool IsAnimated
        {
            get => isAnimated;
            set => isAnimated = value;
        }

        public void RandomizeAnimPhase()
        {
            GetLoopBounds(_swimFrames != null ? _swimFrames.Length : 100, out int start, out int len);
            _frameIndex = start + UnityEngine.Random.Range(0, Mathf.Max(1, len));
            _animTimer = UnityEngine.Random.value * (1f / Mathf.Max(1f, animFps));
        }

        private static void GetLoopBounds(int totalFrames, out int start, out int len)
        {
            if (totalFrames >= SeamlessLoopStart + SeamlessLoopLength)
            {
                start = SeamlessLoopStart;
                len = SeamlessLoopLength;
            }
            else
            {
                start = 0;
                len = Mathf.Max(1, totalFrames);
            }
        }

        public float RotationAngle
        {
            get => rotationAngle;
            set
            {
                rotationAngle = value;
                if (fishImage != null) fishImage.transform.localRotation = Quaternion.Euler(0, 0, rotationAngle);
            }
        }

        private void Awake()
        {
            if (fishImage == null) fishImage = GetComponent<Image>();
            if (fishImage != null)
            {
                fishImage.preserveAspect = true;
                fishImage.transform.localRotation = Quaternion.Euler(0, 0, rotationAngle);
            }
            EnsureMaterial();
        }

        private void OnEnable()
        {
            _animTimer = 0f;
            int total = _swimFrames != null ? _swimFrames.Length : 100;
            GetLoopBounds(total, out int start, out int len);
            if (_frameIndex < start || _frameIndex >= start + len)
                _frameIndex = start;
            if (fishImage != null)
            {
                fishImage.preserveAspect = true;
                fishImage.transform.localRotation = Quaternion.Euler(0, 0, rotationAngle);
            }
        }

        private void OnDisable()
        {
            SetBlessingEffect(0f, 0f);
        }

        private void Update()
        {
            // Tối ưu: Nếu không bật animate hoặc là custom sprite thì thoát ngay, không tốn CPU
            if (!isAnimated || _isCustomSprite || _swimFrames == null || _swimFrames.Length == 0) return;

            // Vòng lặp liền mạch 29 frame [45..73], bước từng frame tránh khựng ở điểm nối
            _animTimer += Time.unscaledDeltaTime;
            float frameDuration = 1f / Mathf.Max(1f, animFps);
            if (_animTimer >= frameDuration)
            {
                int steps = (int)(_animTimer / frameDuration);
                _animTimer %= frameDuration;
                GetLoopBounds(_swimFrames.Length, out int start, out int len);
                int offset = ((_frameIndex - start) + steps) % len;
                if (offset < 0) offset += len;
                _frameIndex = start + offset;
                if (fishImage != null && _swimFrames[_frameIndex] != null)
                {
                    fishImage.sprite = _swimFrames[_frameIndex];
                }
                ApplySpineForCurrentFrame();
            }
        }

        private void ApplySpineForCurrentFrame()
        {
            if (_instancedMat == null) return;
            if (!_isCustomSprite && _swimFrames != null && _swimFrames.Length > 0)
            {
                Fish.GetSpineVectors(_frameIndex, out var spineA, out var spineB);
                _instancedMat.SetVector(SpineAId, spineA);
                _instancedMat.SetVector(SpineBId, spineB);
            }
            else
            {
                _instancedMat.SetVector(SpineAId, Vector4.zero);
                _instancedMat.SetVector(SpineBId, Vector4.zero);
            }
        }

        private void EnsureMaterial()
        {
            if (_instancedMat != null) return;
            if (fishImage == null) fishImage = GetComponent<Image>();
            if (koiUIMaterial != null)
            {
                _instancedMat = new Material(koiUIMaterial);
                if (fishImage != null) fishImage.material = _instancedMat;
            }
            else if (fishImage != null && fishImage.material != null && fishImage.material != fishImage.defaultMaterial)
            {
                _instancedMat = new Material(fishImage.material);
                fishImage.material = _instancedMat;
            }
        }

        private void OnDestroy()
        {
            if (_instancedMat != null)
            {
                Destroy(_instancedMat);
                _instancedMat = null;
            }
        }

        public void Setup(FishDefinition def, KoiPalette palette, bool isLocked, Sprite fallbackSprite = null, Sprite[] swimFrames = null)
        {
            if (def == null)
            {
                gameObject.SetActive(false);
                return;
            }

            gameObject.SetActive(true);
            EnsureMaterial();

            _isLocked = isLocked;
            _swimFrames = swimFrames;
            _isCustomSprite = def.customSprite != null;

            // 1. Sprite
            if (fishImage != null)
            {
                var c = fishImage.color;
                c.a = 1f;
                fishImage.color = c;
                fishImage.preserveAspect = true;
                fishImage.transform.localRotation = Quaternion.Euler(0, 0, rotationAngle);
                if (_isCustomSprite)
                {
                    fishImage.sprite = def.customSprite;
                }
                else if (_swimFrames != null && _swimFrames.Length > 0)
                {
                    GetLoopBounds(_swimFrames.Length, out int start, out int len);
                    if (_frameIndex < start || _frameIndex >= start + len)
                        _frameIndex = start;
                    fishImage.sprite = _swimFrames[_frameIndex];
                }
                else if (fallbackSprite != null)
                {
                    fishImage.sprite = fallbackSprite;
                }
            }

            // 2. Colors
            Color colA = Color.white;
            Color colB = Color.white;
            if (palette != null && palette.entries != null && palette.entries.Length > 0)
            {
                colA = palette.Get(def.koiColor.a);
                colB = palette.Get(def.koiColor.b);
            }

            // 3. Apply shader properties
            if (_instancedMat != null)
            {
                _instancedMat.SetColor(ColorAId, colA);
                _instancedMat.SetColor(ColorBId, colB);
                _instancedMat.SetFloat(SeedId, def.koiColor.PatternSeed);
                _instancedMat.SetFloat(RainbowId, def.IsRainbow ? 1f : 0f);
                _instancedMat.SetFloat(GrayscaleId, isLocked ? 1f : 0f);
                _instancedMat.SetFloat(BlessingIntensityId, 0f);
                _instancedMat.SetFloat(BlessingFlashId, 0f);
                _instancedMat.SetColor(BlessingColorId, new Color(1f, 0.88f, 0.32f, 1f));
                _instancedMat.SetColor(TierColorId, _tierColor);
                _instancedMat.SetFloat(TierGlowId, isLocked ? 0f : _tierGlow);
                _instancedMat.SetFloat(TierSpeedId, _tierSpeed);
                _instancedMat.SetFloat(TierPrismaticId, isLocked ? 0f : _tierPrismatic);
                ApplySpineForCurrentFrame();
            }
            else if (fishImage != null)
            {
                // Fallback if shader not available
                fishImage.color = isLocked ? new Color(0.35f, 0.35f, 0.38f, 1f) : colA;
            }

            // 4. Lock overlay (Icon Lock & Txt level unlock ở giữa)
            if (lockOverlay != null)
            {
                lockOverlay.SetActive(isLocked);
            }

            if (lockIcon != null)
            {
                lockIcon.gameObject.SetActive(isLocked);
            }

            if (levelUnlockText != null)
            {
                levelUnlockText.gameObject.SetActive(isLocked);
                if (isLocked)
                {
                    if (def.IsRainbow)
                        CarpFlow.Localization.LocalizationManager.SetText(levelUnlockText, "ui.spin.title", "Lucky Spin");
                    else
                        CarpFlow.Localization.LocalizationManager.SetText(levelUnlockText, "ui.fish_collection.level_lock", $"Lv. {def.unlockLevel}", def.unlockLevel);
                }
            }
        }

        public void SetAlpha(float alpha)
        {
            if (fishImage != null)
            {
                var c = fishImage.color;
                // Cá đã unlock bắt buộc alpha phải luôn luôn là 1.0f
                c.a = !_isLocked ? 1f : alpha;
                fishImage.color = c;
            }
        }

        /// <summary>
        /// Điều khiển shader hào quang chúc phúc hoàng kim và điểm nổ cực quang trắng vàng
        /// </summary>
        public void SetBlessingEffect(float intensity, float flash = 0f)
        {
            EnsureMaterial();
            if (_instancedMat != null)
            {
                _instancedMat.SetFloat(BlessingIntensityId, Mathf.Clamp01(intensity));
                _instancedMat.SetFloat(BlessingFlashId, Mathf.Clamp01(flash));
            }
        }

        public void SetBlessingColor(Color color)
        {
            EnsureMaterial();
            if (_instancedMat != null)
            {
                _instancedMat.SetColor(BlessingColorId, color);
            }
        }

        public void ApplyLevelTier(int level, KoiFoodConfig foodConfig = null, bool isMaxLevel = false)
        {
            var style = KoiLevelTierVisuals.GetStyle(level, foodConfig, isMaxLevel);
            _tierColor = style.tierColor;
            _tierGlow = _isLocked ? 0f : style.shaderGlow;
            _tierSpeed = style.shaderSpeed;
            _tierPrismatic = (!_isLocked && style.prismatic) ? 1f : 0f;

            EnsureMaterial();
            if (_instancedMat != null)
            {
                _instancedMat.SetColor(TierColorId, _tierColor);
                _instancedMat.SetFloat(TierGlowId, _tierGlow);
                _instancedMat.SetFloat(TierSpeedId, _tierSpeed);
                _instancedMat.SetFloat(TierPrismaticId, _tierPrismatic);
            }
        }

        public void ResetLevelTier()
        {
            _tierGlow = 0f;
            _tierPrismatic = 0f;
            if (_instancedMat != null)
            {
                _instancedMat.SetFloat(TierGlowId, 0f);
                _instancedMat.SetFloat(TierPrismaticId, 0f);
            }
        }

        /// <summary>
        /// Bật/tắt hoặc điều chỉnh cường độ hiệu ứng cầu vồng (_Rainbow) trên shader KoiTintUI.
        /// </summary>
        public void SetRainbow(float value)
        {
            EnsureMaterial();
            if (_instancedMat != null)
            {
                _instancedMat.SetFloat(RainbowId, Mathf.Clamp01(value));
            }
        }
    }
}
