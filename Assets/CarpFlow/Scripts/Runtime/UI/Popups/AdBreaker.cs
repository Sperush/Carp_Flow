using System;
using CarpFlow.Core;
using CarpFlow.Gameplay;
using CarpFlow.Localization;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Lightweight simulated rewarded-ad overlay (<see cref="IAdBreaker"/>).
    /// Displays for a short duration (~1s), hides automatically, and invokes the reward callback.
    /// </summary>
    public class AdBreaker : UIView, IAdBreaker
    {
        [SerializeField] private RectTransform panel;
        [SerializeField] private RectTransform adIcon;
        [SerializeField] private Image progressFill;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField, Min(0.1f)] private float duration = 1.0f;

        private Action _onComplete;
        private Sequence _seq;
        private Tween _iconTween;
        private bool _pausedGameplay;

        public bool IsPlaying { get; private set; }

        protected override void Awake()
        {
            base.Awake();
            Services.Register<IAdBreaker>(this);
        }

        private void OnDisable()
        {
            KillTweens();
            if (IsPlaying)
            {
                RestoreGameplayPause();
                IsPlaying = false;
                _onComplete = null;
            }
        }

        private void OnDestroy()
        {
            KillTweens();
            if (ReferenceEquals(Services.Get<IAdBreaker>(), this)) Services.Unregister<IAdBreaker>();
        }

        public void Play(string placement, Action onComplete)
        {
            if (IsPlaying) return;

            IsPlaying = true;
            _onComplete = onComplete;

            var ctrl = Services.Get<GameController>();
            if (ctrl != null && ctrl.State is GameState.Playing or GameState.Targeting)
            {
                _pausedGameplay = true;
                ctrl.SetPaused(true);
            }
            else
            {
                _pausedGameplay = false;
            }

            Show();

            if (titleLabel != null)
            {
                var loc = LocalizationManager.Instance;
                titleLabel.text = loc != null ? loc.GetWithFallback("ui.ad.break", "AD BREAK...") : "AD BREAK...";
                loc?.ApplyFontAndMaterial(titleLabel);
            }

            KillTweens();

            if (adIcon != null)
            {
                adIcon.localScale = Vector3.one;
                _iconTween = adIcon.DOScale(1.12f, 0.25f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }

            _seq = DOTween.Sequence().SetUpdate(true);
            if (progressFill != null)
            {
                progressFill.fillAmount = 0f;
                _seq.Append(progressFill.DOFillAmount(1f, duration).SetEase(Ease.Linear));
            }
            else
            {
                _seq.AppendInterval(duration);
            }

            if (panel != null)
            {
                panel.localScale = Vector3.one * 0.85f;
                _seq.Join(panel.DOScale(1f, 0.15f).SetEase(Ease.OutBack));
            }

            _seq.OnComplete(CompleteAdBreak);
        }

        private void CompleteAdBreak()
        {
            KillTweens();
            RestoreGameplayPause();

            IsPlaying = false;
            var cb = _onComplete;
            _onComplete = null;
            Hide();
            cb?.Invoke();
        }

        private void RestoreGameplayPause()
        {
            if (!_pausedGameplay) return;
            _pausedGameplay = false;
            if (Router == null || !Router.AnyPausingPopupOpen(null))
            {
                Services.Get<GameController>()?.SetPaused(false);
            }
        }

        private void KillTweens()
        {
            _seq?.Kill();
            _seq = null;
            _iconTween?.Kill();
            _iconTween = null;
            if (panel != null) panel.DOKill();
            if (adIcon != null) adIcon.DOKill();
            if (progressFill != null) progressFill.DOKill();
        }
    }
}
