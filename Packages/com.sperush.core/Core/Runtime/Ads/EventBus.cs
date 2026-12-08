namespace Sperush
{
    public struct MaxInitializedEvent : IEvent
    {
    }

    public struct AdmobInitializedEvent : IEvent
    {
    }

    public struct AdLoadedEvent : IEvent
    {
        public string AdUnit;
        public EAdFormat Format;
    }

    public struct AdImpressionEvent : IEvent
    {
        public string AdUnit;
        public EAdFormat Format;
        public string Position;
    }

    public struct AdPaidEvent : IEvent
    {
        public EAdFormat Format;
        public double Revenue;
    }

    public struct AdClickEvent : IEvent
    {
        public EAdFormat Format;
    }
}