using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sperush
{
    public static class AdStatic
    {
        static EAdProvider CurrentAdProvider { get; set; }
        static Dictionary<EAdFormat, string> AdPositionMap { get; set; } = new();
        static EAdFormat CurrentAdFormat { get; set; }

        /// <summary>Provider quảng cáo đang active (MAX / AdMob / …), dùng cho debug UI.</summary>
        public static EAdProvider ActiveAdProvider => CurrentAdProvider;

        internal static void SetAdProvider(EAdProvider adProvider)
        {
            CurrentAdProvider = adProvider;
            try
            {
                AdProviderPropertyTracking.TrackAdProvider(adProvider);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Failed to track ad provider: {e.Message}");
            }
        }

        internal static void SetCurrentAdPosition(string position, EAdFormat format)
        {
            AdPositionMap[format] = position;
            CurrentAdFormat = format;
        }

        public static string GetAdsPosition(EAdFormat format)
        {
            if (!AdPositionMap.ContainsKey(format))
            {
                return string.Empty;
            }

            return AdPositionMap[CurrentAdFormat];
        }

        #region FullScreenAdShowingFlag

        private static bool _isFullScreenAdShowing;

        public static bool IsFullScreenAdShowing() => _isFullScreenAdShowing;

        public static void SetFullScreenAdShowingFlag()
        {
            _isFullScreenAdShowing = true;
        }

        public static void ClearFullScreenAdShowingFlag()
        {
            _isFullScreenAdShowing = false;
        }

        #endregion
    }
}