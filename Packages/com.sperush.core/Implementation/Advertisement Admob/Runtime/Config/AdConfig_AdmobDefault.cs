using Sperush;
using UnityEditor;
using UnityEngine;

namespace Sperush.Advertisement.Admob
{
    class AdConfig_AdmobDefault : ScriptableSetting<AdConfig_AdmobDefault>
    {
        [Header("Ad")]
        [SerializeField]
        private AdUnitData android;

        [SerializeField]
        private AdUnitData ios;

        internal AdUnitData AdUnitData => Application.platform == RuntimePlatform.IPhonePlayer ? ios : android;

#if UNITY_EDITOR
        [MenuItem("Sperush/Advertisement/AdConfig_AdmobDefault")]
        private static void OpenConfig()
        {
            var config = Instance;
            Selection.activeObject = config;
            EditorUtility.FocusProjectWindow();
        }
#endif
    }
}