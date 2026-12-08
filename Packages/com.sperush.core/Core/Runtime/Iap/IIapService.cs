#if SPERUSH_IAP_PURCHASING_5
using System;
using UnityEngine.Purchasing;

namespace Sperush
{
    public interface IIapService : IGlobalService<IIapService>
    {
        void PurchaseIap(string productId);
        void RegisterOnPurchaseSuccess(Action<Order> onPurchaseSuccess);
        void UnRegisterOnPurchaseSuccess(Action<Order> onPurchaseSuccess);
    }
}

#elif SPERUSH_IAP_PURCHASING_4
using System;
using UnityEngine.Purchasing;

namespace Sperush
{
    public interface IIapService : IGlobalService<IIapService>
    {
        void PurchaseIap(string productId);
        void RegisterOnPurchaseSuccess(Action<PurchaseEventArgs> onPurchaseSuccess);
        void UnRegisterOnPurchaseSuccess(Action<PurchaseEventArgs> onPurchaseSuccess);
    }
}
#endif