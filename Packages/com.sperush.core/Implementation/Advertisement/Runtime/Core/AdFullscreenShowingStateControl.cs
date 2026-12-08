using UnityEngine;

namespace Sperush.Advertisement
{
    static class AdFullscreenShowingStateControl
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            AdCallback.RegisterOnAdDisplayedEvent(AdCallback.ANY_ID, OnAdDisplayed);
            AdCallback.RegisterOnAdClickedEvent(AdCallback.ANY_ID, OnAdClick);
        }

        static void OnAdClick(EAdFormat adFormat, MaxSdkBase.AdInfo adIInfo)
        {
            AdStatic.SetFullScreenAdShowingFlag();
        }

        static void OnAdDisplayed(EAdFormat adFormat, MaxSdkBase.AdInfo adInfo)
        {
            AdStatic.SetFullScreenAdShowingFlag();
        }
    }
}