using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Displays the Slot 3 RightSideBadge ("LIMITED PACK" + live 24h countdown) whenever a
    /// Chapter Clear flash offer is active, opening <see cref="ChapterClearPopup"/> on tap.
    /// </summary>
    public class HomeLimitedPackWidget : MonoBehaviour
    {
        [SerializeField] private Button packButton;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private GameObject alertDot;

        private float _tick;

        private void Awake()
        {
            if (packButton == null) packButton = GetComponent<Button>();
            if (packButton != null) packButton.onClick.AddListener(OnClicked);
        }

        private void OnEnable()
        {
            EventBus<ChapterOfferChangedEvent>.Subscribe(OnOfferChanged);
            EventBus<CosmeticCollectionChangedEvent>.Subscribe(OnCosmeticChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            Refresh();
        }

        private void OnDisable()
        {
            EventBus<ChapterOfferChangedEvent>.Unsubscribe(OnOfferChanged);
            EventBus<CosmeticCollectionChangedEvent>.Unsubscribe(OnCosmeticChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnOfferChanged(ChapterOfferChangedEvent _) => Refresh();
        private void OnCosmeticChanged(CosmeticCollectionChangedEvent _) => Refresh();
        private void OnLanguageChanged(string _) => Refresh();

        private void Update()
        {
            _tick += Time.unscaledDeltaTime;
            if (_tick < 1f) return;
            _tick = 0f;
            Refresh();
        }

        public void Refresh()
        {
            var cos = Services.Get<ChapterCosmeticService>();
            bool active = cos != null && cos.HasActiveFlashOffer;
            gameObject.SetActive(active);
            if (!active) return;

            LocalizationManager.SetText(titleLabel, "ui.home.limited_pack", "LIMITED PACK");
            if (timerText != null) timerText.text = cos.FormatOfferCountdown(shortHomeFormat: true);
            if (alertDot != null) alertDot.SetActive(true);
        }

        private void OnClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            Services.Get<UIRouter>()?.Show<ChapterClearPopup>();
        }
    }
}
