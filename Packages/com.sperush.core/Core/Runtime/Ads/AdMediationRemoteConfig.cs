namespace Sperush
{
    /// <summary>
    /// Remote Config để game / module tùy chọn (ví dụ Bidfloor, AdMob ngoài core) biết nên dùng mediation nào.
    /// Core vẫn khởi tạo MAX (AppLovin) qua SperushAds; không gắn SDK AdMob trong assembly Sperush.
    /// </summary>
    public static class AdMediationRemoteConfig
    {
        /// <summary>Key trên Firebase Remote Config (hoặc backend tương đương).</summary>
        public const string RemoteConfigKey = "sperush_sdk_ad_mediation";

        /// <summary>
        /// Đọc RC và trả về <c>true</c> khi giá trị chọn nhánh AdMob (game/module AdMob tự xử lý).
        /// Mặc định khi không có RC hoặc giá trị không khớp: <c>false</c> (coi như MAX / mặc định core).
        /// </summary>
        public static bool IsAdmobMediationSelected()
        {
            if (!RemoteConfigUtility.Exist)
            {
                return false;
            }

            var value = RemoteConfigUtility.GetRemoteConfigData(RemoteConfigKey, "max");
            return IsAdmobMediationValue(value);
        }

        /// <summary>Phân tích một chuỗi RC (hữu ích khi test hoặc đọc snapshot thủ công).</summary>
        public static bool IsAdmobMediationValue(string remoteConfigValue)
        {
            if (string.IsNullOrWhiteSpace(remoteConfigValue))
            {
                return false;
            }

            switch (remoteConfigValue.Trim().ToLowerInvariant())
            {
                case "admob":
                case "gma":
                case "google":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Nghịch đảo <see cref="IsAdmobMediationSelected"/> khi RC tồn tại; khi không có RC luôn <c>true</c>.</summary>
        public static bool IsMaxMediationSelected()
        {
            if (!RemoteConfigUtility.Exist)
            {
                return true;
            }

            return !IsAdmobMediationSelected();
        }
    }
}
