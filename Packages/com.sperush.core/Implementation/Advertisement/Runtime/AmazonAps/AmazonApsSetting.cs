#if SPERUSH_AMAZON_APS

using UnityEditor;
using UnityEngine;

namespace Sperush.Advertisement
{
    internal class AmazonApsSetting : Sperush.ScriptableSetting<AmazonApsSetting>
    {
        [SerializeField] internal string AmazonAppID;
        [SerializeField] internal string AmazonInterSlotID;
        [SerializeField] internal string AmazonRewardedSlotID;
        [SerializeField] internal string AmazonBannerSlotID;

#if UNITY_EDITOR
        [MenuItem("Sperush/Advertisement/Amazon APS Setting")]
        private static void OpenConfig()
        {
            var config = Instance;
            Selection.activeObject = config;
            EditorUtility.FocusProjectWindow();
        }
#endif
    }
}
#endif