#if !UNITY_EDITOR && !UNITY_ANDROID && !UNITY_IOS
using GoogleMobileAds.Mediation.IronSource.Common;

namespace GoogleMobileAds.Mediation.IronSource
{
    public class IronSourceClientFactory
    {
        public static IIronSourceClient CreateIronSourceClient()
        {
            return new PlaceholderClient();
        }
    }
}
#endif
