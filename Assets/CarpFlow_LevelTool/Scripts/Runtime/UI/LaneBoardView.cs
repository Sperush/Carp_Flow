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

        private readonly int[] _activeCardCount = new int[4];
        private bool _isDragging;
        private int _dragFromLane = -1;
        private int _dragFromFish = -1;
        private int _dragFromSection = -1;
        private int _dragFromOffset = -1;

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
                if (columns[i].CaveUpBtn != null)
                    columns[i].CaveUpBtn.onClick.AddListener(() => ShiftCavePosition(laneIdx, -1));
                if (columns[i].CaveDownBtn != null)
                    columns[i].CaveDownBtn.onClick.AddListener(() => ShiftCavePosition(laneIdx, +1));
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

                int visibleLimit = lane.VisibleFishCount;
                int frontCount = lane.caveCount > 0 ? lane.ResolvedCaveFrontCount : lane.fish.Count;
                int backCount = Mathf.Max(0, visibleLimit - frontCount);
                var displayItems = doc.GetDisplayOrderItems(l);
                _activeCardCount[l] = displayItems.Count;

                EnsureCardPool(l, col, displayItems.Count);

                bool showCave = lane.caveCount > 0 && lane.fish.Count > 0;
                col.CaveDivider.gameObject.SetActive(showCave);
                if (showCave)
                    col.CaveDividerText.text = $"Hang ({lane.caveCount} cá • sau #{frontCount})";
                if (col.CaveUpBtn != null)
                {
                    col.CaveUpBtn.gameObject.SetActive(showCave);
                    col.CaveUpBtn.interactable = showCave && frontCount > 1;
                }
                if (col.CaveDownBtn != null)
                {
                    col.CaveDownBtn.gameObject.SetActive(showCave);
                    col.CaveDownBtn.interactable = showCave && frontCount < visibleLimit;
                }

                bool showEndDiv = showCave && backCount > 0;
                if (col.CaveEndDivider != null)
                {
                    col.CaveEndDivider.gameObject.SetActive(showEndDiv);
                    if (showEndDiv && col.CaveEndDividerText != null)
                        col.CaveEndDividerText.text = $"Phía sau Hang ({backCount} cá)";
                }

                var pool = _lanePools[l];
                int siblingOrder = 0;
                bool insertedCaveDiv = false;
                bool insertedEndDiv = false;

                for (int d = 0; d < pool.Count; d++)
                {
                    var card = pool[d];
                    bool show = d < displayItems.Count;
                    card.gameObject.SetActive(show);
                    if (!show) continue;

                    if (showCave && !insertedCaveDiv && d == frontCount)
                    {
                        col.CaveDivider.SetSiblingIndex(siblingOrder++);
                        insertedCaveDiv = true;
                    }
                    if (showEndDiv && !insertedEndDiv && d == frontCount + lane.caveCount)
                    {
                        col.CaveEndDivider.SetSiblingIndex(siblingOrder++);
                        insertedEndDiv = true;
                    }

                    card.Root.SetSiblingIndex(siblingOrder++);
                    var item = displayItems[d];
                    int section = item.IsInCave ? 1 : (d < frontCount ? 0 : 2);
                    int sectionOffset = section == 0 ? d : (section == 1 ? d - frontCount : d - frontCount - lane.caveCount);
                    string idxLabel = item.IsInCave ? $"H{item.SectionIndex}" : $"#{item.SectionIndex}";
                    bool highlightHead = !item.IsInCave && item.SectionIndex == 1;
                    bool isSelected = _state.SelectedLaneIndex == l && _state.SelectedFishIndex == item.RawIndex;

                    card.Bind(this, _theme, l, item.RawIndex, idxLabel, highlightHead, section, sectionOffset, lane.fish[item.RawIndex], item.IsInCave, isSelected, dimmed: false);
                }

                if (showCave && !insertedCaveDiv)
                    col.CaveDivider.SetSiblingIndex(siblingOrder++);
                if (showEndDiv && !insertedEndDiv)
                    col.CaveEndDivider.SetSiblingIndex(siblingOrder++);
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
                int caveCount = _simulator.GetCaveCount(l);
                int frontRem = _simulator.GetCaveFrontRemaining(l);
                _activeCardCount[l] = laneFish.Count;

                col.TitleText.text = $"Rãnh {l + 1}";
                col.CountText.text = caveCount > 0 ? $"{laneFish.Count}+{caveCount} cá" : $"{laneFish.Count} cá";
                col.CaveBtn.gameObject.SetActive(false);
                col.BambooBtn.gameObject.SetActive(false);
                col.AddFishBtn.gameObject.SetActive(false);
                if (col.CaveUpBtn != null) col.CaveUpBtn.gameObject.SetActive(false);
                if (col.CaveDownBtn != null) col.CaveDownBtn.gameObject.SetActive(false);
                if (col.CaveEndDivider != null) col.CaveEndDivider.gameObject.SetActive(false);

                bool canTap = _simulator.CanTapLane(l, out string reason);
                col.PlaytestTapBtn.gameObject.SetActive(true);
                col.PlaytestTapBtn.interactable = canTap;
                ToolTheme.SetButtonColors(col.PlaytestTapBtn,
                    canTap ? ToolTheme.AccentPrimary : ToolTheme.SurfaceCard,
                    canTap ? ToolTheme.AccentPrimaryDark : ToolTheme.TextMuted);

                if (col.PlaytestTapBtnText != null)
                    col.PlaytestTapBtnText.text = canTap ? "Thả cá đầu rãnh" : (string.IsNullOrEmpty(reason) ? "Không thể thả" : reason);

                if (!canTap && (laneFish.Count > 0 || caveCount > 0))
                {
                    col.LockBanner.SetActive(true);
                    col.LockBannerText.text = reason;
                }
                else
                {
                    col.LockBanner.SetActive(false);
                }

                EnsureCardPool(l, col, laneFish.Count);
                bool showCave = caveCount > 0;
                int caveSlot = Mathf.Clamp(frontRem, 0, laneFish.Count);
                col.CaveDivider.gameObject.SetActive(showCave);
                if (showCave)
                    col.CaveDividerText.text = $"▼ Hang Ngầm (còn {caveCount} cá)";

                var pool = _lanePools[l];
                int siblingOrder = 0;
                bool insertedDiv = false;
                for (int f = 0; f < pool.Count; f++)
                {
                    var card = pool[f];
                    bool show = f < laneFish.Count;
                    card.gameObject.SetActive(show);
                    if (!show) continue;

                    if (showCave && !insertedDiv && f == caveSlot)
                    {
                        col.CaveDivider.SetSiblingIndex(siblingOrder++);
                        insertedDiv = true;
                    }

                    card.Root.SetSiblingIndex(siblingOrder++);
                    card.Bind(this, _theme, l, f, $"#{f + 1}", f == 0 && canTap, 0, f, laneFish[f], inCave: false, isSelected: f == 0 && canTap, dimmed: !canTap);
                }
                if (showCave && !insertedDiv)
                    col.CaveDivider.SetSiblingIndex(siblingOrder++);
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
            _dragFromSection = 0;
            _dragFromOffset = fishIdx;

            var pool = _lanePools[laneIdx];
            for (int i = 0; i < _activeCardCount[laneIdx] && i < pool.Count; i++)
            {
                if (pool[i].RawFishIndex == fishIdx)
                {
                    _dragFromSection = pool[i].Section;
                    _dragFromOffset = pool[i].SectionOffset;
                    break;
                }
            }

            var spec = _state.Document.lanes[laneIdx].fish[fishIdx];
            dragGhostKoi.SetColor(spec.color, _theme);
            dragGhostLabel.text = $"{ToolTheme.GetColorShortName(spec.color)} (R{laneIdx + 1})";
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
            int targetSection = 0;
            int targetOffset = 0;

            for (int l = 0; l < _state.Document.lanes.Count; l++)
            {
                var col = columns[l];
                if (col == null || !RectTransformUtility.RectangleContainsScreenPoint(col.Root, eventData.position, eventData.pressEventCamera))
                    continue;

                targetLane = l;
                var dstLane = _state.Document.lanes[l];
                bool hasCave = dstLane.caveCount > 0;
                int visibleCount = dstLane.VisibleFishCount;
                int frontCount = hasCave ? dstLane.ResolvedCaveFrontCount : visibleCount;
                int backCount = Mathf.Max(0, visibleCount - frontCount);

                targetSection = hasCave ? 2 : 0;
                targetOffset = hasCave ? backCount : visibleCount;

                if (hasCave && col.CaveDivider != null && col.CaveDivider.gameObject.activeSelf &&
                    RectTransformUtility.RectangleContainsScreenPoint(col.CaveDivider, eventData.position, eventData.pressEventCamera))
                {
                    targetSection = 1;
                    targetOffset = 0;
                    break;
                }

                if (hasCave && col.CaveEndDivider != null && col.CaveEndDivider.gameObject.activeSelf &&
                    RectTransformUtility.RectangleContainsScreenPoint(col.CaveEndDivider, eventData.position, eventData.pressEventCamera))
                {
                    targetSection = 2;
                    targetOffset = 0;
                    break;
                }

                var pool = _lanePools[l];
                for (int d = 0; d < _activeCardCount[l] && d < pool.Count; d++)
                {
                    var card = pool[d];
                    var cardRt = card.Root;
                    if (RectTransformUtility.ScreenPointToLocalPointInRectangle(cardRt, eventData.position, eventData.pressEventCamera, out var localPt))
                    {
                        if (localPt.y >= -cardRt.rect.height * 0.5f && localPt.y <= cardRt.rect.height * 0.5f)
                        {
                            targetSection = card.Section;
                            targetOffset = localPt.y >= 0f ? card.SectionOffset : card.SectionOffset + 1;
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
                bool isNoOp = fromL == targetLane && _dragFromSection == targetSection &&
                    (targetOffset == _dragFromOffset || targetOffset == _dragFromOffset + 1);
                if (!isNoOp)
                    _state.ExecuteCommand("Di chuyển cá", doc => doc.MoveFishByDisplayOrder(fromL, fromF, targetLane, targetSection, targetOffset));
            }

            _dragFromLane = -1;
            _dragFromFish = -1;
            _dragFromSection = -1;
            _dragFromOffset = -1;
        }

        private void ShiftCavePosition(int laneIdx, int delta)
        {
            if (_state.IsPlaytestMode) return;
            _state.ExecuteCommand("Đổi vị trí Hang", doc => doc.ShiftLaneCavePosition(laneIdx, delta));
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
