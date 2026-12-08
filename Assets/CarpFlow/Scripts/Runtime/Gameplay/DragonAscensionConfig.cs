using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Cấu hình chi tiết cho hiệu ứng Cá Chép Hóa Rồng (gắn trực tiếp trên Dragon.prefab).
    /// Cho phép chỉnh sửa trực tiếp trong Inspector:
    /// - Giai đoạn 1: Lao ra từ cổng rồi CHẬM DẦN khi cuộn quanh cổng Vũ Môn.
    /// - Giai đoạn 2: GẦN DỪNG HẲN (treo lơ lửng nén lực, đầu hướng lên trời chuẩn bị phóng).
    /// - Giai đoạn 3: PHÓNG 1 MẠCH LÊN TRỜI với tốc độ cao.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DragonAscensionConfig : MonoBehaviour
    {
        [Header("1. Nhịp độ 3 Giai đoạn (Chậm dần -> Gần dừng -> Phóng vút)")]
        [Tooltip("Tổng thời gian từ lúc cá hóa rồng đến khi bay khuất lên bầu trời (giây).")]
        [Range(1.0f, 6.0f)]
        public float totalDuration = 2.45f;

        [Tooltip("Giai đoạn 1 (0 -> coilPhaseRatio): Tỷ lệ thời gian rồng lao ra từ cổng rồi CHẬM DẦN khi cuộn quanh cổng.")]
        [Range(0.15f, 0.70f)]
        public float coilPhaseRatio = 0.42f;

        [Tooltip("Giai đoạn 2 (coilPhaseRatio -> +hoverPhaseRatio): Tỷ lệ thời gian rồng GẦN DỪNG HẲN để lấy đà chuẩn bị phóng lên trời.")]
        [Range(0.0f, 0.45f)]
        public float hoverPhaseRatio = 0.20f;

        [Tooltip("Độ giảm tốc ở Giai đoạn 1 (càng cao thì lúc mới ra càng nhanh và càng chậm dần rõ rệt khi kết thúc vòng cuộn).")]
        [Range(1.2f, 5.0f)]
        public float coilDecelPower = 2.6f;

        [Tooltip("Quãng đường nhích cực nhẹ (đơn vị mét) trong lúc gần dừng hẳn ở Giai đoạn 2 để tạo cảm giác lơ lửng tích lực.")]
        [Range(0.0f, 2.0f)]
        public float hoverCreepDistance = 0.42f;

        [Tooltip("Độ bốc gia tốc ở Giai đoạn 3 khi phóng 1 mạch lên trời (càng cao cú phóng càng dứt khoát, mạnh mẽ).")]
        [Range(1.0f, 5.0f)]
        public float launchAccelPower = 2.35f;

        [Tooltip("Độ co thân nén lực lúc gần dừng hẳn rồi vươn dài khi phóng vút lên trời (0 = tắt).")]
        [Range(0.0f, 0.35f)]
        public float chargeCoilCompression = 0.12f;

        [Tooltip("Độ lóe sáng tích tụ linh khí trên thân rồng ngay trước khoảnh khắc phóng lên trời (0 = tắt).")]
        [Range(0.0f, 1.0f)]
        public float chargeGlowIntensity = 0.32f;

        [Header("2. Kích thước & Quỹ đạo Bay (Size & Trajectory)")]
        [Tooltip("Chiều dài cơ thể rồng dọc theo 64 đốt xương sống.")]
        [Range(2.0f, 8.0f)]
        public float dragonLength = 4.25f;

        [Tooltip("Tỷ lệ chiều rộng / chiều dài cơ thể rồng (mặc định 720/1280 = 0.5625).")]
        [Range(0.25f, 1.0f)]
        public float dragonWidthRatio = 0.5625f;

        [Tooltip("Độ nở ngang khi từng đốt sống vừa chui ra khỏi tâm cổng (0.65 -> 1.0).")]
        [Range(0.2f, 1.0f)]
        public float emergeStartWidthScale = 0.65f;

        [Tooltip("Bán kính vòng lượn quanh cổng Vũ Môn.")]
        [Range(0.8f, 3.5f)]
        public float coilLoopRadius = 1.80f;

        [Tooltip("Độ cao đích khi rồng phóng 1 mạch vút lên bầu trời (ngoài màn hình).")]
        [Range(12.0f, 32.0f)]
        public float skyTargetHeight = 20.5f;

        [Header("3. Chuyển động Uốn lượn Sóng Thân (Serpentine Wave)")]
        [Tooltip("Số bước sóng hình sin truyền dọc thân rồng.")]
        [Range(0.5f, 3.5f)]
        public float waveFrequency = 1.45f;

        [Tooltip("Tốc độ truyền sóng uốn lượn cơ bản dọc thân rồng.")]
        [Range(4.0f, 30.0f)]
        public float waveSpeed = 14.0f;

        [Tooltip("Hệ số biên độ vẫy sóng ngang của thân và đuôi rồng.")]
        [Range(0.0f, 2.5f)]
        public float waveAmplitudeMultiplier = 1.0f;

        [Tooltip("Hệ số tốc độ vẫy sóng trong lúc rồng gần dừng hẳn (vẫy nhẹ lơ lửng).")]
        [Range(0.05f, 1.0f)]
        public float hoverWaveSpeedMultiplier = 0.22f;

        [Tooltip("Hệ số tốc độ vẫy sóng khi rồng phóng vút 1 mạch lên trời.")]
        [Range(1.0f, 3.5f)]
        public float launchWaveSpeedMultiplier = 1.85f;

        [Header("4. Các Kiểu Bay Hóa Rồng (Flight Styles)")]
        [Tooltip("Kiểu 1: Bàn Long Hoàn Vũ - Cuộn vòng tròn 360 độ quanh cổng rồi dừng nhẹ và phóng thẳng lên trời.")]
        public bool allowHaloCoil360 = true;

        [Tooltip("Kiểu 2: Song Long Hí Châu - Lượn vòng số 8 qua cổng rồi dừng nhẹ và phóng thẳng lên trời.")]
        public bool allowFigureEight = true;

        [Tooltip("Kiểu 3: Thăng Thiên Xoắn Ốc - Lượn chữ S quanh cổng rồi dừng nhẹ và phóng xoắn ốc lên trời.")]
        public bool allowCorkscrewBlitz = true;

        [Tooltip("Kiểu 4: Hạ Thủy Phun Châu - Vòng qua mái cổng, sà xuống mặt hồ lấy đà rồi phóng vút lên trời.")]
        public bool allowLowPondSwoop = true;

        [Header("5. Đường cong Tùy chỉnh Nâng cao (Optional Curve Override)")]
        [Tooltip("Nếu bật, quãng đường di chuyển (0..1) sẽ lấy trực tiếp từ đường cong customDistanceCurve bên dưới.")]
        public bool useCustomDistanceCurve = false;

        [Tooltip("Đường cong quãng đường theo thời gian t (0..1). Mặc định: Tăng nhanh rồi phẳng dần ở giữa (gần dừng) -> Dốc đứng ở cuối (phóng vút lên trời).")]
        public AnimationCurve customDistanceCurve = new AnimationCurve(
            new Keyframe(0.00f, 0.00f, 0.0f, 1.45f),
            new Keyframe(0.42f, 0.30f, 0.08f, 0.08f),
            new Keyframe(0.62f, 0.32f, 0.08f, 0.25f),
            new Keyframe(1.00f, 1.00f, 2.85f, 0.0f)
        );
    }
}
