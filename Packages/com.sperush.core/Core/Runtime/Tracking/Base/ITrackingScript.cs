using Firebase.Analytics;

namespace Sperush
{
    public interface ITrackingScript
    {
        string EventName { get; }
        Parameter[] Parameters { get; }
    }
}