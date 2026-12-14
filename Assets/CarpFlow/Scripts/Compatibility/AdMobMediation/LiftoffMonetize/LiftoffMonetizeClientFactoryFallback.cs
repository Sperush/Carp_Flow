#if !UNITY_EDITOR && !UNITY_ANDROID && !UNITY_IOS
using GoogleMobileAds.Mediation.LiftoffMonetize.Common;

namespace GoogleMobileAds.Mediation.LiftoffMonetize
{
    public class LiftoffMonetizeClientFactory
    {
        public static ILiftoffMonetizeClient CreateLiftoffMonetizeClient()
        {
            return new PlaceholderClient();
        }
    }
}
#endif
