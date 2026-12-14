using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Scene-bound Koi fish visual widget using the game's dual-color shader via KoiMaterialCache.
    /// </summary>
    public sealed class KoiIconWidget : MonoBehaviour
    {
        [SerializeField] private Image fishImage;
        private ToolTheme _theme;

        public void Wire(Image image)
        {
            fishImage = image;
        }

        public void Init(ToolTheme theme)
        {
            _theme = theme;
        }

        public void SetColor(KoiColor color, ToolTheme themeOverride = null)
        {
            var theme = themeOverride ?? _theme;
            if (fishImage == null) return;
            color = color.Normalized();

            if (theme != null && theme.MaterialCache != null)
            {
                var mat = theme.MaterialCache.Get(color);
                if (mat != null)
                {
                    fishImage.material = mat;
                    fishImage.color = Color.white;
                    return;
                }
            }

            fishImage.material = null;
            fishImage.color = theme != null ? theme.GetBaseColor(color.a) : Color.white;
        }
    }
}
