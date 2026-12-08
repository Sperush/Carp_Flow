using UnityEngine;
using UnityEditor;
using Sperush; // For ScriptableSetting if in Sperush namespace, or remove if not needed
// using Sperush.Advertisement; // For AdUnitData if in Advertisement namespace

namespace Sperush.Advertisement.AdmobAoa
{
    public class AdMobAoaConfig : ScriptableSetting<AdMobAoaConfig>
    {
        [SerializeField] private bool isAoaEnabled = false;
        [SerializeField] private string android;
        [SerializeField] private string ios;

        public bool IsAoaEnabled => isAoaEnabled;
        public string AdUnitId => Application.platform == RuntimePlatform.IPhonePlayer ? ios : android;

#if UNITY_EDITOR
        [MenuItem("Sperush/Advertisement/AdMob AOA Config")]
        private static void OpenConfig()
        {
            var config = Instance;
            Selection.activeObject = config;
            EditorUtility.FocusProjectWindow();
        }
#endif
    }
}