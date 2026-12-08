using System;
using UnityEditor;
using UnityEngine;

namespace Sperush
{
    internal class AdsTestDevicesProvider : ScriptableSetting<AdsTestDevicesProvider>
    {
        [SerializeField] private string[] testDevices = Array.Empty<string>();

        internal static string[] TestDevices
        {
            get
            {
                if (!IsExist()) return Array.Empty<string>();
                return Instance.testDevices;
            }
        }

// #if UNITY_EDITOR
//         [MenuItem("Sperush/Advertisement/TestDevicesProvider")]
//         static void OpenConfig()
//         {
//             var config = Instance;
//             Selection.activeObject = config;
//             EditorUtility.FocusProjectWindow();
//         }
// #endif
    }
}