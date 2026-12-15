using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Scene-bound top navigation, file I/O, validation status, and playtest toggle bar.
    /// </summary>
    public sealed class TopToolbarView : MonoBehaviour
    {
        [SerializeField] private LayoutElement layoutElement;
        [SerializeField] private RectTransform leftGroup;
        [SerializeField] private RectTransform centerGroup;
        [SerializeField] private RectTransform rightGroup;

        [SerializeField] private Button prevBtn;
        [SerializeField] private Button levelPickerBtn;
        [SerializeField] private TMP_Text levelPickerText;
        [SerializeField] private Button nextBtn;
        [SerializeField] private Button newBtn;

        [SerializeField] private Image statusPillBg;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Button quickFixBtn;

        [SerializeField] private Button undoBtn;
        [SerializeField] private Button redoBtn;
        [SerializeField] private Button importBtn;
        [SerializeField] private Button exportBtn;
        [SerializeField] private Button codeBtn;
        [SerializeField] private Button saveBtn;
        [SerializeField] private Button playtestBtn;
        [SerializeField] private TMP_Text playtestBtnText;
        [SerializeField] private Button inspectorToggleBtn;

        private LevelEditorState _state;
        private bool _initialized;
        private bool _isPortrait;

        public event Action OnPrevLevel;
        public event Action OnNextLevel;
        public event Action OnOpenLevelPicker;
        public event Action OnNewLevel;
        public event Action OnQuickFix;
        public event Action OnImport;
        public event Action OnExport;
        public event Action OnOpenLevelCode;
        public event Action OnSave;
        public event Action OnTogglePlaytest;
        public event Action OnToggleInspectorDrawer;

        public void Wire(
            LayoutElement le,
            RectTransform left,
            RectTransform center,
            RectTransform right,
            Button prev,
            Button picker,
            TMP_Text pickerTxt,
            Button next,
            Button newButton,
            Image statusBg,
            TMP_Text statusTxt,
            Button quickFix,
            Button undo,
            Button redo,
            Button importButton,
            Button exportButton,
            Button codeButton,
            Button saveButton,
            Button playtestButton,
            TMP_Text playtestTxt,
            Button inspToggle)
        {
            layoutElement = le;
            leftGroup = left;
            centerGroup = center;
            rightGroup = right;
            prevBtn = prev;
            levelPickerBtn = picker;
            levelPickerText = pickerTxt;
            nextBtn = next;
            newBtn = newButton;
            statusPillBg = statusBg;
            statusText = statusTxt;
            quickFixBtn = quickFix;
            undoBtn = undo;
            redoBtn = redo;
            importBtn = importButton;
            exportBtn = exportButton;
            codeBtn = codeButton;
            saveBtn = saveButton;
            playtestBtn = playtestButton;
            playtestBtnText = playtestTxt;
            inspectorToggleBtn = inspToggle;
        }

        public void Initialize(LevelEditorState state)
        {
            _state = state;
            if (_initialized) return;
            _initialized = true;

            prevBtn.onClick.AddListener(() => OnPrevLevel?.Invoke());
            levelPickerBtn.onClick.AddListener(() => OnOpenLevelPicker?.Invoke());
            nextBtn.onClick.AddListener(() => OnNextLevel?.Invoke());
            newBtn.onClick.AddListener(() => OnNewLevel?.Invoke());
            quickFixBtn.onClick.AddListener(() => OnQuickFix?.Invoke());
            undoBtn.onClick.AddListener(() => _state?.Undo());
            redoBtn.onClick.AddListener(() => _state?.Redo());
            importBtn.onClick.AddListener(() => OnImport?.Invoke());
            exportBtn.onClick.AddListener(() => OnExport?.Invoke());
            if (codeBtn != null) codeBtn.onClick.AddListener(() => OnOpenLevelCode?.Invoke());
            saveBtn.onClick.AddListener(() => OnSave?.Invoke());
            playtestBtn.onClick.AddListener(() => OnTogglePlaytest?.Invoke());
            inspectorToggleBtn.onClick.AddListener(() => OnToggleInspectorDrawer?.Invoke());
        }

        public void SetResponsiveMode(bool isPortrait)
        {
            if (_isPortrait == isPortrait) return;
            _isPortrait = isPortrait;
            ApplyLayoutMode(isPortrait);
        }

        public void ApplyLayoutMode(bool isPortrait)
        {
            if (inspectorToggleBtn != null)
                inspectorToggleBtn.gameObject.SetActive(isPortrait);

            if (!isPortrait)
            {
                if (layoutElement != null)
                {
                    layoutElement.minHeight = 58f;
                    layoutElement.preferredHeight = 58f;
                    layoutElement.flexibleHeight = 0f;
                }

                leftGroup.anchorMin = new Vector2(0f, 0f);
                leftGroup.anchorMax = new Vector2(0.32f, 1f);
                leftGroup.offsetMin = new Vector2(12f, 6f);
                leftGroup.offsetMax = new Vector2(-4f, -6f);

                centerGroup.anchorMin = new Vector2(0.32f, 0f);
                centerGroup.anchorMax = new Vector2(0.56f, 1f);
                centerGroup.offsetMin = new Vector2(4f, 6f);
                centerGroup.offsetMax = new Vector2(-4f, -6f);

                rightGroup.anchorMin = new Vector2(0.56f, 0f);
                rightGroup.anchorMax = new Vector2(1f, 1f);
                rightGroup.offsetMin = new Vector2(4f, 6f);
                rightGroup.offsetMax = new Vector2(-12f, -6f);
            }
            else
            {
                if (layoutElement != null)
                {
                    layoutElement.minHeight = 104f;
                    layoutElement.preferredHeight = 104f;
                    layoutElement.flexibleHeight = 0f;
                }

                leftGroup.anchorMin = new Vector2(0f, 0.5f);
                leftGroup.anchorMax = new Vector2(0.55f, 1f);
                leftGroup.offsetMin = new Vector2(10f, 4f);
                leftGroup.offsetMax = new Vector2(-4f, -6f);

                centerGroup.anchorMin = new Vector2(0.55f, 0.5f);
                centerGroup.anchorMax = new Vector2(1f, 1f);
                centerGroup.offsetMin = new Vector2(4f, 4f);
                centerGroup.offsetMax = new Vector2(-10f, -6f);

                rightGroup.anchorMin = new Vector2(0f, 0f);
                rightGroup.anchorMax = new Vector2(1f, 0.5f);
                rightGroup.offsetMin = new Vector2(10f, 6f);
                rightGroup.offsetMax = new Vector2(-10f, -2f);
            }
        }

        public void Refresh()
        {
            if (_state == null || _state.Document == null) return;
            var doc = _state.Document;
            var val = _state.Validation;

            string dirtyMark = _state.IsDirty ? " •" : "";
            string title = string.IsNullOrEmpty(doc.displayName) ? $"Level_{doc.levelNumber:000}" : doc.displayName;
            levelPickerText.text = $"{title}{dirtyMark}";

            bool valid = val != null && val.IsValid;
            if (valid)
            {
                statusPillBg.color = ToolTheme.SuccessBg;
                statusText.color = ToolTheme.Success;
                statusText.text = $"Hợp lệ • {doc.TotalFish} cá";
                quickFixBtn.gameObject.SetActive(false);
            }
            else
            {
                statusPillBg.color = ToolTheme.WarningBg;
                statusText.color = ToolTheme.Warning;
                int mismatches = val != null ? val.MismatchColorCount : 0;
                statusText.text = mismatches > 0
                    ? $"! Lệch {mismatches} màu ({doc.TotalFish}/{doc.TotalTaskCount})"
                    : $"! Có lỗi ({doc.TotalFish} cá)";
                quickFixBtn.gameObject.SetActive(!_state.IsPlaytestMode && mismatches > 0);
            }

            undoBtn.interactable = !_state.IsPlaytestMode && _state.CanUndo;
            redoBtn.interactable = !_state.IsPlaytestMode && _state.CanRedo;
            importBtn.interactable = !_state.IsPlaytestMode;
            if (codeBtn != null) codeBtn.interactable = !_state.IsPlaytestMode;
            newBtn.interactable = !_state.IsPlaytestMode;
            saveBtn.interactable = !_state.IsPlaytestMode;

            if (_state.IsPlaytestMode)
                ToolTheme.SetButtonColors(playtestBtn, ToolTheme.Danger, ToolTheme.AccentPrimaryDark);
            else
                ToolTheme.SetButtonColors(playtestBtn, ToolTheme.AccentPrimary, ToolTheme.AccentPrimaryDark);

            if (playtestBtnText != null)
                playtestBtnText.text = _state.IsPlaytestMode ? "Dừng thử" : "Chơi thử";
        }
    }
}
