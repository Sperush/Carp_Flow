using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Scene-bound 1..4 vertical Lane board pooling instances of fishCardTemplate.
    /// </summary>
    public sealed class LaneBoardView : MonoBehaviour
    {
        [SerializeField] private LaneColumnView[] columns = new LaneColumnView[4];
        [SerializeField] private FishCardView fishCardTemplate;
        [SerializeField] private RectTransform dragLayer;
        [SerializeField] private RectTransform dragGhost;
        [SerializeField] private KoiIconWidget dragGhostKoi;
        [SerializeField] private TMP_Text dragGhostLabel;

        private ToolTheme _theme;
        private LevelEditorState _state;
        private LevelPlaytestSimulator _simulator;
        private bool _initialized;

        private readonly List<FishCardView>[] _lanePools =
        {
            new(), new(), new(), new()
        };

        private bool _isDragging;
        private int _dragFromLane = -1;
        private int _dragFromFish = -1;

        public event Action<int> OnPlaytestTapLane;

        public void Wire(
            LaneColumnView[] cols,
            FishCardView cardTemplate,
            RectTransform dLayer,
            RectTransform dGhost,
            KoiIconWidget dGhostKoi,
            TMP_Text dGhostLabel)
        {
            columns = cols;
            fishCardTemplate = cardTemplate;
            dragLayer = dLayer;
            dragGhost = dGhost;
            dragGhostKoi = dGhostKoi;
            dragGhostLabel = dGhostLabel;
        }

        public void Initialize(ToolTheme theme, LevelEditorState state, LevelPlaytestSimulator simulator)
        {
            _theme = theme;
            _state = state;
            _simulator = simulator;

            if (_initialized) return;
            _initialized = true;

            for (int i = 0; i < columns.Length; i++)
            {
                if (columns[i] == null) continue;
                int laneIdx = i;
                columns[i].CaveBtn.onClick.AddListener(() => CycleCaveCount(laneIdx));
                columns[i].BambooBtn.onClick.AddListener(() => CycleBambooTask(laneIdx));
                columns[i].AddFishBtn.onClick.AddListener(() => AddFishToLane(laneIdx));
                columns[i].PlaytestTapBtn.onClick.AddListener(() => OnPlaytestTapLane?.Invoke(laneIdx));
            }

            if (fishCardTemplate != null)
                fishCardTemplate.gameObject.SetActive(false);
            if (dragGhost != null)
                dragGhost.gameObject.SetActive(false);
        }

        public void Refresh()
        {
            if (_state == null || _state.Document == null) return;
            if (_state.IsPlaytestMode)
                RefreshPlaytest();
            else
                RefreshEditMode();
        }

        private void RefreshEditMode()
        {
            var doc = _state.Document;
            for (int l = 0; l < columns.Length; l++)
            {
                var col = columns[l];
                if (col == null) continue;

                bool active = l < doc.lanes.Count;
                col.gameObject.SetActive(active);
                if (!active) continue;

                var lane = doc.lanes[l];
                col.ColumnBg.color = ToolTheme.SurfacePanel;
                col.TitleText.text = $"Rãnh {l + 1}";
                col.CountText.text = $"{lane.fish.Count} cá";

                col.CaveBtn.gameObject.SetActive(true);
                col.BambooBtn.gameObject.SetActive(true);
                col.AddFishBtn.gameObject.SetActive(true);
                col.PlaytestTapBtn.gameObject.SetActive(false);
                col.LockBanner.SetActive(false);

                col.CaveBtnText.text = $"Hang: {lane.caveCount}";
                ToolTheme.SetButtonColors(col.CaveBtn,
                    lane.caveCount > 0 ? ToolTheme.SurfaceSelected : ToolTheme.SurfaceCard,
                    lane.caveCount > 0 ? ToolTheme.AccentSecondary : ToolTheme.TextSecondary);

                col.BambooBtnText.text = lane.bambooTask >= 0 ? $"Tre: T#{lane.bambooTask + 1}" : "Tre: —";
                ToolTheme.SetButtonColors(col.BambooBtn,
                    lane.bambooTask >= 0 ? ToolTheme.SurfaceSelected : ToolTheme.SurfaceCard,
                    lane.bambooTask >= 0 ? ToolTheme.Success : ToolTheme.TextSecondary);

                int visibleLimit = Mathf.Max(0, lane.fish.Count - lane.caveCount);
                EnsureCardPool(l, col, lane.fish.Count);

                col.CaveDivider.gameObject.SetActive(lane.caveCount > 0 && lane.fish.Count > 0);
                if (lane.caveCount > 0)
                    col.CaveDividerText.text = $"▼ Trong Hang ({lane.caveCount} cá)";

                var pool = _lanePools[l];
                int siblingOrder = 0;
                for (int f = 0; f < pool.Count; f++)
                {
                    var card = pool[f];
                    bool show = f < lane.fish.Count;
                    card.gameObject.SetActive(show);
                    if (!show) continue;

                    if (lane.caveCount > 0 && f == visibleLimit)
                        col.CaveDivider.SetSiblingIndex(siblingOrder++);

                    card.Root.SetSiblingIndex(siblingOrder++);
                    bool inCave = lane.caveCount > 0 && f >= visibleLimit;
                    bool isSelected = _state.SelectedLaneIndex == l && _state.SelectedFishIndex == f;
                    card.Bind(this, _theme, l, f, lane.fish[f], inCave, isSelected, dimmed: false);
                }
            }
        }

        private void RefreshPlaytest()
        {
            if (_simulator == null) return;
            for (int l = 0; l < columns.Length; l++)
            {
                var col = columns[l];
                if (col == null) continue;

                bool active = l < _simulator.Lanes.Count;
                col.gameObject.SetActive(active);
                if (!active) continue;

                var laneFish = _simulator.Lanes[l];
                int caveCount = l < _simulator.CaveCounts.Count ? _simulator.CaveCounts[l] : 0;

                col.TitleText.text = $"Rãnh {l + 1}";
                col.CountText.text = $"{laneFish.Count} cá";
                col.CaveBtn.gameObject.SetActive(false);
                col.BambooBtn.gameObject.SetActive(false);
                col.AddFishBtn.gameObject.SetActive(false);

                bool canTap = _simulator.CanTapLane(l, out string reason);
                col.PlaytestTapBtn.gameObject.SetActive(true);
                col.PlaytestTapBtn.interactable = canTap;
                ToolTheme.SetButtonColors(col.PlaytestTapBtn,
                    canTap ? ToolTheme.AccentPrimary : ToolTheme.SurfaceCard,
                    canTap ? ToolTheme.AccentPrimaryDark : ToolTheme.TextMuted);

                if (col.PlaytestTapBtnText != null)
                    col.PlaytestTapBtnText.text = canTap ? "Thả cá đầu rãnh" : (string.IsNullOrEmpty(reason) ? "Không thể thả" : reason);

                if (!canTap && laneFish.Count > 0)
                {
                    col.LockBanner.SetActive(true);
                    col.LockBannerText.text = reason;
                }
                else
                {
                    col.LockBanner.SetActive(false);
                }

                int visibleLimit = Mathf.Max(0, laneFish.Count - caveCount);
                EnsureCardPool(l, col, laneFish.Count);
                col.CaveDivider.gameObject.SetActive(caveCount > 0 && laneFish.Count > 0);
                if (caveCount > 0)
                    col.CaveDividerText.text = $"▼ Trong Hang ({caveCount} cá)";

                var pool = _lanePools[l];
                int siblingOrder = 0;
                for (int f = 0; f < pool.Count; f++)
                {
                    var card = pool[f];
                    bool show = f < laneFish.Count;
                    card.gameObject.SetActive(show);
                    if (!show) continue;

                    if (caveCount > 0 && f == visibleLimit)
                        col.CaveDivider.SetSiblingIndex(siblingOrder++);

                    card.Root.SetSiblingIndex(siblingOrder++);
                    bool inCave = caveCount > 0 && f >= visibleLimit;
                    card.Bind(this, _theme, l, f, laneFish[f], inCave, isSelected: f == 0 && canTap, dimmed: !canTap);
                }
            }
        }

        private void EnsureCardPool(int laneIdx, LaneColumnView col, int needed)
        {
            if (fishCardTemplate == null) return;
            var pool = _lanePools[laneIdx];
            while (pool.Count < needed)
            {
                var inst = Instantiate(fishCardTemplate, col.ScrollContent);
                inst.name = $"FishCard_{pool.Count}";
                pool.Add(inst);
            }
        }

        internal void HandleFishClick(int laneIdx, int fishIdx, PointerEventData.InputButton button)
        {
            if (_state.IsPlaytestMode)
            {
                if (button == PointerEventData.InputButton.Left)
                    OnPlaytestTapLane?.Invoke(laneIdx);
                return;
            }

            if (button == PointerEventData.InputButton.Right)
            {
                _state.ExecuteCommand("Xóa cá", doc => doc.RemoveFish(laneIdx, fishIdx));
                return;
            }

            if (button != PointerEventData.InputButton.Left) return;

            switch (_state.ActiveBrush)
            {
                case BrushMode.PaintColor:
                    var targetColor = _state.ActiveColor;
                    _state.ExecuteCommand("Sơn màu cá", doc =>
                    {
                        if (doc.IsValidFish(laneIdx, fishIdx))
                            doc.lanes[laneIdx].fish[fishIdx].color = targetColor.Normalized();
                    });
                    break;

                case BrushMode.ToggleCloud:
                    _state.ExecuteCommand("Bật/tắt Mây", doc =>
                    {
                        if (doc.IsValidFish(laneIdx, fishIdx))
                            doc.lanes[laneIdx].fish[fishIdx].cloud = !doc.lanes[laneIdx].fish[fishIdx].cloud;
                    });
                    break;

                case BrushMode.CycleSchool:
                    _state.ExecuteCommand("Đặt Đàn nối đuôi", doc =>
                    {
                        if (!doc.IsValidFish(laneIdx, fishIdx)) return;
                        var f = doc.lanes[laneIdx].fish[fishIdx];
                        int next = f.magneticSchoolCount == 0 ? 3 : (f.magneticSchoolCount == 3 ? 4 : 0);
                        f.magneticSchoolCount = next;
                    });
                    break;

                case BrushMode.Erase:
                    _state.ExecuteCommand("Xóa cá", doc => doc.RemoveFish(laneIdx, fishIdx));
                    break;

                case BrushMode.Select:
                    _state.SelectFish(laneIdx, fishIdx);
                    break;
            }
        }

        internal void BeginFishDrag(int laneIdx, int fishIdx, PointerEventData eventData)
        {
            if (_state.IsPlaytestMode || eventData.button != PointerEventData.InputButton.Left) return;
            if (!_state.Document.IsValidFish(laneIdx, fishIdx)) return;

            _isDragging = true;
            _dragFromLane = laneIdx;
            _dragFromFish = fishIdx;

            var spec = _state.Document.lanes[laneIdx].fish[fishIdx];
            dragGhostKoi.SetColor(spec.color, _theme);
            dragGhostLabel.text = $"{ToolTheme.GetColorShortName(spec.color)} (R{laneIdx + 1} #{fishIdx + 1})";
            dragGhost.gameObject.SetActive(true);
            UpdateFishDrag(eventData);
        }

        internal void UpdateFishDrag(PointerEventData eventData)
        {
            if (!_isDragging || dragLayer == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(dragLayer, eventData.position, eventData.pressEventCamera, out var localPt))
                dragGhost.anchoredPosition = localPt;
        }

        internal void EndFishDrag(PointerEventData eventData)
        {
            if (!_isDragging) return;
            _isDragging = false;
            dragGhost.gameObject.SetActive(false);

            int targetLane = -1;
            int targetIndex = -1;

            for (int l = 0; l < _state.Document.lanes.Count; l++)
            {
                var col = columns[l];
                if (col == null || !RectTransformUtility.RectangleContainsScreenPoint(col.Root, eventData.position, eventData.pressEventCamera))
                    continue;

                targetLane = l;
                int fishCount = _state.Document.lanes[l].fish.Count;
                targetIndex = fishCount;

                var pool = _lanePools[l];
                for (int f = 0; f < fishCount && f < pool.Count; f++)
                {
                    var cardRt = pool[f].Root;
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(cardRt, eventData.position, eventData.pressEventCamera, out var localPt))
                    {
                        if (localPt.y >= -cardRt.rect.height * 0.5f && localPt.y <= cardRt.rect.height * 0.5f)
                        {
                            targetIndex = localPt.y >= 0f ? f : f + 1;
                            break;
                        }
                    }
                }
                break;
            }

            if (targetLane >= 0)
            {
                int fromL = _dragFromLane;
                int fromF = _dragFromFish;
                int toL = targetLane;
                int toF = targetIndex;

                if (fromL != toL || (toF != fromF && toF != fromF + 1))
                    _state.ExecuteCommand("Di chuyển cá", doc => doc.MoveFish(fromL, fromF, toL, toF));
            }

            _dragFromLane = -1;
            _dragFromFish = -1;
        }

        private void CycleCaveCount(int laneIdx)
        {
            if (_state.IsPlaytestMode) return;
            _state.ExecuteCommand("Đổi số cá Hang", doc =>
            {
                if (!doc.IsValidLane(laneIdx)) return;
                var lane = doc.lanes[laneIdx];
                int maxCave = Mathf.Max(0, lane.fish.Count - 1);
                if (maxCave == 0)
                {
                    lane.caveCount = 0;
                    return;
                }
                lane.caveCount = lane.caveCount >= maxCave ? 0 : lane.caveCount + 1;
            });
        }

        private void CycleBambooTask(int laneIdx)
        {
            if (_state.IsPlaytestMode) return;
            _state.ExecuteCommand("Đổi Khóa Tre", doc =>
            {
                if (!doc.IsValidLane(laneIdx)) return;
                var lane = doc.lanes[laneIdx];
                if (doc.tasks.Count == 0)
                {
                    lane.bambooTask = -1;
                    return;
                }
                lane.bambooTask = lane.bambooTask >= doc.tasks.Count - 1 ? -1 : lane.bambooTask + 1;
            });
        }

        private void AddFishToLane(int laneIdx)
        {
            if (_state.IsPlaytestMode) return;
            var color = _state.ActiveColor;
            _state.ExecuteCommand("Thêm cá vào rãnh", doc => doc.AddFish(laneIdx, color));
        }
    }
}
