using UnityEngine;

namespace Sperush.MonoBehaviourT
{
    public abstract class MonoBehaviour<T1> : MonoBehaviour
    {
        protected abstract void Init(T1 t1);
    }
}