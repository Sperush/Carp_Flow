using System.Collections;
using CarpFlow.Core;
using CarpFlow.Data;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Sổ sưu tầm (Fish Collection Codex) panel.
    /// Character-select layout with 1 center focused fish and 2 smaller preview fish on sides.
    /// On opening, automatically flips rapidly to the most recently unlocked fish ("hiệu ứng lật lật").
    /// Fish plays gameplay swimming animation and remains pinned in place without vertical bobbing.
    /// </summary>
    public class FishCollectionPanel : UIPopup, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Header("3 Fish Slots (Character Select Style)")]
        [SerializeField] private FishSlotView slotLeftView;
        [SerializeField] private FishSlotView slotCenterView;
        [SerializeField] private FishSlotView slotRightView;

        // Fallback references for backwards compatibility with builders
        [SerializeField] private FishVisualUI slotLeft;
        [SerializeField] private FishVisualUI slotCenter;
        [SerializeField] private FishVisualUI slotRight;
        [SerializeField] private RectTransform slotLeftRt;
        [SerializeField] private RectTransform slotCenterRt;
        [SerializeField] private RectTransform slotRightRt;

        [Header("Navigation Buttons")]
        [SerializeField] private Button preButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private Button closeButton;

        [Header("Header")]
        [SerializeField] private TMP_Text headerTitle;

        [Header("Fish Info")]
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private TMP_Text counterLabel;
        [SerializeField] private GameObject nameHideImage;

        [Header("Description Box (Khung mô tả - ẩn khi chưa unlock)")]
        [SerializeField] private RectTransform descBoxRt;
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text descriptionLabel;
        [SerializeField] private BlessingEnergyBarUI blessingEnergyBar;
        [SerializeField] private Button claimButton;
        [SerializeField] private TMP_Text claimButtonText;
        [SerializeField] private TMP_Text claimLabel;
        [SerializeField] private Sprite summonButtonSprite;
        [SerializeField] private Sprite recallButtonSprite;

        [Header("Grafting Button (Chúc phúc / Ghép cá)")]
        [SerializeField] private Button graftingButton;
        [SerializeField] private TMP_Text graftingCostText;
        [SerializeField] private TMP_Text graftingBlessingsText;
        [SerializeField] private GameObject descBoxHideImage;
        [SerializeField] private TMP_Text rainbowExpiryLabel;
        [SerializeField] private TMP_Text totalBonusLabel;

        [Header("VFX Elements (Ẩn khi focus cá chưa unlock)")]
        [SerializeField] private GameObject itemSparkleYellow;
        [SerializeField] private GameObject magicDust;

        [Header("Hierarchy Containers (for Blessing Ritual)")]
        [SerializeField] private RectTransform carouselAreaRt;
        [SerializeField] private RectTransform layoutRt;
        [SerializeField] private RectTransform headerRt;

        [Header("Animation Settings")]
        [SerializeField] private float flipStepDuration = 0.08f;
        [SerializeField] private float openSlideDuration = 0.28f;
        [SerializeField] private Vector3 centerBaseScale = new Vector3(1.05f, 1.05f, 1f);
        [SerializeField] private Vector3 sideBaseScale = new Vector3(0.55f, 0.55f, 1f);
        [SerializeField, Range(0.1f, 0.6f)] private float holdInitialDelay = 0.25f;
        [SerializeField, Range(0.05f, 0.3f)] private float holdRepeatInterval = 0.12f;
        [SerializeField, Range(0.06f, 0.22f)] private float holdSlideDuration = 0.11f;

        private FishCollectionService _service;
        private KoiPalette _palette;
        private int _currentIndex = 0;
        private int _targetIndex = 0;
        private Coroutine _flipCoroutine;
        private bool _isFlipping = false;
        private Vector2 _dragStartPos;
        private WaitForSecondsRealtime _cachedFlipWait;
        private int _holdDirection;
        private float _holdTimer;
        private bool _holdStepped;
        private int _suppressClickDirection;
        private int _suppressClickFrame = -1;

        private FishSlotView _currCenterSlot;
        private FishSlotView _currLeftSlot;
        private FishSlotView _currRightSlot;
        private Sequence _transitionSeq;
        private bool _isTransitioning = false;
        private Coroutine _graftingCoroutine;
        private bool _isGrafting = false;
        private bool _currencyPinned;
        private float _expiryTickTimer;

        private Vector2 _centerPos = Vector2.zero;
        private Vector2 _leftPos = new Vector2(-250f, 0f);
        private Vector2 _rightPos = new Vector2(250f, 0f);
        private Vector2 _farLeftPos = new Vector2(-480f, 0f);
        private Vector2 _farRightPos = new Vector2(480f, 0f);
        private Vector2 _canonicalSlotSize = new Vector2(678.47f, 410.66f);
        private Vector2 _carouselBasePos = new Vector2(-0.187f, 380.9f);
        private static readonly Vector3 FishUpwardRotation = new Vector3(0f, 0f, 90f);
        private bool _positionsInitialized = false;

        protected override void Awake()
        {
            base.Awake();

            _cachedFlipWait = new WaitForSecondsRealtime(flipStepDuration);

            EnsureSlotViews();
            EnsureVfx();
            InitPositionsOnce();

            if (headerTitle == null) headerTitle = transform.Find("Header/Title")?.GetComponent<TMP_Text>();
            if (claimLabel == null && claimButton != null) claimLabel = claimButton.transform.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            if (nameHideImage == null)
            {
                nameHideImage = transform.Find("Layout/InfoArea/Hide")?.gameObject ?? transform.Find("InfoArea/Hide")?.gameObject;
            }

            if (graftingButton == null)
            {
                graftingButton = transform.Find("Layout/Grafting")?.GetComponent<Button>() ?? transform.Find("Grafting")?.GetComponent<Button>();
            }
            if (graftingButton != null)
            {
                if (graftingCostText == null) graftingCostText = graftingButton.transform.Find("Gems/rewardcount")?.GetComponent<TMP_Text>();
                if (graftingBlessingsText == null) graftingBlessingsText = graftingButton.transform.Find("Blessings")?.GetComponent<TMP_Text>();
                graftingButton.onClick.AddListener(OnGraftingClicked);
            }
            if (descBoxHideImage == null && descBoxRt != null)
            {
                descBoxHideImage = descBoxRt.Find("Hide")?.gameObject;
            }
            if (blessingEnergyBar == null && descBoxRt != null)
            {
                blessingEnergyBar = descBoxRt.GetComponentInChildren<BlessingEnergyBarUI>(true);
            }
            EnsureBonusAndExpiryLabels();

            if (preButton != null)
            {
                preButton.onClick.AddListener(OnPreClicked);
                BindHoldButton(preButton, -1);
            }
            if (nextButton != null)
            {
                nextButton.onClick.AddListener(OnNextClicked);
                BindHoldButton(nextButton, 1);
            }
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (claimButton != null) claimButton.onClick.AddListener(OnClaimClicked);
        }

        private void OnEnable()
        {
            _expiryTickTimer = 0f;
            CarpFlow.Localization.LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
            RefreshAllTexts();
        }

        private void Update()
        {
            if (_isGrafting || (panel != null && !panel.gameObject.activeInHierarchy))
            {
                StopHoldNavigation();
                return;
            }

            UpdateHoldNavigation();

            if (_service == null || _currentIndex < 0 || _currentIndex >= _service.TotalCount) return;

            var def = _service.GetFishByIndex(_currentIndex);
            if (def == null || !def.IsRainbow || !_service.IsUnlocked(def.id)) return;

            _expiryTickTimer += Time.unscaledDeltaTime;
            if (_expiryTickTimer < 1f) return;
            _expiryTickTimer = 0f;

            int capBonus = _service.GetActiveRareFishCapacityBonus();
            if (capBonus <= 0)
            {
                UpdateFishInfoUI(_currentIndex);
            }
            else
            {
                UpdateRainbowExpiryText(def, CarpFlow.Localization.LocalizationManager.Instance);
            }
        }

        private void OnDisable()
        {
            StopHoldNavigation();
            UnpinCurrencyOverlay();
            CarpFlow.Localization.LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
            if (_graftingCoroutine != null)
            {
                StopCoroutine(_graftingCoroutine);
                _graftingCoroutine = null;
            }
            RestoreUiImmediate();
        }

        private void HandleLanguageChanged(string newLang)
        {
            RefreshAllTexts();
        }

        public void RefreshAllTexts()
        {
            var loc = CarpFlow.Localization.LocalizationManager.Instance;
            if (headerTitle != null)
            {
                headerTitle.text = loc != null ? loc.GetWithFallback("ui.fish_collection.title", "SỔ SƯU TẦM") : "SỔ SƯU TẦM";
                loc?.ApplyFontAndMaterial(headerTitle);
            }
            if (claimLabel != null)
            {
                loc?.ApplyFontAndMaterial(claimLabel);
            }
            if (counterLabel != null)
            {
                loc?.ApplyFontAndMaterial(counterLabel);
            }
            if (claimButtonText != null)
            {
                loc?.ApplyFontAndMaterial(claimButtonText);
            }
            if (graftingBlessingsText != null)
            {
                graftingBlessingsText.text = loc != null ? loc.GetWithFallback("ui.fish_collection.blessing", "CHÚC PHÚC") : "CHÚC PHÚC";
                loc?.ApplyFontAndMaterial(graftingBlessingsText);
            }
            if (graftingCostText != null)
            {
                loc?.ApplyFontAndMaterial(graftingCostText);
            }

            if (_service != null && _currentIndex >= 0 && _currentIndex < _service.TotalCount)
            {
                UpdateFishInfoUI(_currentIndex);
            }

            if (_currCenterSlot != null) _currCenterSlot.RefreshLocalization();
            if (_currLeftSlot != null) _currLeftSlot.RefreshLocalization();
            if (_currRightSlot != null) _currRightSlot.RefreshLocalization();
        }

        private void InitPositionsOnce()
        {
            if (_positionsInitialized) return;

            // Đọc vị trí và kích thước thiết kế gốc 1 lần duy nhất từ RectTransform của SlotCenter
            if (slotCenterRt != null)
            {
                _centerPos = slotCenterRt.anchoredPosition;
                _canonicalSlotSize = slotCenterRt.sizeDelta;
            }
            else
            {
                _centerPos = new Vector2(0f, -56.48f);
                _canonicalSlotSize = new Vector2(678.47f, 410.66f);
            }

            if (slotLeftRt != null) _leftPos = slotLeftRt.anchoredPosition;
            else _leftPos = new Vector2(-320f, 0f);

            if (slotRightRt != null) _rightPos = slotRightRt.anchoredPosition;
            else _rightPos = new Vector2(321f, 0f);

            _farLeftPos = _leftPos + (_leftPos - _centerPos) * 0.9f;
            _farRightPos = _rightPos + (_rightPos - _centerPos) * 0.9f;

            // Đồng bộ kích thước chuẩn (sizeDelta) cho cả 3 slot để khi hoán đổi vị trí (Next/Pre),
            // con cá vào slot chính luôn to đẹp 100% đúng chuẩn SlotCenter và con cá ở 2 bên thu nhỏ tương ứng
            if (slotCenterRt != null) slotCenterRt.sizeDelta = _canonicalSlotSize;
            if (slotLeftRt != null) slotLeftRt.sizeDelta = _canonicalSlotSize;
            if (slotRightRt != null) slotRightRt.sizeDelta = _canonicalSlotSize;

            if (carouselAreaRt == null) carouselAreaRt = transform.Find("CarouselArea")?.GetComponent<RectTransform>();
            if (layoutRt == null) layoutRt = transform.Find("Layout")?.GetComponent<RectTransform>();
            if (headerRt == null) headerRt = transform.Find("Header")?.GetComponent<RectTransform>();

            if (carouselAreaRt != null)
            {
                _carouselBasePos = carouselAreaRt.anchoredPosition;
            }

            _positionsInitialized = true;
        }

        private void EnsureVfx()
        {
            if (itemSparkleYellow == null)
            {
                foreach (var child in GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "ItemSparkleYellow")
                    {
                        itemSparkleYellow = child.gameObject;
                        break;
                    }
                }
            }

            if (magicDust == null)
            {
                foreach (var child in GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "MagicDust")
                    {
                        magicDust = child.gameObject;
                        break;
                    }
                }
            }
        }

        private void SetVfxActive(bool active)
        {
            SetVfxState(active, active);
        }

        private void SetVfxState(bool showSparkle, bool showMagicDust)
        {
            EnsureVfx();
            SetParticleActive(itemSparkleYellow, showSparkle);
            SetParticleActive(magicDust, showMagicDust);
        }

        private void SetParticleActive(GameObject go, bool active)
        {
            if (go == null) return;
            if (go.activeSelf != active)
            {
                go.SetActive(active);
            }
            var ps = go.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                if (active) ps.Play(true);
                else ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void EnsureSlotViews()
        {
            if (slotLeftView == null && slotLeft != null)
            {
                slotLeftView = slotLeft.GetComponent<FishSlotView>() ?? slotLeft.gameObject.AddComponent<FishSlotView>();
            }
            if (slotCenterView == null && slotCenter != null)
            {
                slotCenterView = slotCenter.GetComponent<FishSlotView>() ?? slotCenter.gameObject.AddComponent<FishSlotView>();
            }
            if (slotRightView == null && slotRight != null)
            {
                slotRightView = slotRight.GetComponent<FishSlotView>() ?? slotRight.gameObject.AddComponent<FishSlotView>();
            }

            if (_currCenterSlot == null) _currCenterSlot = slotCenterView;
            if (_currLeftSlot == null) _currLeftSlot = slotLeftView;
            if (_currRightSlot == null) _currRightSlot = slotRightView;
        }

        private void ResetSlotsToCanonical()
        {
            if (_transitionSeq != null && _transitionSeq.IsActive())
            {
                _transitionSeq.Kill(false);
                _transitionSeq = null;
            }
            _isTransitioning = false;

            EnsureSlotViews();
            InitPositionsOnce();

            // Khôi phục đúng vai trò gốc của 3 slot
            _currCenterSlot = slotCenterView;
            _currLeftSlot = slotLeftView;
            _currRightSlot = slotRightView;

            if (slotCenterView != null)
            {
                slotCenterView.RectTransform.DOKill();
                slotCenterView.RectTransform.anchoredPosition = _centerPos;
                slotCenterView.RectTransform.localScale = centerBaseScale;
                slotCenterView.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                slotCenterView.RectTransform.sizeDelta = _canonicalSlotSize;
                if (slotCenterView.CanvasGroup != null) slotCenterView.CanvasGroup.alpha = 1f;
                slotCenterView.SetAnimated(false);
                slotCenterView.transform.SetAsLastSibling();
                slotCenterView.SetOnClick(null);
            }

            if (slotLeftView != null)
            {
                slotLeftView.RectTransform.DOKill();
                slotLeftView.RectTransform.anchoredPosition = _leftPos;
                slotLeftView.RectTransform.localScale = sideBaseScale;
                slotLeftView.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                slotLeftView.RectTransform.sizeDelta = _canonicalSlotSize;
                float targetAlpha = (slotLeftView.Visual != null && !slotLeftView.Visual.IsLocked) ? 1f : 0.65f;
                if (slotLeftView.CanvasGroup != null) slotLeftView.CanvasGroup.alpha = targetAlpha;
                slotLeftView.SetAnimated(false);
                slotLeftView.SetOnClick(OnPreClicked);
            }

            if (slotRightView != null)
            {
                slotRightView.RectTransform.DOKill();
                slotRightView.RectTransform.anchoredPosition = _rightPos;
                slotRightView.RectTransform.localScale = sideBaseScale;
                slotRightView.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                slotRightView.RectTransform.sizeDelta = _canonicalSlotSize;
                float targetAlpha = (slotRightView.Visual != null && !slotRightView.Visual.IsLocked) ? 1f : 0.65f;
                if (slotRightView.CanvasGroup != null) slotRightView.CanvasGroup.alpha = targetAlpha;
                slotRightView.SetAnimated(false);
                slotRightView.SetOnClick(OnNextClicked);
            }
        }

        private void EnsureServices()
        {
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
            }
        }

        protected override void OnShow()
        {
            base.OnShow();
            PinCurrencyOverlay();

            ResetSlotsToCanonical();
            EnsureServices();
            RefreshAllTexts();

            if (_service == null || _service.TotalCount == 0) return;

            // Target is the first unlocked fish whose blessing is not finished yet
            _targetIndex = _service.GetFirstUnblessedIndex();

            // Yêu cầu: khi mở panel lên chỉ cần trượt 1 lần thôi nhưng chậm như lúc next để tạo cảm giác trượt
            if (_targetIndex > 0)
            {
                if (_flipCoroutine != null) StopCoroutine(_flipCoroutine);
                _flipCoroutine = StartCoroutine(OpenSlideRoutine(_targetIndex));
            }
            else
            {
                ShowIndex(0, false);
                PunchCenterSlot();
            }
        }

        public override void Close()
        {
            if (_isGrafting) return;
            base.Close();
        }

        private CanvasGroup GetOrAddCanvasGroup(RectTransform rt)
        {
            if (rt == null) return null;
            var cg = rt.GetComponent<CanvasGroup>();
            if (cg == null) cg = rt.gameObject.AddComponent<CanvasGroup>();
            return cg;
        }

        private void RestoreUiAfterGrafting()
        {
            if (carouselAreaRt != null)
            {
                carouselAreaRt.DOKill();
                carouselAreaRt.anchoredPosition = _carouselBasePos;
            }

            var headerCg = headerRt != null ? headerRt.GetComponent<CanvasGroup>() : null;
            if (headerCg != null)
            {
                headerCg.DOKill();
                headerCg.alpha = 1f;
                headerCg.blocksRaycasts = true;
                headerCg.interactable = true;
            }

            var layoutCg = layoutRt != null ? layoutRt.GetComponent<CanvasGroup>() : null;
            if (layoutCg != null)
            {
                layoutCg.DOKill();
                layoutCg.alpha = 1f;
                layoutCg.blocksRaycasts = true;
                layoutCg.interactable = true;
            }

            if (itemSparkleYellow != null)
            {
                itemSparkleYellow.transform.DOKill();
                itemSparkleYellow.transform.localScale = Vector3.one;
                itemSparkleYellow.transform.localRotation = Quaternion.identity;
            }
            if (magicDust != null)
            {
                magicDust.transform.DOKill();
                magicDust.transform.localScale = Vector3.one;
                magicDust.transform.localRotation = Quaternion.identity;
            }

            if (_currCenterSlot != null && _currCenterSlot.RectTransform != null)
            {
                _currCenterSlot.RectTransform.DOKill();
                _currCenterSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
            }
            if (_currLeftSlot != null && _currLeftSlot.RectTransform != null)
            {
                _currLeftSlot.RectTransform.DOKill();
                _currLeftSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
            }
            if (_currRightSlot != null && _currRightSlot.RectTransform != null)
            {
                _currRightSlot.RectTransform.DOKill();
                _currRightSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
            }

            if (closeButton != null) closeButton.interactable = true;
            if (graftingButton != null) graftingButton.interactable = true;
            if (claimButton != null) claimButton.interactable = true;
            if (preButton != null) preButton.interactable = _currentIndex > 0;
            if (nextButton != null) nextButton.interactable = _service != null && _currentIndex < _service.TotalCount - 1;
        }

        protected override void OnHide()
        {
            StopHoldNavigation();

            if (_flipCoroutine != null)
            {
                StopCoroutine(_flipCoroutine);
                _flipCoroutine = null;
            }
            _isFlipping = false;

            if (_graftingCoroutine != null)
            {
                StopCoroutine(_graftingCoroutine);
                _graftingCoroutine = null;
            }
            _isGrafting = false;

            RestoreUiAfterGrafting();

            SetVfxState(false, false);
            ResetSlotsToCanonical();
            Services.Get<FeedbackEventRouter>()?.NotifyCodexClosed();
            UnpinCurrencyOverlay();

            base.OnHide();
        }

        private void PinCurrencyOverlay()
        {
            if (_currencyPinned) return;
            _currencyPinned = true;
            CoinFlyFx.PinOverlay();
        }

        private void UnpinCurrencyOverlay()
        {
            if (!_currencyPinned) return;
            _currencyPinned = false;
            CoinFlyFx.UnpinOverlay();
        }

        private void CompleteCurrentTransition()
        {
            if (_transitionSeq != null && _transitionSeq.IsActive())
            {
                _transitionSeq.Kill(false);
                _transitionSeq = null;
            }

            if (_currCenterSlot != null)
            {
                _currCenterSlot.RectTransform.DOKill();
                _currCenterSlot.RectTransform.anchoredPosition = _centerPos;
                _currCenterSlot.RectTransform.localScale = centerBaseScale;
                _currCenterSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                _currCenterSlot.RectTransform.sizeDelta = _canonicalSlotSize;
                if (_currCenterSlot.CanvasGroup != null) _currCenterSlot.CanvasGroup.alpha = 1f;
            }
            if (_currLeftSlot != null)
            {
                _currLeftSlot.RectTransform.DOKill();
                _currLeftSlot.RectTransform.anchoredPosition = _leftPos;
                _currLeftSlot.RectTransform.localScale = sideBaseScale;
                _currLeftSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                _currLeftSlot.RectTransform.sizeDelta = _canonicalSlotSize;
                bool isUnlocked = _service != null && _currentIndex > 0 && _service.IsUnlockedByIndex(_currentIndex - 1);
                if (_currLeftSlot.CanvasGroup != null) _currLeftSlot.CanvasGroup.alpha = isUnlocked ? 1f : 0.65f;
            }
            if (_currRightSlot != null)
            {
                _currRightSlot.RectTransform.DOKill();
                _currRightSlot.RectTransform.anchoredPosition = _rightPos;
                _currRightSlot.RectTransform.localScale = sideBaseScale;
                _currRightSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                _currRightSlot.RectTransform.sizeDelta = _canonicalSlotSize;
                bool isUnlocked = _service != null && _currentIndex < _service.TotalCount - 1 && _service.IsUnlockedByIndex(_currentIndex + 1);
                if (_currRightSlot.CanvasGroup != null) _currRightSlot.CanvasGroup.alpha = isUnlocked ? 1f : 0.65f;
            }

            _isTransitioning = false;
        }

        /// <summary>
        /// Khi mở panel lên, chỉ trượt 1 lần duy nhất từ con cá liền trước sang con cá đích,
        /// với tốc độ trượt mượt mà giống như bấm Next để tạo cảm giác trượt rõ ràng.
        /// </summary>
        private IEnumerator OpenSlideRoutine(int target)
        {
            _isFlipping = true;

            // 1. Hiển thị ở con cá liền trước (target - 1)
            ShowIndex(target - 1, false);

            // 2. Chờ 0.16s để panel kịp hiển thị trọn vẹn và người chơi nhận thức rõ vị trí bắt đầu
            yield return new WaitForSecondsRealtime(0.16f);

            // 3. Trượt 1 lần duy nhất sang con cá đích (openSlideDuration = 0.28s) mượt mà như lúc bấm Next
            SlideTransition(1, openSlideDuration);
            Services.Get<IFeedbackService>()?.Play(
                FeedbackId.SFX_META_CODEX_SLIDE,
                FeedbackContext.WithDirection(1));

            _isFlipping = false;
        }

        private void PunchCenterSlot()
        {
            if (_currCenterSlot != null)
            {
                _currCenterSlot.Punch(0.20f, 0.3f);
            }
            else if (slotCenterRt != null)
            {
                slotCenterRt.DOKill();
                slotCenterRt.localScale = centerBaseScale;
                slotCenterRt.DOPunchScale(Vector3.one * 0.20f, 0.3f, 5, 0.5f).SetUpdate(true);
            }
        }

        public void SkipFlip()
        {
            if (!_isFlipping) return;
            if (_flipCoroutine != null)
            {
                StopCoroutine(_flipCoroutine);
                _flipCoroutine = null;
            }
            _isFlipping = false;
            ResetSlotsToCanonical();
            ShowIndex(_targetIndex, false);
            PunchCenterSlot();
        }

        /// <summary>
        /// Jump directly to a specific fish by its ID.
        /// </summary>
        public void JumpToFish(int fishId)
        {
            EnsureServices();
            if (_service == null) return;

            int idx = _service.Config != null ? _service.Config.IndexOfId(fishId) : fishId;
            if (idx >= 0)
            {
                ResetSlotsToCanonical();
                ShowIndex(idx, false);
                PunchCenterSlot();
            }
        }

        public void ShowIndex(int index, bool isQuickFlip = false)
        {
            if (!isQuickFlip)
            {
                CompleteCurrentTransition();
            }
            EnsureServices();
            EnsureSlotViews();
            InitPositionsOnce();
            if (_service == null) return;

            int total = _service.TotalCount;
            if (total == 0) return;

            _currentIndex = Mathf.Clamp(index, 0, total - 1);

            var currentDef = _service.GetFishByIndex(_currentIndex);
            if (currentDef == null) return;

            Sprite fallbackSprite = _service.Config != null ? _service.Config.defaultFishSprite : null;
            Sprite[] swimFrames = _service.Config != null ? _service.Config.swimFrames : null;

            // 1. Center Slot
            if (_currCenterSlot != null)
            {
                bool isLocked = !_service.IsUnlocked(currentDef.id);
                _currCenterSlot.SetActive(true);
                _currCenterSlot.Setup(currentDef, _palette, isLocked, fallbackSprite, 1f, swimFrames);
                _currCenterSlot.SetAnimated(!isQuickFlip);
                _currCenterSlot.transform.SetAsLastSibling();
                _currCenterSlot.RectTransform.anchoredPosition = _centerPos;
                _currCenterSlot.RectTransform.localScale = centerBaseScale;
                _currCenterSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                _currCenterSlot.RectTransform.sizeDelta = _canonicalSlotSize;
                if (_currCenterSlot.CanvasGroup != null) _currCenterSlot.CanvasGroup.alpha = 1f;
                _currCenterSlot.SetOnClick(null);
            }

            // 2. Left Slot
            int leftIdx = _currentIndex - 1;
            if (leftIdx >= 0)
            {
                var leftDef = _service.GetFishByIndex(leftIdx);
                bool leftLocked = leftDef != null && !_service.IsUnlocked(leftDef.id);
                float leftAlpha = leftLocked ? 0.65f : 1f;

                if (_currLeftSlot != null)
                {
                    _currLeftSlot.SetActive(true);
                    _currLeftSlot.Setup(leftDef, _palette, leftLocked, fallbackSprite, leftAlpha, swimFrames);
                    _currLeftSlot.SetAnimated(false);
                    _currLeftSlot.RectTransform.anchoredPosition = _leftPos;
                    _currLeftSlot.RectTransform.localScale = sideBaseScale;
                    _currLeftSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                    _currLeftSlot.RectTransform.sizeDelta = _canonicalSlotSize;
                    if (_currLeftSlot.CanvasGroup != null) _currLeftSlot.CanvasGroup.alpha = leftAlpha;
                    _currLeftSlot.SetOnClick(OnPreClicked);
                }
            }
            else
            {
                if (_currLeftSlot != null) _currLeftSlot.SetActive(false);
            }

            // 3. Right Slot
            int rightIdx = _currentIndex + 1;
            if (rightIdx < total)
            {
                var rightDef = _service.GetFishByIndex(rightIdx);
                bool rightLocked = rightDef != null && !_service.IsUnlocked(rightDef.id);
                float rightAlpha = rightLocked ? 0.65f : 1f;

                if (_currRightSlot != null)
                {
                    _currRightSlot.SetActive(true);
                    _currRightSlot.Setup(rightDef, _palette, rightLocked, fallbackSprite, rightAlpha, swimFrames);
                    _currRightSlot.SetAnimated(false);
                    _currRightSlot.RectTransform.anchoredPosition = _rightPos;
                    _currRightSlot.RectTransform.localScale = sideBaseScale;
                    _currRightSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                    _currRightSlot.RectTransform.sizeDelta = _canonicalSlotSize;
                    if (_currRightSlot.CanvasGroup != null) _currRightSlot.CanvasGroup.alpha = rightAlpha;
                    _currRightSlot.SetOnClick(OnNextClicked);
                }
            }
            else
            {
                if (_currRightSlot != null) _currRightSlot.SetActive(false);
            }

            UpdateFishInfoUI(_currentIndex);

            if (!isQuickFlip)
            {
                _service.LastViewedIndex = _currentIndex;
            }
        }

        private void UpdateFishInfoUI(int index)
        {
            if (_service == null) return;
            var def = _service.GetFishByIndex(index);
            if (def == null) return;

            EnsureBonusAndExpiryLabels();

            int total = _service.TotalCount;
            bool isUnlocked = _service.IsUnlocked(def.id);
            bool isGrafted = isUnlocked && _service.IsGrafted(def.id);
            bool hasFullBlessing = isGrafted && _service.GetBlessingStep(def.id) >= FishCollectionService.MaxBlessingSteps;
            bool canClaim = isGrafted && _service.CanClaim(def.id);

            // Cá chưa unlock: ẩn cả 2 VFX. Cá unlock: hiện ItemSparkleYellow. Chỉ khi chúc phúc đủ 3 lần mới hiện MagicDust.
            SetVfxState(isUnlocked, hasFullBlessing);

            var loc = CarpFlow.Localization.LocalizationManager.Instance;

            // 4. Name & Counter
            // Yêu cầu: Cá chưa mở khóa: name bị ẩn và Hide hiện.
            if (nameHideImage == null)
            {
                nameHideImage = transform.Find("Layout/InfoArea/Hide")?.gameObject ?? transform.Find("InfoArea/Hide")?.gameObject;
            }

            if (isUnlocked)
            {
                if (nameLabel != null)
                {
                    nameLabel.gameObject.SetActive(true);
                    nameLabel.text = def.displayName.ToUpper();
                    loc?.ApplyFontAndMaterial(nameLabel);
                }
                if (nameHideImage != null)
                {
                    nameHideImage.SetActive(false);
                }
            }
            else
            {
                if (nameLabel != null)
                {
                    nameLabel.gameObject.SetActive(false);
                }
                if (nameHideImage != null)
                {
                    nameHideImage.SetActive(true);
                }
            }

            if (counterLabel != null)
            {
                counterLabel.text = $"{index + 1} / {total}";
                loc?.ApplyFontAndMaterial(counterLabel);
            }

            // 5. Khung mô tả (DescBox) - Ẩn đi khi chưa unlock
            if (descBoxRt != null)
            {
                descBoxRt.gameObject.SetActive(isUnlocked);
            }

            if (isUnlocked)
            {
                if (!isGrafted)
                {
                    bool revealSpecialInfo = def.IsRainbow;

                    // Khi mở khóa cá thường nhưng chưa chúc phúc: ẩn nội dung title & câu chúc, hiện icon che (?).
                    // Với Cá Cầu Vồng đặc biệt từ Lucky Spin: hiện ngay danh xưng & câu chúc khi mở khóa.
                    if (titleLabel != null)
                    {
                        titleLabel.gameObject.SetActive(revealSpecialInfo);
                        if (revealSpecialInfo)
                        {
                            string key = $"fish.title.{def.id}";
                            titleLabel.text = loc != null ? loc.GetWithFallback(key, def.title) : def.title;
                            loc?.ApplyFontAndMaterial(titleLabel);
                        }
                    }
                    if (descBoxHideImage != null)
                    {
                        descBoxHideImage.SetActive(!revealSpecialInfo);
                    }

                    int step = _service.GetBlessingStep(def.id);
                    int maxSteps = FishCollectionService.MaxBlessingSteps;
                    int stepCost = _service.GetStepCostGems(def.id);
                    int singleFishBonusPct = _service.GetSingleFishGemBonusPercent(def.id);

                    if (descriptionLabel != null)
                    {
                        descriptionLabel.gameObject.SetActive(true);
                        if (revealSpecialInfo)
                        {
                            string key = $"fish.desc.{def.id}";
                            descriptionLabel.text = loc != null ? loc.GetWithFallback(key, def.description) : def.description;
                        }
                        else
                        {
                            descriptionLabel.text = "...";
                        }
                        loc?.ApplyFontAndMaterial(descriptionLabel);
                    }
                    if (blessingEnergyBar != null)
                    {
                        blessingEnergyBar.gameObject.SetActive(!def.IsRainbow);
                        if (!def.IsRainbow)
                        {
                            blessingEnergyBar.SetState(def.id, step, maxSteps, singleFishBonusPct, hasRainbowToken: false, isGrafted: false);
                        }
                    }
                    UpdateRainbowExpiryText(def, loc);

                    // Hiện nút Grafting (giữ chữ CHÚC PHÚC gọn gàng, không kèm (1/3))
                    if (graftingButton != null)
                    {
                        graftingButton.gameObject.SetActive(true);
                        if (graftingCostText != null)
                        {
                            graftingCostText.text = $"{stepCost}";
                            loc?.ApplyFontAndMaterial(graftingCostText);
                        }
                        if (graftingBlessingsText != null)
                        {
                            graftingBlessingsText.gameObject.SetActive(true);
                            graftingBlessingsText.text = loc != null ? loc.GetWithFallback("ui.fish_collection.blessing", "CHÚC PHÚC") : "CHÚC PHÚC";
                            loc?.ApplyFontAndMaterial(graftingBlessingsText);
                        }
                    }

                    // Nút Claim bị ẩn
                    if (claimButton != null)
                    {
                        claimButton.gameObject.SetActive(false);
                    }

                    UpdateTotalBonusText(isUnlocked: true, loc);
                }
                else
                {
                    // Đã chúc phúc thành công: hiển thị cả câu chúc cũ (descriptionLabel) lẫn Thanh Năng Lượng 3/3 thu gọn bên dưới
                    if (titleLabel != null)
                    {
                        titleLabel.gameObject.SetActive(true);
                        string key = $"fish.title.{def.id}";
                        titleLabel.text = loc != null ? loc.GetWithFallback(key, def.title) : def.title;
                        loc?.ApplyFontAndMaterial(titleLabel);
                    }
                    if (descBoxHideImage != null)
                    {
                        descBoxHideImage.SetActive(false);
                    }

                    if (descriptionLabel != null)
                    {
                        descriptionLabel.gameObject.SetActive(true);
                        string key = $"fish.desc.{def.id}";
                        descriptionLabel.text = loc != null ? loc.GetWithFallback(key, def.description) : def.description;
                        loc?.ApplyFontAndMaterial(descriptionLabel);
                    }

                    if (blessingEnergyBar != null && !def.IsRainbow)
                    {
                        blessingEnergyBar.gameObject.SetActive(true);
                        int singleFishBonusPct = _service.GetSingleFishGemBonusPercent(def.id);
                        int maxSteps = FishCollectionService.MaxBlessingSteps;
                        blessingEnergyBar.SetState(def.id, maxSteps, maxSteps, singleFishBonusPct, hasRainbowToken: false, isGrafted: true);
                    }
                    UpdateRainbowExpiryText(def, loc);

                    // Ẩn nút Grafting
                    if (graftingButton != null)
                    {
                        graftingButton.gameObject.SetActive(false);
                    }

                    // Khi chúc phúc đủ 3 lần: ưu tiên hiện nút NHẬN/CLAIM kèm thưởng Gems trước, sau khi nhận mới chuyển thành Triệu hồi / Thu hồi
                    if (claimButton != null)
                    {
                        claimButton.gameObject.SetActive(true);
                        var gemsChild = claimButton.transform.Find("Gems");
                        var btnImg = claimButton.image;

                        if (canClaim)
                        {
                            if (gemsChild != null) gemsChild.gameObject.SetActive(true);
                            if (btnImg != null && summonButtonSprite != null) btnImg.sprite = summonButtonSprite;

                            if (claimButtonText != null)
                            {
                                claimButtonText.text = $"{def.rewardGems}";
                                loc?.ApplyFontAndMaterial(claimButtonText);
                            }
                            if (claimLabel != null)
                            {
                                var labelRt = claimLabel.rectTransform;
                                labelRt.anchoredPosition = new Vector2(0f, 29f);
                                labelRt.sizeDelta = new Vector2(-16f, -64.21f);
                                claimLabel.text = loc != null ? loc.GetWithFallback("ui.common.claim_upper", "CLAIM") : "CLAIM";
                                loc?.ApplyFontAndMaterial(claimLabel);
                            }
                        }
                        else
                        {
                            if (gemsChild != null) gemsChild.gameObject.SetActive(false);

                            bool isSummoned = _service.IsSummoned(def.id);
                            if (btnImg != null)
                            {
                                Sprite targetSprite = isSummoned ? recallButtonSprite : summonButtonSprite;
                                if (targetSprite != null) btnImg.sprite = targetSprite;
                            }

                            if (claimLabel != null)
                            {
                                var labelRt = claimLabel.rectTransform;
                                labelRt.anchoredPosition = new Vector2(0f, 9.5495f);
                                labelRt.sizeDelta = new Vector2(-16f, -29.099f);
                                int summonedCount = _service.SummonedCount;
                                int maxSummoned = FishCollectionService.MaxSummonedFish;
                                claimLabel.text = isSummoned
                                    ? (loc != null ? loc.GetWithFallback("ui.fish_collection.recall", "Thu hồi") : "Thu hồi")
                                    : (loc != null ? loc.GetWithFallback("ui.fish_collection.summon_fmt", $"Triệu hồi\n({summonedCount}/{maxSummoned})", summonedCount, maxSummoned) : $"Triệu hồi\n({summonedCount}/{maxSummoned})");
                                loc?.ApplyFontAndMaterial(claimLabel);
                            }
                        }
                    }

                    UpdateTotalBonusText(isUnlocked: true, loc);
                }
            }
            else
            {
                // Chưa unlock: ẩn cả Grafting, Claim, EnergyBar, HSD và Tổng chúc phúc
                if (blessingEnergyBar != null) blessingEnergyBar.gameObject.SetActive(false);
                if (rainbowExpiryLabel != null) rainbowExpiryLabel.gameObject.SetActive(false);
                if (totalBonusLabel != null) totalBonusLabel.gameObject.SetActive(false);
                if (graftingButton != null) graftingButton.gameObject.SetActive(false);
                if (claimButton != null) claimButton.gameObject.SetActive(false);
            }

            if (layoutRt != null)
            {
                LayoutRebuilder.MarkLayoutForRebuild(layoutRt);
            }

            // Navigation buttons interactability
            if (preButton != null) preButton.interactable = index > 0;
            if (nextButton != null) nextButton.interactable = index < total - 1;
        }

        private void EnsureBonusAndExpiryLabels()
        {
            if (layoutRt == null)
            {
                layoutRt = transform.Find("Layout") as RectTransform;
            }
            if (layoutRt != null)
            {
                var vlg = layoutRt.GetComponent<VerticalLayoutGroup>();
                if (vlg != null)
                {
                    vlg.padding.top = 10;
                    vlg.spacing = 18f;
                }
            }

            if (rainbowExpiryLabel != null)
            {
                rainbowExpiryLabel.gameObject.SetActive(false);
            }

            if (totalBonusLabel == null && layoutRt != null)
            {
                totalBonusLabel = layoutRt.Find("TotalBonusText")?.GetComponent<TMP_Text>();
                if (totalBonusLabel == null)
                {
                    totalBonusLabel = CreateRuntimeLabel(
                        layoutRt,
                        "TotalBonusText",
                        new Color(0.65f, 1f, 0.88f, 1f),
                        new Vector2(680f, 42f),
                        Vector2.zero,
                        centerAnchors: false);
                    if (totalBonusLabel != null)
                    {
                        totalBonusLabel.rectTransform.SetAsLastSibling();
                    }
                }
            }
        }

        private TMP_Text CreateRuntimeLabel(
            RectTransform parent,
            string labelName,
            Color color,
            Vector2 sizeDelta,
            Vector2 anchoredPos,
            bool centerAnchors)
        {
            if (parent == null || descriptionLabel == null) return null;

            var clone = Instantiate(descriptionLabel, parent);
            clone.name = labelName;
            clone.gameObject.layer = parent.gameObject.layer;

            var rt = clone.rectTransform;
            rt.anchorMin = centerAnchors ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 1f);
            rt.anchorMax = rt.anchorMin;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            rt.localScale = Vector3.one;

            clone.text = string.Empty;
            clone.color = color;
            clone.fontStyle = FontStyles.Bold;
            clone.enableAutoSizing = true;
            clone.fontSizeMin = 20f;
            clone.fontSizeMax = 30f;
            clone.fontSize = 30f;
            clone.alignment = TextAlignmentOptions.Center;
            clone.textWrappingMode = TextWrappingModes.NoWrap;
            clone.raycastTarget = false;
            clone.gameObject.SetActive(false);
            return clone;
        }

        private void UpdateRainbowExpiryText(FishDefinition def, CarpFlow.Localization.LocalizationManager loc)
        {
            if (rainbowExpiryLabel != null)
            {
                rainbowExpiryLabel.gameObject.SetActive(false);
            }
            if (def == null || !def.IsRainbow || _service == null || !_service.IsUnlocked(def.id))
            {
                return;
            }

            int capBonus = _service.GetActiveRareFishCapacityBonus();
            string timeLeft = _service.FormatRareFishRemainingTime();
            if (blessingEnergyBar != null)
            {
                bool show = capBonus > 0 && !string.IsNullOrEmpty(timeLeft);
                blessingEnergyBar.gameObject.SetActive(show);
                if (show)
                {
                    blessingEnergyBar.SetRainbowState(capBonus, timeLeft);
                }
            }
        }

        private void UpdateTotalBonusText(bool isUnlocked, CarpFlow.Localization.LocalizationManager loc)
        {
            if (totalBonusLabel == null) return;
            if (!isUnlocked || _service == null)
            {
                totalBonusLabel.gameObject.SetActive(false);
                return;
            }

            int totalBonusPct = _service.GetGemBonusPercent();
            totalBonusLabel.gameObject.SetActive(true);
            totalBonusLabel.text = loc != null
                ? loc.GetWithFallback("ui.fish_collection.total_bonus_fmt", $"Tổng chúc phúc: +{totalBonusPct}% Gems", totalBonusPct)
                : $"Tổng chúc phúc: +{totalBonusPct}% Gems";
            loc?.ApplyFontAndMaterial(totalBonusLabel);
        }

        public void OnNextClicked()
        {
            if (_suppressClickDirection == 1 && _suppressClickFrame == Time.frameCount)
            {
                _suppressClickDirection = 0;
                return;
            }
            _suppressClickDirection = 0;
            StepCarousel(1, 0.22f, skipFlipOnly: true);
        }

        public void OnPreClicked()
        {
            if (_suppressClickDirection == -1 && _suppressClickFrame == Time.frameCount)
            {
                _suppressClickDirection = 0;
                return;
            }
            _suppressClickDirection = 0;
            StepCarousel(-1, 0.22f, skipFlipOnly: true);
        }

        private bool StepCarousel(int direction, float slideDuration, bool skipFlipOnly)
        {
            if (_isGrafting) return false;
            if (_isFlipping)
            {
                SkipFlip();
                if (skipFlipOnly) return false;
            }

            EnsureServices();
            if (_service == null) return false;

            int targetIndex = _currentIndex + direction;
            if (targetIndex < 0 || targetIndex >= _service.TotalCount) return false;

            SlideTransition(direction, slideDuration);
            Services.Get<IFeedbackService>()?.Play(
                FeedbackId.SFX_META_CODEX_SLIDE,
                FeedbackContext.WithDirection(direction));
            return true;
        }

        private void BindHoldButton(Button btn, int direction)
        {
            if (btn == null) return;
            var listener = btn.GetComponent<NavHoldListener>() ?? btn.gameObject.AddComponent<NavHoldListener>();
            listener.Init(this, btn, direction);
        }

        private void BeginHoldNavigation(int direction)
        {
            if (_isGrafting || direction == 0) return;
            _suppressClickDirection = 0;
            _holdDirection = direction;
            _holdTimer = holdInitialDelay;
            _holdStepped = false;
        }

        private void EndHoldNavigation(int direction, bool suppressClickIfStepped)
        {
            if (_holdDirection != direction) return;
            if (_holdStepped && suppressClickIfStepped)
            {
                _suppressClickDirection = direction;
                _suppressClickFrame = Time.frameCount;
            }
            StopHoldNavigation();
        }

        private void StopHoldNavigation()
        {
            _holdDirection = 0;
            _holdTimer = 0f;
            _holdStepped = false;
        }

        private void UpdateHoldNavigation()
        {
            if (_holdDirection == 0) return;
            var btn = _holdDirection < 0 ? preButton : nextButton;
            if (btn == null || !btn.gameObject.activeInHierarchy || !btn.interactable)
            {
                StopHoldNavigation();
                return;
            }

            if (_isFlipping)
            {
                SkipFlip();
            }

            _holdTimer -= Time.unscaledDeltaTime;
            if (_holdTimer > 0f) return;

            _holdTimer = holdRepeatInterval;
            _holdStepped = true;
            if (!StepCarousel(_holdDirection, holdSlideDuration, skipFlipOnly: false))
            {
                StopHoldNavigation();
            }
        }

        private sealed class NavHoldListener : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
        {
            private FishCollectionPanel _panel;
            private Button _button;
            private int _direction;

            public void Init(FishCollectionPanel panel, Button button, int direction)
            {
                _panel = panel;
                _button = button;
                _direction = direction;
            }

            public void OnPointerDown(PointerEventData eventData)
            {
                if (_panel == null || _button == null || !_button.IsInteractable()) return;
                _panel.BeginHoldNavigation(_direction);
            }

            public void OnPointerUp(PointerEventData eventData)
            {
                _panel?.EndHoldNavigation(_direction, suppressClickIfStepped: true);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                _panel?.EndHoldNavigation(_direction, suppressClickIfStepped: false);
            }

            private void OnDisable()
            {
                _panel?.EndHoldNavigation(_direction, suppressClickIfStepped: false);
            }
        }

        /// <summary>
        /// Smooth physical slide transition for Carousel navigation.
        /// direction > 0: Next (slides from Right to Left, center fish pushed left).
        /// direction < 0: Pre (slides from Left to Right, center fish pushed right).
        /// </summary>
        private void SlideTransition(int direction, float duration = 0.22f)
        {
            if (_isTransitioning)
            {
                CompleteCurrentTransition();
            }

            EnsureServices();
            if (_service == null) return;
            int total = _service.TotalCount;
            if (total == 0) return;

            int targetIndex = _currentIndex + direction;
            if (targetIndex < 0 || targetIndex >= total) return;

            Sprite fallbackSprite = _service.Config != null ? _service.Config.defaultFishSprite : null;
            Sprite[] swimFrames = _service.Config != null ? _service.Config.swimFrames : null;

            _isTransitioning = true;
            _transitionSeq = DOTween.Sequence().SetUpdate(true);

            if (direction > 0)
            {
                // NEXT: Trượt từ PHẢI sang TRÁI (cá ở giữa bị đẩy lùi về trái, cá bên phải trượt vào giữa)
                var movingOutToLeft = _currCenterSlot;
                var movingIntoCenter = _currRightSlot;
                var recycledSlot = _currLeftSlot;

                var outDef = _service.GetFishByIndex(_currentIndex);
                bool outLocked = outDef != null && !_service.IsUnlocked(outDef.id);
                float outTargetAlpha = outLocked ? 0.65f : 1f;

                _currLeftSlot = movingOutToLeft;
                _currCenterSlot = movingIntoCenter;
                _currRightSlot = recycledSlot;
                _currentIndex = targetIndex;

                // 1. Cá ở giữa bị đẩy lùi về bên trái
                movingOutToLeft.SetAnimated(false);
                var outRt = movingOutToLeft.RectTransform;
                _transitionSeq.Join(outRt.DOAnchorPos(_leftPos, duration).SetEase(Ease.OutCubic));
                _transitionSeq.Join(outRt.DOScale(sideBaseScale, duration).SetEase(Ease.OutCubic));
                if (movingOutToLeft.CanvasGroup != null)
                {
                    _transitionSeq.Join(movingOutToLeft.CanvasGroup.DOFade(outTargetAlpha, duration));
                }

                // 2. Cá bên phải trượt vào giữa và phóng to lên vị trí chính (alpha luôn là 1)
                movingIntoCenter.transform.SetAsLastSibling();
                movingIntoCenter.SetAnimated(true);
                var inRt = movingIntoCenter.RectTransform;
                _transitionSeq.Join(inRt.DOAnchorPos(_centerPos, duration).SetEase(Ease.OutCubic));
                _transitionSeq.Join(inRt.DOScale(centerBaseScale, duration).SetEase(Ease.OutCubic));
                if (movingIntoCenter.CanvasGroup != null)
                {
                    _transitionSeq.Join(movingIntoCenter.CanvasGroup.DOFade(1f, duration));
                }
                if (movingIntoCenter.Visual != null)
                {
                    movingIntoCenter.Visual.SetAlpha(1f);
                }

                // 3. Slot bên trái cũ được tái sử dụng để hiển thị con cá tiếp theo bên phải (targetIndex + 1)
                int upcomingRightIdx = targetIndex + 1;
                if (upcomingRightIdx < total)
                {
                    var upcomingDef = _service.GetFishByIndex(upcomingRightIdx);
                    bool isLocked = upcomingDef != null && !_service.IsUnlocked(upcomingDef.id);
                    float recTargetAlpha = isLocked ? 0.65f : 1f;
                    recycledSlot.SetActive(true);
                    recycledSlot.Setup(upcomingDef, _palette, isLocked, fallbackSprite, recTargetAlpha, swimFrames);
                    recycledSlot.SetAnimated(false);

                    var recRt = recycledSlot.RectTransform;
                    recRt.anchoredPosition = _farRightPos;
                    recRt.localScale = sideBaseScale;
                    recRt.localRotation = Quaternion.Euler(FishUpwardRotation);
                    recRt.sizeDelta = _canonicalSlotSize;
                    if (recycledSlot.CanvasGroup != null) recycledSlot.CanvasGroup.alpha = 0f;

                    _transitionSeq.Join(recRt.DOAnchorPos(_rightPos, duration).SetEase(Ease.OutCubic));
                    if (recycledSlot.CanvasGroup != null)
                    {
                        _transitionSeq.Join(recycledSlot.CanvasGroup.DOFade(recTargetAlpha, duration));
                    }
                }
                else
                {
                    var recRt = recycledSlot.RectTransform;
                    _transitionSeq.Join(recRt.DOAnchorPos(_farLeftPos, duration * 0.7f).SetEase(Ease.InCubic));
                    if (recycledSlot.CanvasGroup != null)
                    {
                        _transitionSeq.Join(recycledSlot.CanvasGroup.DOFade(0f, duration * 0.7f));
                    }
                    _transitionSeq.AppendCallback(() => recycledSlot.SetActive(false));
                }
            }
            else
            {
                // PREV: Trượt từ TRÁI sang PHẢI (cá ở giữa bị đẩy lùi về phải, cá bên trái trượt vào giữa)
                var movingOutToRight = _currCenterSlot;
                var movingIntoCenter = _currLeftSlot;
                var recycledSlot = _currRightSlot;

                var outDef = _service.GetFishByIndex(_currentIndex);
                bool outLocked = outDef != null && !_service.IsUnlocked(outDef.id);
                float outTargetAlpha = outLocked ? 0.65f : 1f;

                _currRightSlot = movingOutToRight;
                _currCenterSlot = movingIntoCenter;
                _currLeftSlot = recycledSlot;
                _currentIndex = targetIndex;

                // 1. Cá ở giữa bị đẩy lùi về bên phải
                movingOutToRight.SetAnimated(false);
                var outRt = movingOutToRight.RectTransform;
                _transitionSeq.Join(outRt.DOAnchorPos(_rightPos, duration).SetEase(Ease.OutCubic));
                _transitionSeq.Join(outRt.DOScale(sideBaseScale, duration).SetEase(Ease.OutCubic));
                if (movingOutToRight.CanvasGroup != null)
                {
                    _transitionSeq.Join(movingOutToRight.CanvasGroup.DOFade(outTargetAlpha, duration));
                }

                // 2. Cá bên trái trượt vào giữa và phóng to lên vị trí chính (alpha luôn là 1)
                movingIntoCenter.transform.SetAsLastSibling();
                movingIntoCenter.SetAnimated(true);
                var inRt = movingIntoCenter.RectTransform;
                _transitionSeq.Join(inRt.DOAnchorPos(_centerPos, duration).SetEase(Ease.OutCubic));
                _transitionSeq.Join(inRt.DOScale(centerBaseScale, duration).SetEase(Ease.OutCubic));
                if (movingIntoCenter.CanvasGroup != null)
                {
                    _transitionSeq.Join(movingIntoCenter.CanvasGroup.DOFade(1f, duration));
                }
                if (movingIntoCenter.Visual != null)
                {
                    movingIntoCenter.Visual.SetAlpha(1f);
                }

                // 3. Slot bên phải cũ được tái sử dụng để hiển thị con cá tiếp theo bên trái (targetIndex - 1)
                int upcomingLeftIdx = targetIndex - 1;
                if (upcomingLeftIdx >= 0)
                {
                    var upcomingDef = _service.GetFishByIndex(upcomingLeftIdx);
                    bool isLocked = upcomingDef != null && !_service.IsUnlocked(upcomingDef.id);
                    float recTargetAlpha = isLocked ? 0.65f : 1f;
                    recycledSlot.SetActive(true);
                    recycledSlot.Setup(upcomingDef, _palette, isLocked, fallbackSprite, recTargetAlpha, swimFrames);
                    recycledSlot.SetAnimated(false);

                    var recRt = recycledSlot.RectTransform;
                    recRt.anchoredPosition = _farLeftPos;
                    recRt.localScale = sideBaseScale;
                    recRt.localRotation = Quaternion.Euler(FishUpwardRotation);
                    recRt.sizeDelta = _canonicalSlotSize;
                    if (recycledSlot.CanvasGroup != null) recycledSlot.CanvasGroup.alpha = 0f;

                    _transitionSeq.Join(recRt.DOAnchorPos(_leftPos, duration).SetEase(Ease.OutCubic));
                    if (recycledSlot.CanvasGroup != null)
                    {
                        _transitionSeq.Join(recycledSlot.CanvasGroup.DOFade(recTargetAlpha, duration));
                    }
                }
                else
                {
                    var recRt = recycledSlot.RectTransform;
                    _transitionSeq.Join(recRt.DOAnchorPos(_farRightPos, duration * 0.7f).SetEase(Ease.InCubic));
                    if (recycledSlot.CanvasGroup != null)
                    {
                        _transitionSeq.Join(recycledSlot.CanvasGroup.DOFade(0f, duration * 0.7f));
                    }
                    _transitionSeq.AppendCallback(() => recycledSlot.SetActive(false));
                }
            }

            // Gán lại sự kiện click cho các slot theo vai trò mới
            if (_currLeftSlot != null) _currLeftSlot.SetOnClick(OnPreClicked);
            if (_currRightSlot != null) _currRightSlot.SetOnClick(OnNextClicked);
            if (_currCenterSlot != null) _currCenterSlot.SetOnClick(null);

            _service.LastViewedIndex = _currentIndex;
            UpdateFishInfoUI(_currentIndex);

            _transitionSeq.OnComplete(() =>
            {
                _isTransitioning = false;
            });
        }

        private void OnClaimClicked()
        {
            if (_isGrafting) return;
            EnsureServices();
            if (_service == null) return;

            var currentDef = _service.GetFishByIndex(_currentIndex);
            if (currentDef == null || !_service.IsGrafted(currentDef.id)) return;

            if (_service.CanClaim(currentDef.id))
            {
                Vector3 from = claimButton != null ? claimButton.transform.position : transform.position;
                int gems = currentDef.rewardGems;
                _service.Claim(currentDef.id);
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
                if (gems > 0)
                {
                    CoinFlyFx.Play(from, gems);
                }
                PunchCenterSlot();
                UpdateFishInfoUI(_currentIndex);
                return;
            }

            if (_service.IsSummoned(currentDef.id))
            {
                _service.Recall(currentDef.id);
                Services.Get<IFeedbackService>()?.Play(
                    FeedbackId.UI_TOGGLE_SWITCH,
                    FeedbackContext.WithToggle(false));
                UpdateFishInfoUI(_currentIndex);
            }
            else
            {
                int maxSummoned = FishCollectionService.MaxSummonedFish;
                if (_service.SummonedCount >= maxSummoned)
                {
                    Toast.Show("ui.fish_collection.pond_full_fmt", maxSummoned, maxSummoned);
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                    return;
                }

                if (_service.TrySummon(currentDef.id))
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_CORE_TASK_COMPLETE);
                    PunchCenterSlot();
                    UpdateFishInfoUI(_currentIndex);
                }
            }
        }

        private void OnGraftingClicked()
        {
            if (_isGrafting) return;
            EnsureServices();
            if (_service == null) return;

            var currentDef = _service.GetFishByIndex(_currentIndex);
            if (currentDef == null || !_service.CanGraft(currentDef.id)) return;

            if (!_service.TryGraft(currentDef.id, out bool success))
            {
                Toast.Show("ui.hud.not_enough_gems");
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                return;
            }

            if (!success)
            {
                // Bậc 1/3 và 2/3: Tăng thanh năng lượng trực tiếp, mượt mà và tốc độ ngay trên giao diện
                PlayFastBlessingStep(currentDef);
                return;
            }

            if (_graftingCoroutine != null) StopCoroutine(_graftingCoroutine);
            _graftingCoroutine = StartCoroutine(GraftingRitualRoutine(true));
        }

        private void PlayFastBlessingStep(FishDefinition def)
        {
            UpdateFishInfoUI(_currentIndex);

            int step = _service != null && def != null ? _service.GetBlessingStep(def.id) : 1;
            var feedback = Services.Get<IFeedbackService>();
            feedback?.Play(FeedbackId.SFX_COMBO_ASCEND_CHAIN, FeedbackContext.WithStep(step * 2));
            feedback?.Play(FeedbackId.SFX_CORE_TASK_COMPLETE);

            bool hasFullBlessing = _service != null && def != null
                && _service.IsGrafted(def.id)
                && step >= FishCollectionService.MaxBlessingSteps;
            SetParticleActive(itemSparkleYellow, true);
            SetParticleActive(magicDust, hasFullBlessing);

            if (_currCenterSlot != null)
            {
                var centerRt = _currCenterSlot.RectTransform;
                if (centerRt != null)
                {
                    centerRt.DOKill();
                    centerRt.localScale = centerBaseScale;
                    centerRt.DOPunchScale(Vector3.one * 0.22f, 0.38f, 6, 0.6f).SetUpdate(true);
                }

                _currCenterSlot.SetBlessingEffect(0.85f, 0.65f);
                DOVirtual.Float(1f, 0f, 0.45f, t =>
                {
                    if (_currCenterSlot != null) _currCenterSlot.SetBlessingEffect(t * 0.85f, t * 0.65f);
                }).SetEase(Ease.OutQuad).SetUpdate(true);
            }
        }

        private IEnumerator GraftingRitualRoutine(bool success)
        {
            _isGrafting = true;

            // 1. Khóa toàn bộ tương tác người dùng
            if (graftingButton != null) graftingButton.interactable = false;
            if (claimButton != null) claimButton.interactable = false;
            if (preButton != null) preButton.interactable = false;
            if (nextButton != null) nextButton.interactable = false;
            if (closeButton != null) closeButton.interactable = false;

            // Cho thanh năng lượng vọt lên 3/3 (100%) trước mắt người chơi trước khi chuyển sang nghi thức đắc đạo
            var currentDef = _service != null ? _service.GetFishByIndex(_currentIndex) : null;
            if (currentDef != null && blessingEnergyBar != null && blessingEnergyBar.gameObject.activeInHierarchy)
            {
                int maxSteps = FishCollectionService.MaxBlessingSteps;
                blessingEnergyBar.SetState(
                    currentDef.id,
                    maxSteps,
                    maxSteps,
                    _service.GetSingleFishGemBonusPercent(currentDef.id),
                    hasRainbowToken: false,
                    isGrafted: true);
                Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_COMBO_ASCEND_CHAIN, FeedbackContext.WithStep(6));
                yield return new WaitForSecondsRealtime(0.45f);
            }

            // 2. Ẩn toàn bộ UI: Header, Layout (InfoArea, DescBox, Claim, Grafting) và 2 slot cá phụ
            var headerCg = GetOrAddCanvasGroup(headerRt);
            var layoutCg = GetOrAddCanvasGroup(layoutRt);

            if (headerCg != null)
            {
                headerCg.DOKill();
                headerCg.DOFade(0f, 0.35f).SetUpdate(true);
                headerCg.blocksRaycasts = false;
                headerCg.interactable = false;
            }
            if (layoutCg != null)
            {
                layoutCg.DOKill();
                layoutCg.DOFade(0f, 0.35f).SetUpdate(true);
                layoutCg.blocksRaycasts = false;
                layoutCg.interactable = false;
            }

            if (_currLeftSlot != null)
            {
                _currLeftSlot.RectTransform.DOKill();
                _currLeftSlot.RectTransform.DOScale(Vector3.zero, 0.35f).SetEase(Ease.InQuad).SetUpdate(true);
                if (_currLeftSlot.CanvasGroup != null)
                {
                    _currLeftSlot.CanvasGroup.DOKill();
                    _currLeftSlot.CanvasGroup.DOFade(0f, 0.35f).SetUpdate(true);
                }
            }
            if (_currRightSlot != null)
            {
                _currRightSlot.RectTransform.DOKill();
                _currRightSlot.RectTransform.DOScale(Vector3.zero, 0.35f).SetEase(Ease.InQuad).SetUpdate(true);
                if (_currRightSlot.CanvasGroup != null)
                {
                    _currRightSlot.CanvasGroup.DOKill();
                    _currRightSlot.CanvasGroup.DOFade(0f, 0.35f).SetUpdate(true);
                }
            }

            // 3. Kích hoạt hiệu ứng ánh sáng hoàng kim; chỉ bật MagicDust khi chúc phúc đạt đủ 3 lần (success)
            SetParticleActive(itemSparkleYellow, true);
            SetParticleActive(magicDust, success);

            // 4. Di chuyển con cá dần ra giữa màn hình cùng với (ItemSparkleYellow, MagicDust)
            // Screen center relative to FishCollectionPanel is (0, 0)
            float targetCarouselY = -_centerPos.y;
            Vector2 centerRitualPos = new Vector2(_carouselBasePos.x, targetCarouselY);

            if (carouselAreaRt != null)
            {
                carouselAreaRt.DOKill();
                carouselAreaRt.DOAnchorPos(centerRitualPos, 0.65f).SetEase(Ease.InOutCubic).SetUpdate(true);
            }

            var centerRt = _currCenterSlot != null ? _currCenterSlot.RectTransform : null;
            if (centerRt != null)
            {
                centerRt.DOKill();
                centerRt.anchoredPosition = _centerPos;
                centerRt.localRotation = Quaternion.Euler(FishUpwardRotation);
                centerRt.DOScale(centerBaseScale * 1.35f, 0.65f).SetEase(Ease.OutCubic).SetUpdate(true);
            }

            if (_currCenterSlot != null)
            {
                _currCenterSlot.SetBlessingEffect(0f, 0f);
            }

            if (itemSparkleYellow != null)
            {
                itemSparkleYellow.transform.DOKill();
                itemSparkleYellow.transform.localScale = Vector3.one;
                itemSparkleYellow.transform.localRotation = Quaternion.identity;
                itemSparkleYellow.transform.DOScale(Vector3.one * 1.25f, 0.65f).SetEase(Ease.OutCubic).SetUpdate(true);
            }
            if (magicDust != null)
            {
                magicDust.transform.DOKill();
                magicDust.transform.localScale = Vector3.one;
                magicDust.transform.localRotation = Quaternion.identity;
                magicDust.transform.DOScale(Vector3.one * 1.25f, 0.65f).SetEase(Ease.OutCubic).SetUpdate(true);
            }

            var feedback = Services.Get<IFeedbackService>();
            feedback?.SetRitualDuck(true);
            feedback?.Play(
                FeedbackId.SFX_META_CODEX_SLIDE,
                FeedbackContext.WithDirection(1));

            // Chờ lướt ra giữa màn hình
            yield return new WaitForSecondsRealtime(0.65f);

            // 5. NGHI THỨC CHÚC PHÚC THẦN QUANG (Sacred Celestial Blessing Ritual)
            // Không lắc giật qua lại; cá ngự uy nghiêm tại trung tâm hướng thẳng lên trời (90 độ),
            // linh khí dâng trào dọc thân với Shader vàng kim rực rỡ, vòng linh quang kép xoay vần tỏa sáng
            float ritualDuration = 1.8f;

            if (centerRt != null)
            {
                centerRt.DOKill();
                centerRt.localRotation = Quaternion.Euler(FishUpwardRotation);
                // Cá lơ lửng thăng hoa nhẹ nhàng và nở rộng uy nghiêm
                centerRt.DOAnchorPosY(_centerPos.y + 12f, ritualDuration).SetEase(Ease.InOutSine).SetUpdate(true);
                centerRt.DOScale(centerBaseScale * 1.52f, ritualDuration).SetEase(Ease.InOutSine).SetUpdate(true);
            }

            // Kích hoạt Shader chúc phúc: Hào quang hoàng kim và sóng ánh sáng dâng trào từ đuôi lên đầu
            if (_currCenterSlot != null)
            {
                DOVirtual.Float(0f, 1f, 1.6f, v =>
                {
                    if (_currCenterSlot != null) _currCenterSlot.SetBlessingEffect(v, 0f);
                }).SetEase(Ease.InOutSine).SetUpdate(true);
            }

            // Xoay 2 tầng VFX hạt linh quang ngược chiều tạo vòng xoáy hào quang kép
            if (itemSparkleYellow != null)
            {
                itemSparkleYellow.transform.DOKill();
                itemSparkleYellow.transform.DORotate(new Vector3(0, 0, 720f), ritualDuration, RotateMode.FastBeyond360)
                    .SetEase(Ease.InOutSine).SetUpdate(true);
                itemSparkleYellow.transform.DOScale(Vector3.one * 1.65f, ritualDuration * 0.8f)
                    .SetEase(Ease.OutQuad).SetUpdate(true);
            }
            if (magicDust != null)
            {
                magicDust.transform.DOKill();
                magicDust.transform.DORotate(new Vector3(0, 0, -720f), ritualDuration, RotateMode.FastBeyond360)
                    .SetEase(Ease.InOutSine).SetUpdate(true);
                magicDust.transform.DOScale(Vector3.one * 1.65f, ritualDuration * 0.8f)
                    .SetEase(Ease.OutQuad).SetUpdate(true);
            }

            // Nhịp xung năng lượng thần thánh (âm thanh + rung haptic theo nhịp tụ khí)
            float ritualElapsed = 0f;
            bool pulse1 = false;
            bool pulse2 = false;

            while (ritualElapsed < ritualDuration)
            {
                ritualElapsed += Time.unscaledDeltaTime;
                if (!pulse1 && ritualElapsed >= 0.6f)
                {
                    pulse1 = true;
                    feedback?.Play(
                        FeedbackId.SFX_COMBO_ASCEND_CHAIN,
                        FeedbackContext.WithStep(2));
                }
                if (!pulse2 && ritualElapsed >= 1.25f)
                {
                    pulse2 = true;
                    feedback?.Play(
                        FeedbackId.SFX_COMBO_ASCEND_CHAIN,
                        FeedbackContext.WithStep(4));
                }
                yield return null;
            }

            // 6. KẾT QUẢ TÍCH LŨY LINH KHÍ & CLIMAX REVEAL (100% không bao giờ thất bại!)
            if (success)
            {
                // Đạt 3/3: Điểm nổ cực quang trắng vàng chói lọi bừng sáng toàn thân cá
                if (_currCenterSlot != null)
                {
                    _currCenterSlot.SetBlessingEffect(1f, 1f);
                    DOVirtual.Float(1f, 0f, 0.65f, flash =>
                    {
                        if (_currCenterSlot != null) _currCenterSlot.SetBlessingEffect(1f, flash);
                    }).SetEase(Ease.OutQuad).SetUpdate(true);
                }

                // Thành công viên mãn (3/3): Hào quang bùng nổ, linh ngư đắc đạo
                if (centerRt != null)
                {
                    centerRt.DOKill();
                    centerRt.anchoredPosition = new Vector2(_centerPos.x, _centerPos.y + 12f);
                    centerRt.localRotation = Quaternion.Euler(FishUpwardRotation);
                    centerRt.DOPunchScale(Vector3.one * 0.45f, 0.7f, 6, 0.6f).SetUpdate(true);
                }

                if (itemSparkleYellow != null)
                {
                    itemSparkleYellow.transform.DOPunchScale(Vector3.one * 0.65f, 0.7f, 6, 0.6f).SetUpdate(true);
                }
                if (magicDust != null)
                {
                    magicDust.transform.DOPunchScale(Vector3.one * 0.65f, 0.7f, 6, 0.6f).SetUpdate(true);
                }

                feedback?.Play(FeedbackId.SFX_META_BLESSING_RITUAL);
                feedback?.Play(FeedbackId.SFX_META_REWARD_POPUP);

                // Chiêm ngưỡng hình thái kim ngư đắc đạo trong 0.85s
                yield return new WaitForSecondsRealtime(0.85f);
            }
            else
            {
                // Bậc 1/3 hoặc 2/3: Tụ khí thành công 100%, cá sáng bừng nhẹ nhàng tích lũy linh lực
                if (_currCenterSlot != null)
                {
                    _currCenterSlot.SetBlessingEffect(1f, 0.55f);
                    DOVirtual.Float(0.55f, 0f, 0.5f, flash =>
                    {
                        if (_currCenterSlot != null) _currCenterSlot.SetBlessingEffect(0.8f, flash);
                    }).SetEase(Ease.OutQuad).SetUpdate(true);
                }

                if (centerRt != null)
                {
                    centerRt.DOKill();
                    centerRt.anchoredPosition = new Vector2(_centerPos.x, _centerPos.y + 12f);
                    centerRt.localRotation = Quaternion.Euler(FishUpwardRotation);
                    centerRt.DOPunchScale(Vector3.one * 0.28f, 0.5f, 5, 0.5f).SetUpdate(true);
                }

                feedback?.Play(FeedbackId.SFX_CORE_TASK_COMPLETE);

                yield return new WaitForSecondsRealtime(0.55f);
            }

            feedback?.SetRitualDuck(false);

            // 7. TRỞ VỀ BAN ĐẦU ("sau khi xong sẽ trở về ban đầu")
            // Dần thu hồi hào quang về trạng thái thường
            if (_currCenterSlot != null)
            {
                DOVirtual.Float(1f, 0f, 0.5f, v =>
                {
                    if (_currCenterSlot != null) _currCenterSlot.SetBlessingEffect(v, 0f);
                }).SetEase(Ease.InOutSine).SetUpdate(true);
            }

            if (carouselAreaRt != null)
            {
                carouselAreaRt.DOKill();
                carouselAreaRt.DOAnchorPos(_carouselBasePos, 0.5f).SetEase(Ease.InOutCubic).SetUpdate(true);
            }
            if (centerRt != null)
            {
                centerRt.DOKill();
                centerRt.DOAnchorPos(_centerPos, 0.5f).SetEase(Ease.InOutCubic).SetUpdate(true);
                centerRt.DOScale(centerBaseScale, 0.5f).SetEase(Ease.OutCubic).SetUpdate(true);
                centerRt.DORotate(FishUpwardRotation, 0.2f).SetUpdate(true);
            }
            if (itemSparkleYellow != null)
            {
                itemSparkleYellow.transform.DOKill();
                itemSparkleYellow.transform.DOScale(Vector3.one, 0.5f).SetEase(Ease.OutCubic).SetUpdate(true);
                itemSparkleYellow.transform.DORotate(Vector3.zero, 0.5f).SetEase(Ease.OutCubic).SetUpdate(true);
            }
            if (magicDust != null)
            {
                magicDust.transform.DOKill();
                magicDust.transform.DOScale(Vector3.one, 0.5f).SetEase(Ease.OutCubic).SetUpdate(true);
                magicDust.transform.DORotate(Vector3.zero, 0.5f).SetEase(Ease.OutCubic).SetUpdate(true);
            }

            if (_currLeftSlot != null)
            {
                _currLeftSlot.RectTransform.DOKill();
                _currLeftSlot.RectTransform.DOScale(sideBaseScale, 0.45f).SetEase(Ease.OutCubic).SetUpdate(true);
                _currLeftSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                bool leftUnlocked = _service != null && _currentIndex > 0 && _service.IsUnlockedByIndex(_currentIndex - 1);
                float leftAlpha = leftUnlocked ? 1f : 0.65f;
                if (_currLeftSlot.CanvasGroup != null)
                {
                    _currLeftSlot.CanvasGroup.DOKill();
                    _currLeftSlot.CanvasGroup.DOFade(leftAlpha, 0.45f).SetUpdate(true);
                }
            }
            if (_currRightSlot != null)
            {
                _currRightSlot.RectTransform.DOKill();
                _currRightSlot.RectTransform.DOScale(sideBaseScale, 0.45f).SetEase(Ease.OutCubic).SetUpdate(true);
                _currRightSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                bool rightUnlocked = _service != null && _currentIndex < _service.TotalCount - 1 && _service.IsUnlockedByIndex(_currentIndex + 1);
                float rightAlpha = rightUnlocked ? 1f : 0.65f;
                if (_currRightSlot.CanvasGroup != null)
                {
                    _currRightSlot.CanvasGroup.DOKill();
                    _currRightSlot.CanvasGroup.DOFade(rightAlpha, 0.45f).SetUpdate(true);
                }
            }

            if (headerCg != null)
            {
                headerCg.DOKill();
                headerCg.DOFade(1f, 0.4f).SetUpdate(true);
                headerCg.blocksRaycasts = true;
                headerCg.interactable = true;
            }
            if (layoutCg != null)
            {
                layoutCg.DOKill();
                layoutCg.DOFade(1f, 0.4f).SetUpdate(true);
                layoutCg.blocksRaycasts = true;
                layoutCg.interactable = true;
            }

            yield return new WaitForSecondsRealtime(0.55f);

            if (_currCenterSlot != null)
            {
                _currCenterSlot.SetBlessingEffect(0f, 0f);
            }

            // Cập nhật lại UI thông tin cá và hiện toast
            UpdateFishInfoUI(_currentIndex);

            if (success)
            {
                Toast.Show("ui.fish_collection.grafting_success");
            }
            else
            {
                var def = _service.GetFishByIndex(_currentIndex);
                int step = def != null ? _service.GetBlessingStep(def.id) : 1;
                Toast.Show("ui.fish_collection.blessing_step_fmt", step, FishCollectionService.MaxBlessingSteps);
            }

            // Hoàn tất nghi thức, mở lại các nút tương tác
            _isGrafting = false;
            _graftingCoroutine = null;

            if (graftingButton != null) graftingButton.interactable = true;
            if (claimButton != null) claimButton.interactable = true;
            if (preButton != null) preButton.interactable = _currentIndex > 0;
            if (nextButton != null) nextButton.interactable = _currentIndex < _service.TotalCount - 1;
            if (closeButton != null) closeButton.interactable = true;
        }

        private void RestoreUiImmediate()
        {
            _isGrafting = false;

            if (carouselAreaRt != null)
            {
                carouselAreaRt.DOKill();
                carouselAreaRt.anchoredPosition = _carouselBasePos;
            }

            if (_currCenterSlot != null)
            {
                _currCenterSlot.RectTransform.DOKill();
                _currCenterSlot.RectTransform.anchoredPosition = _centerPos;
                _currCenterSlot.RectTransform.localScale = centerBaseScale;
                _currCenterSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                _currCenterSlot.SetBlessingEffect(0f, 0f);
            }

            if (_currLeftSlot != null)
            {
                _currLeftSlot.RectTransform.DOKill();
                _currLeftSlot.RectTransform.localScale = sideBaseScale;
                _currLeftSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                _currLeftSlot.SetBlessingEffect(0f, 0f);
            }

            if (_currRightSlot != null)
            {
                _currRightSlot.RectTransform.DOKill();
                _currRightSlot.RectTransform.localScale = sideBaseScale;
                _currRightSlot.RectTransform.localRotation = Quaternion.Euler(FishUpwardRotation);
                _currRightSlot.SetBlessingEffect(0f, 0f);
            }

            if (itemSparkleYellow != null)
            {
                itemSparkleYellow.transform.DOKill();
                itemSparkleYellow.transform.localScale = Vector3.one;
                itemSparkleYellow.transform.localRotation = Quaternion.identity;
            }

            if (magicDust != null)
            {
                magicDust.transform.DOKill();
                magicDust.transform.localScale = Vector3.one;
                magicDust.transform.localRotation = Quaternion.identity;
            }

            var headerCg = GetOrAddCanvasGroup(headerRt);
            if (headerCg != null)
            {
                headerCg.DOKill();
                headerCg.alpha = 1f;
                headerCg.blocksRaycasts = true;
                headerCg.interactable = true;
            }

            var layoutCg = GetOrAddCanvasGroup(layoutRt);
            if (layoutCg != null)
            {
                layoutCg.DOKill();
                layoutCg.alpha = 1f;
                layoutCg.blocksRaycasts = true;
                layoutCg.interactable = true;
            }

            if (graftingButton != null) graftingButton.interactable = true;
            if (claimButton != null) claimButton.interactable = true;
            if (preButton != null) preButton.interactable = _currentIndex > 0;
            if (nextButton != null) nextButton.interactable = _service != null && _currentIndex < _service.TotalCount - 1;
            if (closeButton != null) closeButton.interactable = true;
        }

        // ── Drag / Swipe Handlers ──
        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_isGrafting) return;
            _dragStartPos = eventData.position;
        }

        public void OnDrag(PointerEventData eventData) { }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (_isFlipping)
            {
                SkipFlip();
                return;
            }

            float deltaX = eventData.position.x - _dragStartPos.x;
            if (deltaX < -50f)
            {
                OnNextClicked(); // Swiped left -> next fish
            }
            else if (deltaX > 50f)
            {
                OnPreClicked();  // Swiped right -> previous fish
            }
        }
    }
}
