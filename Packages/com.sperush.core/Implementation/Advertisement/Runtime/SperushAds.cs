using System;

using Sperush;

namespace Sperush.Advertisement
{
    class SperushAds : AdServiceBase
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
            SperushGo.Instance.InvokeOnMainThread(() =>
            {
                var maxDefault = new AdMaxDefault();
                maxDefault.Configure(SperushSetting.Instance.AdData);
                _provider = maxDefault;
                maxDefault.SetCallback(callback);
                _provider.Init();
            });
        }
    }
}
