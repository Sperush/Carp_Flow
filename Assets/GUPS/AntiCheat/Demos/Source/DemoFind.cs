// Unity
using UnityEngine;

// GUPS
using GUPS.AntiCheat.Core.Detector;

namespace GUPS.AntiCheat.Demo
{
    /// <summary>
    /// Finds a scene object with the API that exists on Unity 2021, 2022 and Unity 6.
    /// </summary>
    public static class DemoFind
    {
        /// <summary>
        /// Returns the first loaded instance of <typeparamref name="T"/>, or <c>null</c>.
        /// </summary>
        /// <typeparam name="T">Component or asset type to find.</typeparam>
        public static T FindFirst<T>() where T : Object
        {
#if UNITY_2023_1_OR_NEWER
            return Object.FindFirstObjectByType<T>();
#else
            return Object.FindObjectOfType<T>();
#endif
        }

        /// <summary>
        /// Returns the detector registered on <see cref="AntiCheatMonitor"/>, or the first one in the scene when the
        /// monitor has not registered it yet.
        /// </summary>
        /// <typeparam name="TDetector">Detector type to resolve.</typeparam>
        public static TDetector ResolveDetector<TDetector>() where TDetector : MonoBehaviour, IDetector
        {
            if (AntiCheatMonitor.Exists)
            {
                TDetector registered = AntiCheatMonitor.Instance.GetDetector<TDetector>();

                if (registered != null)
                {
                    return registered;
                }
            }

            return FindFirst<TDetector>();
        }
    }
}
