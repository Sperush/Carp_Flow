using System.Collections;
using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Gameplay;
using CarpFlow.RemoteConfig;
using CarpFlow.UI;
using UnityEngine;

namespace CarpFlow.Tutorial
{
    /// <summary>
    /// Runs tutorial sequences from <see cref="TutorialConfig"/>. Listens to game events only (no references
    /// from gameplay/UI code back to this class), so it can be removed without touching the rest of the game.
    /// </summary>
    public class TutorialDirector : MonoBehaviour
    {
        private const float StartDelay = 0.8f;
        private const float MinTapDelay = 0.75f;

        private TutorialConfig _cfg;
        private SaveService _save;
        private TutorialOverlay _overlay;
        private TutorialHighlighter _highlighter;
        private readonly List<Transform> _targets = new();

        private readonly List<TutorialSequence> _pending = new();
        private readonly HashSet<TutorialAdvance> _fired = new();
        private Coroutine _routine;
        private TutorialSequence _current;
        private bool _pausedByStep;
        private bool _skipRequested;
        private int _pondSwipeTicks;

        private static readonly TutorialSequence ChallengeSentinelSeq = new() { id = "__challenge_event_tutorial" };
        private ChallengeEventKind _activeChallengeEventKind;
        private bool _challengeEventCompleted;
        private bool _challengeTutorialPausedTimer;
        private bool _tutorialClockPaused;

        public bool IsRunning => _current != null;

        private void SetTutorialClockPaused(bool paused)
        {
            if (_tutorialClockPaused == paused) return;
            _tutorialClockPaused = paused;
            EventBus<TutorialStateChangedEvent>.Raise(new TutorialStateChangedEvent { active = paused });
        }

        public void Init(TutorialConfig cfg, SaveService save)
        {
            _cfg = cfg;
            _save = save;
            if (_cfg == null) return;
            _overlay = TutorialOverlay.Create(_cfg, transform);
            _overlay.Tapped += () => _fired.Add(TutorialAdvance.TapAnywhere);
            _overlay.SkipRequested += () => _skipRequested = true;
            _highlighter = new TutorialHighlighter(SortingLayer.NameToID(_cfg.sortingLayer), _cfg.highlightSortingOrder);
        }

        private void OnEnable()
        {
            EventBus<LevelStartedEvent>.Subscribe(OnLevelStarted);
            EventBus<LevelWonEvent>.Subscribe(OnLevelEnded);
            EventBus<LevelFailedEvent>.Subscribe(OnLevelFailed);
            EventBus<GameStateChangedEvent>.Subscribe(OnStateChanged);
            EventBus<FishReleasedEvent>.Subscribe(OnFishReleased);
            EventBus<TaskCompletedEvent>.Subscribe(OnTaskCompleted);
            EventBus<BoosterActivatedEvent>.Subscribe(OnBoosterActivated);
            EventBus<BoosterFinishedEvent>.Subscribe(OnBoosterFinished);
            EventBus<PondRippleSwipeEvent>.Subscribe(OnPondRippleSwiped);
            EventBus<PondDirectionReversedEvent>.Subscribe(OnPondDirectionReversed);
            EventBus<ChallengeEventStartedEvent>.Subscribe(OnChallengeEventStarted);
            EventBus<ChallengeEventEndedEvent>.Subscribe(OnChallengeEventEnded);
        }

        private void OnDisable()
        {
            SetTutorialClockPaused(false);
            EventBus<LevelStartedEvent>.Unsubscribe(OnLevelStarted);
            EventBus<LevelWonEvent>.Unsubscribe(OnLevelEnded);
            EventBus<LevelFailedEvent>.Unsubscribe(OnLevelFailed);
            EventBus<GameStateChangedEvent>.Unsubscribe(OnStateChanged);
            EventBus<FishReleasedEvent>.Unsubscribe(OnFishReleased);
            EventBus<TaskCompletedEvent>.Unsubscribe(OnTaskCompleted);
            EventBus<BoosterActivatedEvent>.Unsubscribe(OnBoosterActivated);
            EventBus<BoosterFinishedEvent>.Unsubscribe(OnBoosterFinished);
            EventBus<PondRippleSwipeEvent>.Unsubscribe(OnPondRippleSwiped);
            EventBus<PondDirectionReversedEvent>.Unsubscribe(OnPondDirectionReversed);
            EventBus<ChallengeEventStartedEvent>.Unsubscribe(OnChallengeEventStarted);
            EventBus<ChallengeEventEndedEvent>.Unsubscribe(OnChallengeEventEnded);
        }

        // ------------------------------------------------------------------ events
        private void OnFishReleased(FishReleasedEvent _)
        {
            _fired.Add(TutorialAdvance.FishReleased);
            RefreshTutorialHolds();
        }
        private void OnTaskCompleted(TaskCompletedEvent _) => _fired.Add(TutorialAdvance.TaskCompleted);
        private void OnBoosterActivated(BoosterActivatedEvent _) => _fired.Add(TutorialAdvance.BoosterActivated);
        private void OnBoosterFinished(BoosterFinishedEvent _) => _fired.Add(TutorialAdvance.BoosterFinished);
        private void OnPondRippleSwiped(PondRippleSwipeEvent _)
        {
            _pondSwipeTicks++;
            if (_pondSwipeTicks >= 5) _fired.Add(TutorialAdvance.PondSwiped);
        }
        private void OnPondDirectionReversed(PondDirectionReversedEvent _) => _fired.Add(TutorialAdvance.PondReversed);
        private void OnLevelEnded(LevelWonEvent _) => Abort();
        private void OnLevelFailed(LevelFailedEvent _) => Abort();

        private void OnChallengeEventStarted(ChallengeEventStartedEvent e)
        {
            if (_cfg == null || !RemoteKeys.TutorialEnabled.Value || _overlay == null || IsRunning) return;
            if (!e.tutorialMeta.enabled || string.IsNullOrEmpty(e.tutorialMeta.tutorialId) || IsDone(e.tutorialMeta.tutorialId)) return;

            var ctrl = Services.Get<GameController>();
            var router = Services.Get<UIRouter>();
            if (!CanEvaluateTutorials(ctrl, router)) return;

            if (_routine != null) StopCoroutine(_routine);
            _routine = StartCoroutine(RunChallengeEventTutorial(e));
        }

        private void OnChallengeEventEnded(ChallengeEventEndedEvent e)
        {
            if (_activeChallengeEventKind == ChallengeEventKind.None) return;
            if (e.kind == ChallengeEventKind.None || e.kind == _activeChallengeEventKind)
                _challengeEventCompleted = true;
        }

        private IEnumerator RunChallengeEventTutorial(ChallengeEventStartedEvent e)
        {
            _current = ChallengeSentinelSeq;
            _activeChallengeEventKind = e.kind;
            _challengeEventCompleted = false;
            _skipRequested = false;
            SetTutorialClockPaused(true);

            if (e.tutorialMeta.pauseEventTimer)
            {
                _challengeTutorialPausedTimer = true;
                EventBus<ChallengeEventTutorialStateChangedEvent>.Raise(new ChallengeEventTutorialStateChangedEvent
                {
                    active = true,
                    kind = e.kind,
                });
            }

            var ctrl = Services.Get<GameController>();
            _overlay.SetCamera(ctrl != null && ctrl.WorldCamera != null ? ctrl.WorldCamera : Camera.main);

            var loc = Localization.LocalizationManager.Instance;
            bool isVi = loc == null || loc.CurrentLanguageCode.Equals("vi", System.StringComparison.OrdinalIgnoreCase);
            string fallback = isVi ? e.tutorialMeta.fallbackMessageVi : e.tutorialMeta.fallbackMessageEn;
            string rawOrLocMsg = !string.IsNullOrEmpty(e.tutorialMeta.messageLocKey)
                && loc != null
                && !string.Equals(loc.Get(e.tutorialMeta.messageLocKey), e.tutorialMeta.messageLocKey, System.StringComparison.Ordinal)
                ? e.tutorialMeta.messageLocKey
                : fallback;

            int handSwipeDir = e.tutorialMeta.handMode switch
            {
                CarpFlow.Data.ChallengeEventTutorialHandMode.SwipeCircle360 => 2,
                CarpFlow.Data.ChallengeEventTutorialHandMode.SwipeFollowDirection => e.requiredSwimDirection >= 0 ? 1 : -1,
                _ => 0,
            };
            bool showHand = e.tutorialMeta.handMode != CarpFlow.Data.ChallengeEventTutorialHandMode.None;
            bool visible = e.tutorialMeta.dimBackground || showHand || !string.IsNullOrEmpty(rawOrLocMsg);

            if (visible)
            {
                _overlay.Present(rawOrLocMsg, e.tutorialMeta.dimBackground, showHand, tapAnywhere: false);
                Services.Get<Core.IFeedbackService>()?.Play(FeedbackId.UI_TUTORIAL_PROMPT);
            }
            else
            {
                _overlay.Hide();
            }

            const float initialLockSec = 0.45f;
            float t = 0f;
            while (!_skipRequested && !_challengeEventCompleted)
            {
                if (visible)
                {
                    _overlay.SetInputLocked(t < initialLockSec);
                    bool found = TutorialTargets.TryResolveChallengeEventTarget(
                        e.tutorialMeta.targetKind, e.kind, e.sealedLaneIndex, out var rect, _targets);
                    bool dim = e.tutorialMeta.dimBackground && found;
                    _overlay.SetDimEnabled(dim);
                    _overlay.SetHandSwipeDirection(handSwipeDir);
                    _overlay.SetTarget(found ? rect : (Rect?)null, e.tutorialMeta.padding);
                    if (!dim) _targets.Clear();
                    _highlighter.Set(_targets);
                }

                t += Time.unscaledDeltaTime;
                yield return null;
            }

            _highlighter?.Clear();
            _overlay.Hide();

            var endedKind = _activeChallengeEventKind;
            _activeChallengeEventKind = ChallengeEventKind.None;
            _challengeEventCompleted = false;
            _current = null;
            _routine = null;
            SetTutorialClockPaused(false);

            if (_challengeTutorialPausedTimer)
            {
                _challengeTutorialPausedTimer = false;
                EventBus<ChallengeEventTutorialStateChangedEvent>.Raise(new ChallengeEventTutorialStateChangedEvent
                {
                    active = false,
                    kind = endedKind,
                });
            }

            MarkDone(e.tutorialMeta.tutorialId);
            EventBus<TutorialCompletedEvent>.Raise(new TutorialCompletedEvent
            {
                id = e.tutorialMeta.tutorialId,
                skipped = _skipRequested,
            });
        }

        private void OnStateChanged(GameStateChangedEvent e)
        {
            if (e.state == GameState.Targeting) _fired.Add(TutorialAdvance.BoosterTargeting);
            if (e.state is GameState.Idle or GameState.Won or GameState.Lost) Abort();
        }

        private void OnLevelStarted(LevelStartedEvent e)
        {
            Abort();
            if (_cfg == null || !RemoteKeys.TutorialEnabled.Value || _overlay == null) return;

            var ctrl = Services.Get<GameController>();
            if (ctrl != null && ctrl.ActiveChallengeStage > 0) return;
            foreach (var seq in _cfg.sequences)
            {
                if (IsEligible(seq, e.level, ctrl)) _pending.Add(seq);
            }
            RefreshTutorialHolds();
            if (_pending.Count > 0) _routine = StartCoroutine(RunQueue());
        }

        // ------------------------------------------------------------------ flow
        private bool IsEligible(TutorialSequence seq, int level, GameController ctrl)
        {
            if (seq == null || !seq.enabled || seq.steps.Count == 0 || IsDone(seq.id)) return false;
            switch (seq.trigger)
            {
                case TutorialTrigger.AtLevel:
                    return level == seq.level || (seq.id == "pond_swipe" && level >= seq.level);
                case TutorialTrigger.FirstMechanic:
                    return level >= seq.level && TutorialTargets.LevelHas(ctrl, seq.mechanic);
                case TutorialTrigger.BoosterIntro:
                    var def = GameServices.Config != null ? GameServices.Config.boosters.Get(seq.booster) : null;
                    return def != null && level >= def.unlockLevel;
                default:
                    return false;
            }
        }

        private IEnumerator RunQueue()
        {
            yield return new WaitForSecondsRealtime(StartDelay);
            while (_pending.Count > 0)
            {
                TutorialSequence seq;
                while (!TryPopReadySequence(out seq))
                {
                    if (_pending.Count == 0) break;
                    yield return null;
                }
                if (seq == null) break;
                RefreshTutorialHolds();
                yield return RunSequence(seq);
            }
            RefreshTutorialHolds();
            _routine = null;
        }

        private bool TryPopReadySequence(out TutorialSequence seq)
        {
            RefreshTutorialHolds();
            var ctrl = Services.Get<GameController>();
            var router = Services.Get<UIRouter>();
            if (CanEvaluateTutorials(ctrl, router))
            {
                for (int i = 0; i < _pending.Count; i++)
                {
                    if (!CanStartNow(_pending[i], ctrl)) continue;
                    seq = _pending[i];
                    _pending.RemoveAt(i);
                    return true;
                }
            }
            seq = null;
            return false;
        }

        private static bool IsMagneticSchoolSequence(TutorialSequence seq) =>
            seq != null && ((seq.trigger == TutorialTrigger.FirstMechanic && seq.mechanic == TutorialMechanic.MagneticSchool)
                            || (seq.steps.Count > 0 && seq.steps[0].target == TutorialTargetKind.MagneticSchool));

        private static bool CanEvaluateTutorials(GameController ctrl, UIRouter router) =>
            ctrl != null && ctrl.State == GameState.Playing && ctrl.ActiveBooster == null
            && (router == null || !router.AnyPopupOpen());

        private static bool CanStartNow(TutorialSequence seq, GameController ctrl)
        {
            if (seq.trigger == TutorialTrigger.BoosterIntro && !BoosterUsable(ctrl, seq.booster)) return false;
            if (IsMagneticSchoolSequence(seq) && !TutorialTargets.IsMagneticSchoolAtHeadReady(ctrl)) return false;
            if (seq.steps.Count > 0 && seq.steps[0].advance is TutorialAdvance.PondSwiped or TutorialAdvance.PondReversed)
                return ctrl.Pond != null && ctrl.Pond.Fish != null && ctrl.Pond.Fish.Count > 0;
            return true;
        }

        private void RefreshTutorialHolds()
        {
            var ctrl = Services.Get<GameController>();
            if (ctrl?.Lanes == null) return;

            bool holdMagnetic = false;
            for (int i = 0; i < _pending.Count; i++)
            {
                if (IsMagneticSchoolSequence(_pending[i]))
                {
                    holdMagnetic = true;
                    break;
                }
            }

            foreach (var lane in ctrl.Lanes)
            {
                if (lane == null) continue;
                lane.HoldHeadForTutorial = holdMagnetic
                    && lane.Head != null
                    && lane.Head.LinkedSchoolCount > 1
                    && lane.Head.State == FishState.Lane;
            }
        }

        private static bool BoosterUsable(GameController ctrl, BoosterId id)
        {
            var b = Booster.Create(id);
            if (b == null) return false;
            b.Bind(ctrl);
            if (b.CannotUseReason() != null) return false;
            if (id == BoosterId.RainbowFish && ctrl != null && ctrl.Pond != null && ctrl.Pond.Fish != null)
            {
                int candidates = 0;
                foreach (var f in ctrl.Pond.Fish)
                {
                    if (f != null && !f.IsRainbow && f.State == FishState.Pond) candidates++;
                }
                int totalAvailable = candidates;
                if (ctrl.Lanes != null)
                {
                    foreach (var l in ctrl.Lanes) totalAvailable += l.TotalCount;
                }
                int target = GameServices.Config?.boosters != null
                    ? Mathf.Max(1, GameServices.Config.boosters.rainbowFishCount)
                    : 3;
                if (candidates < Mathf.Min(target, Mathf.Max(1, totalAvailable))) return false;
            }
            return true;
        }

        private IEnumerator RunSequence(TutorialSequence seq)
        {
            _current = seq;
            _skipRequested = false;
            if (seq.trigger == TutorialTrigger.BoosterIntro) GrantBoosterIfEmpty(seq);

            foreach (var step in seq.steps)
            {
                yield return RunStep(seq, step);
                if (_skipRequested) break;
            }

            EndStep();
            _overlay.Hide();
            SetTutorialClockPaused(false);
            MarkDone(seq.id);
            EventBus<TutorialCompletedEvent>.Raise(new TutorialCompletedEvent { id = seq.id, skipped = _skipRequested });
            _current = null;
        }

        private IEnumerator RunStep(TutorialSequence seq, TutorialStep step)
        {
            _fired.Clear();
            _pondSwipeTicks = 0;
            var ctrl = Services.Get<GameController>();

            if (step.advance is TutorialAdvance.PondSwiped or TutorialAdvance.PondReversed)
            {
                while (ctrl != null && (ctrl.Pond == null || ctrl.Pond.Fish == null || ctrl.Pond.Fish.Count == 0))
                {
                    SetTutorialClockPaused(false);
                    _overlay.Hide();
                    yield return null;
                }
            }

            SetTutorialClockPaused(true);
            if (step.pauseGame && ctrl != null && ctrl.State == GameState.Playing)
            {
                ctrl.SetPaused(true);
                _pausedByStep = true;
            }

            bool suppressCheckpoint =
                step.advance is TutorialAdvance.PondSwiped or TutorialAdvance.PondReversed ||
                step.target == TutorialTargetKind.PondFish ||
                (seq.trigger == TutorialTrigger.BoosterIntro && seq.booster == BoosterId.RainbowFish);
            if (ctrl?.Pond != null) ctrl.Pond.SuppressCheckpoint = suppressCheckpoint;

            string anchorKey = Format(step.anchorKey, seq);
            bool tapAnywhere = step.advance == TutorialAdvance.TapAnywhere;
            bool visible = tapAnywhere || step.dim || step.showHand || !string.IsNullOrEmpty(step.message);
            _overlay.SetCamera(ctrl != null && ctrl.WorldCamera != null ? ctrl.WorldCamera : Camera.main);
            string rawMsg = step.message;
            var manager = Localization.LocalizationManager.Instance;
            string localizedMsg = manager != null ? manager.Get(rawMsg) : rawMsg;
            string formattedMsg = Format(localizedMsg, seq);
            if (visible)
            {
                _overlay.Present(formattedMsg, step.dim, step.showHand, tapAnywhere);
                Services.Get<Core.IFeedbackService>()?.Play(FeedbackId.UI_TUTORIAL_PROMPT);
            }
            else _overlay.Hide();

            float minDelay = !string.IsNullOrEmpty(step.message) && step.advance is not (TutorialAdvance.Delay or TutorialAdvance.BoosterTargeting)
                ? (_cfg != null ? Mathf.Max(0.5f, _cfg.minAdvanceDelay) : MinTapDelay)
                : 0f;

            float t = 0f;
            while (!_skipRequested)
            {
                bool locked = t < minDelay;
                if (visible) _overlay.SetInputLocked(locked);
                if (locked)
                {
                    _fired.Clear();
                    _pondSwipeTicks = 0;
                }
                else if (t > 0f && (IsComplete(step, t, minDelay) || (step.timeout > 0f && t >= step.timeout)))
                {
                    break;
                }

                if (visible)
                {
                    bool found = TutorialTargets.TryResolve(step, anchorKey, out var rect, _targets);
                    // Never lock the screen on a target that doesn't exist (would soft-lock the player).
                    bool needsTarget = step.target != TutorialTargetKind.None && !tapAnywhere;
                    bool boosterReady = seq.trigger != TutorialTrigger.BoosterIntro
                                        || step.advance != TutorialAdvance.BoosterActivated
                                        || ctrl == null || BoosterUsable(ctrl, seq.booster);
                    bool dim = step.dim && boosterReady && (found || !needsTarget);
                    _overlay.SetDimEnabled(dim);

                    Rect? bubbleRect = step.target == TutorialTargetKind.PondFish && TutorialTargets.TryGetPondScreenRect(out var pondRect)
                        ? (Rect?)pondRect
                        : null;
                    int swipeDir = 0;
                    if (step.advance == TutorialAdvance.PondSwiped)
                        swipeDir = ctrl?.Pond != null ? ctrl.Pond.SwimDirection : 1;
                    else if (step.advance == TutorialAdvance.PondReversed)
                        swipeDir = ctrl?.Pond != null ? -ctrl.Pond.SwimDirection : -1;
                    _overlay.SetHandSwipeDirection(swipeDir);

                    _overlay.SetTarget(found ? rect : (Rect?)null, step.padding, bubbleRect);
                    if (!dim) _targets.Clear();
                    _highlighter.Set(_targets);
                }

                if (IsComplete(step, t, minDelay)) break;
                if (step.timeout > 0f && t >= step.timeout) break;
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            EndStep();
        }

        private bool IsComplete(TutorialStep step, float t, float minDelay)
        {
            switch (step.advance)
            {
                case TutorialAdvance.TapAnywhere:
                    return t >= minDelay && _fired.Contains(TutorialAdvance.TapAnywhere);
                case TutorialAdvance.Delay:
                    return t >= step.delay;
                case TutorialAdvance.BoosterTargeting:
                    var ctrl = Services.Get<GameController>();
                    return _fired.Contains(step.advance) || (ctrl != null && ctrl.State == GameState.Targeting);
                default:
                    return t >= minDelay && _fired.Contains(step.advance);
            }
        }

        private void EndStep()
        {
            _highlighter?.Clear();
            var ctrl = Services.Get<GameController>();
            if (ctrl?.Pond != null) ctrl.Pond.SuppressCheckpoint = false;
            RefreshTutorialHolds();
            if (!_pausedByStep) return;
            _pausedByStep = false;
            ctrl?.SetPaused(false);
        }

        /// <summary>Stops any running / queued tutorial (used by editor tools such as the action log replay).</summary>
        public void AbortAll() => Abort();

        private void Abort()
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            _pending.Clear();
            _current = null;
            _pausedByStep = false; // the level is ending / restarting – don't touch its pause state
            var abortedKind = _activeChallengeEventKind;
            _activeChallengeEventKind = ChallengeEventKind.None;
            _challengeEventCompleted = false;
            SetTutorialClockPaused(false);
            if (_challengeTutorialPausedTimer)
            {
                _challengeTutorialPausedTimer = false;
                EventBus<ChallengeEventTutorialStateChangedEvent>.Raise(new ChallengeEventTutorialStateChangedEvent
                {
                    active = false,
                    kind = abortedKind,
                });
            }
            var ctrl = Services.Get<GameController>();
            if (ctrl?.Pond != null) ctrl.Pond.SuppressCheckpoint = false;
            RefreshTutorialHolds();
            _highlighter?.Clear();
            if (_overlay != null) _overlay.Hide();
        }

        // ------------------------------------------------------------------ helpers
        private static void GrantBoosterIfEmpty(TutorialSequence seq)
        {
            if (seq.grantBoosterIfEmpty <= 0) return;
            var eco = Services.Get<EconomyService>();
            if (eco != null && eco.GetBooster(seq.booster) <= 0) eco.AddBooster(seq.booster, seq.grantBoosterIfEmpty, Placements.Tutorial);
        }

        private static string Format(string text, TutorialSequence seq)
        {
            if (string.IsNullOrEmpty(text) || !text.Contains("{booster")) return text;
            var def = GameServices.Config != null ? GameServices.Config.boosters.Get(seq.booster) : null;
            var manager = Localization.LocalizationManager.Instance;
            string bName = def != null ? (manager != null ? manager.Get(def.displayName) : def.displayName) : seq.booster.ToString();
            return text.Replace("{boosterName}", bName)
                       .Replace("{booster}", seq.booster.ToString());
        }

        private bool IsDone(string id) => _save?.Data != null && _save.Data.tutorialsDone.Contains(id);

        private void MarkDone(string id)
        {
            if (_save?.Data == null || string.IsNullOrEmpty(id) || _save.Data.tutorialsDone.Contains(id)) return;
            _save.Data.tutorialsDone.Add(id);
            _save.Save();
        }

#if UNITY_EDITOR
        [ContextMenu("Reset All Tutorials")]
        private void ResetAll()
        {
            if (_save?.Data == null) return;
            _save.Data.tutorialsDone.Clear();
            _save.Save();
            Debug.Log("[Tutorial] progress reset");
        }
#endif
    }
}
