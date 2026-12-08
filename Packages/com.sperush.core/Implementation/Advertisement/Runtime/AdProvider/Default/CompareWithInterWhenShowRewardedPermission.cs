using System;

namespace Sperush.Advertisement
{
    [Serializable]
    internal class CompareWithInterWhenShowRewardedPermission
    {
        const string RemoteConfigKey = "compare_with_inter_when_show_rewarded_permission";

        internal void Init()
        {
            //SperushGo.Instance.StartCoroutine(WaitForRemoteConfig());
        }

        // IEnumerator WaitForRemoteConfig()
        // {
        //     yield return RemoteConfigUtility.WaitForRemoteConfig();
        //     var value = RemoteConfigUtility.GetRemoteConfigData(RemoteConfigKey, "0");
        //     CanCompare = value == "1";
        // }

        internal bool CanCompare { get; private set; } = false;
    }
}