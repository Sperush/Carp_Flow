using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Displays a RightSideBadge ("LIMITED PACK" + live 24h countdown) for a specific chapter's
    /// Chapter Clear flash offer, opening that chapter's <see cref="ChapterClearPopup"/> on tap.
    /// </summary>
    public class HomeLimitedPackWidget : MonoBehaviour
    {
        [SerializeField] private int chapterNumber = 2;
        [SerializeField] private Button packButton;
        [SerializeField] private Image iconImage;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private GameObject alertDot;

        public int ChapterNumber => chapterNumber;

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
            bool active = cos != null && (chapterNumber > 0
                ? cos.HasActiveFlashOfferForChapter(chapterNumber)
                : cos.HasActiveFlashOffer);
            if (gameObject.activeSelf != active)
            {
                gameObject.SetActive(active);
                if (transform.parent is RectTransform parentRt)
                    LayoutRebuilder.MarkLayoutForRebuild(parentRt);
            }
            if (!active) return;

            LocalizationManager.SetText(titleLabel, "ui.home.limited_pack", "LIMITED PACK");
            if (timerText != null)
            {
                timerText.text = chapterNumber > 0
                    ? cos.FormatOfferCountdown(chapterNumber, shortHomeFormat: true)
                    : cos.FormatOfferCountdown(shortHomeFormat: true);
            }
            if (alertDot != null) alertDot.SetActive(true);
        }

        private void OnClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            var router = Services.Get<UIRouter>();
            if (chapterNumber > 0) router?.Get<ChapterClearPopup>()?.Setup(chapterNumber);
            router?.Show<ChapterClearPopup>();
        }
    }
}
