using System;
using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Popup celebrating a newly unlocked Koi fish.
    /// Displays fish name, animated swimming fish image, description box, and Claim button.
    /// </summary>
    public class FishUnlockPopup : UIPopup
    {
        [Header("UI Elements")]
        [SerializeField] private TMP_Text headerTitle;
        [SerializeField] private TMP_Text nameLabel;

        [Header("Fish Visual")]
        [SerializeField] private FishVisualUI fishVisual;
        [SerializeField] private RectTransform fishContainer;
        [SerializeField] private float iconRotationZ = 70f;

        [Header("Description Box (Khung mô tả)")]
        [SerializeField] private RectTransform descBoxRt;
        [SerializeField] private TMP_Text descriptionLabel;

        [Header("Claim Button")]
        [SerializeField] private Button claimButton;
        [SerializeField] private TMP_Text claimButtonText;

        private FishDefinition _def;
        private Action _onClaimed;
        private bool _previewLocked;
        private FishCollectionService _service;
        private KoiPalette _palette;
        private bool _canAnimate;

        protected override void Awake()
        {
            base.Awake();
            EnsureFishVisual();
            if (claimButton != null) claimButton.onClick.AddListener(OnClaimClicked);
            if (claimButtonText == null && claimButton != null) claimButtonText = claimButton.GetComponentInChildren<TMP_Text>(true);
        }

        private void OnEnable()
        {
            EnsureFishVisual();
            CarpFlow.Localization.LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
            RefreshTexts();
        }

        private void OnDisable()
        {
            CarpFlow.Localization.LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged(string newLang)
        {
            RefreshTexts();
        }

        private void EnsureFishVisual()
        {
            if (fishVisual == null)
            {
                if (fishContainer != null) fishVisual = fishContainer.GetComponentInChildren<FishVisualUI>(true);
                if (fishVisual == null) fishVisual = GetComponentInChildren<FishVisualUI>(true);
            }
            if (fishVisual != null)
            {
                _canAnimate = fishVisual.IsAnimated;
                fishVisual.RotationAngle = iconRotationZ;
            }
        }

        private void EnsureServices()
        {
            EnsureFishVisual();
            if (_service == null)
            {
                _service = Services.Get<FishCollectionService>();
#if UNITY_EDITOR
                if (_service == null)
                {
                    var cfg = UnityEditor.AssetDatabase.LoadAssetAtPath<CarpFlow.GameConfig>("Assets/CarpFlow/Data/GameConfig.asset");
                    if (cfg != null && cfg.fishCollection != null)
                    {
                        var save = new SaveService();
                        save.Load(0);
                        var eco = new EconomyService(save);
                        _service = new FishCollectionService(save, cfg.fishCollection, eco);
                    }
                    if (cfg != null && _palette == null) _palette = cfg.palette;
                }
#endif
            }
            if (_palette == null)
            {
                var cfg = GameServices.Config;
                if (cfg != null) _palette = cfg.palette;
#if UNITY_EDITOR
                if (_palette == null)
                {
                    _palette = UnityEditor.AssetDatabase.LoadAssetAtPath<KoiPalette>("Assets/CarpFlow/Data/KoiPalette.asset");
                }
#endif
            }
        }

        public void Setup(FishDefinition def, Action onClaimed, bool previewLocked = false)
        {
            _def = def;
            _onClaimed = onClaimed;
            _previewLocked = previewLocked;
            EnsureFishVisual();
            EnsureServices();

            if (claimButton != null)
            {
                claimButton.onClick.RemoveListener(OnClaimClicked);
                claimButton.onClick.AddListener(OnClaimClicked);
                if (claimButtonText == null) claimButtonText = claimButton.GetComponentInChildren<TMP_Text>(true);
            }

            RefreshTexts();

            Sprite fallbackSprite = _canAnimate && _service != null && _service.Config != null ? _service.Config.defaultFishSprite : null;
            Sprite[] swimFrames = _canAnimate && _service != null && _service.Config != null ? _service.Config.swimFrames : null;

            if (fishVisual != null && def != null)
            {
                fishVisual.RotationAngle = iconRotationZ;
                fishVisual.Setup(def, _palette, previewLocked, fallbackSprite, swimFrames);
                fishVisual.RotationAngle = iconRotationZ;
            }
        }

        private void RefreshTexts()
        {
            var loc = CarpFlow.Localization.LocalizationManager.Instance;

            if (claimButtonText == null && claimButton != null)
                claimButtonText = claimButton.GetComponentInChildren<TMP_Text>(true);
            if (headerTitle == null)
                headerTitle = transform.Find("Panel/Header/Title")?.GetComponent<TMP_Text>();
            if (nameLabel == null)
                nameLabel = transform.Find("Panel/Name")?.GetComponent<TMP_Text>();
            if (descriptionLabel == null)
                descriptionLabel = transform.Find("Panel/DescBox/Description")?.GetComponent<TMP_Text>();

            if (headerTitle != null)
            {
                string key = _previewLocked ? "ui.fish_unlock.title_info" : "ui.fish_unlock.title_new";
                string fallback = _previewLocked ? "THÔNG TIN CÁ KOI" : "MỞ KHÓA CÁ MỚI!";
                headerTitle.text = loc != null ? loc.GetWithFallback(key, fallback) : fallback;
                loc?.ApplyFontAndMaterial(headerTitle);
            }

            if (nameLabel != null && _def != null)
            {
                string nKey = $"fish.name.{_def.id}";
                string fishName = loc != null ? loc.GetWithFallback(nKey, _def.displayName) : _def.displayName;
                nameLabel.text = fishName.ToUpper();
                loc?.ApplyFontAndMaterial(nameLabel);
            }

            if (descriptionLabel != null && _def != null)
            {
                string key = $"fish.desc.{_def.id}";
                descriptionLabel.text = loc != null ? loc.GetWithFallback(key, _def.description) : _def.description;
                loc?.ApplyFontAndMaterial(descriptionLabel);
            }

            if (claimButtonText != null)
            {
                if (_previewLocked)
                {
                    claimButtonText.text = loc != null ? loc.GetWithFallback("ui.fish_unlock.close", "ĐÓNG") : "ĐÓNG";
                }
                else
                {
                    // Yêu cầu: ở FishUnlockPopup chỉ nhận thôi chứ không nhận gems
                    claimButtonText.text = loc != null ? loc.GetWithFallback("ui.common.claim_upper", "NHẬN") : "NHẬN";
                }
                loc?.ApplyFontAndMaterial(claimButtonText);
            }
        }

        protected override void OnShow()
        {
            base.OnShow();

            if (fishVisual != null && _canAnimate) fishVisual.IsAnimated = true;

            if (fishContainer != null)
            {
                fishContainer.DOKill();
                fishContainer.localScale = Vector3.one * 0.4f;
                fishContainer.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetUpdate(true);
            }

            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
        }

        protected override void OnHide()
        {
            if (fishVisual != null) fishVisual.IsAnimated = false;
            if (fishContainer != null) fishContainer.DOKill();
            base.OnHide();
        }

        private void OnClaimClicked()
        {
            EnsureServices();

            if (_def != null && _service != null)
            {
                // Yêu cầu: ở FishUnlockPopup chỉ nhận thôi chứ không nhận gems (gems nhận trong Sổ Sưu Tầm)
                _service.MarkUnlockSeen(_def.id);
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
            }

            Close();
            _onClaimed?.Invoke();
        }

#if UNITY_EDITOR
        [ContextMenu("Test Show Popup (Unlocked)")]
        public void TestShowUnlocked()
        {
            EnsureServices();
            var def = _service != null ? _service.GetFish(0) : null;
            if (def == null && _service != null && _service.Config != null) def = _service.Config.Get(0);
            if (def != null)
            {
                Setup(def, null, previewLocked: false);
                Show();
            }
        }

        [ContextMenu("Test Show Popup (Locked)")]
        public void TestShowLocked()
        {
            EnsureServices();
            var def = _service != null ? _service.GetFish(10) : null;
            if (def == null && _service != null && _service.Config != null) def = _service.Config.Get(10);
            if (def != null)
            {
                Setup(def, null, previewLocked: true);
                Show();
            }
        }
#endif
    }
}
