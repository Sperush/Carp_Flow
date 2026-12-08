using Firebase.Analytics;

namespace Sperush
{
    public interface IFirebaseTracking : IGlobalService<IFirebaseTracking>
    {
        void LogEvent(string eventName, Parameter[] parameters);
        void LogEvent(ITrackingScript trackingElement)
        {
            LogEvent(trackingElement.EventName, trackingElement.Parameters);
        }

        void SetUserProperty(string propertyName, string propertyValue);
    }

    class FirebaseTrackingValidator : IValidatorService<IFirebaseTracking>
    {
        public EValidatorLevel Level => EValidatorLevel.Error;
    }

    internal static class FirebaseTrackingUtility
    {
        internal static bool Exist
        {
            get
            {
                var isExist = IFirebaseTracking.Exist;
                if (isExist) return true;
                Debugger.LogError("FirebaseTracking is not initialized");
                return false;
            }
        }

        internal static void LogEvent(ITrackingScript trackingElement)
        {
            if (!Exist)
            {
                return;
            }

            IFirebaseTracking.Instance.LogEvent(trackingElement);
        }

        internal static void SetUserProperty(string propertyName, string propertyValue)
        {
            if (!Exist)
            {
                return;
            }

            IFirebaseTracking.Instance.SetUserProperty(propertyName, propertyValue);
        }
    }
}