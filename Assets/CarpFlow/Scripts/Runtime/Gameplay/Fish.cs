using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarpFlow.Gameplay
{
    public enum FishState
    {
        Lane,
        ToPond,
        Pond,
        ToGate,
        Gone,
    }

    /// <summary>Koi view + state. Visual identity comes from the KoiTint shader via a MaterialPropertyBlock.</summary>
    public class Fish : MonoBehaviour
    {
        public const float DefaultLocalZ = 0.65f;
        public static float DefaultZ { get; private set; } = DefaultLocalZ;

        public static void SyncDefaultZ(Transform poolTransform)
        {
            DefaultZ = poolTransform != null
                ? poolTransform.TransformPoint(new Vector3(0f, 0f, DefaultLocalZ)).z
                : DefaultLocalZ;
        }

        private static readonly int ColorAId = Shader.PropertyToID("_ColorA");
        private static readonly int ColorBId = Shader.PropertyToID("_ColorB");
        private static readonly int SeedId = Shader.PropertyToID("_Seed");
        private static readonly int RainbowId = Shader.PropertyToID("_Rainbow");
        private static readonly int FlashId = Shader.PropertyToID("_Flash");
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");
        private static readonly int ColorIndexAId = Shader.PropertyToID("_ColorIndexA");
        private static readonly int ColorIndexBId = Shader.PropertyToID("_ColorIndexB");
        private static readonly int ColorblindGlyphsId = Shader.PropertyToID("_ColorblindGlyphs");
        private static readonly int SpineAId = Shader.PropertyToID("_SpineA");
        private static readonly int SpineBId = Shader.PropertyToID("_SpineB");
        private static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        private static readonly int BlinkPhaseId = Shader.PropertyToID("_BlinkPhase");
        private static readonly int IsSwimmingHash = Animator.StringToHash("isSwimming");
        private static readonly int IsJumbHash = Animator.StringToHash("isJumb");
        private static readonly int IdleStateHash = Animator.StringToHash("idle");
        private static readonly int SwimStateHash = Animator.StringToHash("swim");
        private static readonly int JumbStateHash = Animator.StringToHash("jumb");

        private static readonly Dictionary<int, int> SpriteFrameCache = new Dictionary<int, int>(128);

        // Precomputed 8-station C2-smooth spine curve (u = 0.10, 0.22, 0.34, 0.46, 0.58, 0.70, 0.82, 0.94)
        // for frame_001 .. frame_100 (2 Vector4s per frame = 200 entries).
        private static readonly Vector4[] SpineTable = new Vector4[]
        {
            new Vector4(0.0000f, 0.0000f, 0.0000f, 0.0000f), new Vector4(0.0000f, 0.0000f, 0.0000f, 0.0000f),
            new Vector4(-0.0001f, -0.0017f, -0.0028f, -0.0028f), new Vector4(-0.0020f, -0.0006f, 0.0009f, 0.0024f),
            new Vector4(-0.0006f, -0.0036f, -0.0054f, -0.0053f), new Vector4(-0.0034f, -0.0007f, 0.0022f, 0.0048f),
            new Vector4(-0.0012f, -0.0053f, -0.0078f, -0.0073f), new Vector4(-0.0042f, -0.0002f, 0.0036f, 0.0070f),
            new Vector4(-0.0033f, -0.0080f, -0.0105f, -0.0091f), new Vector4(-0.0045f, 0.0008f, 0.0052f, 0.0088f),
            new Vector4(-0.0088f, -0.0130f, -0.0143f, -0.0110f), new Vector4(-0.0044f, 0.0021f, 0.0068f, 0.0099f),
            new Vector4(-0.0191f, -0.0209f, -0.0193f, -0.0127f), new Vector4(-0.0036f, 0.0038f, 0.0078f, 0.0095f),
            new Vector4(-0.0347f, -0.0317f, -0.0251f, -0.0139f), new Vector4(-0.0021f, 0.0057f, 0.0080f, 0.0071f),
            new Vector4(-0.0557f, -0.0452f, -0.0312f, -0.0143f), new Vector4(0.0003f, 0.0076f, 0.0071f, 0.0021f),
            new Vector4(-0.0812f, -0.0604f, -0.0369f, -0.0132f), new Vector4(0.0037f, 0.0094f, 0.0047f, -0.0057f),
            new Vector4(-0.1106f, -0.0765f, -0.0412f, -0.0103f), new Vector4(0.0082f, 0.0109f, 0.0007f, -0.0165f),
            new Vector4(-0.1426f, -0.0924f, -0.0435f, -0.0052f), new Vector4(0.0136f, 0.0120f, -0.0051f, -0.0302f),
            new Vector4(-0.1739f, -0.1062f, -0.0432f, 0.0017f), new Vector4(0.0195f, 0.0122f, -0.0125f, -0.0462f),
            new Vector4(-0.2006f, -0.1158f, -0.0398f, 0.0098f), new Vector4(0.0244f, 0.0105f, -0.0219f, -0.0637f),
            new Vector4(-0.2166f, -0.1180f, -0.0324f, 0.0185f), new Vector4(0.0275f, 0.0062f, -0.0330f, -0.0818f),
            new Vector4(-0.2158f, -0.1097f, -0.0202f, 0.0277f), new Vector4(0.0288f, -0.0002f, -0.0453f, -0.0993f),
            new Vector4(-0.1945f, -0.0889f, -0.0026f, 0.0382f), new Vector4(0.0299f, -0.0069f, -0.0571f, -0.1153f),
            new Vector4(-0.1536f, -0.0570f, 0.0197f, 0.0504f), new Vector4(0.0328f, -0.0111f, -0.0662f, -0.1281f),
            new Vector4(-0.0977f, -0.0168f, 0.0451f, 0.0642f), new Vector4(0.0386f, -0.0115f, -0.0713f, -0.1367f),
            new Vector4(-0.0339f, 0.0271f, 0.0712f, 0.0781f), new Vector4(0.0458f, -0.0088f, -0.0724f, -0.1400f),
            new Vector4(0.0323f, 0.0714f, 0.0959f, 0.0898f), new Vector4(0.0515f, -0.0059f, -0.0706f, -0.1376f),
            new Vector4(0.0979f, 0.1141f, 0.1178f, 0.0976f), new Vector4(0.0533f, -0.0050f, -0.0675f, -0.1298f),
            new Vector4(0.1608f, 0.1537f, 0.1359f, 0.1007f), new Vector4(0.0502f, -0.0069f, -0.0635f, -0.1173f),
            new Vector4(0.2211f, 0.1901f, 0.1502f, 0.0994f), new Vector4(0.0431f, -0.0109f, -0.0586f, -0.1009f),
            new Vector4(0.2786f, 0.2230f, 0.1605f, 0.0943f), new Vector4(0.0335f, -0.0156f, -0.0523f, -0.0813f),
            new Vector4(0.3350f, 0.2533f, 0.1673f, 0.0862f), new Vector4(0.0225f, -0.0196f, -0.0439f, -0.0585f),
            new Vector4(0.3917f, 0.2816f, 0.1710f, 0.0756f), new Vector4(0.0109f, -0.0225f, -0.0332f, -0.0325f),
            new Vector4(0.4469f, 0.3073f, 0.1717f, 0.0634f), new Vector4(-0.0002f, -0.0235f, -0.0202f, -0.0042f),
            new Vector4(0.4984f, 0.3289f, 0.1694f, 0.0507f), new Vector4(-0.0093f, -0.0216f, -0.0049f, 0.0253f),
            new Vector4(0.5413f, 0.3436f, 0.1632f, 0.0381f), new Vector4(-0.0151f, -0.0159f, 0.0122f, 0.0541f),
            new Vector4(0.5685f, 0.3478f, 0.1518f, 0.0255f), new Vector4(-0.0179f, -0.0073f, 0.0301f, 0.0806f),
            new Vector4(0.5724f, 0.3372f, 0.1338f, 0.0118f), new Vector4(-0.0195f, 0.0020f, 0.0467f, 0.1031f),
            new Vector4(0.5463f, 0.3092f, 0.1087f, -0.0036f), new Vector4(-0.0226f, 0.0086f, 0.0591f, 0.1197f),
            new Vector4(0.4867f, 0.2630f, 0.0772f, -0.0209f), new Vector4(-0.0287f, 0.0100f, 0.0652f, 0.1286f),
            new Vector4(0.3977f, 0.2021f, 0.0418f, -0.0386f), new Vector4(-0.0372f, 0.0065f, 0.0646f, 0.1289f),
            new Vector4(0.2908f, 0.1335f, 0.0061f, -0.0542f), new Vector4(-0.0454f, 0.0005f, 0.0589f, 0.1211f),
            new Vector4(0.1817f, 0.0662f, -0.0258f, -0.0655f), new Vector4(-0.0504f, -0.0047f, 0.0508f, 0.1076f),
            new Vector4(0.0851f, 0.0085f, -0.0505f, -0.0709f), new Vector4(-0.0504f, -0.0070f, 0.0425f, 0.0911f),
            new Vector4(0.0081f, -0.0357f, -0.0667f, -0.0703f), new Vector4(-0.0457f, -0.0062f, 0.0351f, 0.0736f),
            new Vector4(-0.0481f, -0.0658f, -0.0743f, -0.0646f), new Vector4(-0.0375f, -0.0034f, 0.0285f, 0.0562f),
            new Vector4(-0.0887f, -0.0848f, -0.0749f, -0.0550f), new Vector4(-0.0275f, -0.0001f, 0.0220f, 0.0390f),
            new Vector4(-0.1184f, -0.0956f, -0.0702f, -0.0427f), new Vector4(-0.0167f, 0.0031f, 0.0153f, 0.0223f),
            new Vector4(-0.1390f, -0.0997f, -0.0614f, -0.0287f), new Vector4(-0.0058f, 0.0061f, 0.0088f, 0.0067f),
            new Vector4(-0.1505f, -0.0978f, -0.0494f, -0.0139f), new Vector4(0.0047f, 0.0086f, 0.0027f, -0.0074f),
            new Vector4(-0.1521f, -0.0898f, -0.0351f, 0.0008f), new Vector4(0.0143f, 0.0107f, -0.0027f, -0.0194f),
            new Vector4(-0.1432f, -0.0760f, -0.0190f, 0.0148f), new Vector4(0.0227f, 0.0122f, -0.0073f, -0.0293f),
            new Vector4(-0.1239f, -0.0568f, -0.0015f, 0.0280f), new Vector4(0.0297f, 0.0132f, -0.0113f, -0.0373f),
            new Vector4(-0.0960f, -0.0334f, 0.0164f, 0.0396f), new Vector4(0.0352f, 0.0136f, -0.0146f, -0.0431f),
            new Vector4(-0.0616f, -0.0076f, 0.0337f, 0.0493f), new Vector4(0.0390f, 0.0134f, -0.0170f, -0.0466f),
            new Vector4(-0.0238f, 0.0189f, 0.0496f, 0.0569f), new Vector4(0.0412f, 0.0128f, -0.0184f, -0.0478f),
            new Vector4(0.0155f, 0.0451f, 0.0638f, 0.0622f), new Vector4(0.0417f, 0.0116f, -0.0191f, -0.0470f),
            new Vector4(0.0555f, 0.0707f, 0.0764f, 0.0656f), new Vector4(0.0406f, 0.0099f, -0.0192f, -0.0444f),
            new Vector4(0.0954f, 0.0954f, 0.0873f, 0.0670f), new Vector4(0.0380f, 0.0077f, -0.0186f, -0.0400f),
            new Vector4(0.1361f, 0.1196f, 0.0967f, 0.0664f), new Vector4(0.0338f, 0.0048f, -0.0173f, -0.0337f),
            new Vector4(0.1774f, 0.1430f, 0.1043f, 0.0637f), new Vector4(0.0279f, 0.0014f, -0.0153f, -0.0254f),
            new Vector4(0.2200f, 0.1659f, 0.1098f, 0.0585f), new Vector4(0.0202f, -0.0025f, -0.0124f, -0.0151f),
            new Vector4(0.2635f, 0.1879f, 0.1133f, 0.0509f), new Vector4(0.0109f, -0.0068f, -0.0086f, -0.0027f),
            new Vector4(0.3058f, 0.2077f, 0.1141f, 0.0413f), new Vector4(0.0006f, -0.0111f, -0.0040f, 0.0111f),
            new Vector4(0.3444f, 0.2237f, 0.1118f, 0.0299f), new Vector4(-0.0100f, -0.0148f, 0.0014f, 0.0258f),
            new Vector4(0.3753f, 0.2336f, 0.1056f, 0.0171f), new Vector4(-0.0202f, -0.0177f, 0.0073f, 0.0404f),
            new Vector4(0.3925f, 0.2343f, 0.0945f, 0.0031f), new Vector4(-0.0296f, -0.0194f, 0.0134f, 0.0539f),
            new Vector4(0.3891f, 0.2222f, 0.0778f, -0.0117f), new Vector4(-0.0377f, -0.0200f, 0.0193f, 0.0652f),
            new Vector4(0.3598f, 0.1953f, 0.0556f, -0.0263f), new Vector4(-0.0440f, -0.0194f, 0.0245f, 0.0736f),
            new Vector4(0.3041f, 0.1544f, 0.0294f, -0.0397f), new Vector4(-0.0480f, -0.0177f, 0.0287f, 0.0784f),
            new Vector4(0.2291f, 0.1043f, 0.0020f, -0.0504f), new Vector4(-0.0492f, -0.0152f, 0.0314f, 0.0794f),
            new Vector4(0.1466f, 0.0522f, -0.0234f, -0.0576f), new Vector4(-0.0477f, -0.0117f, 0.0326f, 0.0767f),
            new Vector4(0.0687f, 0.0048f, -0.0441f, -0.0607f), new Vector4(-0.0435f, -0.0077f, 0.0324f, 0.0707f),
            new Vector4(0.0036f, -0.0332f, -0.0584f, -0.0597f), new Vector4(-0.0372f, -0.0034f, 0.0310f, 0.0622f),
            new Vector4(-0.0469f, -0.0608f, -0.0660f, -0.0549f), new Vector4(-0.0294f, 0.0009f, 0.0283f, 0.0517f),
            new Vector4(-0.0838f, -0.0785f, -0.0673f, -0.0469f), new Vector4(-0.0206f, 0.0046f, 0.0245f, 0.0400f),
            new Vector4(-0.1098f, -0.0879f, -0.0632f, -0.0364f), new Vector4(-0.0114f, 0.0076f, 0.0196f, 0.0273f),
            new Vector4(-0.1266f, -0.0906f, -0.0549f, -0.0240f), new Vector4(-0.0022f, 0.0099f, 0.0140f, 0.0141f),
            new Vector4(-0.1340f, -0.0869f, -0.0433f, -0.0109f), new Vector4(0.0066f, 0.0114f, 0.0081f, 0.0013f),
            new Vector4(-0.1312f, -0.0770f, -0.0291f, 0.0024f), new Vector4(0.0144f, 0.0122f, 0.0022f, -0.0105f),
            new Vector4(-0.1171f, -0.0608f, -0.0131f, 0.0149f), new Vector4(0.0209f, 0.0124f, -0.0031f, -0.0205f),
            new Vector4(-0.0915f, -0.0389f, 0.0042f, 0.0262f), new Vector4(0.0261f, 0.0120f, -0.0078f, -0.0286f),
            new Vector4(-0.0565f, -0.0124f, 0.0220f, 0.0362f), new Vector4(0.0297f, 0.0111f, -0.0118f, -0.0348f),
            new Vector4(-0.0162f, 0.0159f, 0.0390f, 0.0442f), new Vector4(0.0319f, 0.0097f, -0.0150f, -0.0388f),
            new Vector4(0.0255f, 0.0437f, 0.0540f, 0.0500f), new Vector4(0.0325f, 0.0080f, -0.0172f, -0.0405f),
            new Vector4(0.0652f, 0.0688f, 0.0662f, 0.0533f), new Vector4(0.0316f, 0.0061f, -0.0183f, -0.0400f),
            new Vector4(0.1015f, 0.0906f, 0.0753f, 0.0541f), new Vector4(0.0292f, 0.0039f, -0.0185f, -0.0375f),
            new Vector4(0.1343f, 0.1090f, 0.0814f, 0.0526f), new Vector4(0.0255f, 0.0016f, -0.0179f, -0.0335f),
            new Vector4(0.1624f, 0.1237f, 0.0845f, 0.0492f), new Vector4(0.0208f, -0.0009f, -0.0168f, -0.0287f),
            new Vector4(0.1852f, 0.1341f, 0.0848f, 0.0441f), new Vector4(0.0156f, -0.0033f, -0.0153f, -0.0234f),
            new Vector4(0.2009f, 0.1396f, 0.0821f, 0.0377f), new Vector4(0.0100f, -0.0055f, -0.0137f, -0.0181f),
            new Vector4(0.2078f, 0.1392f, 0.0764f, 0.0303f), new Vector4(0.0046f, -0.0073f, -0.0117f, -0.0129f),
            new Vector4(0.2049f, 0.1327f, 0.0678f, 0.0224f), new Vector4(-0.0006f, -0.0088f, -0.0097f, -0.0078f),
            new Vector4(0.1919f, 0.1203f, 0.0570f, 0.0144f), new Vector4(-0.0050f, -0.0097f, -0.0075f, -0.0033f),
            new Vector4(0.1697f, 0.1029f, 0.0447f, 0.0069f), new Vector4(-0.0084f, -0.0100f, -0.0055f, 0.0005f),
            new Vector4(0.1408f, 0.0823f, 0.0320f, 0.0006f), new Vector4(-0.0106f, -0.0096f, -0.0037f, 0.0033f),
            new Vector4(0.1083f, 0.0604f, 0.0199f, -0.0043f), new Vector4(-0.0115f, -0.0087f, -0.0021f, 0.0050f),
            new Vector4(0.0756f, 0.0394f, 0.0093f, -0.0076f), new Vector4(-0.0112f, -0.0073f, -0.0008f, 0.0057f),
            new Vector4(0.0459f, 0.0211f, 0.0010f, -0.0091f), new Vector4(-0.0098f, -0.0054f, 0.0002f, 0.0056f),
            new Vector4(0.0216f, 0.0069f, -0.0043f, -0.0089f), new Vector4(-0.0075f, -0.0034f, 0.0008f, 0.0046f),
            new Vector4(0.0044f, -0.0021f, -0.0065f, -0.0071f), new Vector4(-0.0047f, -0.0015f, 0.0011f, 0.0030f),
            new Vector4(-0.0054f, -0.0062f, -0.0060f, -0.0042f), new Vector4(-0.0018f, 0.0001f, 0.0009f, 0.0010f),
            new Vector4(-0.0085f, -0.0060f, -0.0033f, -0.0008f), new Vector4(0.0009f, 0.0012f, 0.0003f, -0.0011f),
            new Vector4(-0.0070f, -0.0033f, -0.0001f, 0.0021f), new Vector4(0.0026f, 0.0017f, -0.0003f, -0.0026f),
            new Vector4(-0.0038f, -0.0006f, 0.0020f, 0.0032f), new Vector4(0.0030f, 0.0015f, -0.0007f, -0.0030f),
            new Vector4(-0.0010f, 0.0007f, 0.0020f, 0.0024f), new Vector4(0.0019f, 0.0008f, -0.0006f, -0.0020f),
        };

        public static void GetSpineVectors(int frameIdx, out Vector4 spineA, out Vector4 spineB)
        {
            int clamped = Mathf.Clamp(frameIdx, 0, 99);
            int offset = clamped * 2;
            spineA = SpineTable[offset];
            spineB = SpineTable[offset + 1];
        }

        public static void GetSpineVectors(Sprite sprite, out Vector4 spineA, out Vector4 spineB)
        {
            if (sprite == null)
            {
                spineA = Vector4.zero;
                spineB = Vector4.zero;
                return;
            }
            int id = sprite.GetInstanceID();
            if (!SpriteFrameCache.TryGetValue(id, out int frameIdx))
            {
                frameIdx = ParseFrameIndex(sprite.name);
                SpriteFrameCache[id] = frameIdx;
            }
            GetSpineVectors(frameIdx, out spineA, out spineB);
        }

        private const float SwimFrameDuration = 1f / 30f;
        private const int SeamlessLoopStart = 45;
        private const int SeamlessLoopLength = 29;

        private static Sprite[] _sharedSwimFrames;

        private bool _needsSpineUpdate;
        private Transform _bodyTransform;
        private float _animTimer;
        private int _frameIndex;

        [SerializeField] private SpriteRenderer body;
        [SerializeField] private SpriteRenderer cloud;
        [SerializeField] private Collider2D hitArea;

        [Header("3D Model (Optional)")]
        [SerializeField] private GameObject model3D;
        public GameObject Model3DObject => model3D;
        [SerializeField] private Animator animator3D;
        [SerializeField] private Renderer meshRenderer3D;
        [SerializeField] private float waterBobAmplitude = 0.12f;
        [SerializeField] private float waterBobFrequency = 2.0f;
        [SerializeField] private float waterBobScaleAmount = 0.038f;

        private MaterialPropertyBlock _mpb;
        private KoiPalette _palette;
        private float _wigglePhase;
        private float _wiggleBoostUntil;
        private float _seed;
        private float _jumpEndTime;
        private float _jumpAnimSpeed = 2.4f;
        private bool _isJumping;
        private bool _lastSwimParam;
        private Vector3 _model3DBaseLocalPos;
        private Vector3 _model3DBaseLocalScale = Vector3.one;
        private bool _model3DBaseCaptured;
        private float _bobWeight = 1f;
        private Tween _flashTween;
        private Tween _selectableTween;
        private SpriteRenderer _bubbleOverlay;
        private SpriteRenderer _schoolBadge;
        private SortingGroup _model3DSortingGroup;
        private int _sortingOrder = SortOrder.LaneFish;

        public bool IsUsing3D => model3D != null && meshRenderer3D != null;

        public static float PondDangerAgitation { get; set; } = 1f;
        public static bool PondFrozen { get; set; }
        public static float PondSwimAnimScale { get; set; } = 1f;

        public KoiColor Color { get; private set; }
        public bool Hidden { get; private set; }
        public bool IsRainbow { get; private set; }
        public FishState State { get; set; }
        public Lane Lane { get; set; }
        public float Angle { get; set; }
        public bool Selected { get; private set; }
        public bool IsSelectable => _isSelectable;
        private bool _isSelectable;
        public int LinkedSchoolCount { get; set; }
        private bool _hasResonanceBubble;
        public bool HasResonanceBubble
        {
            get => _hasResonanceBubble;
            set
            {
                _hasResonanceBubble = value;
                UpdateBubbleVisual();
            }
        }
        
        [Header("Rotation")]
        [Tooltip("Góc bù trừ khi cá xoay theo hướng di chuyển. Nếu cá bị nghiêng 90 độ, hãy đổi thành 0 hoặc -180.")]
        public float headingOffset = -90f;
        public float HeadingOffset => headingOffset;

        private static Sprite[] ResolveSwimFrames()
        {
            if (_sharedSwimFrames != null && _sharedSwimFrames.Length > 0 && _sharedSwimFrames[0] != null)
                return _sharedSwimFrames;
            _sharedSwimFrames = Core.GameServices.Config?.fishCollection?.swimFrames;
            return _sharedSwimFrames;
        }

        private void CaptureModel3DBase()
        {
            if (_model3DBaseCaptured || model3D == null) return;
            var lp = model3D.transform.localPosition;
            _model3DBaseLocalPos = new Vector3(lp.x, lp.y, 0f);
            _model3DBaseLocalScale = model3D.transform.localScale;
            _model3DBaseCaptured = true;
        }

        private SortingGroup EnsureModel3DSortingGroup()
        {
            if (model3D == null) return null;
            if (_model3DSortingGroup == null)
            {
                _model3DSortingGroup = model3D.GetComponent<SortingGroup>();
                if (_model3DSortingGroup == null)
                    _model3DSortingGroup = model3D.AddComponent<SortingGroup>();
            }
            return _model3DSortingGroup;
        }

        private void Awake()
        {
            if (IsUsing3D) EnsureModel3DSortingGroup();
            if (body != null) _bodyTransform = body.transform;
            if (IsUsing3D)
            {
                if (body != null) body.gameObject.SetActive(false);
                if (model3D != null)
                {
                    CaptureModel3DBase();
                    model3D.transform.localPosition = _model3DBaseLocalPos;
                    model3D.SetActive(true);
                }
            }
        }

        public void Setup(KoiColor color, bool hidden, KoiPalette palette)
        {
            _palette = palette;
            _mpb ??= new MaterialPropertyBlock();
            _seed = color.PatternSeed;
            _wigglePhase = Random.value * 10f;
            _jumpEndTime = 0f;
            _isJumping = false;
            _lastSwimParam = false;
            _bobWeight = 1f;
            _flashTween?.Kill();
            _flashTween = null;
            _selectableTween?.Kill();
            _selectableTween = null;
            Color = color;
            Hidden = hidden;
            IsRainbow = false;
            Selected = false;
            _isSelectable = false;
            LinkedSchoolCount = 0;
            _hasResonanceBubble = false;
            UpdateBubbleVisual();
            State = FishState.Lane;
            transform.DOKill();
            transform.localScale = Vector3.one;

            if (IsUsing3D)
            {
                if (body != null) body.gameObject.SetActive(false);
                if (model3D != null)
                {
                    CaptureModel3DBase();
                    model3D.transform.localPosition = _model3DBaseLocalPos;
                    model3D.transform.localScale = _model3DBaseLocalScale;
                    model3D.SetActive(true);
                }
                if (animator3D != null && animator3D.gameObject.activeInHierarchy)
                {
                    animator3D.speed = 1f;
                    animator3D.ResetTrigger(IsJumbHash);
                    animator3D.SetBool(IsSwimmingHash, false);
                    animator3D.Play(IdleStateHash, 0, Random.value);
                }
            }
            else if (body != null)
            {
                body.color = UnityEngine.Color.white;
            }

            if (cloud != null)
            {
                cloud.gameObject.SetActive(hidden);
                var cp = cloud.transform.localPosition;
                cloud.transform.localPosition = new Vector3(cp.x, cp.y, -2.5f);
                cloud.transform.localScale = new Vector3(0.64f, 0.64f, 0.64f);
                cloud.color = UnityEngine.Color.white;
            }
            SetSorting(SortOrder.LaneFish);

            if (!IsUsing3D)
            {
                var frames = ResolveSwimFrames();
                if (frames != null && frames.Length > 0)
                {
                    if (frames.Length >= SeamlessLoopStart + SeamlessLoopLength)
                        _frameIndex = SeamlessLoopStart + Random.Range(0, SeamlessLoopLength);
                    else
                        _frameIndex = Random.Range(0, frames.Length);
                    _animTimer = Random.value * SwimFrameDuration;
                    if (body != null && frames[_frameIndex] != null)
                    {
                        body.sprite = frames[_frameIndex];
                    }
                }
                else
                {
                    _frameIndex = 0;
                    _animTimer = 0f;
                }
            }

            ApplyVisual();
        }

        public void SetColor(KoiColor color)
        {
            Color = color;
            _seed = color.PatternSeed;
            ApplyVisual();
        }

        private void ApplyVisual()
        {
            var a = Hidden ? _palette.hiddenColor : _palette.Get(Color.a);
            var b = Hidden ? _palette.hiddenColor : _palette.Get(Color.b);

            bool glyphsOn = !Hidden && CarpFlow.Core.Services.Get<CarpFlow.Core.SaveService>()?.Data?.colorblindGlyphs == true;
            _needsSpineUpdate = (Color.a != Color.b) || glyphsOn;

            if (body != null && body.gameObject.activeInHierarchy)
            {
                body.GetPropertyBlock(_mpb);
                _mpb.SetColor(ColorAId, a);
                _mpb.SetColor(ColorBId, b);
                _mpb.SetFloat(SeedId, _seed);
                _mpb.SetFloat(RainbowId, IsRainbow ? 1f : 0f);
                _mpb.SetFloat(FlashId, 0f);
                _mpb.SetFloat(HitFlashId, 0f);
                _mpb.SetFloat(ColorIndexAId, Color.a);
                _mpb.SetFloat(ColorIndexBId, Color.b);
                _mpb.SetFloat(ColorblindGlyphsId, glyphsOn ? 1f : 0f);
                if (_needsSpineUpdate)
                {
                    int clamped = Mathf.Clamp(_frameIndex, 0, 99);
                    int offset = clamped * 2;
                    _mpb.SetVector(SpineAId, SpineTable[offset]);
                    _mpb.SetVector(SpineBId, SpineTable[offset + 1]);
                }
                body.SetPropertyBlock(_mpb);
            }

            if (meshRenderer3D != null && meshRenderer3D.gameObject.activeInHierarchy)
            {
                meshRenderer3D.GetPropertyBlock(_mpb);
                _mpb.SetColor(ColorAId, a);
                _mpb.SetColor(ColorBId, b);
                _mpb.SetColor("_Color", a);
                _mpb.SetFloat(SeedId, _seed);
                _mpb.SetFloat(RainbowId, IsRainbow ? 1f : 0f);
                _mpb.SetFloat(FlashId, 0f);
                _mpb.SetFloat(HitFlashId, 0f);
                _mpb.SetFloat(AlphaId, 1f);
                _mpb.SetFloat(ColorIndexAId, Color.a);
                _mpb.SetFloat(ColorIndexBId, Color.b);
                _mpb.SetFloat(ColorblindGlyphsId, glyphsOn ? 1f : 0f);
                _mpb.SetFloat(BlinkPhaseId, _wigglePhase);
                meshRenderer3D.SetPropertyBlock(_mpb);
            }
        }

        public void Flash(float duration = 0.25f)
        {
            _flashTween?.Kill();
            _flashTween = DOVirtual.Float(1f, 0f, duration, v =>
            {
                _mpb ??= new MaterialPropertyBlock();
                if (body != null && body.gameObject.activeInHierarchy)
                {
                    body.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(FlashId, v);
                    _mpb.SetFloat(HitFlashId, v);
                    body.SetPropertyBlock(_mpb);
                }
                if (meshRenderer3D != null && meshRenderer3D.gameObject.activeInHierarchy)
                {
                    meshRenderer3D.GetPropertyBlock(_mpb);
                    _mpb.SetFloat(FlashId, v);
                    _mpb.SetFloat(HitFlashId, v);
                    meshRenderer3D.SetPropertyBlock(_mpb);
                }
            }).SetTarget(this);
        }

        public void SetFlash(float v)
        {
            _mpb ??= new MaterialPropertyBlock();
            if (body != null && body.gameObject.activeInHierarchy)
            {
                body.GetPropertyBlock(_mpb);
                _mpb.SetFloat(FlashId, v);
                body.SetPropertyBlock(_mpb);
            }
            if (meshRenderer3D != null && meshRenderer3D.gameObject.activeInHierarchy)
            {
                meshRenderer3D.GetPropertyBlock(_mpb);
                _mpb.SetFloat(FlashId, v);
                _mpb.SetFloat(HitFlashId, v);
                meshRenderer3D.SetPropertyBlock(_mpb);
            }
        }

        /// <summary>Cloud Trap: dissolve the cloud and show the real color.</summary>
        public void Reveal()
        {
            if (!Hidden) return;
            Hidden = false;
            ApplyVisual();
            Flash();
            if (cloud != null)
            {
                cloud.transform.DOScale(1f, 0.35f).SetEase(Ease.OutQuad);
                cloud.DOFade(0f, 0.35f).OnComplete(() => cloud.gameObject.SetActive(false));
            }
        }

        public void MakeRainbow()
        {
            IsRainbow = true;
            if (Hidden) Reveal();
            ApplyVisual();
            Flash(0.4f);
            transform.DOKill(true);
            transform.localScale = Vector3.one;
            transform.DOPunchScale(Vector3.one * 0.35f, 0.4f, 6);
        }

        public void SetSelectable(bool on)
        {
            if (_isSelectable == on) return;
            _isSelectable = on;

            transform.DOKill();
            _selectableTween?.Kill();
            _selectableTween = null;

            if (on)
            {
                transform.DOScale(Vector3.one * 1.25f, 0.4f)
                         .SetEase(Ease.InOutSine)
                         .SetLoops(-1, LoopType.Yoyo);
            }
            else
            {
                transform.localScale = Vector3.one;
            }

            if (IsUsing3D)
            {
                if (on)
                {
                    SetSorting(SortOrder.Highlight);
                    _selectableTween = DOVirtual.Float(0f, 0.42f, 0.4f, v => SetFlash(v))
                        .SetLoops(-1, LoopType.Yoyo)
                        .SetEase(Ease.InOutSine)
                        .SetTarget(this);
                }
                else
                {
                    SetSorting(SortOrder.PondFish);
                    SetFlash(0f);
                }
                return;
            }

            if (on)
            {
                SetSorting(SortOrder.Highlight);
                if (body != null) body.DOFade(0.4f, 0.4f).SetLoops(-1, LoopType.Yoyo);
            }
            else
            {
                SetSorting(SortOrder.PondFish);
                if (body != null)
                {
                    body.DOKill();
                    body.color = UnityEngine.Color.white;
                }
            }
        }

        public void SetSorting(int order)
        {
            _sortingOrder = order;
            if (body != null) body.sortingOrder = order;
            if (cloud != null) cloud.sortingOrder = order + 10;
            if (_bubbleOverlay != null) _bubbleOverlay.sortingOrder = order + 12;
            var sg = EnsureModel3DSortingGroup();
            if (sg != null) sg.sortingOrder = order;
            if (meshRenderer3D != null) meshRenderer3D.sortingOrder = 0;
        }

        public void TriggerJump(float duration = 0.45f)
        {
            if (!IsUsing3D || animator3D == null || !animator3D.gameObject.activeInHierarchy) return;
            _jumpAnimSpeed = Mathf.Clamp(1.0f / Mathf.Max(duration, 0.18f), 1.2f, 3.8f);
            _jumpEndTime = Time.time + duration;
            _isJumping = true;
            bool wantSwimAfter = State != FishState.Lane && State != FishState.Gone;
            _lastSwimParam = wantSwimAfter;
            animator3D.SetBool(IsSwimmingHash, wantSwimAfter);
            animator3D.ResetTrigger(IsJumbHash);
            animator3D.speed = _jumpAnimSpeed;
            animator3D.CrossFadeInFixedTime(JumbStateHash, 0.03f, 0, 0f);
        }

        public bool HitTest(Vector2 world)
        {
            Vector2 d = (Vector2)transform.position - world;
            return d.sqrMagnitude < 1.69f;
        }

        public void FaceUp() => transform.rotation = Quaternion.Euler(0, 0, 90f);

        public void BoostWiggle(float duration = 0.25f)
        {
            _wiggleBoostUntil = Mathf.Max(_wiggleBoostUntil, Time.time + duration);
        }

        private void UpdateBubbleVisual()
        {
            if (_hasResonanceBubble)
            {
                if (_bubbleOverlay == null && (body != null || cloud != null))
                {
                    var go = new GameObject("ResonanceBubble");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = new Vector3(0f, 0f, -1.8f);
                    go.transform.localScale = new Vector3(0.95f, 0.95f, 1f);
                    _bubbleOverlay = go.AddComponent<SpriteRenderer>();
                    _bubbleOverlay.sprite = cloud != null ? cloud.sprite : body.sprite;
                    _bubbleOverlay.sortingOrder = _sortingOrder + 12;
                }
                if (_bubbleOverlay != null)
                {
                    _bubbleOverlay.gameObject.SetActive(true);
                    var col = _palette != null ? _palette.Get(Color.a) : UnityEngine.Color.cyan;
                    col.a = 0.45f;
                    _bubbleOverlay.color = col;
                }
            }
            else if (_bubbleOverlay != null)
            {
                _bubbleOverlay.gameObject.SetActive(false);
            }
        }

        public void PopResonanceBubble()
        {
            if (!_hasResonanceBubble) return;
            _hasResonanceBubble = false;
            if (_bubbleOverlay != null)
            {
                _bubbleOverlay.transform.DOKill();
                _bubbleOverlay.transform.DOScale(1.5f, 0.2f).SetEase(Ease.OutQuad)
                    .OnComplete(() => _bubbleOverlay.gameObject.SetActive(false));
            }
            Flash(0.25f);
        }

        private void Update()
        {
            bool frozen = PondFrozen && State == FishState.Pond;
            float pondAnimScale = State == FishState.Pond ? Mathf.Clamp(PondSwimAnimScale, 0.1f, 2f) : 1f;
            float agitation = State == FishState.Pond ? PondDangerAgitation : 1f;
            float staggeredBoost = Time.time < _wiggleBoostUntil ? 1.5f : 1f;

            if (IsUsing3D)
            {
                if (animator3D != null && animator3D.gameObject.activeInHierarchy)
                {
                    if (frozen)
                    {
                        if (!Mathf.Approximately(animator3D.speed, 0f))
                            animator3D.speed = 0f;
                        return;
                    }

                    if (_isJumping && Time.time >= _jumpEndTime)
                    {
                        _isJumping = false;
                        bool wantSwim = State != FishState.Lane && State != FishState.Gone;
                        _lastSwimParam = wantSwim;
                        animator3D.SetBool(IsSwimmingHash, wantSwim);
                        animator3D.CrossFadeInFixedTime(wantSwim ? SwimStateHash : IdleStateHash, 0.08f, 0);
                    }
                    else if (!_isJumping)
                    {
                        bool wantSwim = State != FishState.Lane && State != FishState.Gone;
                        if (wantSwim != _lastSwimParam || animator3D.GetBool(IsSwimmingHash) != wantSwim)
                        {
                            _lastSwimParam = wantSwim;
                            animator3D.SetBool(IsSwimmingHash, wantSwim);
                            animator3D.CrossFadeInFixedTime(wantSwim ? SwimStateHash : IdleStateHash, 0.10f, 0);
                        }
                    }

                    float desiredSpeed = _isJumping
                        ? _jumpAnimSpeed
                        : (State == FishState.Pond
                            ? Mathf.Clamp(agitation * staggeredBoost * pondAnimScale, 0.15f, 3.0f)
                            : Mathf.Clamp(staggeredBoost, 0.75f, 1.8f));
                    if (!Mathf.Approximately(animator3D.speed, desiredSpeed))
                        animator3D.speed = desiredSpeed;
                }
                else if (frozen)
                {
                    return;
                }

                CaptureModel3DBase();
                _bobWeight = Mathf.MoveTowards(_bobWeight, _isJumping ? 0f : 1f, Time.deltaTime * 6f);
                if (model3D != null)
                {
                    bool inPond = State == FishState.Pond;
                    float bobFreq = waterBobFrequency * (inPond ? 1.0f : 0.75f);
                    float bobAmp = waterBobAmplitude * (inPond ? 1.0f : 0.75f);
                    float phase = Time.time * bobFreq + _wigglePhase;
                    float wave = Mathf.Sin(phase) * 0.78f + Mathf.Sin(phase * 1.73f + 0.9f) * 0.22f;
                    float bobZ = wave * bobAmp * _bobWeight;
                    model3D.transform.localPosition = new Vector3(_model3DBaseLocalPos.x, _model3DBaseLocalPos.y, bobZ);

                    float scaleMul = 1f - wave * waterBobScaleAmount * _bobWeight;
                    model3D.transform.localScale = _model3DBaseLocalScale * scaleMul;
                }
                return;
            }

            if (frozen) return;

            // idle swim wiggle on the body only (root rotation = heading)
            float speed = (State == FishState.Pond ? 9f : 4f) * agitation * staggeredBoost * pondAnimScale;
            float amp = (State == FishState.Pond ? 7f : 3f) * Mathf.Lerp(1f, 1.35f, Mathf.Clamp01(agitation - 1f)) * staggeredBoost;
            Transform bt = _bodyTransform != null ? _bodyTransform : (body != null ? (_bodyTransform = body.transform) : null);
            if (bt != null)
            {
                bt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin((Time.time + _wigglePhase) * speed) * amp);
            }

            var frames = _sharedSwimFrames;
            if (frames != null && frames.Length > 0 && body != null)
            {
                float animScale = State == FishState.Pond ? agitation : 1f;
                _animTimer += Time.deltaTime * animScale * staggeredBoost * pondAnimScale;
                if (_animTimer >= SwimFrameDuration)
                {
                    int steps = (int)(_animTimer / SwimFrameDuration);
                    _animTimer -= steps * SwimFrameDuration;
                    if (frames.Length >= SeamlessLoopStart + SeamlessLoopLength)
                    {
                        int rel = _frameIndex - SeamlessLoopStart;
                        if (rel < 0 || rel >= SeamlessLoopLength) rel = 0;
                        _frameIndex = SeamlessLoopStart + ((rel + steps) % SeamlessLoopLength);
                    }
                    else
                    {
                        _frameIndex = (_frameIndex + steps) % frames.Length;
                    }
                    var sp = frames[_frameIndex];
                    if (sp != null) body.sprite = sp;
                    if (_needsSpineUpdate)
                    {
                        ApplySpineForCurrentFrame();
                    }
                }
            }
        }

        private void ApplySpineForCurrentFrame()
        {
            if (body == null) return;
            if (_mpb == null)
            {
                _mpb = new MaterialPropertyBlock();
                body.GetPropertyBlock(_mpb);
            }
            int clamped = Mathf.Clamp(_frameIndex, 0, 99);
            int offset = clamped * 2;
            _mpb.SetVector(SpineAId, SpineTable[offset]);
            _mpb.SetVector(SpineBId, SpineTable[offset + 1]);
            body.SetPropertyBlock(_mpb);
        }

        private static int ParseFrameIndex(string spriteName)
        {
            if (string.IsNullOrEmpty(spriteName)) return 0;
            int len = spriteName.Length;
            int num = 0;
            int mult = 1;
            for (int i = len - 1; i >= 0; i--)
            {
                char c = spriteName[i];
                if (c >= '0' && c <= '9')
                {
                    num += (c - '0') * mult;
                    mult *= 10;
                }
                else if (mult > 1)
                {
                    break;
                }
            }
            return Mathf.Clamp(num - 1, 0, 99);
        }

        private void OnDisable()
        {
            _flashTween?.Kill();
            _flashTween = null;
            _selectableTween?.Kill();
            _selectableTween = null;
            transform.DOKill();
            DOTween.Kill(this);
            if (cloud != null) cloud.DOKill();
            if (body != null) body.DOKill();
        }
    }
}
