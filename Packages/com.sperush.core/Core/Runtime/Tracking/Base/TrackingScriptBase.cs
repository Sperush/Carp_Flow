using Firebase.Analytics;

namespace Sperush
{
    public abstract class TrackingScriptBase : ITrackingScript
    {
        static IFirebaseTracking _instance;

        public abstract string EventName { get; }
        public abstract Parameter[] Parameters { get; }

        public void Track()
        {
            // if (AntiCheat.IsCheater) return;
            if (_instance == null) IFirebaseTracking.TryGet(out _instance);
            if (_instance == null)
            {
                Debugger.LogError("FirebaseTracking is not initialized");
                return;
            }

            _instance.LogEvent(EventName, Parameters);
        }
    }
}