using System;
using System.Collections;
using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Lucky Spin popup with animated wheel rotation, segment pointer ticks, and reward grant.
    /// </summary>
    public class LuckySpinPopup : UIPopup
    {
        [Header("Wheel")]
        [SerializeField] private RectTransform wheelTransform;
        [SerializeField] private RectTransform pointerTransform;
        [SerializeField] private Image[] segmentRewardIcons;
        [SerializeField] private TMP_Text[] segmentRewardAmounts;

        [Header("Controls")]
        [SerializeField] private Button spinFreeButton;
        [SerializeField] private Button spinAdButton;
        [SerializeField] private Button spinGemButton;
        [SerializeField] private TMP_Text freeCountText;
        [SerializeField] private TMP_Text adCountText;
        [SerializeField] private TMP_Text gemPriceText;
        [SerializeField] private TMP_Text gemCountText;
        [SerializeField] private Button closeButton;

        [Header("V4 Options & Bonus Chest")]
        [SerializeField] private bool alwaysShowFreeAndAdButtons = false;
        [SerializeField] private SlicedFilledImage bonusChestSlider;
        [SerializeField] private TMP_Text bonusChestProgressText;
        [SerializeField] private TMP_Text resetTimerText;
        [SerializeField] private Button bonusChestButton;
        [SerializeField] private Image bonusChestIcon;
        [SerializeField] private GameObject bonusChestReadyGlow;
        [SerializeField] private GameObject bonusChestAlertBadge;
        [SerializeField] private Sprite bonusChestClosedSprite;
        [SerializeField] private Sprite bonusChestOpenSprite;

        [Header("V4 Visual Overrides")]
        [SerializeField] private bool useV4VisualStyle;
        [SerializeField] private bool keepSegmentsUpright;
        [SerializeField] private Sprite v4GemSprite;
        [SerializeField] private Sprite v4GemBagSprite;
        [SerializeField] private Sprite v4GemChestSprite;
        [SerializeField] private Sprite v4AscendSprite;
        [SerializeField] private Sprite v4RainbowSprite;
        [SerializeField] private Sprite v4ShuffleSprite;
        [SerializeField] private Sprite v4RareFishSprite;
        [SerializeField] private Sprite v4HeartSprite;
        [SerializeField] private GameObject[] segmentIconFrames;

        private Sprite _gemIcon;
        private string _shownDate;
        private bool _isSpinning;
        private bool _overlayPinned;
        private LuckySpinService _spinService;
        private Tween _bonusChestTween;

        public bool IsSpinning => _isSpinning;

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            if (_overlayPinned)
            {
                _overlayPinned = false;
                CoinFlyFx.UnpinOverlay();
            }
            if (wheelTransform != null) wheelTransform.DOKill();
            if (pointerTransform != null)
            {
                pointerTransform.DOKill();
                pointerTransform.localRotation = Quaternion.identity;
            }
            StopBonusChestPulse();
        }

        private int _lastTimerSecond = -1;

        private void OnLanguageChanged(string code)
        {
            _lastTimerSecond = -1;
            FillSegments();
            RefreshUI();
            UpdateResetTimerLabel(force: true);
        }

        protected override void Awake()
        {
            base.Awake();
            if (spinFreeButton != null) spinFreeButton.onClick.AddListener(OnFreeSpinClicked);
            if (spinAdButton != null) spinAdButton.onClick.AddListener(OnAdSpinClicked);
            if (spinGemButton != null) spinGemButton.onClick.AddListener(OnGemSpinClicked);
            if (closeButton != null) closeButton.onClick.AddListener(OnCloseClicked);
            AutoWireBonusChest();
            if (bonusChestButton != null) bonusChestButton.onClick.AddListener(OnBonusChestClicked);
            _gemIcon = segmentRewardIcons != null && segmentRewardIcons.Length > 0 && segmentRewardIcons[0] != null
                ? segmentRewardIcons[0].sprite : null;
        }

        private void AutoWireBonusChest()
        {
            var chestBox = transform.Find("Panel/BonusChestBox");
            if (chestBox == null) return;
            var chestTr = chestBox.Find("Chest");
            if (bonusChestIcon == null && chestTr != null) bonusChestIcon = chestTr.GetComponent<Image>();
            if (bonusChestButton == null && chestTr != null) bonusChestButton = chestTr.GetComponent<Button>();
            if (bonusChestReadyGlow == null)
            {
                var g = chestBox.Find("ChestGlow");
                if (g != null) bonusChestReadyGlow = g.gameObject;
            }
            if (bonusChestAlertBadge == null && chestTr != null)
            {
                var b = chestTr.Find("AlertBadge");
                if (b != null) bonusChestAlertBadge = b.gameObject;
            }
        }

        protected override void OnShow()
        {
            base.OnShow();
            if (!_overlayPinned)
            {
                _overlayPinned = true;
                CoinFlyFx.PinOverlay();
            }
            Router?.Get<HomeScreen>()?.GetComponent<HomeSafeAreaLayout>()?.ApplyFromScreen();
            _spinService = Services.Get<LuckySpinService>();
            _isSpinning = false;
            FillSegments();
            SyncSegmentUprightRotation();
            RefreshUI();
        }

        protected override void OnHide()
        {
            if (_overlayPinned)
            {
                _overlayPinned = false;
                CoinFlyFx.UnpinOverlay();
            }
            base.OnHide();
            Router?.Get<HomeScreen>()?.Refresh();
        }

        /// <summary>Writes reward amount / icon of every segment onto the wheel labels.</summary>
        private void FillSegments()
        {
            var cfg = _spinService?.Config;
            if (cfg == null) return;
            var boosters = GameServices.Config != null ? GameServices.Config.boosters : null;

            int maxGemAmt = 0;
            if (useV4VisualStyle)
            {
                for (int i = 0; i < cfg.segments.Length; i++)
                {
                    var segR = cfg.segments[i].reward;
                    if (segR.type == RewardType.Gems && segR.amount > maxGemAmt)
                        maxGemAmt = segR.amount;
                }
            }

            for (int i = 0; i < cfg.segments.Length; i++)
            {
                var r = cfg.segments[i].reward;
                if (segmentRewardAmounts != null && i < segmentRewardAmounts.Length && segmentRewardAmounts[i] != null)
                {
                    var mgr = LocalizationManager.Instance;
                    if (r.type == RewardType.InfiniteHearts)
                        segmentRewardAmounts[i].text = mgr != null ? mgr.GetWithFallback("ui.spin.minutes_short", "{0}m", r.amount) : $"{r.amount}m";
                    else if (useV4VisualStyle)
                        segmentRewardAmounts[i].text = r.type == RewardType.Gems ? $"{r.amount:N0}" : $"×{r.amount}";
                    else
                        segmentRewardAmounts[i].text = r.type == RewardType.Gems ? $"{r.amount}" : $"x{r.amount}";
                    mgr?.ApplyFontAndMaterial(segmentRewardAmounts[i]);
                }

                bool showFrame = false;
                if (segmentRewardIcons != null && i < segmentRewardIcons.Length && segmentRewardIcons[i] != null)
                {
                    var icon = segmentRewardIcons[i];
                    if (useV4VisualStyle)
                    {
                        if (r.type == RewardType.RareRainbowFish)
                        {
                            if (_spinService.Config.rareFishIcon != null)
                            {
                                icon.sprite = _spinService.Config.rareFishIcon;
                                icon.material = _spinService.Config.rareFishMaterial;
                            }
                            else
                            {
                                icon.sprite = v4RareFishSprite != null
                                    ? v4RareFishSprite
                                    : boosters?.Get(BoosterId.RainbowFish)?.icon;
                                icon.material = null;
                            }
                            showFrame = false;
                        }
                        else if (r.type == RewardType.InfiniteHearts)
                        {
                            icon.sprite = v4HeartSprite != null ? v4HeartSprite : _spinService.Config.heartIcon;
                            icon.material = null;
                            showFrame = false;
                        }
                        else if (r.IsBooster)
                        {
                            icon.sprite = GetV4BoosterSprite(r.Booster) ?? boosters?.Get(r.Booster)?.icon;
                            icon.material = null;
                            showFrame = true;
                        }
                        else
                        {
                            int bagMin = cfg.v4GemBagMinAmount > 0 ? cfg.v4GemBagMinAmount : 45;
                            if (maxGemAmt > 0 && r.amount >= maxGemAmt && v4GemChestSprite != null)
                                icon.sprite = v4GemChestSprite;
                            else if (r.amount >= bagMin && v4GemBagSprite != null)
                                icon.sprite = v4GemBagSprite;
                            else
                                icon.sprite = v4GemSprite != null ? v4GemSprite : _gemIcon;
                            icon.material = null;
                        }
                    }
                    else
                    {
                        if (r.type == RewardType.RareRainbowFish)
                        {
                            icon.sprite = _spinService.Config.rareFishIcon ?? boosters?.Get(BoosterId.RainbowFish)?.icon;
                            icon.material = _spinService.Config.rareFishMaterial != null
                                ? _spinService.Config.rareFishMaterial
                                : icon.material;
                        }
                        else if (r.type == RewardType.InfiniteHearts)
                        {
                            icon.sprite = _spinService.Config.heartIcon;
                            icon.material = null;
                        }
                        else
                        {
                            icon.sprite = r.IsBooster ? boosters?.Get(r.Booster)?.icon : _gemIcon;
                            icon.material = null;
                        }
                    }
                    icon.enabled = icon.sprite != null;
                }

                if (segmentIconFrames != null && i < segmentIconFrames.Length && segmentIconFrames[i] != null)
                    segmentIconFrames[i].SetActive(useV4VisualStyle && showFrame);
            }

            SyncSegmentUprightRotation();
        }

        private Sprite GetV4BoosterSprite(BoosterId id) => id switch
        {
            BoosterId.DragonStorm => v4AscendSprite,
            BoosterId.RainbowFish => v4RainbowSprite,
            BoosterId.Vortex => v4ShuffleSprite,
            _ => null,
        };

        private void SyncSegmentUprightRotation()
        {
            if (!keepSegmentsUpright || wheelTransform == null) return;
            SyncSegmentUprightRotation(wheelTransform.localEulerAngles.z);
        }

        private void SyncSegmentUprightRotation(float wheelZ)
        {
            if (!keepSegmentsUpright) return;
            Quaternion counterRot = Quaternion.Euler(0f, 0f, -wheelZ);
            if (segmentIconFrames != null)
            {
                for (int i = 0; i < segmentIconFrames.Length; i++)
                {
                    if (segmentIconFrames[i] != null)
                        segmentIconFrames[i].transform.localRotation = counterRot;
                }
            }
            if (segmentRewardIcons != null)
            {
                for (int i = 0; i < segmentRewardIcons.Length; i++)
                {
                    if (segmentRewardIcons[i] != null)
                        segmentRewardIcons[i].transform.localRotation = counterRot;
                }
            }
            if (segmentRewardAmounts != null)
            {
                for (int i = 0; i < segmentRewardAmounts.Length; i++)
                {
                    if (segmentRewardAmounts[i] != null)
                        segmentRewardAmounts[i].transform.localRotation = counterRot;
                }
            }
        }

        private void Update()
        {
            if (!IsVisible) return;
            if (_shownDate != SaveService.Today) RefreshUI();
            UpdateResetTimerLabel(force: false);
        }

        private void UpdateResetTimerLabel(bool force)
        {
            if (resetTimerText == null) return;
            var now = DateTime.Now;
            var rem = now.Date.AddDays(1) - now;
            int totalSec = Mathf.Max(0, (int)rem.TotalSeconds);
            if (!force && totalSec == _lastTimerSecond) return;
            _lastTimerSecond = totalSec;

            string timeStr = $"{rem.Hours:D2}:{rem.Minutes:D2}:{rem.Seconds:D2}";
            var mgr = LocalizationManager.Instance;
            resetTimerText.text = mgr != null
                ? mgr.GetWithFallback("ui.spin.free_reset_fmt", $"Free Reset - {timeStr}", timeStr)
                : $"Free Reset - {timeStr}";
            mgr?.ApplyFontAndMaterial(resetTimerText);
        }

        public void RefreshUI()
        {
            if (_spinService == null) return;
            _shownDate = SaveService.Today;
            _lastTimerSecond = -1;
            UpdateResetTimerLabel(force: true);
            var manager = LocalizationManager.Instance;

            void ApplyStyle(TMP_Text t)
            {
                if (t != null && manager != null) manager.ApplyFontAndMaterial(t);
            }

            var title = transform.Find("Panel/Header/Title")?.GetComponent<TMP_Text>();
            if (title != null && manager != null)
            {
                title.text = manager.Get("ui.spin.title");
                ApplyStyle(title);
            }
            var hubLabel = transform.Find("Panel/WheelHub/Label")?.GetComponent<TMP_Text>();
            if (hubLabel != null && manager != null)
            {
                hubLabel.text = manager.Get("ui.spin.spin_upper", "SPIN");
                ApplyStyle(hubLabel);
            }
            var chestTitle = transform.Find("Panel/BonusChestBox/Title")?.GetComponent<TMP_Text>();
            if (chestTitle != null && manager != null)
            {
                chestTitle.text = manager.Get("ui.spin.bonus_chest", "BONUS CHEST");
                ApplyStyle(chestTitle);
            }

            int freeLeft = _spinService.FreeSpinsLeft;
            int freeMax = Mathf.Max(1, _spinService.Config.freeSpinsPerDay);
            bool hasFree = freeLeft > 0;
            int adLeft = _spinService.AdSpinsLeft;
            int adMax = Mathf.Max(1, _spinService.Config.adSpinsPerDay);
            bool swapFreeToGem = alwaysShowFreeAndAdButtons && spinGemButton != null;

            if (spinFreeButton != null)
            {
                spinFreeButton.gameObject.SetActive(alwaysShowFreeAndAdButtons ? (!swapFreeToGem || hasFree) : (hasFree && !_isSpinning));
                spinFreeButton.interactable = hasFree && !_isSpinning;
                var lbl = spinFreeButton.transform.Find("Label")?.GetComponent<TMP_Text>();
                if (lbl != null && manager != null)
                {
                    lbl.text = alwaysShowFreeAndAdButtons
                        ? manager.GetWithFallback("ui.spin.free_spin", "FREE SPIN!")
                        : manager.Get("ui.spin.spin", "Spin");
                    ApplyStyle(lbl);
                }
            }

            if (spinAdButton != null)
            {
                spinAdButton.gameObject.SetActive(alwaysShowFreeAndAdButtons ? true : (!hasFree && adLeft > 0 && !_isSpinning));
                spinAdButton.interactable = adLeft > 0 && !_isSpinning;
                var lbl = spinAdButton.transform.Find("Label")?.GetComponent<TMP_Text>();
                if (lbl != null && manager != null)
                {
                    lbl.text = alwaysShowFreeAndAdButtons
                        ? manager.GetWithFallback("ui.spin.spin_upper", "SPIN")
                        : manager.Get("ui.spin.spin", "Spin");
                    ApplyStyle(lbl);
                }
            }

            if (bonusChestSlider != null || bonusChestProgressText != null || bonusChestButton != null)
            {
                int prog = _spinService.BonusChestProgress;
                int req = _spinService.BonusChestRequired;
                bool claimedToday = _spinService.BonusChestClaimedToday;
                bool canClaim = _spinService.CanClaimBonusChest;

                if (bonusChestSlider != null)
                    bonusChestSlider.fillAmount = claimedToday ? 1f : Mathf.Clamp01((float)prog / req);
                if (bonusChestProgressText != null)
                {
                    bonusChestProgressText.text = claimedToday
                        ? (manager != null ? manager.Get("ui.common.claimed", "CLAIMED") : "CLAIMED")
                        : $"{Mathf.Min(prog, req)} / {req}";
                    ApplyStyle(bonusChestProgressText);
                }

                if (bonusChestAlertBadge != null)
                    bonusChestAlertBadge.SetActive(canClaim && !_isSpinning);

                if (bonusChestIcon != null)
                {
                    if (claimedToday && bonusChestOpenSprite != null) bonusChestIcon.sprite = bonusChestOpenSprite;
                    else if (!claimedToday && bonusChestClosedSprite != null) bonusChestIcon.sprite = bonusChestClosedSprite;
                }

                if (bonusChestButton != null)
                    bonusChestButton.interactable = !_isSpinning;

                if (canClaim && !_isSpinning) StartBonusChestPulse();
                else StopBonusChestPulse();
            }

            if (freeCountText != null)
            {
                freeCountText.text = $"({freeLeft}/{freeMax})";
                ApplyStyle(freeCountText);
            }

            if (adCountText != null)
            {
                adCountText.text = $"({adLeft}/{adMax})";
                ApplyStyle(adCountText);
            }

            if (spinGemButton != null)
            {
                int gemLeft = _spinService.GemSpinsLeft;
                spinGemButton.gameObject.SetActive(alwaysShowFreeAndAdButtons ? !hasFree : !_isSpinning);
                spinGemButton.interactable = !_isSpinning && gemLeft > 0;
                if (gemPriceText != null)
                {
                    gemPriceText.text = gemLeft <= 0
                        ? (manager != null ? manager.Get("ui.spin.daily_limit", "DAILY LIMIT") : "DAILY LIMIT")
                        : (useV4VisualStyle
                            ? (manager != null ? manager.Get("ui.shop.gems_amount_fmt", _spinService.Config.gemSpinCost) : $"{_spinService.Config.gemSpinCost} Gems")
                            : $"{_spinService.Config.gemSpinCost}");
                }
                var gemLbl = spinGemButton.transform.Find("Label")?.GetComponent<TMP_Text>();
                if (gemLbl != null && manager != null)
                {
                    gemLbl.text = manager.Get("ui.spin.spin_upper", "SPIN");
                    ApplyStyle(gemLbl);
                }
                if (gemCountText != null)
                {
                    gemCountText.text = string.Empty;
                    gemCountText.gameObject.SetActive(false);
                }
                ApplyStyle(gemPriceText);
            }

            if (closeButton != null) closeButton.interactable = !_isSpinning;
        }

        private void OnFreeSpinClicked()
        {
            StartSpin(SpinPayment.Free);
        }

        private void OnAdSpinClicked()
        {
            if (_isSpinning || _spinService == null || _spinService.AdSpinsLeft <= 0) return;
            var ads = Services.Get<AdService>();
            if (ads == null || !ads.IsRewardedReady)
            {
                Toast.Show("Ad not ready");
                return;
            }
            ads.ShowRewarded(Placements.LuckySpin, () => StartSpin(SpinPayment.Ad),
                () => Toast.Show("Ad not ready"));
        }

        private void OnGemSpinClicked() => StartSpin(SpinPayment.Gems);

        private void StartSpin(SpinPayment payment)
        {
            if (_isSpinning || _spinService == null) return;
            if (payment == SpinPayment.Gems &&
                (Services.Get<EconomyService>()?.Gems ?? 0) < _spinService.Config.gemSpinCost)
            {
                Toast.Show("ui.hud.not_enough_gems");
                return;
            }
            if (_spinService.TrySpin(payment, out int segment) && IsVisible)
                DoSpinAnimation(segment);
            else
                RefreshUI();
        }

        private void DoSpinAnimation(int targetSegmentIndex)
        {
            _isSpinning = true;
            RefreshUI();

            var cfg = _spinService.Config;
            int segmentCount = cfg.segments.Length > 0 ? cfg.segments.Length : 8;
            float anglePerSegment = 360f / segmentCount;

            float baseAngle = targetSegmentIndex * anglePerSegment;
            float fullRotations = (cfg.extraTurns > 0 ? cfg.extraTurns : 5) * 360f;

            float startZ = Mathf.Repeat(wheelTransform.localEulerAngles.z, 360f);
            wheelTransform.localRotation = Quaternion.Euler(0, 0, startZ);
            float finalZ = -fullRotations + baseAngle;

            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);

            wheelTransform.DOKill();
            if (pointerTransform != null)
            {
                pointerTransform.DOKill();
                pointerTransform.localRotation = Quaternion.identity;
            }

            float currentZ = startZ;
            float totalDegrees = Mathf.Max(1f, startZ - finalZ);
            int lastPegIndex = -1;

            DOTween.To(() => currentZ, z =>
            {
                currentZ = z;
                wheelTransform.localRotation = Quaternion.Euler(0, 0, z);
                SyncSegmentUprightRotation(z);

                float rotatedDegrees = startZ - z;
                int currentPegIndex = Mathf.FloorToInt(rotatedDegrees / anglePerSegment);

                if (currentPegIndex != lastPegIndex)
                {
                    lastPegIndex = currentPegIndex;
                    if (pointerTransform != null)
                    {
                        pointerTransform.DOKill();
                        pointerTransform.localRotation = Quaternion.Euler(0, 0, 15f);
                        pointerTransform.DOLocalRotate(Vector3.zero, 0.12f)
                            .SetEase(Ease.OutBack)
                            .SetUpdate(true);
                    }

                    EventBus<SpinWheelPegTickEvent>.Raise(new SpinWheelPegTickEvent
                    {
                        normalizedProgress = Mathf.Clamp01(rotatedDegrees / totalDegrees),
                    });
                }
            }, finalZ, cfg.spinDuration)
            .SetEase(Ease.OutQuart)
            .SetUpdate(true)
            .OnComplete(() =>
            {
                if (pointerTransform != null)
                {
                    pointerTransform.DOKill();
                    pointerTransform.localRotation = Quaternion.identity;
                }
                var winReward = cfg.segments[targetSegmentIndex].reward;
                if (!ShowRewardPopup(winReward))
                {
                    OnRewardClaimed();
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);
                }
            });
        }

        private bool ShowRewardPopup(Reward reward)
        {
            var view = Router?.Get<RewardInfoPopup>();
            if (view == null) return false;
            view.Setup(reward, onClaim: OnRewardClaimed);
            Router.Show<RewardInfoPopup>();
            return true;
        }

        private void OnRewardClaimed()
        {
            _isSpinning = false;
            RefreshUI();
        }

        private void OnCloseClicked()
        {
            if (_isSpinning) return;
            Close();
        }

        private void StartBonusChestPulse()
        {
            if (bonusChestIcon == null || !gameObject.activeInHierarchy) return;
            if (_bonusChestTween != null && _bonusChestTween.IsActive()) return;
            var rt = bonusChestIcon.rectTransform;
            rt.localScale = Vector3.one;
            _bonusChestTween = rt.DOScale(1.12f, 0.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        }

        private void StopBonusChestPulse()
        {
            _bonusChestTween?.Kill();
            _bonusChestTween = null;
            if (bonusChestIcon != null) bonusChestIcon.rectTransform.localScale = Vector3.one;
        }

        private void OnBonusChestClicked()
        {
            if (_isSpinning || _spinService == null) return;

            if (_spinService.CanClaimBonusChest)
            {
                if (_spinService.TryClaimBonusChest(out Reward reward))
                {
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_CHEST_OPEN_SEQ);
                    if (bonusChestIcon != null)
                    {
                        StopBonusChestPulse();
                        bonusChestIcon.rectTransform.DOPunchScale(Vector3.one * 0.22f, 0.35f, 6, 0.7f).SetUpdate(true);
                    }
                    string chestTitle = _spinService.Config != null && !string.IsNullOrEmpty(_spinService.Config.bonusChestTitle)
                        ? _spinService.Config.bonusChestTitle
                        : "LUCKY BONUS CHEST";
                    var rewView = Router?.Get<RewardInfoPopup>();
                    if (rewView != null)
                    {
                        rewView.Setup(reward, chestTitle, OnRewardClaimed);
                        Router.Show<RewardInfoPopup>();
                    }
                    else
                    {
                        RefreshUI();
                        Router?.Get<HomeScreen>()?.Refresh();
                    }
                }
            }
            else if (_spinService.BonusChestClaimedToday)
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                Toast.Show("ui.spin.bonus_claimed_today");
            }
            else
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
                var infoView = Router?.Get<ChestInfoPopup>();
                if (infoView != null)
                {
                    infoView.Setup(_spinService.BuildBonusChestPreview(), "OK", null, hideConfirmIcon: true);
                    Router.Show<ChestInfoPopup>();
                }
                else
                {
                    Toast.Show("ui.spin.spin_to_unlock_chest", _spinService.BonusChestRequired);
                }
            }
        }
    }
}
