using AdjustSdk;
using UnityEditor;
using UnityEngine;

namespace Sperush
{
    internal class SperushSetting : ScriptableSetting<SperushSetting>
    {
        [Header("Debug")] [SerializeField] private ELogLevel logLevel = ELogLevel.Error;
        public ELogLevel LogLevel => logLevel;

        public AdjustConfigData AdjustData
        {
            get
            {
                switch (Platform.Current)
                {
                    case EPlatform.Ios:
                        return adjustConfigIos;
                    case EPlatform.Android:
                        return adjustConfigAndroid;
                }

                return adjustConfigAndroid;
            }
        }

        public AdUnitData AdData
        {
            get
            {
                switch (Platform.Current)
                {
                    case EPlatform.Ios:
                        return adUnitDataIos;
                    case EPlatform.Android:
                        return adUnitDataAndroid;
                }

                return adUnitDataAndroid;
            }
        }

        /// <summary>Ad unit IDs khi chạy Google Mobile Ads (ví dụ Admob Max Fighter).</summary>
        public AdUnitData AdmobAdData
        {
            get
            {
                switch (Platform.Current)
                {
                    case EPlatform.Ios:
                        return admobAdUnitDataIos;
                    case EPlatform.Android:
                        return admobAdUnitDataAndroid;
                }

                return admobAdUnitDataAndroid;
            }
        }

        [Header("Ad — AppLovin MAX")] [SerializeField] private AdUnitData adUnitDataAndroid;

        [SerializeField] private AdUnitData adUnitDataIos;

        [Header("Ad — Google AdMob")]
        [SerializeField]
        private AdUnitData admobAdUnitDataAndroid;

        [SerializeField]
        private AdUnitData admobAdUnitDataIos;

        [Header("Adjust")] [SerializeField] private AdjustConfigData adjustConfigAndroid = new AdjustConfigData()
        {
            Environment = AdjustEnvironment.Production,
            LogLevel = AdjustLogLevel.Info
        };

        [SerializeField] private AdjustConfigData adjustConfigIos = new AdjustConfigData()
        {
            Environment = AdjustEnvironment.Production,
            LogLevel = AdjustLogLevel.Info
        };

#if UNITY_EDITOR
        [MenuItem("Sperush/Sperush Setting")]
        private static void OpenConfig()
        {
            var config = Instance;
            Selection.activeObject = config;
            EditorUtility.FocusProjectWindow();
        }
#endif
    }

    class SperushSettingValidator : IValidatorT<SperushSetting>
    {
        public EValidatorLevel Level => EValidatorLevel.Error;
        public bool IsValid => SperushSetting.Instance != null;
    }
}