using UnityEngine;

namespace CarpFlow.UI
{
    /// <summary>Fits a RectTransform into Screen.safeArea (notches / home indicator).</summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeArea : MonoBehaviour
    {
        private Rect _last;

        private void OnEnable() => Apply();

        private void Update()
        {
            if (_last != Screen.safeArea) Apply();
        }

        private void Apply()
        {
            var rt = (RectTransform)transform;
            var sa = Screen.safeArea;
            _last = sa;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            rt.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
            rt.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
