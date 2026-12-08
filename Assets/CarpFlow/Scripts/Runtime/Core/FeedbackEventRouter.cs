using CarpFlow.Gameplay;
using UnityEngine;

namespace CarpFlow.Core
{
    /// <summary>
    /// Pure Event-Driven Audio &amp; Haptics Coordinator.
    /// Subscribes exclusively to <see cref="EventBus{T}"/> / <see cref="GameEventBus"/> signals and drives
    /// <see cref="FeedbackService"/> + Adaptive BGM State transitions using parameters from <see cref="FeedbackConfig"/>.
    /// Gameplay and UI scripts never need to reference audio clips, pitches, volumes, or haptic hardware APIs.
    /// </summary>
    public sealed class FeedbackEventRouter : MonoBehaviour
    {
        private FeedbackService _feedback;

        private GameState _gameState = GameState.Idle;
        private bool _inGameplay;
        private bool _codexOpen;
        private bool _feverActive;
        private float _feverEndTime = -1f;
        private float _climaxHoldUntil = -1f;

        private int _ascendCombo;
        private float _lastAscendTime = -100f;

        private int _dangerLevel;
        private int _nextGraceTickIndex;
        private float _reviveBgmResumeAt = -1f;

        public void Init(FeedbackService feedback)
        {
            _feedback = feedback;
            SubscribeAll();
        }

        private void OnDestroy()
        {
            UnsubscribeAll();
        }

        private void SubscribeAll()
        {
            // Explicit decoupled feedback & BGM requests
            EventBus<FeedbackRequestEvent>.Subscribe(OnFeedbackRequest);
            EventBus<FeedbackCancelEvent>.Subscribe(OnFeedbackCancel);
            EventBus<BgmStateRequestEvent>.Subscribe(OnBgmStateRequest);

            // System & User Settings
            EventBus<SettingsChangedEvent>.Subscribe(OnSettingsChanged);
            EventBus<AppPausedEvent>.Subscribe(OnAppPaused);

            // UI & Navigation
            EventBus<ScreenShownEvent>.Subscribe(OnScreenShown);
            EventBus<GameSpeedChangedEvent>.Subscribe(OnGameSpeedChanged);
            EventBus<ToastEvent>.Subscribe(OnToast);

            // Core Gameplay Loop
            EventBus<LevelStartedEvent>.Subscribe(OnLevelStarted);
            EventBus<DifficultyAlertShownEvent>.Subscribe(OnDifficultyAlert);
            EventBus<GameStateChangedEvent>.Subscribe(OnGameStateChanged);
            EventBus<LevelRevivedEvent>.Subscribe(OnLevelRevived);
            EventBus<LaneTappedEvent>.Subscribe(OnLaneTapped);
            EventBus<FishReleasedEvent>.Subscribe(OnFishReleased);
            EventBus<FishPreClaimedEvent>.Subscribe(OnFishPreClaimed);
            EventBus<FishLandedInPondEvent>.Subscribe(OnFishLandedInPond);
            EventBus<FishSentToGateEvent>.Subscribe(OnFishSentToGate);
            EventBus<DragonAscensionSpawnedEvent>.Subscribe(OnDragonAscensionSpawned);
            EventBus<TaskCompletedEvent>.Subscribe(OnTaskCompleted);
            EventBus<HintNudgedEvent>.Subscribe(OnHintNudged);

            // Mechanics, Pond Modifiers & Boosters
            EventBus<PondDirectionReversedEvent>.Subscribe(OnPondDirectionReversed);
            EventBus<PondColorFusedEvent>.Subscribe(OnPondColorFused);
            EventBus<LaneMechanicFeedbackEvent>.Subscribe(OnLaneMechanicFeedback);
            EventBus<BoosterActivatedEvent>.Subscribe(OnBoosterActivated);
            EventBus<BoosterUsedEvent>.Subscribe(OnBoosterUsed);
            EventBus<BoosterFinishedEvent>.Subscribe(OnBoosterFinished);

            // Combo / Fever & Danger
            EventBus<FeverModeChangedEvent>.Subscribe(OnFeverModeChanged);
            EventBus<PondDangerStateChangedEvent>.Subscribe(OnPondDangerStateChanged);

            // Results & Meta
            EventBus<VictoryStarShownEvent>.Subscribe(OnVictoryStarShown);
            EventBus<CurrencyFlyLandedEvent>.Subscribe(OnCurrencyFlyLanded);
            EventBus<SpinWheelPegTickEvent>.Subscribe(OnSpinWheelPegTick);
            EventBus<IapPurchaseEvent>.Subscribe(OnIapPurchase);
        }

        private void UnsubscribeAll()
        {
            EventBus<FeedbackRequestEvent>.Unsubscribe(OnFeedbackRequest);
            EventBus<FeedbackCancelEvent>.Unsubscribe(OnFeedbackCancel);
            EventBus<BgmStateRequestEvent>.Unsubscribe(OnBgmStateRequest);

            EventBus<SettingsChangedEvent>.Unsubscribe(OnSettingsChanged);
            EventBus<AppPausedEvent>.Unsubscribe(OnAppPaused);

            EventBus<ScreenShownEvent>.Unsubscribe(OnScreenShown);
            EventBus<GameSpeedChangedEvent>.Unsubscribe(OnGameSpeedChanged);
            EventBus<ToastEvent>.Unsubscribe(OnToast);

            EventBus<LevelStartedEvent>.Unsubscribe(OnLevelStarted);
            EventBus<DifficultyAlertShownEvent>.Unsubscribe(OnDifficultyAlert);
            EventBus<GameStateChangedEvent>.Unsubscribe(OnGameStateChanged);
            EventBus<LevelRevivedEvent>.Unsubscribe(OnLevelRevived);
            EventBus<LaneTappedEvent>.Unsubscribe(OnLaneTapped);
            EventBus<FishReleasedEvent>.Unsubscribe(OnFishReleased);
            EventBus<FishPreClaimedEvent>.Unsubscribe(OnFishPreClaimed);
            EventBus<FishLandedInPondEvent>.Unsubscribe(OnFishLandedInPond);
            EventBus<FishSentToGateEvent>.Unsubscribe(OnFishSentToGate);
            EventBus<DragonAscensionSpawnedEvent>.Unsubscribe(OnDragonAscensionSpawned);
            EventBus<TaskCompletedEvent>.Unsubscribe(OnTaskCompleted);
            EventBus<HintNudgedEvent>.Unsubscribe(OnHintNudged);

            EventBus<PondDirectionReversedEvent>.Unsubscribe(OnPondDirectionReversed);
            EventBus<PondColorFusedEvent>.Unsubscribe(OnPondColorFused);
            EventBus<LaneMechanicFeedbackEvent>.Unsubscribe(OnLaneMechanicFeedback);
            EventBus<BoosterActivatedEvent>.Unsubscribe(OnBoosterActivated);
            EventBus<BoosterUsedEvent>.Unsubscribe(OnBoosterUsed);
            EventBus<BoosterFinishedEvent>.Unsubscribe(OnBoosterFinished);

            EventBus<FeverModeChangedEvent>.Unsubscribe(OnFeverModeChanged);
            EventBus<PondDangerStateChangedEvent>.Unsubscribe(OnPondDangerStateChanged);

            EventBus<VictoryStarShownEvent>.Unsubscribe(OnVictoryStarShown);
            EventBus<CurrencyFlyLandedEvent>.Unsubscribe(OnCurrencyFlyLanded);
            EventBus<SpinWheelPegTickEvent>.Unsubscribe(OnSpinWheelPegTick);
            EventBus<IapPurchaseEvent>.Unsubscribe(OnIapPurchase);
        }

        private void Update()
        {
            if (_feedback == null || _feedback.RuntimeData == null) return;
            float now = Time.unscaledTime;

            // Auto-expire Fever state after its configured duration if no explicit Fever end event was emitted
            if (_feverActive && _feverEndTime > 0f && now >= _feverEndTime)
            {
                _feverActive = false;
                _feverEndTime = -1f;
                _climaxHoldUntil = now + _feedback.RuntimeData.Mixer.climaxExitHoldSec;
                _feedback.Play(FeedbackId.SFX_COMBO_FEVER_END);
                RefreshAdaptiveGameplayBgm();
            }
            else if (_climaxHoldUntil > 0f && now >= _climaxHoldUntil)
            {
                _climaxHoldUntil = -1f;
                RefreshAdaptiveGameplayBgm();
            }

            if (_reviveBgmResumeAt > 0f && now >= _reviveBgmResumeAt)
            {
                _reviveBgmResumeAt = -1f;
                if (_inGameplay && _gameState == GameState.Playing)
                    RefreshAdaptiveGameplayBgm();
            }
        }

        // ------------------------------------------------------------------
        // Explicit Requests & System Handlers
        // ------------------------------------------------------------------

        private void OnFeedbackRequest(FeedbackRequestEvent e)
        {
            if (_feedback == null) return;
            if (e.id != FeedbackId.None)
            {
                if (e.delaySec > 0.001f)
                    _feedback.PlayDelayed(e.id, e.delaySec, e.context);
                else
                    _feedback.Play(e.id, e.context);
            }
            else if (!string.IsNullOrEmpty(e.customKey))
            {
                _feedback.PlayByKey(e.customKey, e.context);
            }
        }

        private void OnFeedbackCancel(FeedbackCancelEvent e) => _feedback?.StopFeedback(e.id);

        private void OnBgmStateRequest(BgmStateRequestEvent e) => _feedback?.SetBgmState(e.state, e.immediate);

        private void OnSettingsChanged(SettingsChangedEvent e) => _feedback?.SyncSettingsFromSave();

        private void OnAppPaused(AppPausedEvent e) => _feedback?.NotifyApplicationPaused(e.paused);

        // ------------------------------------------------------------------
        // Navigation & UI Handlers
        // ------------------------------------------------------------------

        private void OnScreenShown(ScreenShownEvent e)
        {
            if (_feedback == null || string.IsNullOrEmpty(e.screen)) return;

            switch (e.screen)
            {
                case "HomeScreen":
                    _inGameplay = false;
                    _codexOpen = false;
                    _feverActive = false;
                    _dangerLevel = 0;
                    _feedback.SetFocusMode(false);
                    _feedback.SetDangerOverlay(0, 0f);
                    _feedback.SetRitualDuck(false);
                    _feedback.SetBgmState(BgmStateId.BGM_MENU_ZEN);
                    break;

                case "FishCollectionPanel":
                    _codexOpen = true;
                    _feedback.SetBgmState(BgmStateId.BGM_CODEX_SANCTUARY);
                    break;

                case "GameHUD":
                    _inGameplay = true;
                    _codexOpen = false;
                    RefreshAdaptiveGameplayBgm();
                    break;
            }
        }

        public void NotifyCodexClosed()
        {
            if (!_codexOpen) return;
            _codexOpen = false;
            _feedback?.SetRitualDuck(false);
            if (!_inGameplay)
                _feedback?.SetBgmState(BgmStateId.BGM_MENU_ZEN);
        }

        private void OnGameSpeedChanged(GameSpeedChangedEvent e)
        {
            if (_feedback == null) return;
            _feedback.SetFastSpeedMode(e.fast);
            _feedback.Play(FeedbackId.UI_SPEED_TOGGLE, FeedbackContext.WithToggle(e.fast));
        }

        private void OnToast(ToastEvent e) => _feedback?.Play(FeedbackId.UI_TOAST_POP);

        // ------------------------------------------------------------------
        // Core Gameplay Loop Handlers
        // ------------------------------------------------------------------

        private void OnLevelStarted(LevelStartedEvent e)
        {
            if (_feedback == null) return;

            _inGameplay = true;
            _feverActive = false;
            _feverEndTime = -1f;
            _climaxHoldUntil = -1f;
            _reviveBgmResumeAt = -1f;
            _ascendCombo = 0;
            _lastAscendTime = -100f;
            _dangerLevel = 0;
            _nextGraceTickIndex = 0;

            _feedback.StopFeedback(FeedbackId.SFX_DANGER_GRACE_TICK);
            _feedback.SetDangerOverlay(0, 0f);
            _feedback.SetFocusMode(false);
            _feedback.SetBgmState(BgmStateId.BGM_GAME_FLOW);
            _feedback.Play(FeedbackId.SFX_CORE_LEVEL_START);
        }

        private void OnDifficultyAlert(DifficultyAlertShownEvent e)
        {
            if (_feedback?.RuntimeData == null || e.difficulty == LevelDifficulty.Normal) return;
            float pitch = e.difficulty == LevelDifficulty.SuperHard
                ? _feedback.RuntimeData.Mixer.superHardAlertPitchMultiplier
                : 1f;
            _feedback.Play(FeedbackId.SFX_CORE_DIFFICULTY_ALERT, FeedbackContext.WithPitch(pitch));
        }

        private void OnGameStateChanged(GameStateChangedEvent e)
        {
            if (_feedback?.RuntimeData == null) return;
            _gameState = e.state;

            if (e.state == GameState.Idle)
            {
                _feedback.StopFeedback(FeedbackId.SFX_DANGER_GRACE_TICK);
                _feedback.SetFocusMode(false);
                _feedback.SetDangerOverlay(0, 0f);
                return;
            }

            if (e.state == GameState.Won)
            {
                _feverActive = false;
                _dangerLevel = 0;
                _feedback.StopFeedback(FeedbackId.SFX_DANGER_GRACE_TICK);
                _feedback.SetFocusMode(false);
                _feedback.SetDangerOverlay(0, 0f);
                _feedback.SetBgmState(BgmStateId.BGM_RESULT_WIN);
                _feedback.Play(FeedbackId.SFX_RESULT_WIN_FANFARE);
                _feedback.PlayDelayed(FeedbackId.SFX_RESULT_CONFETTI_BURST, _feedback.RuntimeData.Mixer.confettiDelayAfterWinSec);
                return;
            }

            if (e.state == GameState.Lost)
            {
                _feverActive = false;
                _dangerLevel = 0;
                _feedback.StopFeedback(FeedbackId.SFX_DANGER_GRACE_TICK);
                _feedback.SetFocusMode(false);
                _feedback.SetDangerOverlay(0, 0f);
                _feedback.SetBgmState(BgmStateId.BGM_RESULT_LOSE);
                _feedback.Play(FeedbackId.SFX_RESULT_LOSE_SIGH);
                return;
            }

            bool focused = e.state is GameState.Paused or GameState.Targeting;
            _feedback.SetFocusMode(focused);

            if (_inGameplay)
                RefreshAdaptiveGameplayBgm();
        }

        private void OnLevelRevived(LevelRevivedEvent e)
        {
            if (_feedback?.RuntimeData == null) return;
            _dangerLevel = 0;
            _nextGraceTickIndex = 0;
            _feedback.StopFeedback(FeedbackId.SFX_DANGER_GRACE_TICK);
            _feedback.SetDangerOverlay(0, 0f);
            _feedback.Play(FeedbackId.SFX_RESULT_REVIVE_BLESS);
            _reviveBgmResumeAt = Time.unscaledTime + _feedback.RuntimeData.Mixer.reviveBgmResumeDelaySec;
        }

        private void OnLaneTapped(LaneTappedEvent e)
        {
            if (_feedback == null) return;
            switch (e.result)
            {
                case LaneTapResult.Locked:
                    _feedback.Play(FeedbackId.SFX_MECH_LANE_LOCKED);
                    break;
                case LaneTapResult.PondFull:
                    _feedback.Play(FeedbackId.SFX_DANGER_POND_FULL_TAP);
                    break;
            }
        }

        private void OnFishReleased(FishReleasedEvent e) => _feedback?.Play(FeedbackId.SFX_CORE_FISH_TAP);

        private void OnFishPreClaimed(FishPreClaimedEvent e) => _feedback?.Play(FeedbackId.SFX_CORE_PRECLAIM_SPARK);

        private void OnFishLandedInPond(FishLandedInPondEvent e)
        {
            if (e.laneIndex < 0) return;
            _feedback?.Play(FeedbackId.SFX_CORE_POND_SPLASH);
        }

        private void OnFishSentToGate(FishSentToGateEvent e)
        {
            if (_feedback?.RuntimeData == null) return;

            float now = Time.unscaledTime;
            var mixer = _feedback.RuntimeData.Mixer;
            if (now - _lastAscendTime > mixer.ascendComboWindowSec)
                _ascendCombo = 0;

            int step = _ascendCombo;
            _ascendCombo++;
            _lastAscendTime = now;

            _feedback.Play(FeedbackId.SFX_COMBO_ASCEND_CHAIN, FeedbackContext.WithStep(step));

            if (_ascendCombo >= mixer.climaxComboThreshold)
            {
                _climaxHoldUntil = Mathf.Max(_climaxHoldUntil, now + mixer.ascendComboWindowSec);
                RefreshAdaptiveGameplayBgm();
            }
        }

        private void OnDragonAscensionSpawned(DragonAscensionSpawnedEvent e)
        {
            if (_feedback?.RuntimeData == null) return;
            _feedback.Play(FeedbackId.SFX_CORE_DRAGON_ASCEND);
        }

        private void OnTaskCompleted(TaskCompletedEvent e) => _feedback?.Play(FeedbackId.SFX_CORE_TASK_COMPLETE);

        private void OnHintNudged(HintNudgedEvent e) => _feedback?.Play(FeedbackId.SFX_CORE_HINT_NUDGE);

        // ------------------------------------------------------------------
        // Mechanics, Modifiers & Boosters Handlers
        // ------------------------------------------------------------------

        private void OnPondDirectionReversed(PondDirectionReversedEvent e)
        {
            _feedback?.Play(FeedbackId.SFX_CORE_POND_REVERSE, FeedbackContext.WithDirection(e.swimDirection));
        }

        private void OnPondColorFused(PondColorFusedEvent e) => _feedback?.Play(FeedbackId.SFX_MECH_COLOR_FUSION);

        private void OnLaneMechanicFeedback(LaneMechanicFeedbackEvent e)
        {
            if (_feedback == null || e.id == FeedbackId.None) return;
            FeedbackContext ctx = e.hasToggleState
                ? FeedbackContext.WithToggle(e.toggleState)
                : FeedbackContext.WithStep(e.stepIndex);
            _feedback.Play(e.id, ctx);
        }

        private void OnBoosterActivated(BoosterActivatedEvent e)
        {
            if (_feedback == null) return;
            _feedback.StopFeedback(FeedbackId.SFX_DANGER_GRACE_TICK);
            _feedback.Play(FeedbackId.SFX_BOOST_TARGET_START);
        }

        private void OnBoosterUsed(BoosterUsedEvent e)
        {
            if (_feedback == null) return;
            switch (e.id)
            {
                case BoosterId.DragonStorm:
                    _feedback.Play(FeedbackId.SFX_BOOST_DRAGON_STORM);
                    break;
                case BoosterId.RainbowFish:
                    _feedback.Play(FeedbackId.SFX_BOOST_RAINBOW_BLESS);
                    break;
                case BoosterId.Vortex:
                    _feedback.Play(FeedbackId.SFX_BOOST_VORTEX_SWIRL);
                    break;
            }
        }

        private void OnBoosterFinished(BoosterFinishedEvent e)
        {
            if (_feedback == null) return;
            if (!e.applied)
                _feedback.Play(FeedbackId.UI_POPUP_CLOSE);
            RefreshAdaptiveGameplayBgm();
        }

        // ------------------------------------------------------------------
        // Combo / Fever & Danger Handlers
        // ------------------------------------------------------------------

        private void OnFeverModeChanged(FeverModeChangedEvent e)
        {
            if (_feedback?.RuntimeData == null) return;
            var mixer = _feedback.RuntimeData.Mixer;

            if (e.active)
            {
                _feverActive = true;
                _feverEndTime = Time.unscaledTime + Mathf.Max(0.1f, e.remainingTime);
                _climaxHoldUntil = _feverEndTime + mixer.climaxExitHoldSec;
                _feedback.Play(FeedbackId.SFX_COMBO_FEVER_IGNITE);
                RefreshAdaptiveGameplayBgm();
                return;
            }

            if (_feverActive)
            {
                _feverActive = false;
                _feverEndTime = -1f;
                _climaxHoldUntil = Time.unscaledTime + mixer.climaxExitHoldSec;
                _feedback.Play(FeedbackId.SFX_COMBO_FEVER_END);
                RefreshAdaptiveGameplayBgm();
                return;
            }

            if (e.stacks >= mixer.pearlChargeMinStack)
            {
                int chargeStep = e.stacks - mixer.pearlChargeMinStack;
                _feedback.Play(FeedbackId.SFX_COMBO_PEARL_CHARGE, FeedbackContext.WithStep(chargeStep));
            }
        }

        private void OnPondDangerStateChanged(PondDangerStateChangedEvent e)
        {
            if (_feedback?.RuntimeData == null) return;
            var mixer = _feedback.RuntimeData.Mixer;

            int prevDanger = _dangerLevel;
            _dangerLevel = e.dangerLevel;
            _feedback.SetDangerOverlay(e.dangerLevel, e.loseProgress);

            if (e.dangerLevel < 2)
            {
                _nextGraceTickIndex = 0;
                if (prevDanger == 2)
                    _feedback.StopFeedback(FeedbackId.SFX_DANGER_GRACE_TICK);
            }

            if (prevDanger == 0 && e.dangerLevel == 1)
            {
                _feedback.Play(FeedbackId.SFX_DANGER_LAST_SLOT);
            }
            else if (e.dangerLevel == 2)
            {
                float elapsedSec = e.loseProgress * mixer.dangerGraceDurationSec;
                float interval = Mathf.Max(0.2f, mixer.dangerGraceTickIntervalSec);
                int currentBeat = Mathf.FloorToInt(elapsedSec / interval);
                if (currentBeat >= _nextGraceTickIndex)
                {
                    _feedback.Play(FeedbackId.SFX_DANGER_GRACE_TICK, FeedbackContext.WithStep(currentBeat));
                    _nextGraceTickIndex = currentBeat + 1;
                }
            }

            if (_inGameplay && _gameState == GameState.Playing)
                RefreshAdaptiveGameplayBgm();
        }

        private void RefreshAdaptiveGameplayBgm()
        {
            if (_feedback == null || !_inGameplay) return;
            if (_gameState is GameState.Won or GameState.Lost or GameState.Idle) return;

            if (_gameState is GameState.Paused or GameState.Targeting)
            {
                _feedback.SetBgmState(BgmStateId.BGM_GAME_FOCUS);
                return;
            }

            float now = Time.unscaledTime;
            bool inClimax = _feverActive || (_climaxHoldUntil > 0f && now < _climaxHoldUntil);

            if (inClimax)
                _feedback.SetBgmState(BgmStateId.BGM_GAME_CLIMAX);
            else if (_dangerLevel >= 1)
                _feedback.SetBgmState(BgmStateId.BGM_GAME_DANGER);
            else
                _feedback.SetBgmState(BgmStateId.BGM_GAME_FLOW);
        }

        // ------------------------------------------------------------------
        // Results & Meta Handlers
        // ------------------------------------------------------------------

        private void OnVictoryStarShown(VictoryStarShownEvent e)
        {
            _feedback?.Play(FeedbackId.SFX_RESULT_STAR_HIT, FeedbackContext.WithStep(e.starIndex));
        }

        private void OnCurrencyFlyLanded(CurrencyFlyLandedEvent e)
        {
            _feedback?.Play(FeedbackId.SFX_META_COIN_FLY_LAND, FeedbackContext.WithStep(e.landedIndex));
        }

        private void OnSpinWheelPegTick(SpinWheelPegTickEvent e)
        {
            _feedback?.Play(FeedbackId.SFX_META_SPIN_PEG_TICK, FeedbackContext.WithProgress(e.normalizedProgress));
        }

        private void OnIapPurchase(IapPurchaseEvent e)
        {
            if (e.success)
                _feedback?.Play(FeedbackId.SFX_META_SHOP_PURCHASE);
        }
    }
}

