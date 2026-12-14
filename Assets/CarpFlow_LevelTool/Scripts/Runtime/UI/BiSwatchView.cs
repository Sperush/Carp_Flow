using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Scene-bound Bi-color palette swatch inside InspectorPanelView.
    /// </summary>
    public sealed class BiSwatchView : MonoBehaviour
    {
        [SerializeField] private byte colorA;
        [SerializeField] private byte colorB;
        [SerializeField] private Button button;
        [SerializeField] private Image bgImage;
        [SerializeField] private KoiIconWidget koiIcon;
        [SerializeField] private TMP_Text label;

        public KoiColor Color => KoiColor.Bi(colorA, colorB);
        public Button Button => button;
        public Image BgImage => bgImage;
        public KoiIconWidget KoiIcon => koiIcon;

        public void Wire(KoiColor kc, Button btn, Image bg, KoiIconWidget koi, TMP_Text lbl)
        {
            kc = kc.Normalized();
            colorA = kc.a;
            colorB = kc.b;
            button = btn;
            bgImage = bg;
            koiIcon = koi;
            label = lbl;
        }

        public void Init(ToolTheme theme, Action<KoiColor> onSelect)
        {
            koiIcon.SetColor(Color, theme);
            button.onClick.RemoveAllListeners();
            var kc = Color;
            button.onClick.AddListener(() => onSelect?.Invoke(kc));
        }
    }
}
