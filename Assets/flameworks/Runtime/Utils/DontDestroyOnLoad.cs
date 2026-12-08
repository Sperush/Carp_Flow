using UnityEngine;

namespace Flameworks.Runtime.Utils
{
    /// <summary>
    /// This is a MonoBehaviour that prevents the GameObject it is attached to from being destroyed when loading a new scene.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Flameworks/Utils/DontDestroyOnLoad")]
    public class DontDestroyOnLoad : MonoBehaviour
    {
        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
        }
    }
}
