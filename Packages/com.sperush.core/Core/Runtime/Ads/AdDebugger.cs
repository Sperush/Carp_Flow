namespace Sperush
{
    public static class AdDebugger
    {
        const string DEBUG_TAG = "SperushAds";
        public static void Log(string message) => Debugger.LogInfo(message, DEBUG_TAG);
        public static void LogError(string message) => Debugger.LogError(message, DEBUG_TAG);
        public static void LogWarning(string message) => Debugger.LogWarning(message, DEBUG_TAG);
        public static void LogSilly(string message) => Debugger.LogSilly(message, DEBUG_TAG);
    }
}