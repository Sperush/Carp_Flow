using UnityEngine;

namespace Flameworks.Runtime.Utils
{
    public static class ColorExtension
    {
        public static string ToHex(this Color color, bool includeAlpha = false)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(color.r * 255f), 0, 255);
            int g = Mathf.Clamp(Mathf.RoundToInt(color.g * 255f), 0, 255);
            int b = Mathf.Clamp(Mathf.RoundToInt(color.b * 255f), 0, 255);
            int a = Mathf.Clamp(Mathf.RoundToInt(color.a * 255f), 0, 255);

            if (includeAlpha)
            {
                return $"#{r:X2}{g:X2}{b:X2}{a:X2}";
            }
            else
            {
                return $"#{r:X2}{g:X2}{b:X2}";
            }
        }
    }
}