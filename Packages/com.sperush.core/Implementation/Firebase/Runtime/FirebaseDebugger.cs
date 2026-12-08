
namespace Sperush.Firebase
{
    static class FirebaseDebugger
    {
        const string DEBUG_CATEGORY = "SperushFirebase";
        public static void LogInfo(string message)
        {
            Debugger.LogInfo(message, DEBUG_CATEGORY);
        }

        public static void LogError(string message)
        {
            Debugger.LogError(message, DEBUG_CATEGORY);
        }
        
        public static void LogWarning(string message)
        {
            Debugger.LogWarning(message, DEBUG_CATEGORY);
        }
    }
}