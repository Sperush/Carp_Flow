#if !UNITY_EDITOR && !UNITY_ANDROID && !UNITY_IOS
using GoogleMobileAds.Mediation.Moloco.Common;

namespace GoogleMobileAds.Mediation.Moloco
{
    public class MolocoClientFactory
    {
        public static IMolocoClient CreateMolocoClient()
        {
            return new PlaceholderClient();
        }
    }
}
#endif
