using Firebase.Analytics;

namespace Sperush
{
    internal static class AdProviderPropertyTracking
    {
        const string AD_PROVIDER_PROPERTY = "ad_provider";

        internal static void TrackAdProvider(EAdProvider adProvider)
        {
            if (IFirebaseTracking.TryGet(out var firebaseTracking))
            {
                firebaseTracking.SetUserProperty(AD_PROVIDER_PROPERTY, adProvider.EnumToSnakeCase());
            }
        }
    }
}