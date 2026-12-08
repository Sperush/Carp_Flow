using System;
using Sperush;
using Sperush.Advertisement;
using UnityEngine;

namespace Sperush.Advertisement.Admob
{
    class SperushAd_Admob : AdServiceBase
    {
        protected override IAdProvider Provider => _provider;

        IAdProvider _provider;

        protected override void Awake()
        {
            base.Awake();
            IAdService.Set(this);
        }

        private void Start()
        {
            Init(null);
        }

        public override void Init(Action<AdsInitializeCallback> callback)
        {
            SperushGo.Instance.InvokeOnMainThread(() => StartAdmobWithOptionalMaxFallback(callback));
        }

        void StartAdmobWithOptionalMaxFallback(Action<AdsInitializeCallback> outerCallback)
        {
            var admob = new AdAdmobDefault();
            admob.Configure(AdConfig_AdmobDefault.Instance.AdUnitData);
            admob.SetCallback(result =>
            {
                if (result.Result == EAdsInitializeResult.Fail)
                {
                    AdAdmobDefault.ClearInstanceForDebug();
                    AdDebugger.LogWarning(
                        $"AdMob init failed ({result.Message}); falling back to AppLovin MAX.");
                    var max = new AdMaxDefault();
                    max.Configure(SperushSetting.Instance.AdData);
                    max.SetCallback(outerCallback);
                    _provider = max;
                    max.Init();
                    return;
                }

                outerCallback?.Invoke(result);
            });
            _provider = admob;
            admob.Init();
        }
    }
}
