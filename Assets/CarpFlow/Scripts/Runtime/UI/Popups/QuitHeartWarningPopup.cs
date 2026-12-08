using System;
using CarpFlow.Core;
using CarpFlow.Localization;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Confirmation popup shown when quitting or restarting an in-progress level that has already
    /// released at least one fish, warning that the player will lose 1 Heart (and Win Streak).
    /// </summary>
    public class QuitHeartWarningPopup : UIPopup
    {
        [Header("Header & Preview")]
        [SerializeField] private TMP_Text headerTitleText;
        [SerializeField] private RectTransform heartGlowRt;
        [SerializeField] private RectTransform heartIconRt;
        [SerializeField] private RectTransform sparkleTlRt;
        [SerializeField] private RectTransform sparkleBrRt;
        [SerializeField] private TMP_Text badgeTitleText;
        [SerializeField] private TMP_Text warningText;

        [Header("Actions")]
        [SerializeField] private Button confirmQuitButton;
        [SerializeField] private TMP_Text confirmQuitLabel;
        [SerializeField] private Button stayButton;
        [SerializeField] private TMP_Text stayLabel;
        [SerializeField] private Button closeButton;

        private bool _isRestart;
        private int _activeWinStreak;
        private Action _onConfirmLeave;
        private Action _onStay;

        protected override void Awake()
        {
            base.Awake();
            if (confirmQuitButton != null) confirmQuitButton.onClick.AddListener(OnConfirmQuitClicked);
            if (stayButton != null) stayButton.onClick.AddListener(OnStayClicked);
            if (closeButton != null) closeButton.onClick.AddListener(OnStayClicked);
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            KillIdleAnimations();
        }

        private void OnLanguageChanged(string _) => RefreshLocalizedTexts();

        public void Setup(bool isRestart, int activeWinStreak, Action onConfirmLeave, Action onStay = null)
        {
            _isRestart = isRestart;
            _activeWinStreak = Mathf.Max(0, activeWinStreak);
            _onConfirmLeave = onConfirmLeave;
            _onStay = onStay;
            RefreshLocalizedTexts();
        }

        protected override void OnShow()
        {
            base.OnShow();
            RefreshLocalizedTexts();
            StartIdleAnimations();
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_POPUP_OPEN);
        }

        protected override void OnHide()
        {
            KillIdleAnimations();
            base.OnHide();
        }

        private void RefreshLocalizedTexts()
        {
            var mgr = LocalizationManager.Instance;

            if (headerTitleText != null)
            {
                headerTitleText.text = _isRestart
                    ? (mgr != null ? mgr.GetWithFallback("ui.quit_heart.title_restart", "RESTART LEVEL?") : "RESTART LEVEL?")
                    : (mgr != null ? mgr.GetWithFallback("ui.quit_heart.title_leave", "LEAVE LEVEL?") : "LEAVE LEVEL?");
                mgr?.ApplyFontAndMaterial(headerTitleText);
            }

            if (badgeTitleText != null)
            {
                badgeTitleText.text = mgr != null ? mgr.GetWithFallback("ui.quit_heart.badge", "-1 HEART") : "-1 HEART";
                mgr?.ApplyFontAndMaterial(badgeTitleText);
            }

            if (warningText != null)
            {
                if (_isRestart)
                {
                    warningText.text = _activeWinStreak > 0
                        ? (mgr != null
                            ? mgr.GetWithFallback("ui.quit_heart.body_restart_streak", $"If you restart now, you will lose 1 Heart\nand reset your {_activeWinStreak} Win Streak!", _activeWinStreak)
                            : $"If you restart now, you will lose 1 Heart\nand reset your {_activeWinStreak} Win Streak!")
                        : (mgr != null
                            ? mgr.GetWithFallback("ui.quit_heart.body_restart", "If you restart now, you will lose 1 Heart!")
                            : "If you restart now, you will lose 1 Heart!");
                }
                else
                {
                    warningText.text = _activeWinStreak > 0
                        ? (mgr != null
                            ? mgr.GetWithFallback("ui.quit_heart.body_leave_streak", $"If you leave now, you will lose 1 Heart\nand reset your {_activeWinStreak} Win Streak!", _activeWinStreak)
                            : $"If you leave now, you will lose 1 Heart\nand reset your {_activeWinStreak} Win Streak!")
                        : (mgr != null
                            ? mgr.GetWithFallback("ui.quit_heart.body_leave", "If you leave now, you will lose 1 Heart!")
                            : "If you leave now, you will lose 1 Heart!");
                }
                mgr?.ApplyFontAndMaterial(warningText);
            }

            if (stayLabel != null)
            {
                stayLabel.text = mgr != null ? mgr.GetWithFallback("ui.quit_heart.stay_btn", "KEEP PLAYING") : "KEEP PLAYING";
                mgr?.ApplyFontAndMaterial(stayLabel);
            }

            if (confirmQuitLabel != null)
            {
                confirmQuitLabel.text = _isRestart
                    ? (mgr != null ? mgr.GetWithFallback("ui.quit_heart.restart_btn", "RESTART") : "RESTART")
                    : (mgr != null ? mgr.GetWithFallback("ui.quit_heart.leave_btn", "LEAVE") : "LEAVE");
                mgr?.ApplyFontAndMaterial(confirmQuitLabel);
            }
        }

        private void StartIdleAnimations()
        {
            KillIdleAnimations();
            if (!Application.isPlaying) return;

            if (heartGlowRt != null)
            {
                heartGlowRt.localScale = Vector3.one * 0.96f;
                heartGlowRt.DOScale(1.08f, 1.1f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }
            if (heartIconRt != null)
            {
                heartIconRt.localScale = Vector3.one;
                heartIconRt.DOPunchScale(Vector3.one * 0.12f, 0.45f, 6, 0.6f).SetUpdate(true);
            }
            if (sparkleTlRt != null)
            {
                sparkleTlRt.localScale = Vector3.one * 0.85f;
                sparkleTlRt.DOScale(1.16f, 0.75f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }
            if (sparkleBrRt != null)
            {
                sparkleBrRt.localScale = Vector3.one * 1.12f;
                sparkleBrRt.DOScale(0.82f, 0.85f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }
        }

        private void KillIdleAnimations()
        {
            if (heartGlowRt != null)
            {
                heartGlowRt.DOKill();
                heartGlowRt.localScale = Vector3.one;
            }
            if (heartIconRt != null)
            {
                heartIconRt.DOKill();
                heartIconRt.localScale = Vector3.one;
            }
            if (sparkleTlRt != null)
            {
                sparkleTlRt.DOKill();
                sparkleTlRt.localScale = Vector3.one;
            }
            if (sparkleBrRt != null)
            {
                sparkleBrRt.DOKill();
                sparkleBrRt.localScale = Vector3.one;
            }
        }

        private void OnStayClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            var stay = _onStay;
            _onConfirmLeave = null;
            _onStay = null;
            Close();
            stay?.Invoke();
        }

        private void OnConfirmQuitClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            var leave = _onConfirmLeave;
            _onConfirmLeave = null;
            _onStay = null;
            Close();
            leave?.Invoke();
        }
    }
}
