using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Scene-bound Playtest HUD pooling instances of pondKoiTemplate.
    /// </summary>
    public sealed class PlaytestOverlayView : MonoBehaviour
    {
        [SerializeField] private TMP_Text pondLabel;
        [SerializeField] private Image pondBarFill;
        [SerializeField] private RectTransform pondFishRow;
        [SerializeField] private KoiIconWidget pondKoiTemplate;

        [SerializeField] private Image[] taskPillBgs = new Image[4];
        [SerializeField] private KoiIconWidget[] taskPillKois = new KoiIconWidget[4];
        [SerializeField] private TMP_Text[] taskPillTexts = new TMP_Text[4];

        [SerializeField] private Button undoStepBtn;
        [SerializeField] private Button resetBtn;
        [SerializeField] private Button hintBtn;
        [SerializeField] private Button autoRunBtn;
        [SerializeField] private TMP_Text autoRunBtnText;
        [SerializeField] private Image resultBanner;
        [SerializeField] private TMP_Text resultText;

        private ToolTheme _theme;
        private LevelPlaytestSimulator _sim;
        private bool _initialized;
        private readonly List<KoiIconWidget> _pondFishPool = new();

        public event Action OnHintStep;
        public event Action OnToggleAutoPlay;

        public void Wire(
            TMP_Text pLabel,
            Image pBarFill,
            RectTransform pFishRow,
            KoiIconWidget pKoiTemplate,
            Image[] tBgs,
            KoiIconWidget[] tKois,
            TMP_Text[] tTexts,
            Button undoBtn,
            Button rstBtn,
            Button hntBtn,
            Button autoBtn,
            TMP_Text autoTxt,
            Image resBanner,
            TMP_Text resTxt)
        {
            pondLabel = pLabel;
            pondBarFill = pBarFill;
            pondFishRow = pFishRow;
            pondKoiTemplate = pKoiTemplate;
            taskPillBgs = tBgs;
            taskPillKois = tKois;
            taskPillTexts = tTexts;
            undoStepBtn = undoBtn;
            resetBtn = rstBtn;
            hintBtn = hntBtn;
            autoRunBtn = autoBtn;
            autoRunBtnText = autoTxt;
            resultBanner = resBanner;
            resultText = resTxt;
        }

        public void Initialize(ToolTheme theme, LevelPlaytestSimulator sim)
        {
            _theme = theme;
            _sim = sim;
            if (_initialized) return;
            _initialized = true;

            undoStepBtn.onClick.AddListener(() => _sim?.UndoStep());
            resetBtn.onClick.AddListener(() => _sim?.Reset());
            hintBtn.onClick.AddListener(() => OnHintStep?.Invoke());
            autoRunBtn.onClick.AddListener(() => OnToggleAutoPlay?.Invoke());

            if (pondKoiTemplate != null)
                pondKoiTemplate.gameObject.SetActive(false);
        }

        public void Refresh(bool isAutoPlaying)
        {
            if (_sim == null) return;

            int count = _sim.Pond.Count;
            int cap = Mathf.Max(1, _sim.PondCapacity);
            float ratio = Mathf.Clamp01(count / (float)cap);

            pondLabel.text = $"Hồ: {count} / {cap}";
            pondBarFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
            pondBarFill.color = ratio >= 0.99f
                ? ToolTheme.Danger
                : (ratio >= 0.72f ? ToolTheme.Warning : ToolTheme.AccentPrimary);

            undoStepBtn.interactable = _sim.StepCount > 0;
            hintBtn.interactable = _sim.Status == PlaytestStatus.Playing;

            if (autoRunBtnText != null)
                autoRunBtnText.text = isAutoPlaying ? "Dừng" : "Tự chạy";
            ToolTheme.SetButtonColors(autoRunBtn,
                isAutoPlaying ? ToolTheme.Warning : ToolTheme.AccentPrimary,
                ToolTheme.AccentPrimaryDark);

            for (int i = 0; i < taskPillBgs.Length; i++)
            {
                bool hasSlot = i < _sim.ActiveTaskIndices.Count && _sim.ActiveTaskIndices[i] >= 0;
                taskPillBgs[i].gameObject.SetActive(hasSlot);
                if (!hasSlot) continue;

                var t = _sim.Tasks[_sim.ActiveTaskIndices[i]];
                taskPillKois[i].SetColor(t.Color, _theme);
                taskPillTexts[i].text = $"{t.CollectedCount}/{t.TargetCount}";
            }

            if (_sim.Status == PlaytestStatus.Playing)
            {
                resultBanner.gameObject.SetActive(false);
                pondFishRow.gameObject.SetActive(true);

                if (pondKoiTemplate != null)
                {
                    while (_pondFishPool.Count < _sim.Pond.Count)
                    {
                        var koi = Instantiate(pondKoiTemplate, pondFishRow);
                        koi.name = $"PondKoi_{_pondFishPool.Count}";
                        _pondFishPool.Add(koi);
                    }
                }

                for (int i = 0; i < _pondFishPool.Count; i++)
                {
                    bool active = i < _sim.Pond.Count;
                    _pondFishPool[i].gameObject.SetActive(active);
                    if (active) _pondFishPool[i].SetColor(_sim.Pond[i], _theme);
                }
            }
            else
            {
                pondFishRow.gameObject.SetActive(false);
                resultBanner.gameObject.SetActive(true);
                bool won = _sim.Status == PlaytestStatus.Won;
                resultBanner.color = won ? ToolTheme.SuccessBg : ToolTheme.DangerBg;
                resultText.color = won ? ToolTheme.Success : ToolTheme.Danger;
                resultText.text = won
                    ? $"THẮNG SAU {_sim.StepCount} BƯỚC!"
                    : "KẸT CỨNG (HỒ ĐẦY / KHÓA)";
            }
        }
    }
}
