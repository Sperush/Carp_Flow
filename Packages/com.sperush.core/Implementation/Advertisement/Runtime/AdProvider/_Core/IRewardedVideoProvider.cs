using System;

namespace Sperush.Advertisement
{
    internal interface IRewardedVideoProvider : IAdsUnitProvider
    {
        bool Show(Action onRecive);
    }
}