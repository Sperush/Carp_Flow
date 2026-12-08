using System;
using UnityEngine;

namespace Sperush
{
    /// <summary>Vị trí banner trên màn hình. Adaptive (full width anchored) chỉ dùng cho <see cref="TopCenter"/> và <see cref="BottomCenter"/>.</summary>
    public enum EBannerPlacement
    {
        TopLeft,
        TopCenter,
        TopRight,
        BottomLeft,
        BottomCenter,
        BottomRight,
    }

    [Serializable]
    class AdUnitData
    {
        [SerializeField] internal string interstitialId;
        [SerializeField] internal string rewardedVideoId;
        [SerializeField] internal string bannerId;

        [Tooltip("TopCenter / BottomCenter: banner adaptive (full width). Các góc / cạnh còn lại: banner chuẩn 320×50.")]
        [SerializeField]
        internal EBannerPlacement bannerPlacement = EBannerPlacement.BottomCenter;

        public bool IsDataValid()
        {
            return !string.IsNullOrEmpty(interstitialId) && !string.IsNullOrEmpty(rewardedVideoId) && !string.IsNullOrEmpty(bannerId);
        }
    }
}