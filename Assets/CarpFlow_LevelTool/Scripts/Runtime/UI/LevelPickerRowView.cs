using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Scene-bound Level Picker list row cloned from PickerRowTemplate.
    /// </summary>
    public sealed class LevelPickerRowView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image bgImage;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text metaText;
        [SerializeField] private TMP_Text diffText;

        private LevelEntryInfo _entry;

        public void Wire(Button btn, Image bg, TMP_Text titleTxt, TMP_Text metaTxt, TMP_Text diffTxt)
        {
            button = btn;
            bgImage = bg;
            titleText = titleTxt;
            metaText = metaTxt;
            diffText = diffTxt;
        }

        public void Bind(LevelEntryInfo entry, bool isCurrent, Action<LevelEntryInfo> onPick)
        {
            _entry = entry;
            bgImage.color = isCurrent ? ToolTheme.SurfaceSelected : ToolTheme.SurfaceCard;
            titleText.text = $"{entry.Name}  (Lv.{entry.LevelNumber})";
            metaText.text = $"{entry.TotalFish} cá";
            diffText.text = ToolTheme.GetDifficultyLabelVi(entry.Difficulty);
            diffText.color = ToolTheme.GetDifficultyColor(entry.Difficulty);

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onPick?.Invoke(_entry));
        }
    }
}
