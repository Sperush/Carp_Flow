using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Scene-bound horizontal Task Queue editor pooling instances of cardTemplate.
    /// </summary>
    public sealed class TaskQueueView : MonoBehaviour
    {
        [SerializeField] private TMP_Text headerTitle;
        [SerializeField] private GameObject selectedActionsGroup;
        [SerializeField] private TMP_Text selectedLabel;
        [SerializeField] private Button moveLeftBtn;
        [SerializeField] private Button moveRightBtn;
        [SerializeField] private Button paintSelectedBtn;
        [SerializeField] private Button deleteSelectedBtn;
        [SerializeField] private RectTransform scrollContent;
        [SerializeField] private TaskCardView cardTemplate;
        [SerializeField] private Button addTaskBtn;

        private ToolTheme _theme;
        private LevelEditorState _state;
        private bool _initialized;
        private readonly List<TaskCardView> _pool = new();

        public void Wire(
            TMP_Text header,
            GameObject selectedActions,
            TMP_Text selLabel,
            Button moveLeft,
            Button moveRight,
            Button paintSel,
            Button deleteSel,
            RectTransform content,
            TaskCardView template,
            Button addBtn)
        {
            headerTitle = header;
            selectedActionsGroup = selectedActions;
            selectedLabel = selLabel;
            moveLeftBtn = moveLeft;
            moveRightBtn = moveRight;
            paintSelectedBtn = paintSel;
            deleteSelectedBtn = deleteSel;
            scrollContent = content;
            cardTemplate = template;
            addTaskBtn = addBtn;
        }

        public void Initialize(ToolTheme theme, LevelEditorState state)
        {
            _theme = theme;
            _state = state;
            if (_initialized) return;
            _initialized = true;

            moveLeftBtn.onClick.AddListener(() => MoveSelected(-1));
            moveRightBtn.onClick.AddListener(() => MoveSelected(1));
            paintSelectedBtn.onClick.AddListener(PaintSelectedWithBrush);
            deleteSelectedBtn.onClick.AddListener(DeleteSelected);
            addTaskBtn.onClick.AddListener(AddTaskWithBrush);

            if (cardTemplate != null)
                cardTemplate.gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (_state == null || _state.Document == null || cardTemplate == null) return;
            var doc = _state.Document;
            var val = _state.Validation;
            bool editable = !_state.IsPlaytestMode;

            headerTitle.text = $"Hàng Nhiệm Vụ ({doc.tasks.Count})  •  Đang mở: {doc.slotCount} ô đầu";

            var bambooTargets = new Dictionary<int, string>();
            for (int l = 0; l < doc.lanes.Count; l++)
            {
                int bt = doc.lanes[l].bambooTask;
                if (bt >= 0)
                    bambooTargets[bt] = bambooTargets.TryGetValue(bt, out var ex) ? $"{ex},R{l + 1}" : $"Tre R{l + 1}";
            }

            while (_pool.Count < doc.tasks.Count)
            {
                var inst = Instantiate(cardTemplate, scrollContent);
                inst.name = $"TaskCard_{_pool.Count}";
                inst.InitListeners(OnCardClicked, ChangeTaskCount);
                _pool.Add(inst);
            }

            for (int i = 0; i < _pool.Count; i++)
            {
                bool active = i < doc.tasks.Count;
                _pool[i].gameObject.SetActive(active);
                if (!active) continue;

                _pool[i].Root.SetSiblingIndex(i);
                var task = doc.tasks[i];
                bool isActiveSlot = i < doc.slotCount;
                bool isSelected = i == _state.SelectedTaskIndex && editable;
                bambooTargets.TryGetValue(i, out string bTag);

                int delta = 0;
                if (val != null && val.ColorDelta.TryGetValue(task.color.Normalized(), out int d))
                    delta = d;

                _pool[i].Bind(i, task, _theme, isActiveSlot, isSelected, editable, bTag, delta);
            }

            addTaskBtn.gameObject.SetActive(editable);
            addTaskBtn.transform.SetAsLastSibling();

            bool hasSel = editable && _state.SelectedTaskIndex >= 0 && _state.SelectedTaskIndex < doc.tasks.Count;
            selectedActionsGroup.SetActive(hasSel);
            if (hasSel)
            {
                selectedLabel.text = $"Task #{_state.SelectedTaskIndex + 1}:";
                moveLeftBtn.interactable = _state.SelectedTaskIndex > 0;
                moveRightBtn.interactable = _state.SelectedTaskIndex < doc.tasks.Count - 1;
                deleteSelectedBtn.interactable = doc.tasks.Count > 1;
            }
        }

        private void OnCardClicked(int index)
        {
            if (_state.IsPlaytestMode) return;
            if (index < 0 || index >= _state.Document.tasks.Count) return;

            if (_state.ActiveBrush == BrushMode.PaintColor && _state.SelectedTaskIndex == index)
            {
                PaintTask(index);
                return;
            }

            _state.SelectTask(index);
        }

        private void ChangeTaskCount(int index, int delta)
        {
            if (_state.IsPlaytestMode) return;
            _state.ExecuteCommand("Sửa số lượng Task", doc =>
            {
                if (index < 0 || index >= doc.tasks.Count) return;
                doc.tasks[index].count = Mathf.Clamp(doc.tasks[index].count + delta, 1, 20);
            });
            _state.SelectTask(index);
        }

        private void PaintTask(int index)
        {
            var color = _state.ActiveColor;
            _state.ExecuteCommand("Đổi màu Task", doc =>
            {
                if (index >= 0 && index < doc.tasks.Count)
                    doc.tasks[index].color = color.Normalized();
            });
        }

        private void PaintSelectedWithBrush()
        {
            if (_state.SelectedTaskIndex < 0) return;
            PaintTask(_state.SelectedTaskIndex);
        }

        private void MoveSelected(int dir)
        {
            int from = _state.SelectedTaskIndex;
            int to = from + dir;
            if (from < 0 || to < 0 || to >= _state.Document.tasks.Count) return;
            _state.ExecuteCommand("Di chuyển Task", doc => doc.MoveTask(from, to));
            _state.SelectTask(to);
        }

        private void DeleteSelected()
        {
            int idx = _state.SelectedTaskIndex;
            if (idx < 0 || _state.Document.tasks.Count <= 1) return;
            _state.ExecuteCommand("Xóa Task", doc => doc.RemoveTask(idx));
        }

        private void AddTaskWithBrush()
        {
            if (_state.IsPlaytestMode) return;
            var color = _state.ActiveColor;
            _state.ExecuteCommand("Thêm Task", doc => doc.AddTask(color, 3));
            _state.SelectTask(_state.Document.tasks.Count - 1);
        }
    }
}
