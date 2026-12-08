namespace Sperush.Advertisement
{
    internal interface IDebuggerRewardProvider : IGlobalService<IDebuggerRewardProvider>
    {
        AdUnit[] Ids { get; }
    }
}