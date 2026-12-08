using System.IO;
using UnityEditor;
using UnityEngine;

namespace Sperush
{
    public abstract class ScriptableSetting<T> : ScriptableObject where T : ScriptableObject
    {
        private const string CREATE_PATH = "_Sperush/Resources/";

        private static T _instance;

        public static T Instance
        {
            get
            {
                if (_instance != null) return _instance;
                _instance = Resources.Load<T>(typeof(T).Name);
#if UNITY_EDITOR
                if (_instance == null)
                {
                    var directory = Application.dataPath + "/" + CREATE_PATH;
                    EnsureDirectoryExists(directory);

                    _instance = CreateInstance<T>();
                    var path = $"Assets/{CREATE_PATH}{typeof(T).Name}.asset";
                    AssetDatabase.CreateAsset(_instance, path);
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

                    Debug.Log($"Create new instance of {typeof(T).Name} at {path}");
                }
#endif
                if (_instance == null)
                {
                    Debug.Log($"Failed to get instance of {typeof(T).Name}");
                }

                return _instance;
            }
        }

        private static void EnsureDirectoryExists(string directory)
        {
#if UNITY_EDITOR
            if (Directory.Exists(directory)) return;
            Directory.CreateDirectory(directory);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
#endif
        }

        public static bool IsExist() => Resources.Load<T>(typeof(T).Name) != null;
    }
}