using UnityEngine;

namespace Sperush
{
    public class DontDestroyOnLoad : MonoBehaviour
    {
        void Awake()
        {
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }
    }
}