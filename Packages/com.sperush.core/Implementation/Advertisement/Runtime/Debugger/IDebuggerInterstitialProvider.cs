namespace Sperush.Advertisement
{
    internal interface IDebuggerInterstitialProvider : IGlobalService<IDebuggerInterstitialProvider>
    {
        AdUnit[] Ids { get; }
    }
}