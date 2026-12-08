namespace Sperush
{
    public static class SdkDebugger
    {
        public static void Show()
            => CanvasSdkDebugger.ShowVisualizer();
        
        public static void ShowStringInfo(string title, string content) =>
            CanvasSdkDebugger.ShowStringInfo(title, content);
    }
}