using UnityEngine;

namespace Flameworks.Runtime.Utils
{
    public static class ObjectUtility
    {
        public static void DestroyObject(Object obj)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(obj);
            }
            else
            {
                Object.DestroyImmediate(obj);
            }
        }
    }
}