namespace Sperush.Advertisement
{
    public struct MaxAdImpressionEvent : IEvent
    {
        public MaxSdkBase.AdInfo AdInfo;
        public EAdFormat AdFormat;
    }
}