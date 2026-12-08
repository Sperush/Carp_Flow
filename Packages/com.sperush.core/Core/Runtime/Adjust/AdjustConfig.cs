// using AdjustSdk;
// using UnityEditor;
// using UnityEngine;
//
// namespace Sperush
// {
//     class AdjustConfig : ScriptableSetting<AdjustConfig>
//     {
//         [SerializeField] private AdjustConfigData android = new AdjustConfigData()
//         {
//             Environment = AdjustEnvironment.Production,
//             LogLevel = AdjustLogLevel.Info
//         };
//
//         [SerializeField] private AdjustConfigData ios = new AdjustConfigData()
//         {
//             Environment = AdjustEnvironment.Production,
//             LogLevel = AdjustLogLevel.Info
//         };
//
//         public AdjustConfigData Data
//         {
//             get
//             {
//                 switch (Platform.Current)
//                 {
//                     case EPlatform.Ios:
//                         return ios;
//                         break;
//                     case EPlatform.Android:
//                         return android;
//                         break;
//                 }
//
//                 return new AdjustConfigData();
//             }
//         }
//
// #if UNITY_EDITOR
//
//         [MenuItem("Sperush/Adjust Config")]
//         private static void OpenConfig()
//         {
//             var config = Instance;
//             Selection.activeObject = config;
//             EditorUtility.FocusProjectWindow();
//         }
// #endif
//     }
// }