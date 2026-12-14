using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Scene-bound Task Card item cloned from TaskCardTemplate in TaskQueueView.
    /// </summary>
    public sealed class TaskCardView : MonoBehaviour
    {
        [SerializeField] private RectTransform root;
        [SerializeField] private Image bgImage;
        [SerializeField] private Image topAccent;
        [SerializeField] private Button cardBtn;
        [SerializeField] private TMP_Text indexText;
        [SerializeField] private TMP_Text bambooText;
        [SerializeField] private KoiIconWidget koiIcon;
        [SerializeField] private Image deltaBadgeBg;
        [SerializeField] private TMP_Text deltaText;
        [SerializeField] private Button minusBtn;
        [SerializeField] private TMP_Text countText;
        [SerializeField] private Button plusBtn;

        private int _index;

        public RectTransform Root => root != null ? root : (RectTransform)transform;

        public void Wire(
            RectTransform rt,
            Image bg,
            Image accent,
            Button cardButton,
            TMP_Text idxTxt,
            TMP_Text bambooTxt,
            KoiIconWidget koi,
            Image deltaBg,
            TMP_Text deltaTxt,
            Button minusButton,
            TMP_Text countTxt,
            Button plusButton)
        {
            root = rt;
            bgImage = bg;
            topAccent = accent;
            cardBtn = cardButton;
            indexText = idxTxt;
            bambooText = bambooTxt;
            koiIcon = koi;
            deltaBadgeBg = deltaBg;
            deltaText = deltaTxt;
            minusBtn = minusButton;
            countText = countTxt;
            plusBtn = plusButton;
        }

        public void InitListeners(Action<int> onCardClick, Action<int, int> onChangeCount)
        {
            cardBtn.onClick.RemoveAllListeners();
            cardBtn.onClick.AddListener(() => onCardClick?.Invoke(_index));

            minusBtn.onClick.RemoveAllListeners();
            minusBtn.onClick.AddListener(() => onChangeCount?.Invoke(_index, -1));

            plusBtn.onClick.RemoveAllListeners();
            plusBtn.onClick.AddListener(() => onChangeCount?.Invoke(_index, +1));
        }

        public void Bind(
            int index,
            TaskSpec task,
            ToolTheme theme,
            bool isActiveSlot,
            bool isSelected,
            bool editable,
            string bambooTag,
            int colorDelta)
        {
            _index = index;

            bgImage.color = isSelected ? ToolTheme.SurfaceSelected : ToolTheme.SurfaceCard;
            topAccent.color = isSelected
                ? ToolTheme.AccentPrimary
                : (isActiveSlot ? ToolTheme.AccentSecondary : ToolTheme.Border);

            indexText.text = $"#{index + 1}";
            koiIcon.SetColor(task.color, theme);
            countText.text = $"×{task.count}";

            if (!string.IsNullOrEmpty(bambooTag))
            {
                bambooText.gameObject.SetActive(true);
                bambooText.text = bambooTag;
            }
            else
            {
                bambooText.gameObject.SetActive(false);
            }

            if (colorDelta != 0)
            {
                deltaBadgeBg.gameObject.SetActive(true);
                deltaBadgeBg.color = colorDelta > 0 ? ToolTheme.WarningBg : ToolTheme.DangerBg;
                deltaText.color = colorDelta > 0 ? ToolTheme.Warning : ToolTheme.Danger;
                deltaText.text = colorDelta > 0 ? $"+{colorDelta}" : colorDelta.ToString();
            }
            else
            {
                deltaBadgeBg.gameObject.SetActive(false);
            }

            minusBtn.interactable = editable && task.count > 1;
            plusBtn.interactable = editable && task.count < 20;
        }
    }
}
