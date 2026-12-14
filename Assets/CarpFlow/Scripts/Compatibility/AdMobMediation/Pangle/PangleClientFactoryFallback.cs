#if !UNITY_EDITOR && !UNITY_ANDROID && !UNITY_IOS
using GoogleMobileAds.Mediation.Pangle.Common;

namespace GoogleMobileAds.Mediation.Pangle
{
    public class PangleClientFactory
    {
        public static IPangleClient PangleInstance()
        {
            return new PlaceholderClient();
        }
    }
}
#endif
