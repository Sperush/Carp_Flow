using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    [Serializable]
    public struct StepperBinding
    {
        public Button minusBtn;
        public Button plusBtn;
        public TMP_Text valueText;
        public TMP_InputField inputField;

        public void SetDisplay(string text)
        {
            if (inputField != null)
            {
                if (!inputField.isFocused)
                    inputField.SetTextWithoutNotify(text);
            }
            else if (valueText != null)
            {
                valueText.text = text;
            }
        }

        public void BindNumericInput(Action<int> onValidInt, Action onRestore)
        {
            var field = inputField;
            if (field == null) return;
            field.onSelect.AddListener(raw =>
            {
                string digits = ExtractDigits(raw);
                if (!string.IsNullOrEmpty(digits) && digits != raw)
                    field.SetTextWithoutNotify(digits);
            });
            field.onEndEdit.AddListener(raw =>
            {
                string digits = ExtractDigits(raw);
                if (!string.IsNullOrEmpty(digits) && int.TryParse(digits, out int parsed))
                    onValidInt?.Invoke(parsed);
                else
                    onRestore?.Invoke();
            });
        }

        private static string ExtractDigits(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            var chars = new char[raw.Length];
            int len = 0;
            for (int i = 0; i < raw.Length; i++)
                if (char.IsDigit(raw[i])) chars[len++] = raw[i];
            return len > 0 ? new string(chars, 0, len) : string.Empty;
        }
    }

    /// <summary>
    /// Scene-bound right-hand tabbed inspector (Brush, Settings, Diagnostics).
    /// </summary>
    public sealed class InspectorPanelView : MonoBehaviour
    {
        [Header("Tabs")]
        [SerializeField] private Button tabBrushBtn;
        [SerializeField] private Button tabSettingsBtn;
        [SerializeField] private Button tabGenBtn;
        [SerializeField] private Button tabDiagBtn;
        [SerializeField] private GameObject brushPage;
        [SerializeField] private GameObject settingsPage;
        [SerializeField] private GameObject genPage;
        [SerializeField] private GameObject diagPage;
        [SerializeField] private QuickGenPanelView quickGenPanel;

        [Header("Brush Tab")]
        [SerializeField] private Button brushPaintBtn;
        [SerializeField] private Button brushCloudBtn;
        [SerializeField] private Button brushSchoolBtn;
        [SerializeField] private Button brushEraseBtn;
        [SerializeField] private Button brushSelectBtn;
        [SerializeField] private KoiIconWidget activeColorKoi;
        [SerializeField] private TMP_Text activeColorName;
        [SerializeField] private Button[] monoButtons = new Button[7];
        [SerializeField] private Image[] monoRings = new Image[7];
        [SerializeField] private Button biFilterBtn;
        [SerializeField] private TMP_Text biFilterBtnText;
        [SerializeField] private BiSwatchView[] biSwatches = new BiSwatchView[21];
        [SerializeField] private Button syncTasksBtn;
        [SerializeField] private Button fillFishBtn;
        [SerializeField] private Button shuffleBtn;

        [Header("Settings Tab")]
        [SerializeField] private StepperBinding levelNumStepper;
        [SerializeField] private Button[] diffBtns = new Button[4];
        [SerializeField] private StepperBinding pondCapStepper;
        [SerializeField] private Button[] slotBtns = new Button[3];
        [SerializeField] private Button[] laneCountBtns = new Button[4];
        [SerializeField] private StepperBinding gemsStepper;
        [SerializeField] private TMP_InputField noteInput;
        [SerializeField] private Button openGenTabBtn;

        [Header("Diagnostics Tab")]
        [SerializeField] private Image diagValBanner;
        [SerializeField] private TMP_Text diagValTitle;
        [SerializeField] private RectTransform balanceListRoot;
        [SerializeField] private BalanceRowView balanceRowTemplate;
        [SerializeField] private Button solveBtn;
        [SerializeField] private Image solverCardBg;
        [SerializeField] private TMP_Text solverSummaryText;
        [SerializeField] private TMP_Text solverMovesText;
        [SerializeField] private Button autoPlaySolBtn;

        private ToolTheme _theme;
        private LevelEditorState _state;
        private bool _initialized;
        private bool _showAllBiColors;
        private bool _suppressNoteEvent;
        private readonly List<BalanceRowView> _balanceRows = new();

        public event Action OnAutoPlaySolutionRequested;

        public void Wire(
            Button tabBrush, Button tabSettings, Button tabGen, Button tabDiag,
            GameObject pBrush, GameObject pSettings, GameObject pGen, GameObject pDiag,
            QuickGenPanelView genPanel,
            Button bPaint, Button bCloud, Button bSchool, Button bErase, Button bSelect,
            KoiIconWidget actKoi, TMP_Text actName,
            Button[] mBtns, Image[] mRings,
            Button bFilterBtn, TMP_Text bFilterTxt, BiSwatchView[] biSw,
            Button syncBtn, Button fillBtn, Button shufBtn,
            StepperBinding lvlStep, Button[] dBtns, StepperBinding pondStep,
            Button[] sBtns, Button[] lBtns, StepperBinding gStep, TMP_InputField noteIn,
            Button openGenBtn,
            Image valBanner, TMP_Text valTitle, RectTransform balRoot, BalanceRowView balTemplate,
            Button slvBtn, Image slvCardBg, TMP_Text slvSummary, TMP_Text slvMoves, Button autoPlayBtn)
        {
            tabBrushBtn = tabBrush;
            tabSettingsBtn = tabSettings;
            tabGenBtn = tabGen;
            tabDiagBtn = tabDiag;
            brushPage = pBrush;
            settingsPage = pSettings;
            genPage = pGen;
            diagPage = pDiag;
            quickGenPanel = genPanel;

            brushPaintBtn = bPaint;
            brushCloudBtn = bCloud;
            brushSchoolBtn = bSchool;
            brushEraseBtn = bErase;
            brushSelectBtn = bSelect;
            activeColorKoi = actKoi;
            activeColorName = actName;
            monoButtons = mBtns;
            monoRings = mRings;
            biFilterBtn = bFilterBtn;
            biFilterBtnText = bFilterTxt;
            biSwatches = biSw;
            syncTasksBtn = syncBtn;
            fillFishBtn = fillBtn;
            shuffleBtn = shufBtn;

            levelNumStepper = lvlStep;
            diffBtns = dBtns;
            pondCapStepper = pondStep;
            slotBtns = sBtns;
            laneCountBtns = lBtns;
            gemsStepper = gStep;
            noteInput = noteIn;
            openGenTabBtn = openGenBtn;

            diagValBanner = valBanner;
            diagValTitle = valTitle;
            balanceListRoot = balRoot;
            balanceRowTemplate = balTemplate;
            solveBtn = slvBtn;
            solverCardBg = slvCardBg;
            solverSummaryText = slvSummary;
            solverMovesText = slvMoves;
            autoPlaySolBtn = autoPlayBtn;
        }

        public void Initialize(ToolTheme theme, LevelEditorState state)
        {
            _theme = theme;
            _state = state;
            if (_initialized) return;
            _initialized = true;

            tabBrushBtn.onClick.AddListener(() => _state.SetInspectorTab(InspectorTab.Brush));
            tabSettingsBtn.onClick.AddListener(() => _state.SetInspectorTab(InspectorTab.Settings));
            if (tabGenBtn != null)
                tabGenBtn.onClick.AddListener(() => _state.SetInspectorTab(InspectorTab.Generator));
            tabDiagBtn.onClick.AddListener(() => _state.SetInspectorTab(InspectorTab.Diagnostics));
            if (quickGenPanel != null)
                quickGenPanel.Initialize(_theme, _state);

            // Brush tab
            brushPaintBtn.onClick.AddListener(() => _state.SetBrush(BrushMode.PaintColor));
            brushCloudBtn.onClick.AddListener(() => _state.SetBrush(BrushMode.ToggleCloud));
            brushSchoolBtn.onClick.AddListener(() => _state.SetBrush(BrushMode.CycleSchool));
            brushEraseBtn.onClick.AddListener(() => _state.SetBrush(BrushMode.Erase));
            brushSelectBtn.onClick.AddListener(() => _state.SetBrush(BrushMode.Select));

            for (int i = 0; i < monoButtons.Length; i++)
            {
                int idx = i;
                monoButtons[i].onClick.AddListener(() => _state.SetActiveColor(KoiColor.Mono(idx)));
            }

            biFilterBtn.onClick.AddListener(ToggleBiColorFilter);

            for (int i = 0; i < biSwatches.Length; i++)
            {
                if (biSwatches[i] != null)
                    biSwatches[i].Init(_theme, kc => _state.SetActiveColor(kc));
            }

            syncTasksBtn.onClick.AddListener(() =>
            {
                _state.ExecuteCommand("Đồng bộ Task", LevelValidator.AutoSyncTasksFromLanes);
                _state.NotifyToast("Đã cân bằng Task theo cá trên rãnh", false);
            });
            fillFishBtn.onClick.AddListener(() =>
            {
                _state.ExecuteCommand("Bù Cá theo Task", LevelValidator.AutoFillMissingFishToLanes);
                _state.NotifyToast("Đã điều chỉnh cá khớp với Task", false);
            });
            shuffleBtn.onClick.AddListener(() =>
            {
                int seed = UnityEngine.Random.Range(1, 99999);
                _state.ExecuteCommand("Xáo trộn rãnh", doc => LevelValidator.SmartShuffleLanes(doc, seed));
                _state.NotifyToast("Đã xáo trộn cá trên các rãnh", false);
            });

            // Settings tab
            levelNumStepper.minusBtn.onClick.AddListener(() => _state.ExecuteCommand("Đổi số màn", d => d.levelNumber = Mathf.Max(1, d.levelNumber - 1)));
            levelNumStepper.plusBtn.onClick.AddListener(() => _state.ExecuteCommand("Đổi số màn", d => d.levelNumber++));
            levelNumStepper.BindNumericInput(v => _state.ExecuteCommand("Nhập số màn", d => d.levelNumber = Mathf.Max(1, v)), RefreshSettingsTab);

            var diffs = new[] { LevelDifficulty.Normal, LevelDifficulty.Bonus, LevelDifficulty.Hard, LevelDifficulty.SuperHard };
            for (int i = 0; i < diffBtns.Length && i < diffs.Length; i++)
            {
                var dVal = diffs[i];
                diffBtns[i].onClick.AddListener(() => _state.ExecuteCommand("Đổi độ khó", doc => doc.difficulty = dVal));
            }

            pondCapStepper.minusBtn.onClick.AddListener(() => _state.ExecuteCommand("Giảm sức chứa hồ", d => d.pondCapacity = Mathf.Clamp(d.pondCapacity - 1, 6, 20)));
            pondCapStepper.plusBtn.onClick.AddListener(() => _state.ExecuteCommand("Tăng sức chứa hồ", d => d.pondCapacity = Mathf.Clamp(d.pondCapacity + 1, 6, 20)));
            pondCapStepper.BindNumericInput(v => _state.ExecuteCommand("Nhập sức chứa hồ", d => d.pondCapacity = Mathf.Clamp(v, 6, 20)), RefreshSettingsTab);

            for (int i = 0; i < slotBtns.Length; i++)
            {
                int slotVal = i + 2;
                slotBtns[i].onClick.AddListener(() => _state.ExecuteCommand("Đổi số ô Task", doc => doc.slotCount = slotVal));
            }

            for (int i = 0; i < laneCountBtns.Length; i++)
            {
                int targetLanes = i + 1;
                laneCountBtns[i].onClick.AddListener(() =>
                {
                    _state.ExecuteCommand("Đổi số rãnh", doc =>
                    {
                        while (doc.lanes.Count < targetLanes) doc.AddLane();
                        while (doc.lanes.Count > targetLanes) doc.RemoveLane(doc.lanes.Count - 1);
                    });
                });
            }

            gemsStepper.minusBtn.onClick.AddListener(() => _state.ExecuteCommand("Giảm Gem", d => d.rewardGems = Mathf.Max(0, d.rewardGems - 5)));
            gemsStepper.plusBtn.onClick.AddListener(() => _state.ExecuteCommand("Tăng Gem", d => d.rewardGems += 5));
            gemsStepper.BindNumericInput(v => _state.ExecuteCommand("Nhập Gem", d => d.rewardGems = Mathf.Max(0, v)), RefreshSettingsTab);

            noteInput.onEndEdit.AddListener(val =>
            {
                if (_suppressNoteEvent) return;
                _state.ExecuteCommand("Sửa ghi chú", doc => doc.designNote = val);
            });

            if (openGenTabBtn != null)
                openGenTabBtn.onClick.AddListener(() => _state.SetInspectorTab(InspectorTab.Generator));

            // Diagnostics tab
            solveBtn.onClick.AddListener(RunSolver);
            autoPlaySolBtn.onClick.AddListener(() => OnAutoPlaySolutionRequested?.Invoke());

            if (balanceRowTemplate != null)
                balanceRowTemplate.gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (_state == null || _state.Document == null) return;

            var tab = _state.ActiveTab;
            brushPage.SetActive(tab == InspectorTab.Brush);
            settingsPage.SetActive(tab == InspectorTab.Settings);
            if (genPage != null) genPage.SetActive(tab == InspectorTab.Generator);
            diagPage.SetActive(tab == InspectorTab.Diagnostics);

            ToolTheme.SetButtonColors(tabBrushBtn, tab == InspectorTab.Brush ? ToolTheme.AccentPrimary : ToolTheme.BgCanvas, tab == InspectorTab.Brush ? ToolTheme.AccentPrimaryDark : ToolTheme.TextSecondary);
            ToolTheme.SetButtonColors(tabSettingsBtn, tab == InspectorTab.Settings ? ToolTheme.AccentPrimary : ToolTheme.BgCanvas, tab == InspectorTab.Settings ? ToolTheme.AccentPrimaryDark : ToolTheme.TextSecondary);
            if (tabGenBtn != null)
                ToolTheme.SetButtonColors(tabGenBtn, tab == InspectorTab.Generator ? ToolTheme.AccentPrimary : ToolTheme.BgCanvas, tab == InspectorTab.Generator ? ToolTheme.AccentPrimaryDark : ToolTheme.TextSecondary);
            ToolTheme.SetButtonColors(tabDiagBtn, tab == InspectorTab.Diagnostics ? ToolTheme.AccentPrimary : ToolTheme.BgCanvas, tab == InspectorTab.Diagnostics ? ToolTheme.AccentPrimaryDark : ToolTheme.TextSecondary);

            RefreshBrushTab();
            RefreshSettingsTab();
            if (quickGenPanel != null && tab == InspectorTab.Generator)
                quickGenPanel.Refresh();
            RefreshDiagnosticsTab();
        }

        private void RefreshBrushTab()
        {
            var mode = _state.ActiveBrush;
            SetBrushBtnStyle(brushPaintBtn, mode == BrushMode.PaintColor);
            SetBrushBtnStyle(brushCloudBtn, mode == BrushMode.ToggleCloud);
            SetBrushBtnStyle(brushSchoolBtn, mode == BrushMode.CycleSchool);
            SetBrushBtnStyle(brushEraseBtn, mode == BrushMode.Erase);
            SetBrushBtnStyle(brushSelectBtn, mode == BrushMode.Select);

            var c = _state.ActiveColor.Normalized();
            activeColorKoi.SetColor(c, _theme);
            activeColorName.text = $"Đang chọn: {ToolTheme.GetColorShortName(c)} ({(c.IsMono ? "Đơn sắc" : "Nhị sắc")})";

            for (int i = 0; i < monoRings.Length; i++)
            {
                bool sel = c.IsMono && c.a == i;
                monoRings[i].color = sel ? ToolTheme.AccentPrimary : ToolTheme.Border;
            }

            var usedBi = new HashSet<KoiColor>();
            var doc = _state.Document;
            for (int t = 0; t < doc.tasks.Count; t++)
            {
                var tc = doc.tasks[t].color.Normalized();
                if (!tc.IsMono) usedBi.Add(tc);
            }
            for (int l = 0; l < doc.lanes.Count; l++)
            {
                for (int f = 0; f < doc.lanes[l].fish.Count; f++)
                {
                    var fc = doc.lanes[l].fish[f].color.Normalized();
                    if (!fc.IsMono) usedBi.Add(fc);
                }
            }
            if (!c.IsMono) usedBi.Add(c);

            biFilterBtnText.text = _showAllBiColors ? "Tất cả (21)" : $"Trong màn ({usedBi.Count})";

            for (int i = 0; i < biSwatches.Length; i++)
            {
                var sw = biSwatches[i];
                if (sw == null) continue;
                bool show = _showAllBiColors || usedBi.Contains(sw.Color);
                sw.gameObject.SetActive(show);
                if (show)
                    sw.BgImage.color = sw.Color == c ? ToolTheme.SurfaceSelected : ToolTheme.SurfaceCard;
            }
        }

        private void RefreshSettingsTab()
        {
            var doc = _state.Document;
            levelNumStepper.SetDisplay(doc.levelNumber.ToString());
            pondCapStepper.SetDisplay(doc.pondCapacity.ToString());
            gemsStepper.SetDisplay(doc.rewardGems.ToString());

            var diffs = new[] { LevelDifficulty.Normal, LevelDifficulty.Bonus, LevelDifficulty.Hard, LevelDifficulty.SuperHard };
            for (int i = 0; i < diffBtns.Length && i < diffs.Length; i++)
            {
                bool sel = doc.difficulty == diffs[i];
                ToolTheme.SetButtonColors(diffBtns[i], sel ? ToolTheme.AccentPrimary : ToolTheme.SurfaceCard, sel ? ToolTheme.AccentPrimaryDark : ToolTheme.TextPrimary);
            }

            for (int i = 0; i < slotBtns.Length; i++)
            {
                bool sel = doc.slotCount == (i + 2);
                ToolTheme.SetButtonColors(slotBtns[i], sel ? ToolTheme.AccentPrimary : ToolTheme.SurfaceCard, sel ? ToolTheme.AccentPrimaryDark : ToolTheme.TextPrimary);
            }

            for (int i = 0; i < laneCountBtns.Length; i++)
            {
                bool sel = doc.lanes.Count == (i + 1);
                ToolTheme.SetButtonColors(laneCountBtns[i], sel ? ToolTheme.AccentPrimary : ToolTheme.SurfaceCard, sel ? ToolTheme.AccentPrimaryDark : ToolTheme.TextPrimary);
            }

            _suppressNoteEvent = true;
            if (!noteInput.isFocused)
                noteInput.text = doc.designNote ?? string.Empty;
            _suppressNoteEvent = false;
        }

        private void RefreshDiagnosticsTab()
        {
            var val = _state.Validation;
            if (val == null || balanceRowTemplate == null) return;

            diagValBanner.color = val.IsValid ? ToolTheme.SuccessBg : ToolTheme.WarningBg;
            diagValTitle.color = val.IsValid ? ToolTheme.Success : ToolTheme.Warning;
            diagValTitle.text = val.IsValid
                ? $"Màn hợp lệ ({val.TotalLaneFish} cá)"
                : $"! Có {val.Issues.Count} vấn đề cần chú ý";

            var keys = new List<KoiColor>(val.ColorDelta.Keys);
            keys.Sort((a, b) => a.Key.CompareTo(b.Key));

            while (_balanceRows.Count < keys.Count)
            {
                var inst = Instantiate(balanceRowTemplate, balanceListRoot);
                inst.name = $"BalRow_{_balanceRows.Count}";
                _balanceRows.Add(inst);
            }

            for (int i = 0; i < _balanceRows.Count; i++)
            {
                bool active = i < keys.Count;
                _balanceRows[i].gameObject.SetActive(active);
                if (!active) continue;

                var c = keys[i];
                int tCnt = val.TaskCounts.TryGetValue(c, out int tv) ? tv : 0;
                int fCnt = val.FishCounts.TryGetValue(c, out int fv) ? fv : 0;
                _balanceRows[i].Bind(c, tCnt, fCnt, _theme);
            }

            var sol = _state.LastSolverReport;
            if (sol == null)
            {
                solverCardBg.color = ToolTheme.SurfaceCard;
                solverSummaryText.color = ToolTheme.TextSecondary;
                solverSummaryText.text = "Bấm \"Giải thử & Đánh giá độ khó\" để kiểm tra màn chơi.";
                solverMovesText.gameObject.SetActive(false);
                autoPlaySolBtn.gameObject.SetActive(false);
            }
            else if (sol.Solvable)
            {
                solverCardBg.color = ToolTheme.SuccessBg;
                solverSummaryText.color = ToolTheme.TextPrimary;
                var ev = _state.LastEvalReport;
                solverSummaryText.text = ev != null && ev.hasMonteCarlo
                    ? $"{sol.Summary}\nSmart WR: {ev.smartWinRate:0.0}% | Random WR: {ev.randomWinRate:0.0}% | FinalDiff: {ev.finalDiffScore:0.0}"
                    : sol.Summary;
                solverMovesText.gameObject.SetActive(true);
                solverMovesText.text = $"Thứ tự tap: {sol.CompactMoves}";
                autoPlaySolBtn.gameObject.SetActive(true);
            }
            else
            {
                solverCardBg.color = ToolTheme.DangerBg;
                solverSummaryText.color = ToolTheme.Danger;
                solverSummaryText.text = sol.Summary;
                solverMovesText.gameObject.SetActive(false);
                autoPlaySolBtn.gameObject.SetActive(false);
            }
        }

        private static void SetBrushBtnStyle(Button btn, bool active)
        {
            ToolTheme.SetButtonColors(btn,
                active ? ToolTheme.AccentPrimary : ToolTheme.SurfaceCard,
                active ? ToolTheme.AccentPrimaryDark : ToolTheme.TextPrimary);
        }

        private void ToggleBiColorFilter()
        {
            _showAllBiColors = !_showAllBiColors;
            RefreshBrushTab();
        }

        private void RunSolver()
        {
            _state.LastSolverReport = LevelSolver.Solve(_state.Document);
            _state.LastEvalReport = LevelToolAutoGenerator.Evaluate(_state.Document, _state.GenOptions.simRuns);
            RefreshDiagnosticsTab();
        }
    }
}
