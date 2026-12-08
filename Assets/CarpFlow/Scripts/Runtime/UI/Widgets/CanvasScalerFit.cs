using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>Matches width on tall phones and height on wide screens so the 856x1852 Figma layout always fits.</summary>
    [RequireComponent(typeof(CanvasScaler))]
    public class CanvasScalerFit : MonoBehaviour
    {
        private void Awake() => Apply();
        private void OnRectTransformDimensionsChange() => Apply();

        private void Apply()
        {
            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null || Screen.height == 0) return;
            float aspect = (float)Screen.width / Screen.height;
            float refAspect = scaler.referenceResolution.x / scaler.referenceResolution.y;
            scaler.matchWidthOrHeight = aspect > refAspect ? 1f : 0f;
        }
    }
}
