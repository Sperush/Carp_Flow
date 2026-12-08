namespace Sperush.Advertisement
{
    internal interface IAdsUnitProvider
    {
        bool IsReady { get; }
        AdUnit[] AllIds { get; }
    }
}