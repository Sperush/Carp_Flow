using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Data;
using UnityEngine;

namespace CarpFlow.Gameplay
{
    /// <summary>
    /// Modular coordinator for Surprise Events across Weekly Challenge (<c>ActiveChallengeStage &gt; 0</c>)
    /// and Adventure Hard / SuperHard levels.
    /// Reads all tunables and registered event definitions from <see cref="ChallengeEventConfig"/>
    /// (<c>GameConfig.challengeEvents</c>) and delegates event mechanics to plug-and-play
    /// <see cref="IChallengeEventHandler"/> instances with zero runtime GC allocations.
    /// </summary>
    public sealed class ChallengeEventController : MonoBehaviour, IPondModifier, IChallengeEventContext
    {
        private GameController _ctrl;
        private ChallengeEventVfxRig _vfxRig;
        private ChallengeEventConfig _config;
        private bool _ownsFallbackConfig;
        private bool _initialized;

        private readonly List<IChallengeEventHandler> _handlers = new(8);
        private readonly List<IChallengeEventHandler> _allowedHandlers = new(8);
        private readonly List<IChallengeEventHandler> _bag = new(8);

        private EventModeSchedule _activeSchedule;
        private bool _eligibleForRun;
        private bool _suspendedOnLose;
        private int _eventsTriggeredInRun;
        private int _reviveBonusEvents;

        private bool _enabledForRun;
        private bool _firstFishReleased;
        private float _nextTriggerTime = float.MaxValue;

        private IChallengeEventHandler _activeHandler;
        private IChallengeEventHandler _lastTriggeredHandler;
        private float _remainingTime;
        private int _lastPostedSecond = -1;
        private bool _tutorialTimerPaused;
        private bool _anyTutorialActive;

        private int EffectiveMaxEvents => _activeSchedule.maxEventsPerRun > 0
            ? _activeSchedule.maxEventsPerRun + _reviveBonusEvents
            : 0;

        public ChallengeEventConfig ActiveConfig => _config;
        public ChallengeEventKind ActiveKind => _activeHandler != null ? _activeHandler.Kind : ChallengeEventKind.None;
        public float RemainingTime => _remainingTime;
        public bool IsAnyEventActive => _activeHandler != null;
        public bool IsPondFrozen => _enabledForRun && _activeHandler != null && _activeHandler.IsPondFrozen;
        public bool IsGateDirectionBlocked => _enabledForRun && _activeHandler != null && _activeHandler.IsGateDirectionBlocked;

        // ------------------------------------------------------------------ IChallengeEventContext

        public Pond Pond => _ctrl != null ? _ctrl.Pond : null;
        public BoardLayout Layout => _ctrl != null ? _ctrl.Layout : null;
        public GateView Gate => _ctrl != null ? _ctrl.Gate : null;
        public IReadOnlyList<Lane> Lanes => _ctrl != null ? _ctrl.Lanes : null;
        public System.Random Rng => _ctrl != null ? _ctrl.Rng : null;
        public float NowUnscaled => Time.unscaledTime;

        public Vector3 PondCenterWorld =>
            _ctrl != null && _ctrl.Layout != null
                ? new Vector3(_ctrl.Layout.pondCenter.x, _ctrl.Layout.pondCenter.y, 0f)
                : Vector3.zero;

        public int UnlockedNonEmptyLaneCount
        {
            get
            {
                if (_ctrl == null || _ctrl.Lanes == null) return 0;
                int count = 0;
                for (int i = 0; i < _ctrl.Lanes.Count; i++)
                {
                    var l = _ctrl.Lanes[i];
                    if (l != null && !l.IsEmpty && !l.IsLocked) count++;
                }
                return count;
            }
        }

        public int RemainingFishCount
        {
            get
            {
                if (_ctrl == null) return 0;
                int total = _ctrl.Pond != null ? _ctrl.Pond.Count : 0;
                if (_ctrl.Lanes != null)
                {
                    for (int i = 0; i < _ctrl.Lanes.Count; i++)
                    {
                        if (_ctrl.Lanes[i] != null) total += _ctrl.Lanes[i].TotalCount;
                    }
                }
                return total;
            }
        }

        public void PlayFeedback(FeedbackId id)
        {
            if (id != FeedbackId.None)
                Services.Get<IFeedbackService>()?.Play(id);
        }

        public void PlayFeedback(FeedbackId id, FeedbackContext ctx)
        {
            if (id != FeedbackId.None)
                Services.Get<IFeedbackService>()?.Play(id, ctx);
        }

        public void ReportProgress(int step, int maxSteps, Vector3 worldPos)
        {
            if (_activeHandler == null) return;
            EventBus<ChallengeEventProgressEvent>.Raise(new ChallengeEventProgressEvent
            {
                kind = _activeHandler.Kind,
                currentStep = step,
                targetSteps = maxSteps,
                remainingTime = _remainingTime,
                worldPos = worldPos,
                isStepChange = true,
            });
        }

        public void CompleteActiveEarly(float rewardDuration, int rewardStacks = 0)
        {
            EndActiveEvent(resolvedEarly: true, rewardDuration: rewardDuration, rewardStacks: rewardStacks);
        }

        public void NotifyFrostSectors(float[] sectors, Vector3 hitWorldPos)
        {
            EventBus<ChallengeFrostSectorsUpdatedEvent>.Raise(new ChallengeFrostSectorsUpdatedEvent
            {
                sectors = sectors,
                worldPos = hitWorldPos,
            });
        }

        public void NotifyGateBounce(Vector3 worldPos)
        {
            EventBus<ChallengeGateBounceEvent>.Raise(new ChallengeGateBounceEvent { worldPos = worldPos });
        }

        // ------------------------------------------------------------------ Lifecycle

        public void Init(GameController ctrl)
        {
            _ctrl = ctrl;
            if (_initialized) return;
            _initialized = true;

            ResolveAndBuildHandlers();

            _vfxRig = GetComponent<ChallengeEventVfxRig>() ?? gameObject.AddComponent<ChallengeEventVfxRig>();
            _vfxRig.Init(ctrl);
        }

        private void OnEnable()
        {
            EventBus<FishReleasedEvent>.Subscribe(OnFishReleased);
            EventBus<FishAscendedEvent>.Subscribe(OnFishAscended);
            EventBus<ChallengeEventTutorialStateChangedEvent>.Subscribe(OnTutorialStateChanged);
            EventBus<TutorialStateChangedEvent>.Subscribe(OnAnyTutorialStateChanged);
            GameEventBus.Subscribe<PondRippleSwipeEvent>(OnPondRippleSwipe);
            GameEventBus.Subscribe<PondDirectionReversedEvent>(OnPondDirectionReversed);
            BindPondSwipeEnded();
        }

        private void OnDisable()
        {
            EventBus<FishReleasedEvent>.Unsubscribe(OnFishReleased);
            EventBus<FishAscendedEvent>.Unsubscribe(OnFishAscended);
            EventBus<ChallengeEventTutorialStateChangedEvent>.Unsubscribe(OnTutorialStateChanged);
            EventBus<TutorialStateChangedEvent>.Unsubscribe(OnAnyTutorialStateChanged);
            GameEventBus.Unsubscribe<PondRippleSwipeEvent>(OnPondRippleSwipe);
            GameEventBus.Unsubscribe<PondDirectionReversedEvent>(OnPondDirectionReversed);
            UnbindPondSwipeEnded();
        }

        private void OnTutorialStateChanged(ChallengeEventTutorialStateChangedEvent e)
        {
            _tutorialTimerPaused = e.active;
        }

        private void OnAnyTutorialStateChanged(TutorialStateChangedEvent e)
        {
            _anyTutorialActive = e.active;
        }

        private void OnDestroy()
        {
            if (_ownsFallbackConfig && _config != null)
            {
                for (int i = 0; i < _config.events.Count; i++)
                {
                    if (_config.events[i] != null) Destroy(_config.events[i]);
                }
                Destroy(_config);
                _config = null;
                _ownsFallbackConfig = false;
            }
        }

        public void SetVisualsActive(bool active)
        {
            _vfxRig?.SetVisualsActive(active);
        }

        public void OnLevelStarted(int challengeStage, LevelDefinition def)
        {
            ResetImmediate();
            ResolveAndBuildHandlers();

            _eligibleForRun = _config != null
                && _handlers.Count > 0
                && _config.TryResolveSchedule(challengeStage, def, out _activeSchedule);

            if (!_eligibleForRun || _ctrl == null || _ctrl.Pond == null) return;

            BuildAllowedHandlersForRun();
            if (_allowedHandlers.Count == 0)
            {
                _eligibleForRun = false;
                return;
            }

            _enabledForRun = true;
            _suspendedOnLose = false;
            _eventsTriggeredInRun = 0;
            _reviveBonusEvents = 0;

            _ctrl.Pond.AddModifier(this);
            BindPondSwipeEnded();
            _bag.Clear();
            _lastTriggeredHandler = null;
        }

        /// <summary>
        /// Clears any active event VFX/state when entering Lost state while preserving run eligibility,
        /// sampled event pool, bag state, and counters so reviving resumes events cleanly.
        /// </summary>
        public void OnLevelLost()
        {
            _activeHandler = null;
            for (int i = 0; i < _handlers.Count; i++)
            {
                _handlers[i]?.OnReset(this);
            }

            _enabledForRun = false;
            _suspendedOnLose = true;
            _nextTriggerTime = float.MaxValue;
            _remainingTime = 0f;
            _lastPostedSecond = -1;
            _tutorialTimerPaused = false;
            _anyTutorialActive = false;
            _ctrl?.Pond?.SetWaterCausticsOverride(1f, 1f);

            EventBus<ChallengeEventEndedEvent>.Raise(new ChallengeEventEndedEvent { kind = ChallengeEventKind.None });
        }

        /// <summary>
        /// Re-enables the event scheduler after a Continue/Revive with a brief grace delay.
        /// Grants +1 bonus event allowance if the run had already hit its cap.
        /// </summary>
        public void OnLevelRevived()
        {
            if (!_eligibleForRun || _ctrl == null || _ctrl.Pond == null || _config == null || _allowedHandlers.Count == 0)
                return;

            _enabledForRun = true;
            _suspendedOnLose = false;
            _firstFishReleased = true;
            _tutorialTimerPaused = false;
            _anyTutorialActive = false;

            _ctrl.Pond.AddModifier(this);
            BindPondSwipeEnded();

            if (_activeSchedule.maxEventsPerRun > 0 && _eventsTriggeredInRun >= EffectiveMaxEvents)
            {
                _reviveBonusEvents++;
            }

            _nextTriggerTime = NowUnscaled + Mathf.Max(1f, _activeSchedule.reviveGraceDelaySec);
        }

        public void ResetImmediate()
        {
            _activeHandler = null;
            for (int i = 0; i < _handlers.Count; i++)
            {
                _handlers[i]?.OnReset(this);
            }

            _enabledForRun = false;
            _eligibleForRun = false;
            _suspendedOnLose = false;
            _activeSchedule = default;
            _allowedHandlers.Clear();
            _bag.Clear();
            _lastTriggeredHandler = null;
            _eventsTriggeredInRun = 0;
            _reviveBonusEvents = 0;
            _firstFishReleased = false;
            _nextTriggerTime = float.MaxValue;
            _remainingTime = 0f;
            _lastPostedSecond = -1;
            _tutorialTimerPaused = false;
            _anyTutorialActive = false;
            _ctrl?.Pond?.SetWaterCausticsOverride(1f, 1f);

            EventBus<ChallengeEventEndedEvent>.Raise(new ChallengeEventEndedEvent { kind = ChallengeEventKind.None });
        }

        public void Tick(float dt)
        {
            if (!_enabledForRun || _ctrl == null || _ctrl.Pond == null || _config == null) return;

            for (int i = 0; i < _handlers.Count; i++)
            {
                _handlers[i]?.TickPostReward(this);
            }

            if (_activeHandler != null)
            {
                if (!_tutorialTimerPaused)
                {
                    _remainingTime -= dt;
                    if (_remainingTime <= 0f)
                    {
                        EndActiveEvent(resolvedEarly: false);
                        return;
                    }
                }

                int sec = Mathf.CeilToInt(_remainingTime);
                if (sec != _lastPostedSecond)
                {
                    _lastPostedSecond = sec;
                    EventBus<ChallengeEventProgressEvent>.Raise(new ChallengeEventProgressEvent
                    {
                        kind = _activeHandler.Kind,
                        currentStep = _activeHandler.CurrentStep,
                        targetSteps = _activeHandler.TargetSteps,
                        remainingTime = _remainingTime,
                        worldPos = _activeHandler.GetAnchorPosition(this),
                        isStepChange = false,
                    });
                }
                return;
            }

            if (_anyTutorialActive) return;
            if (EffectiveMaxEvents > 0 && _eventsTriggeredInRun >= EffectiveMaxEvents) return;
            float now = NowUnscaled;
            if (!_firstFishReleased || now < _nextTriggerTime) return;
            if (!CanStartRandomEvent())
            {
                _nextTriggerTime = now + _config.retryDelayWhenIneligibleSec;
                return;
            }

            TryStartNextEvent();
        }

        // ------------------------------------------------------------------ IPondModifier

        public float EvaluateSpeedMultiplier(PondContext ctx, PondFishEntity fish)
        {
            if (!_enabledForRun) return 1f;
            if (_activeHandler != null)
                return _activeHandler.EvaluateSpeedMultiplier(this, fish, isActiveHandler: true);

            float boost = 1f;
            for (int i = 0; i < _handlers.Count; i++)
            {
                var h = _handlers[i];
                if (h == null) continue;
                float hm = h.EvaluateSpeedMultiplier(this, fish, isActiveHandler: false);
                if (hm > boost) boost = hm;
            }
            return boost;
        }

        public void OnPointerSwipeOnPond(PondContext ctx, Vector2 screenPos, Vector2 delta) { }
        public void OnFishStepAngle(PondContext ctx, PondFishEntity fish, float prevAngle, float currAngle) { }

        // ------------------------------------------------------------------ Gameplay Hooks

        public bool IsLaneSealed(Lane lane)
            => _enabledForRun && _activeHandler != null && _activeHandler.IsLaneSealed(lane);

        public void NotifyFrozenLaneTap()
            => _activeHandler?.OnFrozenLaneTapped(this);

        public bool TryHandleTap(Vector2 worldPos, Lane hitLane)
            => _enabledForRun && _activeHandler != null && _activeHandler.TryHandleTap(this, worldPos, hitLane);

        public bool TryInterceptGateEntry(Fish f, TaskSlot slot)
            => _enabledForRun && _activeHandler != null && _activeHandler.TryInterceptGateEntry(this, f, slot);

        // ------------------------------------------------------------------ EventBus Listeners

        private void OnFishReleased(FishReleasedEvent _)
        {
            if (!_enabledForRun || _firstFishReleased || _config == null) return;
            _firstFishReleased = true;
            _nextTriggerTime = NowUnscaled + _activeSchedule.firstEventDelaySec;
        }

        private void OnPondSwipeEnded()
        {
            if (_enabledForRun && _activeHandler != null)
                _activeHandler.OnPondSwipeEnded(this);
        }

        private void OnPondDirectionReversed(PondDirectionReversedEvent e)
        {
            if (_enabledForRun && _activeHandler != null)
                _activeHandler.OnPondDirectionReversed(this, e.swimDirection);
        }

        private void OnPondRippleSwipe(PondRippleSwipeEvent e)
        {
            if (_enabledForRun && _activeHandler != null)
                _activeHandler.OnPondRippleSwipe(this, e.worldPos);
        }

        private void OnFishAscended(FishAscendedEvent _)
        {
            if (_enabledForRun && _activeHandler != null)
                _activeHandler.OnFishAscended(this);
        }

        // ------------------------------------------------------------------ Modular Scheduler

        private void ResolveAndBuildHandlers()
        {
            var configured = GameServices.Config != null ? GameServices.Config.challengeEvents : null;
            if (configured != null)
            {
                if (_ownsFallbackConfig && _config != null)
                {
                    Destroy(_config);
                    _ownsFallbackConfig = false;
                }
                if (configured == _config && _handlers.Count > 0) return;
                _config = configured;
            }
            else if (_config == null)
            {
                _config = ChallengeEventConfig.CreateRuntimeDefault();
                _ownsFallbackConfig = true;
            }
            else
            {
                if (_handlers.Count > 0) return;
            }

            _handlers.Clear();
            _bag.Clear();
            if (_config == null || _config.events == null) return;

            for (int i = 0; i < _config.events.Count; i++)
            {
                var def = _config.events[i];
                if (def == null) continue;
                var handler = def.CreateHandler();
                if (handler != null) _handlers.Add(handler);
            }
        }

        private bool CanStartRandomEvent()
        {
            if (_ctrl == null || _ctrl.Pond == null || _ctrl.Tasks == null || _ctrl.Tasks.AllDone || _config == null)
                return false;
            if (_ctrl.State != GameState.Playing || _ctrl.ActiveBooster != null)
                return false;
            if (EffectiveMaxEvents > 0 && _eventsTriggeredInRun >= EffectiveMaxEvents)
                return false;
            if (RemainingFishCount < _activeSchedule.minRemainingFishToTrigger) return false;
            if (_ctrl.Pond.Capacity > 1 && (_ctrl.Pond.Capacity - _ctrl.Pond.Count) < _activeSchedule.minFreePondSlotsToTrigger)
                return false;
            return true;
        }

        private void BuildAllowedHandlersForRun()
        {
            _allowedHandlers.Clear();
            for (int i = 0; i < _handlers.Count; i++)
            {
                var h = _handlers[i];
                if (h != null && h.IsEnabled)
                    _allowedHandlers.Add(h);
            }

            if (_allowedHandlers.Count <= 1) return;

            WeightedShuffle(_allowedHandlers);

            int maxDistinct = _activeSchedule.distinctEventTypesPerRun;
            if (maxDistinct > 0 && maxDistinct < _allowedHandlers.Count)
            {
                _allowedHandlers.RemoveRange(maxDistinct, _allowedHandlers.Count - maxDistinct);
            }
        }

        private void TryStartNextEvent()
        {
            if (_bag.Count == 0)
                RefillWeightedBag();

            for (int i = 0; i < _bag.Count; i++)
            {
                var candidate = _bag[i];
                if (candidate == null || !candidate.IsEnabled || !candidate.CanStart(this)) continue;
                _bag.RemoveAt(i);
                StartHandler(candidate);
                return;
            }

            _bag.Clear();
            _nextTriggerTime = NowUnscaled + Mathf.Max(0.5f, _config.retryDelayWhenIneligibleSec * 2f);
        }

        private void RefillWeightedBag()
        {
            _bag.Clear();
            var source = _allowedHandlers.Count > 0 ? _allowedHandlers : _handlers;
            for (int i = 0; i < source.Count; i++)
            {
                var h = source[i];
                if (h != null && h.IsEnabled)
                    _bag.Add(h);
            }

            if (_bag.Count <= 1) return;

            WeightedShuffle(_bag);

            if (_bag.Count > 1 && ReferenceEquals(_bag[0], _lastTriggeredHandler))
            {
                (_bag[0], _bag[_bag.Count - 1]) = (_bag[_bag.Count - 1], _bag[0]);
            }
        }

        private void WeightedShuffle(List<IChallengeEventHandler> list)
        {
            // Weighted shuffle without GC allocations: weighted partial selection swap
            for (int i = 0; i < list.Count - 1; i++)
            {
                float totalW = 0f;
                for (int k = i; k < list.Count; k++)
                    totalW += list[k].Weight;

                float roll = (Rng != null ? (float)Rng.NextDouble() : Random.value) * totalW;
                int chosen = list.Count - 1;
                float accum = 0f;
                for (int k = i; k < list.Count; k++)
                {
                    accum += list[k].Weight;
                    if (roll <= accum)
                    {
                        chosen = k;
                        break;
                    }
                }
                (list[i], list[chosen]) = (list[chosen], list[i]);
            }
        }

        private void StartHandler(IChallengeEventHandler handler)
        {
            if (handler == null) return;

            if (_activeHandler != null)
            {
                _activeHandler.OnReset(this);
                _activeHandler = null;
                _ctrl?.Pond?.SetWaterCausticsOverride(1f, 1f);
                EventBus<ChallengeEventEndedEvent>.Raise(new ChallengeEventEndedEvent { kind = ChallengeEventKind.None });
            }

            _activeHandler = handler;
            if (!handler.OnStart(this))
            {
                _activeHandler = null;
                return;
            }

            _eventsTriggeredInRun++;
            _lastTriggeredHandler = handler;
            _remainingTime = handler.Duration;
            _lastPostedSecond = Mathf.CeilToInt(_remainingTime);

            Vector3 anchor = handler.GetAnchorPosition(this);
            int dirHint = handler.GetDirectionHint(this);

            EventBus<ChallengeEventStartedEvent>.Raise(new ChallengeEventStartedEvent
            {
                kind = handler.Kind,
                duration = _remainingTime,
                targetSteps = handler.TargetSteps,
                sealedLaneIndex = handler.SealedLaneIndex,
                requiredSwimDirection = dirHint,
                worldPos = anchor,
                hudMeta = handler.Definition.hud,
                tutorialMeta = handler.Definition.tutorial,
            });
        }

        private void EndActiveEvent(bool resolvedEarly, float rewardDuration = 0f, int rewardStacks = 0)
        {
            var finished = _activeHandler;
            if (finished == null) return;

            Vector3 anchor = finished.GetAnchorPosition(this);
            var finishedKind = finished.Kind;
            _activeHandler = null;
            _remainingTime = 0f;
            _lastPostedSecond = -1;
            _tutorialTimerPaused = false;

            finished.OnEnd(this, resolvedEarly, rewardDuration, rewardStacks);

            if (_config != null)
            {
                float minCd = _activeSchedule.minCooldownBetweenEventsSec > 0f
                    ? _activeSchedule.minCooldownBetweenEventsSec
                    : _config.minCooldownBetweenEventsSec;
                float maxCd = _activeSchedule.minCooldownBetweenEventsSec > 0f
                    ? Mathf.Max(minCd, _activeSchedule.maxCooldownBetweenEventsSec)
                    : Mathf.Max(minCd, _config.maxCooldownBetweenEventsSec);
                float delay = Rng != null
                    ? minCd + (float)(Rng.NextDouble() * (maxCd - minCd))
                    : Random.Range(minCd, maxCd);
                _nextTriggerTime = NowUnscaled + delay;
            }

            EventBus<ChallengeEventEndedEvent>.Raise(new ChallengeEventEndedEvent
            {
                kind = finishedKind,
                resolvedEarly = resolvedEarly,
                rewardDuration = rewardDuration,
                rewardStacks = rewardStacks,
                worldPos = anchor,
            });
        }

        private void BindPondSwipeEnded()
        {
            if (_ctrl != null && _ctrl.Pond != null)
            {
                _ctrl.Pond.SwipeEnded -= OnPondSwipeEnded;
                _ctrl.Pond.SwipeEnded += OnPondSwipeEnded;
            }
        }

        private void UnbindPondSwipeEnded()
        {
            if (_ctrl != null && _ctrl.Pond != null)
            {
                _ctrl.Pond.SwipeEnded -= OnPondSwipeEnded;
            }
        }

        // ------------------------------------------------------------------ ContextMenu & Public Debug Triggers

        public void DebugTriggerEvent(ChallengeEventKind kind)
        {
            ResolveAndBuildHandlers();
            _eligibleForRun = true;
            _enabledForRun = true;
            _suspendedOnLose = false;
            _ctrl?.Pond?.AddModifier(this);
            BindPondSwipeEnded();
            for (int i = 0; i < _handlers.Count; i++)
            {
                if (_handlers[i].Kind == kind)
                {
                    StartHandler(_handlers[i]);
                    return;
                }
            }
        }

        [ContextMenu("Debug Trigger Reverse Gate")]
        public void DebugTriggerReverseGate() => DebugTriggerEvent(ChallengeEventKind.ReverseGate);

        [ContextMenu("Debug Trigger Frost Current")]
        public void DebugTriggerFrostCurrent() => DebugTriggerEvent(ChallengeEventKind.FrostCurrent);

        [ContextMenu("Debug Trigger Whirlpool Seal")]
        public void DebugTriggerWhirlpoolSeal() => DebugTriggerEvent(ChallengeEventKind.WhirlpoolSeal);

        [ContextMenu("Debug Trigger Storm Tailwind (Mat Bao)")]
        public void DebugTriggerStormTailwind() => DebugTriggerEvent(ChallengeEventKind.ShrinkingPond);
    }
}
