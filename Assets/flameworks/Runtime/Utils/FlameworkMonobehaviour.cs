using UnityEngine;

namespace Flameworks.Runtime.Utils
{
    public class FlameworkMonobehaviour : MonoBehaviour
    {
        private static FlameworkMonobehaviour _instance;
        
        public static FlameworkMonobehaviour Instance
        {
            get
            {
                if (_instance) return _instance;

                _instance = new GameObject("FlameworkMonobehaviour").AddComponent<FlameworkMonobehaviour>();
                DontDestroyOnLoad(_instance.gameObject);
                return _instance;
            }
        }
    }
}
