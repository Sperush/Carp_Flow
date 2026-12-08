namespace Sperush.Advertisement.Admob
{
    partial class AdAdmobDefault
    {
        private void OnAdClicked(EAdFormat format)
        {
            EventBus<AdClickEvent>.Raise(new AdClickEvent()
            {
                Format = format,
            });
        }

        private void OnAdRevenuePaid(EAdFormat format, double revenue)
        {
            EventBus<AdPaidEvent>.Raise(new AdPaidEvent()
            {
                Format = format,
                Revenue = revenue,
            });
        }

        private void OnAdDisplayed(EAdFormat format, string adId)
        {
            EventBus<AdImpressionEvent>.Raise(new AdImpressionEvent()
            {
                AdUnit = adId,
                Format = format,
                Position = AdStatic.GetAdsPosition(format),
            });
        }

        private void OnAdLoaded(EAdFormat format, string adId)
        {
            EventBus<AdLoadedEvent>.Raise(new AdLoadedEvent()
            {
                AdUnit = adId,
                Format = format,
            });
        }
    }
}
