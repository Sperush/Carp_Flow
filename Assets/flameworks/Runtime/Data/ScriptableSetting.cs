using System;
using UnityEngine;

namespace Flameworks.Runtime.Data
{
    /// <summary>
    /// Credit: KhanhND/Sperush 2025
    /// </summary>
    public abstract class ScriptableSetting<T> : ScriptableObject where T : ScriptableObject
    {
        private static T _instance;

        public static T Instance
        {
            get
            {
                if (_instance) return _instance;

                _instance = Resources.Load<T>(typeof(T).Name);
                if (!_instance)
                    throw new Exception($"Scriptable setting for {typeof(T)} must be create before use!");
                return _instance;
            }
        }

        public static bool IsExist() => Resources.Load<T>(typeof(T).Name) != null;
    }
}