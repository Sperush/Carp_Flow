namespace Sperush.Advertisement
{
    /// <summary>
    /// Gọi từ game sau UMP / form privacy, <b>trước</b> khi MAX khởi tạo (trước khi <see cref="SperushAds"/> chạy <c>Start</c> / <c>Init</c>).
    /// Nếu không gọi: dùng giá trị trên Ad Unit Data (Sperush Setting) nếu bật cờ, ngược lại giữ hành vi cũ (consent granted / không bán).
    /// </summary>
    public static class ApplovinMaxConsent
    {
        static bool _hasRuntimeOverride;
        static bool _runtimeHasUserConsent;
        static bool _runtimeDoNotSell;

        /// <param name="hasUserConsent">Kết quả UMP / GDPR cho personalized ads.</param>
        /// <param name="doNotSell">CCPA / tương đương.</param>
        public static void SetFromUmpOrPrivacyForm(bool hasUserConsent, bool doNotSell = false)
        {
            _hasRuntimeOverride = true;
            _runtimeHasUserConsent = hasUserConsent;
            _runtimeDoNotSell = doNotSell;
        }

        internal static void ApplyBeforeMaxInitialize(bool useInspectorValues, bool inspectorHasConsent, bool inspectorDoNotSell)
        {
            if (_hasRuntimeOverride)
            {
                MaxSdk.SetHasUserConsent(_runtimeHasUserConsent);
                MaxSdk.SetDoNotSell(_runtimeDoNotSell);
                return;
            }

            if (useInspectorValues)
            {
                MaxSdk.SetHasUserConsent(inspectorHasConsent);
                MaxSdk.SetDoNotSell(inspectorDoNotSell);
                return;
            }

            MaxSdk.SetHasUserConsent(true);
            MaxSdk.SetDoNotSell(false);
        }
    }
}
