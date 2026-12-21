using System.Collections.Generic;
using System.Linq;
using CarpFlow.Core;
using CarpFlow.Meta;
using CarpFlow.UI;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CarpFlow.Gameplay
{
    public enum GameState
    {
        Idle,
        Playing,
        Targeting,
        Paused,
        Won,
        Lost,
    }

    public struct GameStateChangedEvent { public GameState state; }

    /// <summary>
    /// Level orchestrator: builds the board from a <see cref="LevelDefinition"/>, routes input, moves fish between
    /// lanes → pond → gate, evaluates win/lose and runs boosters. UI talks to it only through public methods + EventBus.
    /// </summary>
    public class GameController : MonoBehaviour
    {
        private const float JumpToGateTime = 0.48f;
        private const float LoseGrace = 1.2f;
        private const float HintDelay = 4f;

        [SerializeField] private BoardLayout layout;
        [SerializeField] private Pond pond;
        [SerializeField] private TaskBoard taskBoard;
        [SerializeField] private GateView gate;
        [SerializeField] private FishPool pool;
        [SerializeField] private Transform lanesRoot;
        [SerializeField] private SpriteRenderer[] streams;
        [SerializeField] private SpriteRenderer background;
        [SerializeField] private Camera worldCamera;

        private readonly List<Lane> _lanes = new();
        private GameConfig _cfg;
        private IBoosterStrategy _booster;
        private GameState _stateBeforePause;
        private int _toGate;
        private float _loseTimer;
        private float _idleTimer;
        private float _lastTapTime;
        private Vector2 _lastPointerScreenPos;
        private bool _isPointerDown;
        private Lane _heldLane;
        private float _holdTimer;
        private bool _fast;
        private bool _autoFastTriggered;
        private bool _autoFastActive;
        private int _dangerLevel;
        private float _redZoneSeconds;
        private float _levelElapsedSeconds;
        private bool _tutorialTimerPaused;
        private int _lastScreenW;
        private int _lastScreenH;
        private Rect _lastSafeArea;
        private GameObject[] _boardVisualRoots;
        private bool _boardVisualsActive = true;
        private static readonly List<RaycastResult> _uiRaycastResults = new(8);
        private static PointerEventData _pointerEventData;
        private static EventSystem _pointerEventSystem;

        public bool BoardVisualsActive => _boardVisualsActive;

        public float DangerTime => _redZoneSeconds;
        public float LevelElapsedSeconds => _levelElapsedSeconds;
        public bool IsTutorialTimerPaused => _tutorialTimerPaused;

        public GameState State { get; private set; }
        public LevelDefinition Level { get; private set; }
        public BoardContext Ctx { get; private set; }
        public BoardLayout Layout => layout;
        public Pond Pond => pond;
        public TaskBoard Tasks => taskBoard;
        public GateView Gate => gate;
        public FishPool Pool => pool;
        public int InFlightToGate => _toGate;
        public IReadOnlyList<Lane> Lanes => _lanes;
        public ChallengeEventController ChallengeEvents { get; private set; }
        public int BoostersUsed { get; private set; }
        public int ContinuesUsed { get; private set; }
        public int Attempt { get; private set; }
        private int _gemRevivesUsed;
        public bool HasReleasedAnyFishInAttempt { get; private set; }
        private bool _heartDeductedForAttempt;
        public bool IsFast => _fast;
        public Camera WorldCamera => worldCamera;
        
        [Header("Animation Settings - Gate Jump")]
        [Tooltip("Độ phình của đường cong C khi nhảy vào cổng (số càng to cong càng nhiều)")]
        public float jumpCurveBulge = 3.5f;

        [Header("Animation Settings - Pond Jump")]
        [Tooltip("Thời gian cá nhảy từ làn ra hồ (giây)")]
        [Range(0.2f, 1.2f)]
        public float jumpToPondDuration = 0.36f;

        [Tooltip("Độ dài đoạn cá lao thẳng ra trước khi uốn lượn (càng to cá đi thẳng càng xa)")]
        [Range(0.2f, 1.5f)]
        public float pondStraightRatio = 0.7f;

        [Tooltip("Độ dài tiếp tuyến bẻ cua đón vào hồ (càng to vòng cung vào hồ càng rộng và êm)")]
        [Range(0.1f, 1.0f)]
        public float pondCurveTangent = 0.45f;

        [Tooltip("Thời điểm đầu cá bắt đầu quay theo hồ (0.3: bẻ sớm từ 30% hành trình; 0.6: bẻ muộn khi đã gần sát hồ)")]
        [Range(0.1f, 0.8f)]
        public float pondTurnStartTiming = 0.4f;

        [Tooltip("Độ nảy to/nhỏ của cá khi bay lên không trung")]
        [Range(0f, 0.5f)]
        public float pondJumpScale = 0.12f;

        [Header("Input Settings - Hold to Release")]
        [Tooltip("Thời gian nhấn giữ ban đầu trước khi bắt đầu đẩy cá liên tục (giây)")]
        [Range(0.05f, 1.0f)]
        [SerializeField] private float holdReleaseInitialDelay = 0.30f;

        [Tooltip("Khoảng thời gian giữa mỗi lần đẩy cá khi đang nhấn giữ (giây)")]
        [Range(0.05f, 0.6f)]
        [SerializeField] private float holdReleaseInterval = 0.16f;
        
        public BoosterId? ActiveBooster => _booster?.Id;
        public int CurrentStars => EvaluateStars(_levelElapsedSeconds);

        /// <summary>Evaluates 1..3 stars for the active level at <paramref name="elapsedSeconds"/> based on its difficulty.</summary>
        public int EvaluateStars(float elapsedSeconds)
        {
            LevelDifficulty diff = Level != null ? Level.difficulty : LevelDifficulty.Normal;
            var eco = _cfg != null ? _cfg.economy : GameServices.Config?.economy;
            return eco != null
                ? eco.EvaluateStars(diff, elapsedSeconds)
                : EconomyConfig.EvaluateStarsDefault(diff, elapsedSeconds);
        }

        /// <summary>Seed of the current attempt. Every gameplay randomness must use <see cref="Rng"/> so a replay is deterministic.</summary>
        public int Seed { get; private set; }
        public System.Random Rng { get; private set; } = new System.Random();

        private void Awake()
        {
            GameServices.EnsureInit();
            Services.Register(this);
            pond.CheckpointCrossed += OnCheckpoint;
            pond.Changed += () => EventBus<PondChangedEvent>.Raise(new PondChangedEvent { count = pond.Count, capacity = pond.Capacity });
            taskBoard.TaskCompleted += OnTaskCompleted;
            EventBus<PondFishPassedAngleEvent>.Subscribe(OnPondFishPassedAngle);
            EventBus<TutorialStateChangedEvent>.Subscribe(OnTutorialStateChanged);
            EnsureChallengeEvents();
            FitCamera();
        }

        private void EnsureChallengeEvents()
        {
            if (ChallengeEvents == null)
                ChallengeEvents = GetComponent<ChallengeEventController>() ?? gameObject.AddComponent<ChallengeEventController>();
            ChallengeEvents.Init(this);
        }

        private void OnDestroy()
        {
            EventBus<PondFishPassedAngleEvent>.Unsubscribe(OnPondFishPassedAngle);
            EventBus<TutorialStateChangedEvent>.Unsubscribe(OnTutorialStateChanged);
            if (Services.Get<GameController>() == this) Services.Unregister<GameController>();
            Time.timeScale = 1f;
        }

        private void OnTutorialStateChanged(TutorialStateChangedEvent e)
        {
            _tutorialTimerPaused = e.active;
        }

        private void OnPondFishPassedAngle(PondFishPassedAngleEvent e)
        {
            for (int i = 0; i < _lanes.Count; i++)
            {
                _lanes[i]?.NotifyPondFishPassedAngle(e.color, e.currAngle);
            }
        }

        private void Start() => FitCamera();

        public void SetBoardVisualsActive(bool active)
        {
            if (_boardVisualRoots == null)
            {
                var roots = new List<GameObject>(6);
                void AddChild(string childName)
                {
                    var t = transform.Find(childName);
                    if (t != null) roots.Add(t.gameObject);
                }

                AddChild("Background");
                AddChild("Pond (1)");
                AddChild("Lanes");
                AddChild("GateView");
                AddChild("CapacitySlider");
                AddChild("TaskBoard");
                _boardVisualRoots = roots.ToArray();
            }

            if (_boardVisualsActive == active) return;
            _boardVisualsActive = active;

            for (int i = 0; i < _boardVisualRoots.Length; i++)
            {
                if (_boardVisualRoots[i] != null)
                {
                    _boardVisualRoots[i].SetActive(active);
                }
            }

            if (pond != null) pond.VisualsActive = active;
            ChallengeEvents?.SetVisualsActive(active);
        }

        // ------------------------------------------------------------------ level lifecycle
        public int ActiveChallengeStage { get; private set; }

        /// <param name="seed">0 = random (normal play). Pass a recorded seed to replay an attempt.</param>
        public void StartLevel(LevelDefinition def, int seed = 0)
            => StartLevelCore(def, seed, challengeStage: 0);

        private void StartLevelCore(LevelDefinition def, int seed, int challengeStage)
        {
            ActiveChallengeStage = challengeStage;
            SetBoardVisualsActive(true);
            ClearBoard();
            Seed = seed != 0 ? seed : UnityEngine.Random.Range(1, int.MaxValue);
            Rng = new System.Random(Seed);
            _cfg = GameServices.Config;
            Level = def;
            Ctx = new BoardContext
            {
                Controller = this,
                Layout = layout,
                Pool = pool,
                Palette = _cfg.palette,
                Config = _cfg,
                Level = def,
                LaneCount = Mathf.Clamp(def.lanes.Count, 1, 4),
            };

            int bonusCap = Services.Get<FishCollectionService>()?.GetActiveRareFishCapacityBonus() ?? 0;
            pond.Init(layout, def.pondCapacity + bonusCap);
            taskBoard.Setup(def, layout, _cfg.palette);
            gate.Init(_cfg.palette, _cfg.dragonSprite);
            SetupStreams(Ctx.LaneCount);
            FitCamera();

            for (int i = 0; i < def.lanes.Count; i++)
            {
                var go = new GameObject();
                go.transform.SetParent(lanesRoot, false);
                var lane = go.AddComponent<Lane>();
                lane.Build(def.lanes[i], i, Ctx);
                _lanes.Add(lane);
                PlayLaneIntro(lane);
            }

            if (pond != null)
            {
                bool hasPondAngleListeners = false;
                for (int i = 0; i < _lanes.Count; i++)
                {
                    if (_lanes[i].HasPondAngleMechanic)
                    {
                        hasPondAngleListeners = true;
                        break;
                    }
                }
                pond.HasPondAngleListeners = hasPondAngleListeners;
            }

            BoostersUsed = 0;
            ContinuesUsed = 0;
            _gemRevivesUsed = 0;
            HasReleasedAnyFishInAttempt = false;
            _heartDeductedForAttempt = false;
            Attempt++;
            _toGate = 0;
            _loseTimer = 0;
            _idleTimer = 0;
            _redZoneSeconds = 0f;
            _levelElapsedSeconds = 0f;
            _tutorialTimerPaused = false;
            ResetAutoFast();
            SetDangerState(0, 0f);
            SetState(GameState.Playing);
            ApplySpeed();
            ChallengeEvents?.OnLevelStarted(ActiveChallengeStage, def);
            EventBus<LevelStartedEvent>.Raise(new LevelStartedEvent
            {
                level = def.levelNumber,
                isChallenge = ActiveChallengeStage > 0,
                challengeStage = ActiveChallengeStage,
                seasonId = ActiveChallengeStage > 0 ? (Services.Get<ProgressService>()?.CurrentChallengeSeason ?? 0) : 0
            });
        }

        public void Restart()
        {
            if (Level == null) return;
            if (ActiveChallengeStage > 0) StartChallengeStage(ActiveChallengeStage, Level);
            else StartLevel(Level);
        }

        public void ClearBoard()
        {
            CancelBooster();
            ChallengeEvents?.ResetImmediate();
            DOTween.Kill(this);
            foreach (var l in _lanes)
            {
                l.Clear();
                Destroy(l.gameObject);
            }
            _lanes.Clear();
            pond.Clear();
            taskBoard.Clear();
            pool.ReleaseAll();
            _toGate = 0;
            _levelElapsedSeconds = 0f;
            _tutorialTimerPaused = false;
            HasReleasedAnyFishInAttempt = false;
            _heartDeductedForAttempt = false;
            SetDangerState(0, 0f);
            SetState(GameState.Idle);
            ResetAutoFast();
            Time.timeScale = 1f;
        }

        private void ResetAutoFast()
        {
            _autoFastTriggered = false;
            if (!_autoFastActive) return;
            _autoFastActive = false;
            SetFast(false);
        }

        private void SetupStreams(int laneCount)
        {
            for (int i = 0; i < streams.Length; i++)
            {
                bool on = i < laneCount;
                streams[i].gameObject.SetActive(on);
                if (!on) continue;
                var p = streams[i].transform.position;
                streams[i].transform.position = new Vector3(layout.LaneX(i, laneCount), p.y, p.z);
            }
        }

        private void PlayLaneIntro(Lane lane)
        {
            for (int i = 0; i < lane.Queue.Count; i++)
            {
                var f = lane.Queue[i];
                var target = lane.QueuePos(i);
                f.transform.position = target + new Vector3(0, -4f, 0);
                f.transform.DOMove(target, 0.5f).SetEase(Ease.OutBack).SetDelay(0.15f + i * 0.05f + lane.Index * 0.08f);
            }
        }

        private void SetState(GameState s)
        {
            if (State == s) return;
            State = s;
            if (s != GameState.Playing)
            {
                _heldLane = null;
                _holdTimer = 0f;
            }
            EventBus<GameStateChangedEvent>.Raise(new GameStateChangedEvent { state = s });
        }

        // ------------------------------------------------------------------ speed / pause
        public void ToggleSpeed()
        {
            _autoFastActive = false;
            SetFast(!_fast);
        }

        /// <summary>Sets x2 speed on/off (player button, or the replay tool restoring the recorded speed).</summary>
        public void SetFast(bool fast)
        {
            if (_fast == fast) return;
            _fast = fast;
            ApplySpeed();
            EventBus<GameSpeedChangedEvent>.Raise(new GameSpeedChangedEvent { fast = fast });
        }

        private void ApplySpeed() => Time.timeScale = State is GameState.Playing or GameState.Targeting ? (_fast ? 2f : 1f) : (State == GameState.Paused ? 0f : 1f);

        public void SetPaused(bool paused)
        {
            if (paused)
            {
                if (State is not (GameState.Playing or GameState.Targeting)) return;
                _stateBeforePause = State;
                SetState(GameState.Paused);
            }
            else
            {
                if (State != GameState.Paused) return;
                SetState(_stateBeforePause);
            }
            ApplySpeed();
        }

        // ------------------------------------------------------------------ update / input
        private void Update()
        {
            if (Screen.width != _lastScreenW || Screen.height != _lastScreenH || Screen.safeArea != _lastSafeArea)
            {
                FitCamera();
            }

            if (State is not (GameState.Playing or GameState.Targeting)) return;

            if (State == GameState.Targeting)
            {
                if (_booster != null)
                {
                    if (!_booster.HasValidTargets())
                    {
                        bool applied = _booster.Committed;
                        FinishBooster(applied);
                        if (!applied)
                            Toast.Show("Không còn mục tiêu để chọn!");
                        return;
                    }
                    _booster.UpdateTargeting();
                }
            }

            HandleInput();
            if (State == GameState.Playing)
            {
                if (!_tutorialTimerPaused)
                    _levelElapsedSeconds += Time.deltaTime;
                UpdateDynamicPondSpeed();
                ChallengeEvents?.Tick(Time.deltaTime);
                CheckEnd();
                if (!_tutorialTimerPaused)
                    UpdateHint();
            }
        }

        private void UpdateDynamicPondSpeed()
        {
            if (pond == null || taskBoard == null) return;

            int remainingFish = pond.Count;
            for (int i = 0; i < _lanes.Count; i++)
                remainingFish += _lanes[i].TotalCount;

            if (!_autoFastTriggered && remainingFish > 0 && remainingFish <= pond.Capacity)
            {
                _autoFastTriggered = true;
                if (!_fast)
                {
                    _autoFastActive = true;
                    SetFast(true);
                }
            }

            if (_fast || pond.Fish.Count == 0)
            {
                pond.SpeedMultiplier = 1f;
                return;
            }

            bool allLanesEmpty = true;
            bool anyLaneHeadMatches = false;
            for (int i = 0; i < _lanes.Count; i++)
            {
                var l = _lanes[i];
                if (!l.IsEmpty) allLanesEmpty = false;
                if (!anyLaneHeadMatches && l.CanRelease && l.Head != null && !l.Head.Hidden &&
                    taskBoard.FindMatch(l.Head.Color, l.Head.IsRainbow) != null)
                {
                    anyLaneHeadMatches = true;
                }
            }

            bool pondHasMatch = false;
            var pondFish = pond.Fish;
            for (int i = 0; i < pondFish.Count; i++)
            {
                if (taskBoard.AnyMatch(pondFish[i]))
                {
                    pondHasMatch = true;
                    break;
                }
            }

            bool allActiveSlotsCovered = true;
            for (int i = 0; i < taskBoard.SlotCount; i++)
            {
                var s = taskBoard.Slots[i];
                if (s != null && s.IsActive && s.UnclaimedAvailable > 0)
                {
                    allActiveSlotsCovered = false;
                    break;
                }
            }

            bool playerStoppedTapping = (Time.unscaledTime - _lastTapTime) >= 0.6f;
            bool fastForward = allLanesEmpty || (pondHasMatch && (allActiveSlotsCovered || (!anyLaneHeadMatches && playerStoppedTapping)));
            pond.SpeedMultiplier = fastForward ? 1.8f : 1f;
        }

        private void HandleInput()
        {
            if (State != GameState.Playing && _heldLane != null)
            {
                _heldLane = null;
                _holdTimer = 0f;
            }

            if (Input.GetMouseButton(0) && !Input.GetMouseButtonDown(0) && State == GameState.Playing)
            {
                Vector2 currScreen = Input.mousePosition;
                if (_isPointerDown)
                {
                    Vector2 delta = currScreen - _lastPointerScreenPos;
                    if (delta.sqrMagnitude > 0.05f && pond != null)
                    {
                        pond.NotifyPointerSwipe(currScreen, delta);
                        _lastPointerScreenPos = currScreen;
                    }
                }
                else
                {
                    _lastPointerScreenPos = currScreen;
                    _isPointerDown = true;
                }

                UpdateHeldLane(currScreen);
            }
            else if (!Input.GetMouseButton(0) && (_isPointerDown || _heldLane != null))
            {
                _isPointerDown = false;
                _heldLane = null;
                _holdTimer = 0f;
                pond?.ResetPointerSwipe();
            }

            if (!Input.GetMouseButtonDown(0)) return;
            Vector2 world = worldCamera.ScreenToWorldPoint(Input.mousePosition);
            _idleTimer = 0;
            _lastTapTime = Time.unscaledTime;
            _lastPointerScreenPos = Input.mousePosition;
            _isPointerDown = true;
            _heldLane = null;
            _holdTimer = 0f;

            if (State == GameState.Targeting)
            {
                if (IsPointerOverBlockingTargetingUI()) return;
                TapBoosterTarget(world);
                return;
            }

            if (IsPointerOverUI()) return;

            Lane best = null;
            float bestDist = float.MaxValue;
            foreach (var lane in _lanes)
            {
                if (!lane.Contains(world)) continue;
                float d = Mathf.Abs(world.x - lane.HitRect.center.x);
                if (d < bestDist) { bestDist = d; best = lane; }
            }
            if (best != null)
            {
                if (ChallengeEvents != null && ChallengeEvents.TryHandleTap(world, best))
                    return;

                TryRelease(best);
                if (!best.IsEmpty && !best.HoldHeadForTutorial)
                {
                    _heldLane = best;
                    _holdTimer = Mathf.Max(holdReleaseInitialDelay, 0.28f);
                }
            }
            else if (ChallengeEvents != null && ChallengeEvents.TryHandleTap(world, null))
            {
                return;
            }
            else if (pond != null)
            {
                pond.NotifyPointerSwipe(Input.mousePosition, Vector2.zero);
            }
        }

        private void UpdateHeldLane(Vector2 currScreen)
        {
            if (_heldLane == null) return;
            if (IsPointerOverUI() || _heldLane.IsEmpty)
            {
                _heldLane = null;
                return;
            }

            Vector2 world = worldCamera.ScreenToWorldPoint(currScreen);
            if (!_heldLane.Contains(world))
            {
                _heldLane = null;
                return;
            }

            _holdTimer -= Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (_holdTimer > 0f) return;

            if (!_heldLane.CanRelease || (pond != null && pond.IsFull) || (ChallengeEvents != null && ChallengeEvents.IsPondFrozen))
            {
                _holdTimer = 0f;
                return;
            }

            _idleTimer = 0f;
            _lastTapTime = Time.unscaledTime;
            _holdTimer = holdReleaseInterval;
            TryRelease(_heldLane);
        }

        /// <summary>Same as a player tapping the board while a booster is targeting (used by input and by the replay tool).</summary>
        public bool TapBoosterTarget(Vector2 world)
        {
            if (State != GameState.Targeting || _booster == null) return false;
            if (!_booster.HandleTap(world)) return false;
            EventBus<BoosterTargetEvent>.Raise(new BoosterTargetEvent { id = _booster.Id, target = _booster.LastTarget });
            if (_booster.IsComplete)
                FinishBooster(true);
            return true;
        }

        private static bool IsPointerOverUI()
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (Input.touchCount > 0) return es.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
            return es.IsPointerOverGameObject();
        }

        private static bool IsPointerOverBlockingTargetingUI()
        {
            var es = EventSystem.current;
            if (es == null) return false;

            if (_pointerEventData == null || _pointerEventSystem != es)
            {
                _pointerEventSystem = es;
                _pointerEventData = new PointerEventData(es);
            }

            _pointerEventData.position = Input.touchCount > 0
                ? Input.GetTouch(0).position
                : (Vector2)Input.mousePosition;

            _uiRaycastResults.Clear();
            es.RaycastAll(_pointerEventData, _uiRaycastResults);
            if (_uiRaycastResults.Count == 0) return false;

            var topGo = _uiRaycastResults[0].gameObject;
            if (topGo == null) return false;

            var overlay = Services.Get<UIRouter>()?.Get<GameHUD>()?.BoosterOverlay;
            if (overlay != null && topGo.transform.IsChildOf(overlay.transform))
            {
                var selectable = topGo.GetComponentInParent<UnityEngine.UI.Selectable>();
                bool isInteractiveOverlayChild = selectable != null && selectable.transform.IsChildOf(overlay.transform);
                return isInteractiveOverlayChild;
            }

            return true;
        }

        public void TryRelease(Lane lane)
        {
            if (lane.IsEmpty)
            {
                RaiseTap(lane, LaneTapResult.NotReady);
                return;
            }
            if (ChallengeEvents != null && ChallengeEvents.IsPondFrozen)
            {
                RaiseTap(lane, LaneTapResult.Locked);
                lane.Shake();
                ChallengeEvents.NotifyFrozenLaneTap();
                return;
            }
            if (lane.IsLocked)
            {
                RaiseTap(lane, LaneTapResult.Locked);
                lane.Shake();
                return;
            }

            if (pond.IsFull)
            {
                RaiseTap(lane, LaneTapResult.PondFull);
                lane.Shake();
                EventBus<PondFullWarningEvent>.Raise(default);
                return;
            }

            if (lane.HoldHeadForTutorial)
            {
                _heldLane = null;
                return;
            }
            if (!lane.CanRelease)
            {
                RaiseTap(lane, LaneTapResult.NotReady);
                return;
            }
            RaiseTap(lane, LaneTapResult.Released);
            var fish = lane.PopHead();
            JumpToPond(fish, lane.Index, isChainFollower: false);
        }

        public void ReleaseChainFishToPond(Fish fish, int laneIndex)
        {
            if (fish == null) return;
            JumpToPond(fish, laneIndex, isChainFollower: true);
        }

        private static void RaiseTap(Lane lane, LaneTapResult result) =>
            EventBus<LaneTappedEvent>.Raise(new LaneTappedEvent { lane = lane.Index, result = result });

        private static Vector3 CubicBezier(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float u = 1f - t;
            float tt = t * t;
            float uu = u * u;
            return (uu * u) * p0 + (3f * uu * t) * p1 + (3f * u * tt) * p2 + (tt * t) * p3;
        }

        private void JumpToPond(Fish fish, int laneIndex, bool isChainFollower = false)
        {
            float entry = layout.EntryAngle(laneIndex, Ctx.LaneCount);
            float landing = pond.Reserve(entry, jumpToPondDuration);
            fish.State = FishState.ToPond;
            fish.SetSorting(SortOrder.FlyingFish);
            fish.TriggerJump(jumpToPondDuration);
            var target = layout.RingPoint(landing);
            var t = fish.transform;
            t.DOKill();

            Vector3 p0 = t.position;
            // P1: Điểm điều khiển đầu - đi thẳng ra hồ theo hướng lane (+Y)
            float dy = Mathf.Max(0.6f, target.y - p0.y);
            Vector3 p1 = p0 + Vector3.up * (dy * pondStraightRatio);

            // Vector và góc di chuyển của hồ tại điểm đến (landing) theo đúng chiều bơi hiện tại của hồ
            int swimDir = pond != null ? pond.SwimDirection : 1;
            float targetAngle = layout.RingHeading(landing, swimDir);
            float rad = landing * Mathf.Deg2Rad;
            Vector3 pondDir = new Vector3(-Mathf.Sin(rad) * layout.ringRadius.x * swimDir, Mathf.Cos(rad) * layout.ringRadius.y * swimDir, 0f);
            float pondSpeedUnits = pondDir.magnitude * (layout.swimSpeed * Mathf.Deg2Rad);
            pondDir.Normalize();

            // P2: Điểm điều khiển cuối - khớp vận tốc tiếp tuyến tiếp đất mượt mà với vận tốc bơi của hồ
            float tangentLength = Mathf.Max(0.3f, (pondSpeedUnits * jumpToPondDuration) * (pondCurveTangent / 0.45f));
            Vector3 p2 = target - pondDir * tangentLength;

#if UNITY_EDITOR
            // Vẽ đường quỹ đạo nhảy ra hồ trong Scene View để dễ quan sát
            Vector3 debugPrev = p0;
            for (int i = 1; i <= 20; i++)
            {
                float v = i / 20f;
                Vector3 pt = CubicBezier(p0, p1, p2, target, v);
                Debug.DrawLine(debugPrev, pt, Color.yellow, 2.5f);
                debugPrev = pt;
            }
#endif

            float startAngle = 90f; // Góc hướng thẳng đứng khi ở trong lane

            // 0ms Flash & Pre-Claim feedback on matching TaskSlot so player immediately sees the slot acknowledge this fish
            fish.Flash(0.08f);
            if (!fish.Hidden)
            {
                taskBoard.TryPreClaim(fish.Color, fish.IsRainbow, p0);
            }

            DOVirtual.Float(0f, 1f, jumpToPondDuration, val =>
            {
                if (t == null) return;
                Vector3 nextPos = CubicBezier(p0, p1, p2, target, val);
                t.position = nextPos;

                // Squash & Stretch micro-choreography (0-45ms squash Scale(1.18, 0.82), launch stretch Scale(0.88, 1.15), smooth landing)
                if (val < 0.125f)
                {
                    float p = val / 0.125f;
                    float s = Mathf.Sin(p * Mathf.PI);
                    t.localScale = new Vector3(1f + 0.18f * s, 1f - 0.18f * s, 1f);
                }
                else
                {
                    float air = Mathf.Sin(((val - 0.125f) / 0.875f) * Mathf.PI);
                    float boost = pondJumpScale * Mathf.Sin(val * Mathf.PI);
                    float landScale = Mathf.Lerp(1f, pond.TargetFishScale, (val - 0.125f) / 0.875f);
                    t.localScale = new Vector3(landScale + boost - 0.12f * air, landScale + boost + 0.15f * air, 1f);
                }

                // Chuyển tiếp góc quay từ thẳng đứng (startAngle) sang góc bơi hiện tại của hồ mượt mà 100%
                float dynamicTargetAngle = layout.RingHeading(landing, pond != null ? pond.SwimDirection : 1);
                float turnFactor = Mathf.Clamp01((val - pondTurnStartTiming) / Mathf.Max(0.01f, 1f - pondTurnStartTiming));
                float smoothTurn = Mathf.SmoothStep(0f, 1f, turnFactor);
                float currentHeading = Mathf.LerpAngle(startAngle, dynamicTargetAngle, smoothTurn);
                t.rotation = Quaternion.Euler(0, 0, currentHeading);
            })
            .SetEase(Ease.Linear)
            .SetTarget(this)
            .OnComplete(() =>
            {
                if (t == null || fish.State != FishState.ToPond) return;
                t.localScale = Vector3.one * pond.TargetFishScale;
                t.position = target;
                t.rotation = Quaternion.Euler(0, 0, layout.RingHeading(landing, pond != null ? pond.SwimDirection : 1));
                pond.Land(fish, landing);
                Vfx.Spawn(VfxId.Splash, target, 0.5f);
                EventBus<FishLandedInPondEvent>.Raise(new FishLandedInPondEvent { laneIndex = laneIndex });
            });

            if (!isChainFollower)
            {
                HasReleasedAnyFishInAttempt = true;
                EventBus<FishReleasedEvent>.Raise(default);
            }
        }

        // ------------------------------------------------------------------ matching
        private void OnCheckpoint(Fish f)
        {
            if (State is not (GameState.Playing or GameState.Targeting)) return;
            if (f.State != FishState.Pond) return;
            var slot = taskBoard.FindMatch(f.Color, f.IsRainbow);
            if (slot == null) return;
            if (ChallengeEvents != null && ChallengeEvents.TryInterceptGateEntry(f, slot)) return;
            if (f.IsRainbow && slot.Color != f.Color) RebalanceRainbow(f.Color, slot.Color);
            SendToGate(f, slot, 0f);
        }

        /// <summary>
        /// A rainbow fish (true color Y) filled a slot of color X. To keep the "fish == task requirements" invariant,
        /// one remaining X fish elsewhere becomes Y.
        /// </summary>
        private void RebalanceRainbow(KoiColor y, KoiColor x)
        {
            foreach (var lane in _lanes)
                for (int i = lane.Hidden.Count - 1; i >= 0; i--)
                    if (lane.Hidden[i].color == x)
                    {
                        lane.Hidden[i].color = y;
                        return;
                    }

            foreach (var lane in _lanes)
                for (int i = lane.Pending.Count - 1; i >= 0; i--)
                    if (lane.Pending[i] != null && lane.Pending[i].color == x)
                    {
                        lane.Pending[i].color = y;
                        return;
                    }

            foreach (var lane in _lanes)
                for (int i = lane.Queue.Count - 1; i >= 0; i--)
                {
                    var f = lane.Queue[i];
                    if (f.Color != x) continue;
                    f.SetColor(y);
                    if (!f.Hidden) f.Flash();
                    return;
                }

            foreach (var f in pond.Fish)
                if (!f.IsRainbow && f.Color == x && f.State == FishState.Pond)
                {
                    f.SetColor(y);
                    f.Flash();
                    return;
                }
        }

        private void SendToGate(Fish f, TaskSlot slot, float delay)
        {
            pond.Remove(f);
            f.State = FishState.ToGate;
            f.SetSorting(SortOrder.FlyingFish);
            bool jumpTriggered = false;
            if (delay <= 0.001f && f != null)
            {
                f.TriggerJump(JumpToGateTime);
                jumpTriggered = true;
            }
            _toGate++;
            slot.Reserve();
            var color = slot.Color;
            var t = f.transform;
            t.DOKill();
            var seq = DOTween.Sequence().SetTarget(this);
            seq.AppendInterval(delay);
            Vector3 lastPos = t.position;
            Vector3 p0 = t.position;
            Vector3 p1 = t.position;
            Vector3 p2 = gate.PortalPosition;
            
            var jumpTween = DOVirtual.Float(0, 1, JumpToGateTime, val =>
            {
                if (t == null) return;
                float u = 1f - val;
                Vector3 nextPos = u * u * p0 + 2f * u * val * p1 + val * val * p2;
                Vector3 tangent = 2f * u * (p1 - p0) + 2f * val * (p2 - p1);
                if (tangent.sqrMagnitude > 0.0001f)
                {
                    float targetAngle = Mathf.Atan2(tangent.y, tangent.x) * Mathf.Rad2Deg;
                    float currentAngle = t.eulerAngles.z;
                    float nextAngle = Mathf.MoveTowardsAngle(currentAngle, targetAngle, 1440f * Time.deltaTime);
                    t.rotation = Quaternion.Euler(0, 0, nextAngle);
                }
                if (f != null && val > 0.62f)
                {
                    float flashT = Mathf.Clamp01((val - 0.62f) / 0.38f);
                    f.SetFlash(flashT * flashT * 0.95f);
                }
                t.position = nextPos;
                lastPos = nextPos;
            })
            .SetEase(Ease.InSine)
            .OnStart(() =>
            {
                if (!jumpTriggered && f != null)
                {
                    f.TriggerJump(JumpToGateTime);
                    jumpTriggered = true;
                }
                Vfx.Spawn(VfxId.Splash, t.position, 0.5f);
                EventBus<FishLandedInPondEvent>.Raise(new FishLandedInPondEvent { laneIndex = -1 });
                p0 = t.position; 
                p1 = (p0 + p2) / 2f + new Vector3(p0.x >= 0 ? jumpCurveBulge : -jumpCurveBulge, 0, 0); 
                lastPos = p0; 
                
#if UNITY_EDITOR
                // Vẽ đường cong Bezier ra màn hình Scene view
                Vector3 prev = p0;
                for (int i = 1; i <= 20; i++)
                {
                    float v = i / 20f;
                    Vector3 pt = Mathf.Pow(1 - v, 2) * p0 + 2 * (1 - v) * v * p1 + Mathf.Pow(v, 2) * p2;
                    Debug.DrawLine(prev, pt, Color.magenta, 3f); // Vẽ line màu hồng tồn tại 3 giây
                    prev = pt;
                }
#endif
            });

            seq.Append(jumpTween);
            seq.Join(t.DOScale(0.45f, JumpToGateTime).SetEase(Ease.InQuad));
            seq.InsertCallback(delay + 0.06f, () =>
            {
                EventBus<FishSentToGateEvent>.Raise(new FishSentToGateEvent
                {
                    color = color,
                    isRainbow = f != null && f.IsRainbow,
                });
            });
            seq.OnComplete(() =>
            {
                _toGate--;
                bool isRainbow = f.IsRainbow;
                Vector3 entryDir = (p2 - p1).sqrMagnitude > 0.001f ? (p2 - p1).normalized : Vector3.up;
                f.SetFlash(0f);
                pool.Release(f);
                gate.PlayAscension(color, isRainbow, entryDir);
                pond?.DragonPearl?.NotifyFishAscended();
                taskBoard.Deliver(slot);
                EventBus<FishAscendedEvent>.Raise(new FishAscendedEvent { color = color });
            });
        }

        private void OnTaskCompleted(int taskIndex)
        {
            TaskSlot slot = null;
            var slots = taskBoard.Slots;
            for (int i = 0; i < taskBoard.SlotCount && i < slots.Count; i++)
            {
                var candidate = slots[i];
                if (candidate != null && candidate.TaskIndex == taskIndex)
                {
                    slot = candidate;
                    break;
                }
            }
            var completedColor = (Level != null && taskIndex >= 0 && taskIndex < Level.tasks.Count)
                ? Level.tasks[taskIndex].color
                : (slot != null ? slot.Color : default);
            if (slot != null) Vfx.Spawn(VfxId.TaskComplete, slot.transform.position, 0.7f);
            for (int i = 0; i < _lanes.Count; i++) _lanes[i].NotifyTaskCompleted(taskIndex, completedColor);
            EventBus<TaskCompletedEvent>.Raise(new TaskCompletedEvent { taskIndex = taskIndex });
        }

        public void OnLaneUnlocked(Lane lane) => _idleTimer = 0;

        // ------------------------------------------------------------------ win / lose
        private void SetDangerState(int level, float progress)
        {
            Fish.PondDangerAgitation = level == 2 ? 1.65f : level == 1 ? 1.25f : 1.0f;
            pond?.SetDangerPulse(level == 2 ? Mathf.Lerp(0.6f, 1.0f, progress) : level == 1 ? 0.45f : 0f);
            if (_dangerLevel == level && level < 2) return;
            _dangerLevel = level;
            EventBus<PondDangerStateChangedEvent>.Raise(new PondDangerStateChangedEvent
            {
                dangerLevel = level,
                loseProgress = progress
            });
        }

        private void CheckEnd()
        {
            int freeSlots = Mathf.Max(0, pond.Capacity - pond.Count);
            int baseDanger = (pond.Capacity > 1 && freeSlots <= 1 && !taskBoard.AllDone) ? 1 : 0;

            if (_toGate > 0 || pond.Count != pond.Fish.Count)
            {
                _loseTimer = 0;
                SetDangerState(baseDanger, 0f);
                return;
            }

            if (ChallengeEvents != null && ChallengeEvents.IsPondFrozen)
            {
                _loseTimer = 0;
                SetDangerState(baseDanger, 0f);
                return;
            }

            bool allLanesEmpty = true;
            bool anyLaneCanRelease = false;
            for (int i = 0; i < _lanes.Count; i++)
            {
                var l = _lanes[i];
                if (!l.IsEmpty) allLanesEmpty = false;
                if (l.CanRelease) anyLaneCanRelease = true;
            }

            if (taskBoard.AllDone && pond.Count == 0 && allLanesEmpty)
            {
                SetDangerState(0, 0f);
                Win();
                return;
            }

            bool gateDirectionBlocked = ChallengeEvents != null && ChallengeEvents.IsGateDirectionBlocked;
            bool pondCanMatch = false;
            if (!gateDirectionBlocked)
            {
                var pondFish = pond.Fish;
                for (int i = 0; i < pondFish.Count; i++)
                {
                    if (taskBoard.AnyMatch(pondFish[i]))
                    {
                        pondCanMatch = true;
                        break;
                    }
                }
            }
            bool canAct = !pond.IsFull && anyLaneCanRelease;
            if (pondCanMatch || canAct)
            {
                _loseTimer = 0;
                SetDangerState(baseDanger, 0f);
                return;
            }

            if (_tutorialTimerPaused) return;
            _loseTimer += Time.unscaledDeltaTime;
            _redZoneSeconds += Time.unscaledDeltaTime;
            SetDangerState(2, Mathf.Clamp01(_loseTimer / LoseGrace));
            if (_loseTimer >= LoseGrace) Lose();
        }

        public void StartChallengeStage(int stage, LevelDefinition def, int seed = 0)
            => StartLevelCore(def, seed, Mathf.Max(1, stage));

        private void Win()
        {
            ChallengeEvents?.ResetImmediate();
            SetDangerState(0, 0f);
            SetState(GameState.Won);
            ApplySpeed();
            // Completion-time star rating per difficulty (persists highest star count for the level).
            int stars = CurrentStars;
            Services.Get<DailyTaskService>()?.RecordLevelWin();
            var progress = Services.Get<ProgressService>();
            int gems = progress.RewardFor(Level);
            int levelNumber = Level.levelNumber;
            bool isChallenge = ActiveChallengeStage > 0;
            int challengeStage = ActiveChallengeStage;
            if (isChallenge)
                progress.CompleteChallengeStage(challengeStage, stars, gems);
            else
                progress.CompleteLevel(levelNumber, stars, gems);
            Vfx.Spawn(VfxId.Confetti, gate.PortalPosition + Vector3.up * 2f, 1f);
            DOVirtual.DelayedCall(0.9f, () =>
                    EventBus<LevelWonEvent>.Raise(new LevelWonEvent
                    {
                        level = levelNumber,
                        stars = stars,
                        gems = gems,
                        isChallenge = isChallenge,
                        challengeStage = challengeStage
                    }))
                .SetTarget(this);
        }

        private void Lose()
        {
            ChallengeEvents?.OnLevelLost();
            SetDangerState(0, 0f);
            SetState(GameState.Lost);
            ApplySpeed();
            foreach (var f in pond.Fish) f.transform.DOPunchScale(Vector3.one * 0.2f, 0.4f, 6);
            DOVirtual.DelayedCall(0.6f, () =>
                {
                    if (State != GameState.Lost) return;
                    EventBus<LevelFailedEvent>.Raise(new LevelFailedEvent { level = Level.levelNumber });
                })
                .SetTarget(this);
        }

        /// <summary>
        /// Deducts 1 heart for a failed or abandoned attempt only if the player has already released
        /// at least 1 fish onto the board (avoids punishing accidental Play -> Quit).
        /// Guarded so at most 1 heart is deducted per attempt.
        /// </summary>
        public bool TryDeductHeartForAttempt(string placement = "level_fail")
        {
            if (_heartDeductedForAttempt) return false;
            if (!HasReleasedAnyFishInAttempt) return false;
            if (State == GameState.Idle || State == GameState.Won) return false;
            _heartDeductedForAttempt = true;
            return Services.Get<EconomyService>()?.ConsumeHeart(placement) ?? false;
        }

        public int GemReviveCost => State != GameState.Lost || _cfg == null ? 0 : _gemRevivesUsed switch
        {
            0 => _cfg.economy.firstGemReviveCost,
            1 => _cfg.economy.secondGemReviveCost,
            _ => 0,
        };

        public bool TryContinueWithGems(int extraCapacity)
        {
            int cost = GemReviveCost;
            var economy = Services.Get<EconomyService>();
            if (cost <= 0 || economy == null || economy.Gems < cost) return false;
            _gemRevivesUsed++;
            if (!economy.TrySpendGems(cost, Placements.Revive))
            {
                _gemRevivesUsed--;
                return false;
            }
            Continue(extraCapacity);
            return true;
        }

        /// <summary>"Play On": extra pond capacity + converts up to 2 oldest pond fish into Rainbow Koi and sends them to Gate.</summary>
        public void Continue(int extraCapacity)
        {
            if (State != GameState.Lost) return;
            ContinuesUsed++;
            pond.Capacity += extraCapacity;
            _loseTimer = 0;
            _redZoneSeconds = 0f;
            SetDangerState(0, 0f);
            SetState(GameState.Playing);
            ApplySpeed();

            // Automatically bless up to 2 oldest pond fish into Rainbow Koi and send them straight to the Gate
            var rescueCandidates = pond.Fish.Where(f => f != null && f.State == FishState.Pond).Take(2).ToList();
            float delay = 0.05f;
            foreach (var f in rescueCandidates)
            {
                var slot = taskBoard.FindMatch(f.Color, true);
                if (slot == null) break;
                if (!f.IsRainbow) f.MakeRainbow();
                if (slot.Color != f.Color) RebalanceRainbow(f.Color, slot.Color);
                SendToGate(f, slot, delay);
                delay += 0.12f;
            }

            EventBus<LevelRevivedEvent>.Raise(new LevelRevivedEvent { level = Level != null ? Level.levelNumber : 0, extraCapacity = extraCapacity });
            EventBus<PondChangedEvent>.Raise(new PondChangedEvent { count = pond.Count, capacity = pond.Capacity });
            ChallengeEvents?.OnLevelRevived();
        }

        // ------------------------------------------------------------------ hint
        private void UpdateHint()
        {
            _idleTimer += Time.unscaledDeltaTime;
            if (_idleTimer < HintDelay) return;
            _idleTimer = 0;
            Lane lane = null;
            Lane fallbackLane = null;
            for (int i = 0; i < _lanes.Count; i++)
            {
                var l = _lanes[i];
                if (l == null || !l.CanRelease) continue;
                if (fallbackLane == null) fallbackLane = l;
                if (l.Head != null && !l.Head.Hidden && taskBoard.FindMatch(l.Head.Color, false) != null)
                {
                    lane = l;
                    break;
                }
            }
            if (lane == null) lane = fallbackLane;
            if (lane == null || pond.IsFull) return;
            lane.Head.Flash(0.5f);
            lane.Head.transform.DOKill(true);
            lane.Head.transform.localScale = Vector3.one;
            lane.Head.transform.DOPunchScale(Vector3.one * 0.25f, 0.5f, 5);
            EventBus<HintNudgedEvent>.Raise(new HintNudgedEvent { laneIndex = lane.Index });
        }

        // ------------------------------------------------------------------ boosters
        /// <summary>Starts a booster. Returns null on success or a user-facing reason.</summary>
        public string BeginBooster(BoosterId id)
        {
            if (State == GameState.Targeting)
            {
                return null;
            }
            if (State != GameState.Playing) return "Not now!";
            var b = Booster.Create(id);
            if (b == null) return "Unknown booster";
            b.Bind(this);
            var reason = b.CannotUseReason();
            if (reason != null) return reason;

            _booster = b;
            _loseTimer = 0f;
            SetDangerState(0, 0f);
            EventBus<BoosterActivatedEvent>.Raise(new BoosterActivatedEvent { id = id });

            if (b.NeedsTarget)
            {
                // Frame-0 targeting activation: locks lane input immediately and highlights valid targets
                SetState(GameState.Targeting);
                b.Begin();
            }
            else
            {
                // Non-targeted booster (Vortex): lock state immediately so player can't mis-tap lanes, execute after brief banner beat
                SetState(GameState.Targeting);
                DOVirtual.DelayedCall(0.25f, () =>
                {
                    if (_booster != b) return;
                    if (!b.HasValidTargets())
                    {
                        FinishBooster(false);
                        string noTargetMsg = b.CannotUseReason() ?? "Không còn mục tiêu để chọn!";
                        Toast.Show(noTargetMsg);
                        return;
                    }
                    b.Execute();
                    FinishBooster(true);
                }).SetTarget(this);
            }
            return null;
        }

        public void CancelBooster()
        {
            if (_booster == null) return;
            bool applied = _booster.Committed;
            FinishBooster(applied);
        }

        private void FinishBooster(bool applied)
        {
            var b = _booster;
            _booster = null;
            if (b == null) return;
            b.End();
            if (applied)
            {
                Services.Get<EconomyService>()?.TryConsumeBooster(b.Id, Placements.Level);
                BoostersUsed++;
                _loseTimer = 0f;
                _redZoneSeconds = 0f;
                EventBus<BoosterUsedEvent>.Raise(new BoosterUsedEvent { id = b.Id });
            }
            if (State == GameState.Targeting) SetState(GameState.Playing);
            EventBus<BoosterFinishedEvent>.Raise(new BoosterFinishedEvent { id = b.Id, applied = applied });
        }

        /// <summary>Dragon Storm: sends the required amount of matching fish (pond first, then lanes, then caves) to the slot.</summary>
        public void CompleteSlotWithStorm(TaskSlot slot)
        {
            int need = slot.Available;
            var color = slot.Color;
            float delay = 0f;

            foreach (var f in pond.Fish.Where(f => f.State == FishState.Pond && !f.IsRainbow && f.Color == color).Take(need).ToList())
            {
                SendToGate(f, slot, delay);
                delay += 0.1f;
                need--;
            }

            foreach (var lane in _lanes)
            {
                while (need > 0)
                {
                    Fish match = null;
                    for (int i = 0; i < lane.Queue.Count; i++)
                    {
                        var candidate = lane.Queue[i];
                        if (candidate != null && candidate.State == FishState.Lane && candidate.Color == color)
                        {
                            match = candidate;
                            break;
                        }
                    }
                    if (match == null) break;
                    if (match.Hidden) match.Reveal();
                    lane.Remove(match);
                    SendToGate(match, slot, delay);
                    delay += 0.1f;
                    need--;
                }
                if (need <= 0) break;
            }

            foreach (var lane in _lanes)
            {
                for (int i = lane.Pending.Count - 1; i >= 0 && need > 0; i--)
                {
                    var ps = lane.Pending[i];
                    if (ps == null || ps.color != color) continue;
                    var f = lane.PopPendingAt(i);
                    if (f == null) continue;
                    SendToGate(f, slot, delay);
                    delay += 0.1f;
                    need--;
                }
                if (need <= 0) break;
            }

            foreach (var lane in _lanes)
            {
                for (int i = lane.Hidden.Count - 1; i >= 0 && need > 0; i--)
                {
                    if (lane.Hidden[i].color != color) continue;
                    lane.Hidden.RemoveAt(i);
                    var f = pool.Get(color, false, Ctx.Palette, lane.GetCaveWorldPos());
                    lane.Relayout();
                    SendToGate(f, slot, delay);
                    delay += 0.1f;
                    need--;
                }
            }

            // Fallback: Nếu không đủ cá tương ứng trên bàn chơi, spawn trực tiếp từ pool để hoàn thành ô nhiệm vụ
            while (need > 0)
            {
                var f = pool.Get(color, false, Ctx.Palette, slot.transform.position + Vector3.down * 1.5f);
                SendToGate(f, slot, delay);
                delay += 0.1f;
                need--;
            }

            Vfx.Spawn(VfxId.GateBurst, slot.transform.position, 1.2f);
        }

        // ------------------------------------------------------------------ camera
        [ContextMenu("Apply Responsive Camera Now")]
        public void FitCamera()
        {
            if (worldCamera == null) return;
            int w = Screen.width > 0 ? Screen.width : 856;
            int h = Screen.height > 0 ? Screen.height : 1852;
            _lastScreenW = Screen.width;
            _lastScreenH = Screen.height;
            _lastSafeArea = Screen.safeArea;

            float aspect = (float)w / h;
            float orthoSize;
            float cameraY = 0f;

            if (layout != null)
            {
                float topFrac = 0.105f;
                float bottomFrac = 0.115f;
                var hud = Services.Get<UIRouter>()?.Get<GameHUD>();
                if (hud != null)
                {
                    hud.GetViewportHudFractions(layout.wideAspectThreshold, out topFrac, out bottomFrac);
                }
                else
                {
                    Rect sa = Screen.safeArea.width > 0f ? Screen.safeArea : new Rect(0f, 0f, w, h);
                    topFrac = Mathf.Clamp(0.10f + Mathf.Max(0f, h - sa.yMax) / h, 0f, 0.4f);
                    bottomFrac = Mathf.Clamp(0.115f + (Mathf.Max(0f, sa.yMin) * 0.65f) / h, 0f, 0.4f);
                }
                layout.EvaluateCameraFraming(aspect, topFrac, bottomFrac, out orthoSize, out cameraY);
            }
            else
            {
                const float refHalfW = 4.28f, refHalfH = 9.26f;
                orthoSize = Mathf.Max(refHalfH, refHalfW / aspect);
            }

            worldCamera.orthographicSize = orthoSize;
            var camPos = worldCamera.transform.position;
            worldCamera.transform.position = new Vector3(0f, cameraY, camPos.z);

            if (background == null || background.sprite == null) return;
            float viewH = orthoSize * 2f;
            float viewW = viewH * aspect;
            float requiredHeight = viewH + Mathf.Abs(cameraY - background.transform.position.y) * 2f;
            var size = background.sprite.bounds.size;
            float s = Mathf.Max(viewW / Mathf.Max(0.01f, size.x), requiredHeight / Mathf.Max(0.01f, size.y), 1f);
            background.transform.localScale = Vector3.one * s;
        }
    }
}
