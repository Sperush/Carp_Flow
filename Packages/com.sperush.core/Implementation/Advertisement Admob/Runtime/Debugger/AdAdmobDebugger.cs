using GoogleMobileAds.Api;
using UnityEngine;

namespace Sperush.Advertisement.Admob
{
    class AdAdmobDebugger : DebuggerCategoryT<AdAdmobDebugger>
    {
        public override DebuggerButton[] Buttons => new[]
        {
            new DebuggerButton("Show Admob Debug Panel", PanelAdMobDebugger.Show),
            new DebuggerButton("Show Admob Inspector", ShowAdmobInspector),
            new DebuggerButton("Show Collapsible Banner On Win", ShowCollapsibleBannerOnWinFromDebugger),
        };

        static void ShowAdmobInspector()
        {
            MobileAds.OpenAdInspector(error =>
            {
                if (error != null)
                {
                    Debug.LogWarning("[AdAdmobDebugger] Ad Inspector: " + error.GetMessage());
                }
            });
        }

        static void ShowCollapsibleBannerOnWinFromDebugger()
        {
            if (AdAdmobDefault.InstanceForDebug == null)
            {
                Debug.LogWarning(
                    "[AdAdmobDebugger] Không có AdMob provider (chưa init, đang dùng MAX, hoặc đã fallback).");
                return;
            }

            AdAdmobDefault.InstanceForDebug.ShowCollapsibleBanner();
        }
    }
}
