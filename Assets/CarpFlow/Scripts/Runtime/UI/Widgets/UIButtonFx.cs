using CarpFlow.Core;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>Press-scale feedback + click sound/haptic for any Button.</summary>
    [RequireComponent(typeof(Button))]
    public class UIButtonFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        [SerializeField] private float pressedScale = 0.92f;
        [SerializeField] private bool playClick = true;
        [Tooltip("Analytics button name. Empty = GameObject name. Untick 'track' for buttons that must not be logged.")]
        [SerializeField] private string trackingId;
        [SerializeField] private bool track = true;
        private Vector3 _base = Vector3.one;
        private Button _button;

        private void Awake()
        {
            _base = transform.localScale;
            _button = GetComponent<Button>();
            _button.onClick.AddListener(() =>
            {
                if (playClick)
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                }
                else
                {
                    var onlyHaptic = FeedbackContext.Default;
                    onlyHaptic.SuppressSfx = true;
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP, onlyHaptic);
                }
                if (track) RaiseClick();
            });
        }

        /// <summary>Name sent to analytics / the action log (trackingId, or the GameObject name).</summary>
        public string TrackingName => string.IsNullOrEmpty(trackingId) ? name : trackingId;

        private void RaiseClick()
        {
            var view = GetComponentInParent<UIView>(true);
            EventBus<UiButtonClickedEvent>.Raise(new UiButtonClickedEvent
            {
                button = TrackingName,
                screen = view != null ? view.ScreenName : "none",
            });
        }

        public void SetBaseScale(Vector3 baseScale)
        {
            _base = baseScale;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (!_button.interactable) return;
            transform.DOKill();
            transform.DOScale(_base * pressedScale, 0.08f).SetUpdate(true);
        }

        public void OnPointerUp(PointerEventData e)
        {
            transform.DOKill();
            transform.DOScale(_base, 0.18f).SetEase(Ease.OutBack).SetUpdate(true);
        }

        private void OnDisable()
        {
            transform.DOKill();
            transform.localScale = _base;
        }
    }
}
