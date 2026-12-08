using System;

namespace Sperush
{
    class AdServiceDebugger : IDebuggerCategory
    {
        private IAdService AdService => IAdService.Instance;

        public string Name => "AdService";

        public DebuggerButton[] Buttons
        {
            get
            {
                if (!IAdService.Exist) return Array.Empty<DebuggerButton>();

                return new DebuggerButton[]
                {
                    new("Show Interstitial", () => AdService.ShowInterstitial("test", () => { })),
                    new("Show Rewarded Video", () => AdService.ShowRewardedVideo("test", () => { })),
                    new("Show Banner", () => AdService.ShowBanner()),
                    new("Hide Banner", () => AdService.HideBanner()),
                    new("Destroy Banner", () => AdService.DestroyBanner()),
                };
            }
        }

        public DebuggerField[] Fields
        {
            get
            {
                if (!IAdService.Exist)
                {
                    return new DebuggerField[]
                    {
                        new("AdService", "Not Exist")
                    };
                }

                return new DebuggerField[]
                {
                    new("Is Interstitial Ready", AdService.IsInterstitialReady.ToString()),
                    new("Is Rewarded Video Ready", AdService.IsRewardedVideoReady.ToString()),
                    new("Is Banner Showing", AdService.IsBannerShowing.ToString()),
                    //new("Ids", string.Join("|====|", AdmobBiddingIdsProvider.Ids))
                };
            }
        }

        public DebuggerObjectField[] ObjectFields
        {
            get
            {
                return new DebuggerObjectField[]
                {
                    new("AdService", AdService)
                };
            }
        }
    }
}