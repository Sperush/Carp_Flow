using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>Sorting orders for world sprites (single place to tweak layering).</summary>
    public static class SortOrder
    {
        public const int Background = -100;
        public const int Stream = -60;
        public const int Pond = -50;
        public const int LaneMechanic = -5;
        public const int LaneFish = -8;
        public const int Gate = 5;
        public const int Slot = 8;
        public const int PondFish = 0;
        public const int FlyingFish = 30;
        public const int Dragon = 5;
        public const int Highlight = 100;
    }

    /// <summary>
    /// World-space layout of the board, derived from the Figma GameUI frame (856x1852 px, 100 px = 1 unit, origin at frame center).
    /// Tweak in the inspector to re-layout without touching code.
    /// </summary>
    public class BoardLayout : MonoBehaviour
    {
        [Header("Pond ring (fish swim counter-clockwise)")]
        public Vector2 pondCenter = new(0.03f, 0.40f);
        public Vector2 ringRadius = new(2.95f, 2.8f);
        [Tooltip("Degrees, 0 = right, 90 = top. Fish matching a task jump into the gate when crossing this angle.")]
        public float checkpointAngle = 90f;
        public float swimSpeed = 66f;
        [Tooltip("Minimum angular gap between two pond fish when landing.")]
        public float minGapDeg = 20f;

        [Header("Gate & task slots")]
        public Vector2 gatePortal = new(0f, 0.95f);
        public float slotY = -0.4f;
        public float slotSpacing = 1.02f;

        [Header("Lanes (streams)")]
        public float laneHeadY = -3.90f;
        public float laneSpacing = 1.85f;
        public float streamTopY = -1.76f;
        public float[] laneX2 = { -0.685f, 0.685f };
        public float[] laneX3 = { -1.37f, 0f, 1.37f };
        public float[] laneX4 = { -2.055f, -0.685f, 0.685f, 2.055f };

        [Header("Responsive Camera & Aspect Framing (Căn chỉnh màn rộng iPad / màn dài dọc)")]
        [Tooltip("Nửa chiều rộng thiết kế chuẩn (world units).")]
        public float referenceHalfWidth = 4.28f;
        [Tooltip("Nửa chiều cao thiết kế chuẩn (world units).")]
        public float referenceHalfHeight = 9.26f;
        [Tooltip("Ngưỡng tỉ lệ (Width/Height) bắt đầu coi là màn rộng như iPad/tablet.")]
        public float wideAspectThreshold = 0.50f;
        [Tooltip("Độ zoom camera cộng thêm cho màn rộng để hồ và làn cá không bị to quá cỡ.")]
        public float wideAspectExtraOrthoSize = 0.65f;
        [Tooltip("Dịch chuyển Y của camera ở màn rộng.")]
        public float wideAspectCameraOffsetY = 0f;
        [Tooltip("Ngưỡng tỉ lệ (Width/Height) bắt đầu coi là màn dài dọc.")]
        public float tallAspectThreshold = 0.46f;
        [Tooltip("Dịch chuyển Y của camera ở màn dài dọc để cân đối giữa notch trên và thanh booster dưới.")]
        public float tallAspectCameraOffsetY = 0f;
        [Tooltip("Biên trên vùng bàn chơi cần nằm trọn dưới Top HUD (world Y).")]
        public float boardTopWorldY = 5.50f;
        [Tooltip("Biên dưới vùng bàn chơi cần nằm trọn trên thanh Booster (world Y).")]
        public float boardBottomWorldY = -8.00f;

        [Header("Lane click area")]
        [Tooltip("Width of the tap area of each lane (world units, >= 1.8 = 180px for zero-miss thumb taps).")]
        public float laneHitWidth = 1.8f;
        [Tooltip("Horizontal offset of the tap area relative to the lane X.")]
        public float laneHitOffsetX = 0f;
        [Tooltip("How far the tap area extends above the head fish.")]
        public float laneHitTop = 0.8f;
        [Tooltip("How far the tap area extends below the head fish.")]
        public float laneHitBottom = 4.5f;

#if UNITY_EDITOR
        [Header("Gizmos")]
        public bool drawLaneHitArea = true;
        [Range(2, 4)] public int gizmoLaneCount = 4;
#endif

        public Vector3 RingPoint(float deg)
        {
            float r = deg * Mathf.Deg2Rad;
            return new Vector3(pondCenter.x + Mathf.Cos(r) * ringRadius.x, pondCenter.y + Mathf.Sin(r) * ringRadius.y, Fish.DefaultZ);
        }

        /// <summary>Heading (z rotation) of a fish swimming on the ring at the given angle (direction: +1 = CCW, -1 = CW).</summary>
        public float RingHeading(float deg, int direction = 1)
        {
            float r = deg * Mathf.Deg2Rad;
            float dir = direction >= 0 ? 1f : -1f;
            var tangent = new Vector2(-Mathf.Sin(r) * ringRadius.x * dir, Mathf.Cos(r) * ringRadius.y * dir);
            return Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;
        }

        public float LaneX(int lane, int laneCount)
        {
            var arr = laneCount <= 2 ? laneX2 : laneCount == 3 ? laneX3 : laneX4;
            return arr[Mathf.Clamp(lane, 0, arr.Length - 1)];
        }

        public Vector3 LanePos(int lane, int laneCount, int index) =>
            new(LaneX(lane, laneCount), laneHeadY - index * laneSpacing, Fish.DefaultZ);

        /// <summary>Ring angle (bottom half) right above a lane, where released fish land.</summary>
        public float EntryAngle(int lane, int laneCount)
        {
            float x = Mathf.Clamp((LaneX(lane, laneCount) - pondCenter.x) / ringRadius.x, -0.95f, 0.95f);
            return 360f - Mathf.Acos(x) * Mathf.Rad2Deg;
        }

        public Vector3 SlotPos(int i, int count) =>
            new(gatePortal.x + (i - (count - 1) * 0.5f) * slotSpacing, slotY, 0f);

        /// <summary>World-space tap area of a lane.</summary>
        public Rect LaneHitRect(int lane, int laneCount)
        {
            float cx = LaneX(lane, laneCount) + laneHitOffsetX;
            float top = laneHeadY + laneHitTop;
            float bottom = laneHeadY - laneHitBottom;
            return Rect.MinMaxRect(cx - laneHitWidth * 0.5f, bottom, cx + laneHitWidth * 0.5f, top);
        }

        /// <summary>
        /// Computes responsive orthographic camera size and vertical offset so the playable board
        /// fits cleanly between Top HUD and Bottom HUD across wide tablets (iPad) and tall phones.
        /// </summary>
        public void EvaluateCameraFraming(
            float aspect,
            float topHudNormalized,
            float bottomHudNormalized,
            out float orthoSize,
            out float cameraY)
        {
            float safeAspect = Mathf.Max(aspect, 0.25f);
            float topFrac = Mathf.Clamp(topHudNormalized, 0f, 0.4f);
            float bottomFrac = Mathf.Clamp(bottomHudNormalized, 0f, 0.4f);

            orthoSize = Mathf.Max(referenceHalfHeight, referenceHalfWidth / safeAspect);

            float wideT = Mathf.Clamp01((safeAspect - wideAspectThreshold) / 0.25f);
            float tallT = Mathf.Clamp01((tallAspectThreshold - safeAspect) / 0.06f);
            orthoSize += wideAspectExtraOrthoSize * wideT;
            cameraY = wideAspectCameraOffsetY * wideT + tallAspectCameraOffsetY * tallT;

            float topSpanFrac = Mathf.Max(0.2f, 1f - 2f * topFrac);
            float botSpanFrac = Mathf.Max(0.2f, 1f - 2f * bottomFrac);
            float minTopOrtho = (boardTopWorldY - cameraY) / topSpanFrac;
            float minBotOrtho = (cameraY - boardBottomWorldY) / botSpanFrac;
            orthoSize = Mathf.Max(orthoSize, minTopOrtho, minBotOrtho);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            for (int a = 0; a < 360; a += 10) Gizmos.DrawLine(RingPoint(a), RingPoint(a + 10));
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(RingPoint(checkpointAngle), 0.2f);
            Gizmos.DrawWireSphere(gatePortal, 0.3f);

            Gizmos.color = new Color(0.2f, 0.95f, 0.5f, 0.7f);
            var frameCenter = new Vector3(0f, (boardTopWorldY + boardBottomWorldY) * 0.5f, 0f);
            var frameSize = new Vector3(referenceHalfWidth * 2f, Mathf.Max(0.5f, boardTopWorldY - boardBottomWorldY), 0f);
            Gizmos.DrawWireCube(frameCenter, frameSize);

            if (drawLaneHitArea) DrawLaneHitGizmos();
        }

        private void DrawLaneHitGizmos()
        {
            // In play mode use the real lane count of the current level, otherwise the preview count.
            int count = gizmoLaneCount;
            if (Application.isPlaying)
            {
                var lanes = FindObjectsByType<Lane>(FindObjectsSortMode.None);
                if (lanes.Length > 0) count = lanes.Length;
            }

            for (int i = 0; i < count; i++)
            {
                var r = LaneHitRect(i, count);
                var c = new Vector3(r.center.x, r.center.y, 0f);
                var s = new Vector3(r.width, r.height, 0f);
                Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.18f);
                Gizmos.DrawCube(c, s);
                Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.9f);
                Gizmos.DrawWireCube(c, s);
                // Lane center line (where fish are placed)
                float x = LaneX(i, count);
                Gizmos.color = Color.green;
                Gizmos.DrawLine(new Vector3(x, r.yMin, 0f), new Vector3(x, r.yMax, 0f));
                UnityEditor.Handles.Label(new Vector3(r.xMin + 0.05f, r.yMax + 0.25f, 0f), $"Lane {i}");
            }
        }
#endif
    }
}
