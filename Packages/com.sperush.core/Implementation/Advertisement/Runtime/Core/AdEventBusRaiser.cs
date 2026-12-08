using UnityEngine;

namespace Sperush.Advertisement
{
    static class AdEventBusRaiser
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            AdCallback.RegisterOnAdLoadedEvent(AdCallback.ANY_ID, OnAdLoaded);
            AdCallback.RegisterOnAdDisplayedEvent(AdCallback.ANY_ID, OnAdDisplayed);
            AdCallback.RegisterOnAdRevenuePaidEvent(AdCallback.ANY_ID, OnAdRevenuePaid);
            AdCallback.RegisterOnAdClickedEvent(AdCallback.ANY_ID, OnAdClicked);
        }

        static void OnAdClicked(EAdFormat format, MaxSdkBase.AdInfo arg2)
        {
            EventBus<AdClickEvent>.Raise(new AdClickEvent()
            {
                Format = format,
            });
        }

        static void OnAdRevenuePaid(EAdFormat format, MaxSdkBase.AdInfo info)
        {
            EventBus<AdPaidEvent>.Raise(new AdPaidEvent()
            {
                Format = format,
                Revenue = info.Revenue,
            });
        }

        static void OnAdDisplayed(EAdFormat format, MaxSdkBase.AdInfo info)
        {
            EventBus<AdImpressionEvent>.Raise(new AdImpressionEvent()
            {
                AdUnit = info.AdUnitIdentifier,
                Format = format,
                Position = AdStatic.GetAdsPosition(format),
            });
        }

        static void OnAdLoaded(EAdFormat format, MaxSdkBase.AdInfo info)
        {
            EventBus<AdLoadedEvent>.Raise(new AdLoadedEvent()
            {
                AdUnit = info.AdUnitIdentifier,
                Format = format,
            });
        }
    }
}