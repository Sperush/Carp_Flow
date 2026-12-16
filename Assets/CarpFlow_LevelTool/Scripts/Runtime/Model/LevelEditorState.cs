using System;
using System.Collections.Generic;

namespace CarpFlow.LevelTool
{
    public enum BrushMode
    {
        PaintColor,
        ToggleCloud,
        CycleSchool,
        Erase,
        Select
    }

    public enum InspectorTab
    {
        Brush,
        Settings,
        Generator,
        Diagnostics
    }

    /// <summary>
    /// Central observable state container with Undo/Redo command history for the Level Editor Tool.
    /// </summary>
    public sealed class LevelEditorState
    {
        private const int MaxUndoSteps = 60;

        private readonly List<LevelDocument> _undoStack = new();
        private readonly List<LevelDocument> _redoStack = new();

        public LevelDocument Document { get; private set; }
        public ValidationReport Validation { get; private set; }
        public SolverReport LastSolverReport { get; set; }
        public LevelEvalReport LastEvalReport { get; set; }
        public QuickGenOptions GenOptions { get; } = new();

        public bool IsDirty { get; private set; }
        public BrushMode ActiveBrush { get; private set; } = BrushMode.PaintColor;
        public KoiColor ActiveColor { get; private set; } = KoiColor.Mono(0);
        public InspectorTab ActiveTab { get; private set; } = InspectorTab.Brush;
        public bool IsPlaytestMode { get; private set; }

        public int SelectedLaneIndex { get; private set; } = -1;
        public int SelectedFishIndex { get; private set; } = -1;
        public int SelectedTaskIndex { get; private set; } = -1;

        public bool CanUndo => _undoStack.Count > 0;
        public bool CanRedo => _redoStack.Count > 0;

        public event Action OnDocumentChanged;
        public event Action OnSelectionChanged;
        public event Action OnBrushChanged;
        public event Action OnModeChanged;
        public event Action<string, bool> OnToastMessage;

        public LevelEditorState()
        {
            LoadDocument(LevelDocument.CreateDefault(1), markDirty: false);
        }

        public void LoadDocument(LevelDocument doc, bool markDirty = false)
        {
            Document = doc != null ? doc.DeepClone() : LevelDocument.CreateDefault(1);
            Document.ClampMechanics();
            _undoStack.Clear();
            _redoStack.Clear();
            IsDirty = markDirty;
            LastSolverReport = null;
            LastEvalReport = null;
            GenOptions.targetWinRate = LevelToolAutoGenerator.ComputeSuggestedTargetWinRate(Document.levelNumber, Document.difficulty);
            LevelToolAutoGenerator.SyncCustomColorsFromDocument(Document, GenOptions);
            SelectedLaneIndex = -1;
            SelectedFishIndex = -1;
            SelectedTaskIndex = Document.tasks.Count > 0 ? 0 : -1;

            if (IsPlaytestMode)
            {
                IsPlaytestMode = false;
                OnModeChanged?.Invoke();
            }

            Validation = LevelValidator.Validate(Document);
            OnDocumentChanged?.Invoke();
            OnSelectionChanged?.Invoke();
        }

        public void ExecuteCommand(string actionLabel, Action<LevelDocument> mutator)
        {
            if (Document == null || mutator == null) return;

            _undoStack.Add(Document.DeepClone());
            if (_undoStack.Count > MaxUndoSteps)
                _undoStack.RemoveAt(0);
            _redoStack.Clear();

            mutator(Document);
            Document.ClampMechanics();
            IsDirty = true;
            LastSolverReport = null;
            LastEvalReport = null;

            ClampSelection();
            Validation = LevelValidator.Validate(Document);
            OnDocumentChanged?.Invoke();
        }

        public bool Undo()
        {
            if (!CanUndo) return false;
            _redoStack.Add(Document.DeepClone());
            Document = _undoStack[_undoStack.Count - 1];
            _undoStack.RemoveAt(_undoStack.Count - 1);

            IsDirty = true;
            LastSolverReport = null;
            LastEvalReport = null;
            ClampSelection();
            Validation = LevelValidator.Validate(Document);
            OnDocumentChanged?.Invoke();
            NotifyToast("Đã hoàn tác", false);
            return true;
        }

        public bool Redo()
        {
            if (!CanRedo) return false;
            _undoStack.Add(Document.DeepClone());
            Document = _redoStack[_redoStack.Count - 1];
            _redoStack.RemoveAt(_redoStack.Count - 1);

            IsDirty = true;
            LastSolverReport = null;
            LastEvalReport = null;
            ClampSelection();
            Validation = LevelValidator.Validate(Document);
            OnDocumentChanged?.Invoke();
            NotifyToast("Đã làm lại", false);
            return true;
        }

        public void MarkSaved(string newAssetPath = null, string newDisplayName = null)
        {
            if (!string.IsNullOrEmpty(newAssetPath))
                Document.sourceAssetPath = newAssetPath;
            if (!string.IsNullOrEmpty(newDisplayName))
                Document.displayName = newDisplayName;
            IsDirty = false;
            OnDocumentChanged?.Invoke();
        }

        public void SetBrush(BrushMode mode)
        {
            if (ActiveBrush == mode) return;
            ActiveBrush = mode;
            OnBrushChanged?.Invoke();
        }

        public void SetActiveColor(KoiColor color)
        {
            var normalized = color.Normalized();
            ActiveColor = normalized;
            if (ActiveBrush == BrushMode.Erase || ActiveBrush == BrushMode.Select)
                ActiveBrush = BrushMode.PaintColor;
            OnBrushChanged?.Invoke();
        }

        public void SetInspectorTab(InspectorTab tab)
        {
            if (ActiveTab == tab) return;
            ActiveTab = tab;
            OnModeChanged?.Invoke();
        }

        public void SetPlaytestMode(bool enabled)
        {
            if (IsPlaytestMode == enabled) return;
            IsPlaytestMode = enabled;
            OnModeChanged?.Invoke();
        }

        public void SelectFish(int laneIndex, int fishIndex)
        {
            SelectedLaneIndex = laneIndex;
            SelectedFishIndex = fishIndex;
            OnSelectionChanged?.Invoke();
        }

        public void SelectTask(int taskIndex)
        {
            SelectedTaskIndex = taskIndex;
            OnSelectionChanged?.Invoke();
        }

        public void NotifyToast(string msg, bool isError = false)
        {
            OnToastMessage?.Invoke(msg, isError);
        }

        private void ClampSelection()
        {
            if (Document == null)
            {
                SelectedLaneIndex = -1;
                SelectedFishIndex = -1;
                SelectedTaskIndex = -1;
                return;
            }

            if (SelectedTaskIndex >= Document.tasks.Count)
                SelectedTaskIndex = Document.tasks.Count - 1;

            if (!Document.IsValidFish(SelectedLaneIndex, SelectedFishIndex))
            {
                SelectedLaneIndex = -1;
                SelectedFishIndex = -1;
            }
        }
    }
}
