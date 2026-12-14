using TMPro;
using UnityEngine;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Scene-bound per-color balance diagnostic row cloned from BalanceRowTemplate.
    /// </summary>
    public sealed class BalanceRowView : MonoBehaviour
    {
        [SerializeField] private KoiIconWidget koiIcon;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text countText;

        public void Wire(KoiIconWidget koi, TMP_Text nameTxt, TMP_Text countTxt)
        {
            koiIcon = koi;
            nameText = nameTxt;
            countText = countTxt;
        }

        public void Bind(KoiColor c, int taskCount, int fishCount, ToolTheme theme)
        {
            int delta = taskCount - fishCount;
            koiIcon.SetColor(c, theme);
            nameText.text = ToolTheme.GetColorShortName(c);
            countText.text = delta == 0
                ? $"Task {taskCount} / Cá {fishCount}"
                : $"Task {taskCount} / Cá {fishCount} ({(delta > 0 ? "+" + delta : delta.ToString())})";
            countText.color = delta == 0 ? ToolTheme.Success : ToolTheme.Warning;
        }
    }
}
