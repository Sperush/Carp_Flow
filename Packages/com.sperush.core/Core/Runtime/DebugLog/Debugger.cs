using UnityEngine;

namespace Sperush
{
    public static class Debugger
    {
        static string _message = "";

        static ELogLevel LogLevel
        {
            get
            {
                if (!Application.isPlaying) return ELogLevel.Silly;
                if (SperushSetting.IsExist()) return SperushSetting.Instance.LogLevel;
                return ELogLevel.Info;
            }
        }

        public static void LogError(string message, string tag = null)
        {
            if (LogLevel < ELogLevel.Error) return;
            _message = "";
            if (tag != null) _message = $"[<color=red>{tag}</color>] ";
            _message += message;
            Debug.LogError(_message);
        }

        public static void LogWarning(string message, string tag = null)
        {
            if (LogLevel < ELogLevel.Warning) return;
            _message = "";
            if (tag != null) _message = $"[<color=yellow>{tag}</color>] ";
            _message += message;
            Debug.LogWarning(_message);
        }

        public static void LogInfo(string message, string tag = null)
        {
            if (LogLevel < ELogLevel.Info) return;
            _message = "";
            if (tag != null) _message = $"[<color=lime>{tag}</color>] ";
            _message += message;
            Debug.Log(_message);
        }

        public static void LogSilly(string message, string tag = null)
        {
            if (LogLevel < ELogLevel.Silly) return;
            _message = "";
            if (tag != null) _message = $"[<color=lime>{tag}</color>] ";
            _message += message;
            Debug.Log(_message);
        }
    }
}