using System.Collections.Generic;
using UnityEngine;

namespace CarpFlow.Tutorial
{
    /// <summary>
    /// Marks a UI element as a tutorial target. Steps reference it by <see cref="Key"/> only,
    /// so screens never need to know about the tutorial system.
    /// </summary>
    [DisallowMultipleComponent]
    public class TutorialAnchor : MonoBehaviour
    {
        private static readonly Dictionary<string, RectTransform> Map = new();

        [SerializeField] private string key;

        public string Key => key;

        /// <summary>Adds (or re-keys) an anchor from code, e.g. for dynamically built buttons.</summary>
        public static TutorialAnchor Ensure(GameObject go, string anchorKey)
        {
            if (go == null) return null;
            var a = go.GetComponent<TutorialAnchor>();
            if (a == null) a = go.AddComponent<TutorialAnchor>();
            a.Unregister();
            a.key = anchorKey;
            a.Register();
            return a;
        }

        public static bool TryGet(string anchorKey, out RectTransform rt)
        {
            if (!string.IsNullOrEmpty(anchorKey) && Map.TryGetValue(anchorKey, out rt) && rt != null && rt.gameObject.activeInHierarchy)
                return true;
            rt = null;
            return false;
        }

        private void Awake() => Register();
        private void OnEnable() => Register();
        private void OnDestroy() => Unregister();

        private void Register()
        {
            if (!string.IsNullOrEmpty(key) && transform is RectTransform rt) Map[key] = rt;
        }

        private void Unregister()
        {
            if (!string.IsNullOrEmpty(key) && Map.TryGetValue(key, out var rt) && rt == transform) Map.Remove(key);
        }
    }
}
