using System;

namespace Sperush.Advertisement
{
    internal interface IInterstitialProvider :IAdsUnitProvider
    {
        bool Show(Action onClose);
    }
}