using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CarpFlow.LevelTool
{
    /// <summary>
    /// Root MonoBehaviour orchestrating the pre-built Level Tool Scene, responsive layout,
    /// keyboard shortcuts, auto-playtest stepping, and File/Database operations.
    /// Zero UI hierarchy objects are constructed at runtime.
    /// </summary>
    public sealed class LevelToolApp : MonoBehaviour
    {
        [Header("Core Data Assets")]
        [SerializeField] private KoiPalette koiPalette;
        [SerializeField] private LevelDatabase levelDatabase;

        [Header("Scene UI Views (Wired in Scene)")]
        [SerializeField] private RectTransform centerColumn;
        [SerializeField] private TopToolbarView toolbar;
        [SerializeField] private TaskQueueView taskQueue;
        [SerializeField] private PlaytestOverlayView playtestOverlay;
        [SerializeField] private LaneBoardView laneBoard;
        [SerializeField] private InspectorPanelView inspector;
        [SerializeField] private Button drawerScrim;
        [SerializeField] private ModalAndToastView modals;

        private ToolTheme _theme;
        private KoiMaterialCache _matCache;
        private LevelEditorState _state;
        private LevelPlaytestSimulator _simulator;

        private List<LevelEntryInfo> _dbEntries = new();
        private int _currentDbIndex = -1;
        private bool _isPortraitLayout;
        private bool _portraitDrawerOpen;
        private int _lastScreenW = -1;
        private int _lastScreenH = -1;
        private int _overrideW;
        private int _overrideH;
        private bool _eventsBound;

        private bool _isAutoPlaying;
        private readonly Queue<int> _autoPlayMoves = new();
        private float _autoPlayTimer;

        [Header("Shared Theme References")]
        [SerializeField] private Material koiUiMaterial;

        public LevelEditorState State => _state;
        public LevelPlaytestSimulator Simulator => _simulator;
        public InspectorPanelView Inspector => inspector;
        public ModalAndToastView Modals => modals;

        public void ConfigureAssets(KoiPalette palette, LevelDatabase database, Material koiMat)
        {
            koiPalette = palette;
            levelDatabase = database;
            koiUiMaterial = koiMat;
        }

        public void WireSceneViews(
            RectTransform centerCol,
            TopToolbarView topBar,
            TaskQueueView tQueue,
            PlaytestOverlayView ptOverlay,
            LaneBoardView lBoard,
            InspectorPanelView insp,
            Button scrim,
            ModalAndToastView modalView)
        {
            centerColumn = centerCol;
            toolbar = topBar;
            taskQueue = tQueue;
            playtestOverlay = ptOverlay;
            laneBoard = lBoard;
            inspector = insp;
            drawerScrim = scrim;
            modals = modalView;
        }

        private void Awake()
        {
            InitializeIfNeeded();
        }

        public void InitializeIfNeeded()
        {
            if (_state != null) return;

            _matCache = new KoiMaterialCache(koiUiMaterial, koiPalette);
            _theme = new ToolTheme
            {
                KoiUiMaterial = koiUiMaterial,
                Palette = koiPalette,
                MaterialCache = _matCache
            };

            _state = new LevelEditorState();
            _simulator = new LevelPlaytestSimulator();

            toolbar.Initialize(_state);
            taskQueue.Initialize(_theme, _state);
            playtestOverlay.Initialize(_theme, _simulator);
            laneBoard.Initialize(_theme, _state, _simulator);
            inspector.Initialize(_theme, _state);
            modals.Initialize();

            if (drawerScrim != null)
            {
                drawerScrim.onClick.RemoveAllListeners();
                drawerScrim.onClick.AddListener(() => SetPortraitDrawerOpen(false));
                drawerScrim.gameObject.SetActive(false);
            }

            BindEvents();

            _dbEntries = LevelFileIO.GetDatabaseEntries(levelDatabase);
            if (_dbEntries.Count > 0)
                LoadDatabaseEntry(0);
            else
                _state.LoadDocument(LevelDocument.CreateDefault(1), markDirty: false);

            CheckResponsiveLayout(force: true);
            RefreshAllViews();
        }

        private void OnDestroy()
        {
            _matCache?.Dispose();
        }

        private void Update()
        {
            if (_state == null) InitializeIfNeeded();
            if (_state == null) return;
            CheckResponsiveLayout(force: false);
            HandleHotkeys();
            UpdateAutoPlay();
        }

        private void BindEvents()
        {
            if (_eventsBound) return;
            _eventsBound = true;

            _state.OnDocumentChanged += RefreshAllViews;
            _state.OnSelectionChanged += RefreshAllViews;
            _state.OnBrushChanged += RefreshAllViews;
            _state.OnModeChanged += HandleModeChanged;
            _state.OnToastMessage += (msg, err) => modals.ShowToast(msg, err);

            _simulator.OnStateChanged += HandleSimulatorChanged;

            toolbar.OnPrevLevel += () => StepDatabaseLevel(-1);
            toolbar.OnNextLevel += () => StepDatabaseLevel(+1);
            toolbar.OnOpenLevelPicker += OpenLevelPicker;
            toolbar.OnNewLevel += CreateNewLevel;
            toolbar.OnQuickFix += () =>
            {
                _state.ExecuteCommand("Cân bằng Task", LevelValidator.AutoSyncTasksFromLanes);
                modals.ShowToast("Đã cân bằng Task khớp với cá trên rãnh");
            };
            toolbar.OnImport += ImportLevel;
            toolbar.OnExport += ExportLevelAsset;
            toolbar.OnOpenLevelCode += OpenLevelCodeModal;
            toolbar.OnSave += SaveLevel;
            toolbar.OnTogglePlaytest += TogglePlaytest;
            toolbar.OnToggleInspectorDrawer += TogglePortraitDrawer;

            laneBoard.OnPlaytestTapLane += HandlePlaytestTapLane;
            playtestOverlay.OnHintStep += HandleHintStep;
            playtestOverlay.OnToggleAutoPlay += ToggleAutoPlaytest;
            inspector.OnAutoPlaySolutionRequested += StartPlaytestWithSolverSolution;
        }

        public void SetViewportOverride(int width, int height)
        {
            _overrideW = width;
            _overrideH = height;
            CheckResponsiveLayout(force: true);
        }

        public void SetPortraitDrawerOpen(bool open)
        {
            if (!_isPortraitLayout) return;
            _portraitDrawerOpen = open;
            if (drawerScrim != null)
            {
                drawerScrim.gameObject.SetActive(open);
                if (open) drawerScrim.transform.SetAsLastSibling();
            }
            inspector.gameObject.SetActive(_portraitDrawerOpen);
            if (_portraitDrawerOpen)
                inspector.transform.SetAsLastSibling();
        }

        public void OpenLevelPicker()
        {
            _dbEntries = LevelFileIO.GetDatabaseEntries(levelDatabase);
            modals.ShowLevelPicker(_dbEntries, _state.Document.levelNumber, entry =>
            {
                ConfirmDiscardIfDirty(() => LoadDatabaseEntry(entry.Index));
            });
        }

        public void CheckResponsiveLayout(bool force)
        {
            int w = _overrideW > 0 ? _overrideW : Screen.width;
            int h = _overrideH > 0 ? _overrideH : Screen.height;
            if (!force && w == _lastScreenW && h == _lastScreenH) return;
            _lastScreenW = w;
            _lastScreenH = h;

            bool portrait = w < 1260 || h > w;
            if (!force && portrait == _isPortraitLayout) return;

            _isPortraitLayout = portrait;
            toolbar.SetResponsiveMode(portrait);

            var inspRt = (RectTransform)inspector.transform;
            if (!portrait)
            {
                _portraitDrawerOpen = false;
                if (drawerScrim != null) drawerScrim.gameObject.SetActive(false);
                centerColumn.anchorMin = Vector2.zero;
                centerColumn.anchorMax = Vector2.one;
                centerColumn.offsetMin = Vector2.zero;
                centerColumn.offsetMax = new Vector2(-368f, 0f);

                inspRt.gameObject.SetActive(true);
                inspRt.anchorMin = new Vector2(1f, 0f);
                inspRt.anchorMax = new Vector2(1f, 1f);
                inspRt.pivot = new Vector2(1f, 0.5f);
                inspRt.offsetMin = new Vector2(-356f, 0f);
                inspRt.offsetMax = Vector2.zero;
            }
            else
            {
                centerColumn.anchorMin = Vector2.zero;
                centerColumn.anchorMax = Vector2.one;
                centerColumn.offsetMin = Vector2.zero;
                centerColumn.offsetMax = Vector2.zero;

                inspRt.anchorMin = new Vector2(1f, 0f);
                inspRt.anchorMax = new Vector2(1f, 1f);
                inspRt.pivot = new Vector2(1f, 0.5f);
                inspRt.offsetMin = new Vector2(-360f, 0f);
                inspRt.offsetMax = Vector2.zero;
                SetPortraitDrawerOpen(_portraitDrawerOpen);
            }
        }

        private void TogglePortraitDrawer()
        {
            if (!_isPortraitLayout) return;
            SetPortraitDrawerOpen(!_portraitDrawerOpen);
        }

        private void HandleModeChanged()
        {
            _isAutoPlaying = false;
            _autoPlayMoves.Clear();

            if (_state.IsPlaytestMode)
            {
                _simulator.Initialize(_state.Document);
                taskQueue.gameObject.SetActive(false);
                playtestOverlay.gameObject.SetActive(true);
            }
            else
            {
                playtestOverlay.gameObject.SetActive(false);
                taskQueue.gameObject.SetActive(true);
            }
            RefreshAllViews();
        }

        private void HandleSimulatorChanged()
        {
            if (_state.IsPlaytestMode)
            {
                playtestOverlay.Refresh(_isAutoPlaying);
                laneBoard.Refresh();
            }
        }

        private void RefreshAllViews()
        {
            toolbar.Refresh();
            taskQueue.Refresh();
            laneBoard.Refresh();
            inspector.Refresh();
            if (_state.IsPlaytestMode)
                playtestOverlay.Refresh(_isAutoPlaying);
        }

        private void StepDatabaseLevel(int delta)
        {
            if (_dbEntries.Count == 0) return;
            int targetIdx = _currentDbIndex < 0 ? 0 : Mathf.Clamp(_currentDbIndex + delta, 0, _dbEntries.Count - 1);
            if (targetIdx == _currentDbIndex && _currentDbIndex >= 0) return;

            ConfirmDiscardIfDirty(() => LoadDatabaseEntry(targetIdx));
        }

        public void LoadDatabaseEntry(int entryIndex)
        {
            if (entryIndex < 0 || entryIndex >= _dbEntries.Count) return;
            var entry = _dbEntries[entryIndex];
            _currentDbIndex = entryIndex;
            var doc = LevelDocument.FromLevelDefinition(entry.AssetRef, entry.AssetPath);
            _state.LoadDocument(doc, markDirty: false);
            modals.ShowToast($"Đã mở {doc.displayName}");
        }

        private void CreateNewLevel()
        {
            ConfirmDiscardIfDirty(() =>
            {
                _currentDbIndex = -1;
                int nextNum = _dbEntries.Count + 1;
                _state.LoadDocument(LevelDocument.CreateDefault(nextNum), markDirty: true);
                modals.ShowToast($"Đã tạo bản nháp Level_{nextNum:000}");
            });
        }

        private void ImportLevel()
        {
            ConfirmDiscardIfDirty(() =>
            {
                var doc = LevelFileIO.ImportWithDialog(out string msg);
                if (doc != null)
                {
                    _currentDbIndex = -1;
                    _state.LoadDocument(doc, markDirty: true);
                    modals.ShowToast(msg);
                }
                else if (!string.IsNullOrEmpty(msg))
                {
                    modals.ShowToast(msg, isError: true);
                }
            });
        }

        private void ExportLevelAsset()
        {
            if (LevelFileIO.ExportAssetWithDialog(_state.Document, out _, out string msg))
                modals.ShowToast(msg);
            else if (!string.IsNullOrEmpty(msg))
                modals.ShowToast(msg, isError: true);
        }

        public void OpenLevelCodeModal()
        {
            if (_state == null || _state.Document == null || modals == null) return;
            string code = _state.Document.ExportLevelCode();
            string status = _state.Validation != null && _state.Validation.IsValid
                ? $"Hợp lệ • {code.Length} ký tự (CF1 Full Snapshot + CRC16)"
                : $"Cảnh báo màu • {code.Length} ký tự (CF1 Full Snapshot + CRC16)";

            modals.ShowLevelCode(
                code,
                status,
                text =>
                {
                    GUIUtility.systemCopyBuffer = (text ?? string.Empty).Trim();
                    modals.ShowToast("Đã sao chép mã CF1 vào clipboard");
                },
                text =>
                {
                    if (!LevelDocument.TryImportLevelCode(text, out var imported, out string err))
                    {
                        modals.ShowToast($"Mã CF1 lỗi: {err}", isError: true);
                        return;
                    }
                    modals.CloseModals();
                    ConfirmDiscardIfDirty(() =>
                    {
                        _currentDbIndex = -1;
                        _state.LoadDocument(imported, markDirty: true);
                        modals.ShowToast($"Đã nhập Level {imported.levelNumber} từ mã CF1 ({imported.TotalFish} cá)");
                    });
                });
        }

        private void SaveLevel()
        {
            var doc = _state.Document;
            if (!LevelAssetBridge.IsEditorBridgeAvailable)
            {
                ExportLevelAsset();
                return;
            }

            if (_currentDbIndex >= 0 && _currentDbIndex < _dbEntries.Count && _dbEntries[_currentDbIndex].AssetRef != null)
            {
                var target = _dbEntries[_currentDbIndex].AssetRef;
                if (LevelAssetBridge.SaveToExistingAssetFunc(target, doc))
                {
                    _state.MarkSaved(_dbEntries[_currentDbIndex].AssetPath, target.name);
                    _dbEntries = LevelFileIO.GetDatabaseEntries(levelDatabase);
                    modals.ShowToast($"Đã lưu vào {target.name}.asset");
                    return;
                }
            }

            if (LevelAssetBridge.CreateNewAssetFunc != null)
            {
                string createdPath = LevelAssetBridge.CreateNewAssetFunc(doc, levelDatabase);
                if (!string.IsNullOrEmpty(createdPath))
                {
                    _dbEntries = LevelFileIO.GetDatabaseEntries(levelDatabase);
                    _currentDbIndex = _dbEntries.FindIndex(e => e.AssetPath == createdPath);
                    _state.MarkSaved(createdPath, System.IO.Path.GetFileNameWithoutExtension(createdPath));
                    modals.ShowToast($"Đã tạo mới {System.IO.Path.GetFileName(createdPath)}");
                    return;
                }
            }

            ExportLevelAsset();
        }

        private void TogglePlaytest()
        {
            if (!_state.IsPlaytestMode && _state.Validation != null && !_state.Validation.IsValid)
            {
                modals.ShowToast("Cân bằng màu Task và Cá trước khi chơi thử!", isError: true);
                return;
            }
            _state.SetPlaytestMode(!_state.IsPlaytestMode);
        }

        private void HandlePlaytestTapLane(int laneIdx)
        {
            if (!_state.IsPlaytestMode) return;
            if (!_simulator.TapLane(laneIdx, out string msg) && !string.IsNullOrEmpty(msg))
                modals.ShowToast(msg, isError: true, duration: 1.6f);
        }

        private void HandleHintStep()
        {
            int lane = _simulator.SuggestNextLane();
            if (lane >= 0)
                _simulator.TapLane(lane, out _);
            else
                modals.ShowToast("Không còn bước đi hợp lệ!", isError: true);
        }

        private void ToggleAutoPlaytest()
        {
            if (_isAutoPlaying)
            {
                _isAutoPlaying = false;
                _autoPlayMoves.Clear();
                playtestOverlay.Refresh(false);
                return;
            }

            if (_simulator.StepCount == 0)
            {
                StartPlaytestWithSolverSolution();
            }
            else
            {
                _isAutoPlaying = true;
                _autoPlayTimer = 0.25f;
                playtestOverlay.Refresh(true);
            }
        }

        private void StartPlaytestWithSolverSolution()
        {
            var sol = _state.LastSolverReport ?? LevelSolver.Solve(_state.Document);
            _state.LastSolverReport = sol;
            if (sol == null || !sol.Solvable)
            {
                modals.ShowToast("Không có lời giải tự động!", isError: true);
                return;
            }

            if (!_state.IsPlaytestMode)
                _state.SetPlaytestMode(true);
            else
                _simulator.Reset();

            _autoPlayMoves.Clear();
            for (int i = 0; i < sol.Steps.Count; i++)
                _autoPlayMoves.Enqueue(sol.Steps[i].LaneIndex);

            _isAutoPlaying = true;
            _autoPlayTimer = 0.3f;
            playtestOverlay.Refresh(true);
        }

        private void UpdateAutoPlay()
        {
            if (!_isAutoPlaying || !_state.IsPlaytestMode) return;
            if (_simulator.Status != PlaytestStatus.Playing)
            {
                _isAutoPlaying = false;
                _autoPlayMoves.Clear();
                playtestOverlay.Refresh(false);
                return;
            }

            _autoPlayTimer -= Time.unscaledDeltaTime;
            if (_autoPlayTimer > 0f) return;
            _autoPlayTimer = 0.35f;

            int nextLane = _autoPlayMoves.Count > 0 ? _autoPlayMoves.Dequeue() : _simulator.SuggestNextLane();
            if (nextLane < 0 || !_simulator.TapLane(nextLane, out _))
            {
                _isAutoPlaying = false;
                _autoPlayMoves.Clear();
                playtestOverlay.Refresh(false);
            }
        }

        private void ConfirmDiscardIfDirty(System.Action proceed)
        {
            if (!_state.IsDirty)
            {
                proceed?.Invoke();
                return;
            }

            modals.ShowConfirm(
                "Thay đổi chưa lưu",
                "Màn hiện tại có chỉnh sửa chưa lưu. Bạn có muốn bỏ qua và chuyển màn khác không?",
                proceed);
        }

        private void HandleHotkeys()
        {
            if (_state == null || modals == null) return;
            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject != null &&
                es.currentSelectedGameObject.GetComponent<TMP_InputField>() != null)
            {
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape) && modals.IsAnyModalOpen)
            {
                modals.CloseModals();
                return;
            }

            if (modals.IsAnyModalOpen) return;

            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ||
                        Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);

            if (ctrl && Input.GetKeyDown(KeyCode.Z))
            {
                if (_state.IsPlaytestMode) _simulator.UndoStep();
                else _state.Undo();
                return;
            }

            if (ctrl && Input.GetKeyDown(KeyCode.Y))
            {
                if (!_state.IsPlaytestMode) _state.Redo();
                return;
            }

            if (ctrl && Input.GetKeyDown(KeyCode.S))
            {
                if (!_state.IsPlaytestMode) SaveLevel();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                TogglePlaytest();
                return;
            }

            if (_state.IsPlaytestMode) return;

            if (Input.GetKeyDown(KeyCode.Q)) _state.SetBrush(BrushMode.PaintColor);
            else if (Input.GetKeyDown(KeyCode.W)) _state.SetBrush(BrushMode.ToggleCloud);
            else if (Input.GetKeyDown(KeyCode.E)) _state.SetBrush(BrushMode.CycleSchool);
            else if (Input.GetKeyDown(KeyCode.R)) _state.SetBrush(BrushMode.Erase);

            for (int k = 0; k < 7; k++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + k))
                    _state.SetActiveColor(KoiColor.Mono(k));
            }
        }
    }
}
