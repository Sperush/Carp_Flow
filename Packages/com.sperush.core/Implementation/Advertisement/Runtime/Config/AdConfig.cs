// using UnityEditor;
// using UnityEngine;
//
// namespace Sperush.Advertisement
// {
//     internal class AdConfig : ScriptableSetting<AdConfig>
//     {
//         [SerializeField]
//         private AdUnitData android;
//
//         [SerializeField]
//         private AdUnitData ios;
//
//         internal AdUnitData AdData =>
//             Application.platform == RuntimePlatform.IPhonePlayer ? ios : android;
//
// #if UNITY_EDITOR
//         [MenuItem("Sperush/Advertisement/AdConfig")]
//         private static void OpenConfig()
//         {
//             var config = Instance;
//             Selection.activeObject = config;
//             EditorUtility.FocusProjectWindow();
//         }
// #endif
//     }
// }