namespace Sperush
{
    internal static class Platform
    {
        internal static EPlatform Current
        {
            get
            {
#if UNITY_ANDROID
                return EPlatform.Android;
#elif UNITY_IOS
                return EPlatform.Ios;
#else
                return EPlatform.Windows;
#endif
            }
        }
    }

    internal enum EPlatform
    {
        Ios,
        Android,
        Windows,
    }
}