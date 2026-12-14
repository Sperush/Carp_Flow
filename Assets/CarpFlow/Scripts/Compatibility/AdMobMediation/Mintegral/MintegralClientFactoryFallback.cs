#if !UNITY_EDITOR && !UNITY_ANDROID && !UNITY_IOS
using GoogleMobileAds.Mediation.Mintegral.Common;

namespace GoogleMobileAds.Mediation.Mintegral
{
    public class MintegralClientFactory
    {
        public static IMintegralClient MintegralInstance()
        {
            return new PlaceholderClient();
        }
    }
}
#endif
