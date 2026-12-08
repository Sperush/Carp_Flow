using CarpFlow.Core;
using CarpFlow.Meta;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// In-game rating prompt (1 to 5 stars) conforming to mobile UX standards.
    /// </summary>
    public class RateUsPopup : UIPopup
    {
        [Header("Stars")]
        [SerializeField] private Button[] starButtons;
        [SerializeField] private GameObject[] starFills;

        [Header("Controls")]
        [SerializeField] private Button submitButton;
        [SerializeField] private Button laterButton;

        private int _selectedRating = 5;

        protected override void Awake()
        {
            base.Awake();
            for (int i = 0; i < starButtons.Length; i++)
            {
                int index = i + 1;
                starButtons[i].onClick.AddListener(() => SetRating(index));
            }
            if (submitButton != null) submitButton.onClick.AddListener(OnSubmitClicked);
            if (laterButton != null) laterButton.onClick.AddListener(Close);
        }

        protected override void OnShow()
        {
            base.OnShow();
            SetRating(5);
        }

        private void SetRating(int stars)
        {
            _selectedRating = Mathf.Clamp(stars, 1, 5);
            for (int i = 0; i < starFills.Length; i++)
            {
                bool active = i < _selectedRating;
                if (starFills[i] != null)
                {
                    starFills[i].SetActive(active);
                    if (active)
                    {
                        starFills[i].transform.DOKill();
                        starFills[i].transform.localScale = Vector3.one * 0.7f;
                        starFills[i].transform.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetUpdate(true);
                    }
                }
            }
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
        }

        private void OnSubmitClicked()
        {
            var prog = Services.Get<ProgressService>();
            prog?.MarkRated();
            bool redirected = _selectedRating >= 4;
            EventBus<RateUsSubmittedEvent>.Raise(new RateUsSubmittedEvent { stars = _selectedRating, redirectedStore = redirected });

            if (redirected)
            {
                // Positive feedback: open app store page
#if UNITY_ANDROID
                Application.OpenURL("market://details?id=" + Application.identifier);
#elif UNITY_IOS
                Application.OpenURL("itms-apps://itunes.apple.com/app/id" + Application.identifier);
#endif
                Toast.Show("Thank you for your love!");
            }
            else
            {
                Toast.Show("Thank you for your feedback!");
            }

            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_CORE_POND_SPLASH);
            Close();
        }
    }
}
