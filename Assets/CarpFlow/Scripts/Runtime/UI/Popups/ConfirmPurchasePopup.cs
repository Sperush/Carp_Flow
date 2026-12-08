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
    /// Confirmation modal ("19 — Confirm Purchase (Popup)") for spending Gems to unlock items such as Avatars.
    /// </summary>
    public class ConfirmPurchasePopup : UIPopup
    {
        [Header("Header & Preview")]
        [SerializeField] private TMP_Text headerTitleText;
        [SerializeField] private Image heroPortraitImg;
        [SerializeField] private RectTransform avatarGlowRt;
        [SerializeField] private RectTransform sparkleTlRt;
        [SerializeField] private RectTransform sparkleBrRt;
        [SerializeField] private TMP_Text itemTitleText;
        [SerializeField] private TMP_Text priceText;
        [SerializeField] private TMP_Text questionText;

        [Header("Actions")]
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button buyButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private TMP_Text cancelLabel;
        [SerializeField] private TMP_Text buyLabel;

        private int _gemCost;
        private string _placement;
        private string _rawItemName;
        private string _rawQuestion;
        private string _rawTitle;
        private Action _onPurchased;

        protected override void Awake()
        {
            base.Awake();
            if (cancelButton != null) cancelButton.onClick.AddListener(OnCancelClicked);
            if (closeButton != null) closeButton.onClick.AddListener(OnCancelClicked);
            if (buyButton != null) buyButton.onClick.AddListener(OnBuyClicked);
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        private void OnLanguageChanged(string _) => RefreshLocalizedTexts();

        public void Setup(
            Sprite itemIcon,
            string itemName,
            int gemCost,
            Action onPurchased,
            string customQuestion = null,
            string customTitle = null,
            string placement = null)
        {
            _gemCost = Mathf.Max(0, gemCost);
            _onPurchased = onPurchased;
            _placement = string.IsNullOrEmpty(placement) ? Placements.AvatarUnlock : placement;
            _rawItemName = itemName;
            _rawQuestion = customQuestion;
            _rawTitle = customTitle;

            if (heroPortraitImg != null)
            {
                heroPortraitImg.sprite = itemIcon;
                heroPortraitImg.enabled = itemIcon != null;
            }
            if (priceText != null) priceText.text = _gemCost.ToString("N0");
            RefreshLocalizedTexts();
        }

        private void RefreshLocalizedTexts()
        {
            var mgr = LocalizationManager.Instance;
            if (itemTitleText != null)
            {
                itemTitleText.text = string.IsNullOrEmpty(_rawItemName)
                    ? (mgr != null ? mgr.GetWithFallback("ui.common.item", "Item") : "Item")
                    : (mgr != null ? mgr.Get(_rawItemName) : _rawItemName);
                mgr?.ApplyFontAndMaterial(itemTitleText);
            }
            if (questionText != null)
            {
                questionText.text = !string.IsNullOrEmpty(_rawQuestion)
                    ? (mgr != null ? mgr.Get(_rawQuestion) : _rawQuestion)
                    : (mgr != null
                        ? mgr.GetWithFallback("ui.confirm.avatar_question", $"Do you want to unlock this avatar\nfor {_gemCost:N0} Gems?", $"{_gemCost:N0}")
                        : $"Do you want to unlock this avatar\nfor {_gemCost:N0} Gems?");
                mgr?.ApplyFontAndMaterial(questionText);
            }
            if (headerTitleText != null)
            {
                headerTitleText.text = !string.IsNullOrEmpty(_rawTitle)
                    ? (mgr != null ? mgr.Get(_rawTitle) : _rawTitle)
                    : (mgr != null ? mgr.GetWithFallback("ui.confirm.title", "CONFIRM PURCHASE") : "CONFIRM PURCHASE");
                mgr?.ApplyFontAndMaterial(headerTitleText);
            }
            if (cancelLabel != null)
            {
                cancelLabel.text = mgr != null ? mgr.GetWithFallback("ui.common.cancel_upper", "CANCEL") : "CANCEL";
                mgr?.ApplyFontAndMaterial(cancelLabel);
            }
            if (buyLabel != null)
            {
                buyLabel.text = mgr != null ? mgr.GetWithFallback("ui.common.buy_upper", "BUY") : "BUY";
                mgr?.ApplyFontAndMaterial(buyLabel);
            }
        }

        protected override void OnShow()
        {
            base.OnShow();
            StartIdleAnimations();
        }

        protected override void OnHide()
        {
            KillIdleAnimations();
            base.OnHide();
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            KillIdleAnimations();
        }

        private void StartIdleAnimations()
        {
            KillIdleAnimations();
            if (!Application.isPlaying) return;

            if (avatarGlowRt != null)
            {
                avatarGlowRt.localScale = Vector3.one * 0.96f;
                avatarGlowRt.DOScale(1.06f, 1.3f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }
            if (sparkleTlRt != null)
            {
                sparkleTlRt.localScale = Vector3.one * 0.85f;
                sparkleTlRt.DOScale(1.18f, 0.75f)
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
            if (avatarGlowRt != null)
            {
                avatarGlowRt.DOKill();
                avatarGlowRt.localScale = Vector3.one;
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
            if (buyButton != null)
            {
                buyButton.transform.DOKill();
                buyButton.transform.localScale = Vector3.one;
            }
        }

        private void OnCancelClicked()
        {
            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            Close();
        }

        private void OnBuyClicked()
        {
            var eco = Services.Get<EconomyService>();
            if (eco == null || !eco.TrySpendGems(_gemCost, _placement))
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                if (buyButton != null)
                {
                    var t = buyButton.transform;
                    t.DOKill();
                    t.localScale = Vector3.one;
                    t.DOPunchScale(Vector3.one * 0.1f, 0.25f, 8, 0.7f).SetUpdate(true);
                }
                Toast.Show("Not enough gems!");
                var shop = Services.Get<Meta.ShopService>();
                if (shop != null && !shop.StarterPackPurchased && Router?.Get<StarterPackPopup>() != null)
                {
                    Close();
                    Router.Show<StarterPackPopup>();
                }
                return;
            }

            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_SHOP_PURCHASE);
            var cb = _onPurchased;
            _onPurchased = null;
            Close();
            cb?.Invoke();
        }
    }
}
