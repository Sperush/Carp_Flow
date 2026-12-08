using System;
using System.Collections.Generic;
using CarpFlow.Core;
using CarpFlow.Localization;
using CarpFlow.Meta;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    [Serializable]
    public class DailyTaskItemView
    {
        public GameObject root;
        public TMP_Text titleLabel;
        public SlicedFilledImage progressSlider;
        public TMP_Text progressLabel;
        public Image rewardIcon;
        public TMP_Text rewardLabel;
        public Button goButton;
        public Button claimButton;
        public GameObject checkmark;

        public void AutoWireIfMissing()
        {
            if (rewardIcon == null && root != null)
            {
                var t = root.transform.Find("RewardBox/icon") ??
                        root.transform.Find("RewardBox/Icon") ??
                        root.transform.Find("Reward/icon") ??
                        root.transform.Find("icon") ??
                        root.transform.Find("Icon");
                if (t != null) rewardIcon = t.GetComponent<Image>();
            }
        }
    }

    /// <summary>
    /// Daily task popup: displays countdown, overall daily progress, and list of daily missions.
    /// </summary>
    public class DailyTaskPopup : UIPopup
    {
        [Header("Header & Countdown")]
        [SerializeField] private TMP_Text timerLabel;
        [SerializeField] private SlicedFilledImage overallSlider;
        [SerializeField] private TMP_Text overallProgressLabel;
        [SerializeField] private Button bonusGiftButton;
        [SerializeField] private GameObject bonusClaimableGlow;
        [SerializeField] private Image bonusGiftIcon;
        [SerializeField] private Sprite bonusGiftClosedSprite;
        [SerializeField] private Sprite bonusGiftOpenSprite;

        [Header("Rewards & Sprites")]
        [SerializeField] private Sprite gemSprite;

        [Header("Tasks")]
        [SerializeField] private DailyTaskItemView[] items;

        [Header("Close")]
        [SerializeField] private Button closeButton;

        [Header("V4 Footer Tabs")]
        [SerializeField] private Button[] comingSoonTabButtons;

        [Header("V4 Visual Options")]
        [SerializeField] private bool useV4VisualStyle;
        [SerializeField] private string timerFormat = "{0:D2}:{1:D2}:{2:D2}";
        [SerializeField] private Sprite v4AscendSprite;
        [SerializeField] private Sprite v4RainbowSprite;
        [SerializeField] private Sprite v4ShuffleSprite;
        [SerializeField] private Image[] milestoneChestImages;
        [SerializeField] private Sprite starSprite;
        [SerializeField] private RectTransform starBadgeRt;
        [SerializeField] private GameObject dailyTabAlertBadge;
        [SerializeField] private Button[] milestoneChestButtons;
        [SerializeField] private GameObject[] milestoneChestGlows;
        [SerializeField] private TMP_Text[] milestoneChestLabels;
        [SerializeField] private Sprite milestoneChestClosedSprite;
        [SerializeField] private Sprite milestoneChestOpenSprite;

        [Header("Win Streak (Scene References)")]
        [SerializeField] private RectTransform streakBannerRoot;
        [SerializeField] private Image streakBannerBg;
        [SerializeField] private RectTransform streakFlameIconRt;
        [SerializeField] private Image streakFlameGlow;
        [SerializeField] private ParticleSystem[] streakFireParticles;
        [SerializeField] private TMP_Text streakCountLabel;
        [SerializeField] private TMP_Text streakTitleLabel;
        [SerializeField] private TMP_Text streakSubtitleLabel;
        [SerializeField] private TMP_Text streakProgressText;

        [Header("Win Streak Energy Bar")]
        [SerializeField] private RectTransform streakBarTrackRt;
        [SerializeField] private RectTransform streakFillClipRt;
        [SerializeField] private RectTransform streakFillBarRt;
        [SerializeField] private Image streakFillBarImg;
        [SerializeField] private RectTransform streakCometHeadRt;
        [SerializeField] private Image streakCometHeadImg;
        [SerializeField] private Image streakCometCoreImg;
        [SerializeField] private RectTransform[] streakSparkRts;
        [SerializeField] private Image[] streakSparkImgs;

        [Header("Win Streak Gift Milestone 1 (Streak >= 5)")]
        [SerializeField] private Button milestone1Btn;
        [SerializeField] private RectTransform milestone1NodeRt;
        [SerializeField] private Image milestone1GiftImg;
        [SerializeField] private GameObject milestone1Glow;
        [SerializeField] private Image milestone1GlowImg;
        [SerializeField] private GameObject milestone1Badge;
        [SerializeField] private TMP_Text milestone1BonusLabel;
        [SerializeField] private TMP_Text milestone1TargetLabel;

        [Header("Win Streak Gift Milestone 2 (Streak >= 10)")]
        [SerializeField] private Button milestone2Btn;
        [SerializeField] private RectTransform milestone2NodeRt;
        [SerializeField] private Image milestone2GiftImg;
        [SerializeField] private GameObject milestone2Glow;
        [SerializeField] private Image milestone2GlowImg;
        [SerializeField] private GameObject milestone2Badge;
        [SerializeField] private TMP_Text milestone2BonusLabel;
        [SerializeField] private TMP_Text milestone2TargetLabel;

        [Header("Win Streak Gift Sprites")]
        [SerializeField] private Sprite streakGiftClosedSprite;
        [SerializeField] private Sprite streakGiftOpenSprite;

        [Header("Win Streak Gift Tooltip")]
        [SerializeField] private CanvasGroup streakInfoBubbleCg;
        [SerializeField] private RectTransform streakInfoBubbleRt;
        [SerializeField] private TMP_Text streakInfoBubbleText;

        private Tween _flamePulseTween;
        private Tween _glowPulseTween;
        private Tween _barFillTween;
        private Tween _m1PulseTween;
        private Tween _m1RockTween;
        private Tween _m2PulseTween;
        private Tween _m2RockTween;
        private Tween _infoBubbleTween;
        private Tween[] _milestonePulseTweens;
        private Tween[] _milestoneRockTweens;

        private bool UsesStarMilestones => useV4VisualStyle || (milestoneChestButtons != null && milestoneChestButtons.Length > 0);

        private float _displayedFill;
        private float _targetFill;
        private float _vfxClock;
        private int _streakTier;
        private float _cometHeadBaseY;
        private float _infoBubbleBaseY = 36f;
        private RectTransform _starFlyLayer;
        private Tween _overallFillTween;
        private int _starFlyRunning;
        private int _displayedStarPoints;
        private bool _holdingStarPoints;

        protected override void Awake()
        {
            base.Awake();
            if (streakCometHeadRt != null) _cometHeadBaseY = streakCometHeadRt.anchoredPosition.y;
            if (streakInfoBubbleRt != null) _infoBubbleBaseY = streakInfoBubbleRt.anchoredPosition.y;
            if (closeButton != null) closeButton.onClick.AddListener(Close);

            bool wiredMultiMilestones = false;
            bool bonusIncludedInMilestones = false;
            if (milestoneChestButtons != null && milestoneChestButtons.Length > 0)
            {
                wiredMultiMilestones = true;
                for (int m = 0; m < milestoneChestButtons.Length; m++)
                {
                    if (milestoneChestButtons[m] == bonusGiftButton) bonusIncludedInMilestones = true;
                    int idx = m;
                    if (milestoneChestButtons[m] != null)
                        milestoneChestButtons[m].onClick.AddListener(() => OnMilestoneChestClicked(idx));
                }
            }
            if (bonusGiftButton != null && (!wiredMultiMilestones || !bonusIncludedInMilestones))
                bonusGiftButton.onClick.AddListener(OnBonusClicked);
            if (milestone1Btn != null) milestone1Btn.onClick.AddListener(() => OnStreakMilestoneClicked(1));
            if (milestone2Btn != null) milestone2Btn.onClick.AddListener(() => OnStreakMilestoneClicked(2));

            if (comingSoonTabButtons != null)
            {
                for (int i = 0; i < comingSoonTabButtons.Length; i++)
                {
                    if (comingSoonTabButtons[i] != null)
                    {
                        comingSoonTabButtons[i].onClick.AddListener(() =>
                        {
                            Toast.Show("Coming Soon!");
                            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                        });
                    }
                }
            }

            if (streakInfoBubbleCg != null)
            {
                streakInfoBubbleCg.alpha = 0f;
                streakInfoBubbleCg.gameObject.SetActive(false);
            }

            for (int i = 0; i < items.Length; i++)
            {
                int idx = i;
                items[i]?.AutoWireIfMissing();
                if (items[i].claimButton != null) items[i].claimButton.onClick.AddListener(() => OnClaimTask(idx));
                if (items[i].goButton != null) items[i].goButton.onClick.AddListener(() => OnGoTask(idx));
            }
        }

        private void OnEnable()
        {
            EventBus<DailyTasksChangedEvent>.Subscribe(OnDailyTasksChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        }

        private void OnDisable()
        {
            ClearStarFlyVisuals(resetBadgeScale: true);
            EventBus<DailyTasksChangedEvent>.Unsubscribe(OnDailyTasksChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        }

        private void OnLanguageChanged(string code) => Refresh();

        protected override void OnShow()
        {
            base.OnShow();
            ClearStarFlyVisuals(resetBadgeScale: true);
            Refresh();
            var daily = Services.Get<DailyTaskService>();
            StartStreakAnimations(daily);
            StartMilestoneChestAnimations(daily);
            RefreshStreakUI(daily, animateBar: true);
        }

        protected override void OnHide()
        {
            ClearStarFlyVisuals(resetBadgeScale: true);
            KillStreakTweens(resetTransforms: true, includeFillTween: true);
            KillMilestoneChestTweens(resetTransforms: true);
            HideStreakInfoBubbleImmediate();
            base.OnHide();
            Router?.Get<HomeScreen>()?.Refresh();
        }

        private void OnDestroy()
        {
            ClearStarFlyVisuals(resetBadgeScale: false);
            KillStreakTweens(resetTransforms: false, includeFillTween: true);
            KillMilestoneChestTweens(resetTransforms: false);
        }

        private void ClearStarFlyVisuals(bool resetBadgeScale)
        {
            _overallFillTween?.Kill();
            _overallFillTween = null;
            StarFlyFx.ClearLayer(_starFlyLayer);
            _starFlyRunning = 0;
            _holdingStarPoints = false;
            if (resetBadgeScale && starBadgeRt != null)
            {
                starBadgeRt.DOKill();
                starBadgeRt.localScale = Vector3.one;
            }
        }

        private string _shownDate;
        private int _lastDailyTimerSec = -1;

        private void Update()
        {
            if (!IsVisible) return;
            var daily = Services.Get<DailyTaskService>();
            if (daily != null && _shownDate != SaveService.Today) Refresh();
            UpdateDailyTimerLabel(daily, force: false);
            UpdateStreakEnergyVfx(Time.unscaledDeltaTime);
        }

        private void UpdateDailyTimerLabel(DailyTaskService daily, bool force)
        {
            if (daily == null || timerLabel == null) return;
            var span = daily.TimeLeft;
            int totalSec = Mathf.Max(0, (int)span.TotalSeconds);
            if (!force && totalSec == _lastDailyTimerSec) return;
            _lastDailyTimerSec = totalSec;

            var mgr = LocalizationManager.Instance;
            string timeOnly = $"{span.Hours:D2}:{span.Minutes:D2}:{span.Seconds:D2}";
            if (useV4VisualStyle || (!string.IsNullOrEmpty(timerFormat) && timerFormat.Contains("Refresh Timer")))
            {
                timerLabel.text = mgr != null
                    ? mgr.GetWithFallback("ui.daily.refresh_timer_fmt", $"Refresh Timer: {timeOnly}", timeOnly)
                    : $"Refresh Timer: {timeOnly}";
            }
            else
            {
                string fmt = string.IsNullOrEmpty(timerFormat) ? "{0:D2}:{1:D2}:{2:D2}" : timerFormat;
                timerLabel.text = string.Format(fmt, span.Hours, span.Minutes, span.Seconds);
            }
            mgr?.ApplyFontAndMaterial(timerLabel);
        }

        public void Refresh()
        {
            var daily = Services.Get<DailyTaskService>();
            if (daily == null) return;
            daily.Refresh();
            _shownDate = daily.Date;
            _lastDailyTimerSec = -1;
            UpdateDailyTimerLabel(daily, force: true);

            var manager = LocalizationManager.Instance;

            void ApplyStyle(TMP_Text t)
            {
                if (t != null && manager != null) manager.ApplyFontAndMaterial(t);
            }

            var title = transform.Find("Panel/Header/Title")?.GetComponent<TMP_Text>();
            if (title != null && manager != null)
            {
                title.text = useV4VisualStyle
                    ? manager.GetWithFallback("ui.daily.title_v4", "Daily")
                    : manager.Get("ui.daily.title");
                ApplyStyle(title);
            }

            void LocalizeTab(string path, string key, string fallback)
            {
                var lbl = transform.Find(path)?.GetComponent<TMP_Text>();
                if (lbl == null) return;
                if (manager != null)
                {
                    lbl.text = manager.GetWithFallback(key, fallback);
                    ApplyStyle(lbl);
                }
            }
            LocalizeTab("Panel/Tab_SignIn/Label", "ui.daily.tab_signin", "Sign in");
            LocalizeTab("Panel/Tab_Daily/Label", "ui.daily.tab_daily", "Daily");
            LocalizeTab("Panel/Tab_Weekly/Label", "ui.daily.tab_weekly", "Weekly");
            LocalizeTab("Panel/Tab_Achieve/Label", "ui.daily.tab_achieve", "Achieve");

            int count = daily.Count;
            int claimed = daily.ClaimedCount;

            if (UsesStarMilestones)
            {
                bool hold = _starFlyRunning > 0 || _holdingStarPoints;
                if (!hold)
                    _displayedStarPoints = daily.DailyPoints;
                int shownPoints = hold ? _displayedStarPoints : daily.DailyPoints;

                ApplyStarMilestoneVisuals(daily, shownPoints, daily.MaxDailyPoints, animateSlider: false);

                if (dailyTabAlertBadge != null)
                {
                    dailyTabAlertBadge.SetActive(daily.HasClaimable);
                }
            }
            else
            {
                if (overallSlider != null)
                {
                    overallSlider.fillAmount = count > 0 ? (float)claimed / count : 0f;
                }

                if (overallProgressLabel != null)
                {
                    overallProgressLabel.text = $"{claimed}/{count}";
                    ApplyStyle(overallProgressLabel);
                }

                if (milestoneChestImages != null && milestoneChestImages.Length > 0)
                {
                    float ratio = count > 0 ? (float)claimed / count : 0f;
                    for (int i = 0; i < milestoneChestImages.Length; i++)
                    {
                        var img = milestoneChestImages[i];
                        if (img == null) continue;
                        float threshold = (i + 1f) / milestoneChestImages.Length;
                        img.color = ratio + 0.0001f >= threshold
                            ? Color.white
                            : new Color(0.82f, 0.88f, 0.96f, 0.92f);
                    }
                }

                if (bonusClaimableGlow != null)
                {
                    bonusClaimableGlow.SetActive(daily.CanClaimBonus);
                }

                var bonusImg = bonusGiftIcon != null
                    ? bonusGiftIcon
                    : (bonusGiftButton != null ? bonusGiftButton.GetComponent<Image>() : null);
                if (bonusImg != null && (bonusGiftClosedSprite != null || bonusGiftOpenSprite != null))
                {
                    bonusImg.sprite = daily.BonusClaimed
                        ? (bonusGiftOpenSprite != null ? bonusGiftOpenSprite : bonusGiftClosedSprite)
                        : (bonusGiftClosedSprite != null ? bonusGiftClosedSprite : bonusGiftOpenSprite);
                }
            }

            if (useV4VisualStyle)
            {
                var listRt = transform.Find("Panel/TaskList");
                var vlg = listRt != null ? listRt.GetComponent<VerticalLayoutGroup>() : null;
                if (vlg != null) vlg.spacing = count <= 4 ? 20f : 14f;
                float rowH = count <= 4 ? 186f : 152f;
                for (int i = 0; i < items.Length; i++)
                {
                    if (items[i]?.root == null) continue;
                    var le = items[i].root.GetComponent<LayoutElement>();
                    if (le != null) le.preferredHeight = rowH;
                }
            }

            for (int i = 0; i < items.Length; i++)
            {
                var view = items[i];
                if (i >= count)
                {
                    if (view.root != null) view.root.SetActive(false);
                    continue;
                }

                if (view.root != null) view.root.SetActive(true);
                var template = daily.Get(i);
                var reward = daily.RewardOf(i);
                int cur = daily.ProgressOf(i);
                int target = template.target;
                bool isDone = daily.IsDone(i);
                bool isClaimed = daily.IsClaimed(i);

                if (view.titleLabel != null)
                {
                    view.titleLabel.text = daily.TitleOf(i);
                    ApplyStyle(view.titleLabel);
                }
                if (view.progressSlider != null)
                {
                    view.progressSlider.fillAmount = target > 0 ? (float)cur / target : 0f;
                }
                if (view.progressLabel != null)
                {
                    view.progressLabel.text = $"{cur}/{target}";
                    ApplyStyle(view.progressLabel);
                }
                view.AutoWireIfMissing();

                if (UsesStarMilestones)
                {
                    int stars = daily.StarPointsOf(i);
                    if (view.rewardLabel != null)
                    {
                        view.rewardLabel.text = $"+{stars}";
                        ApplyStyle(view.rewardLabel);
                    }

                    if (view.rewardIcon != null)
                    {
                        Sprite icon = starSprite != null ? starSprite : gemSprite;
                        if (icon != null)
                        {
                            view.rewardIcon.sprite = icon;
                            view.rewardIcon.enabled = true;
                            view.rewardIcon.preserveAspect = true;
                        }
                    }
                }
                else
                {
                    if (view.rewardLabel != null)
                    {
                        view.rewardLabel.text = reward.IsBooster ? $"x{reward.amount}" : $"+{reward.amount}";
                        ApplyStyle(view.rewardLabel);
                    }

                    if (view.rewardIcon != null)
                    {
                        Sprite icon = GetRewardSprite(reward);
                        if (icon != null)
                        {
                            view.rewardIcon.sprite = icon;
                            view.rewardIcon.enabled = true;
                            view.rewardIcon.preserveAspect = true;
                        }
                    }
                }

                if (view.checkmark != null) view.checkmark.SetActive(isClaimed);

                if (view.claimButton != null)
                {
                    view.claimButton.gameObject.SetActive(isDone && !isClaimed);
                    var claimLbl = view.claimButton.GetComponentInChildren<TMP_Text>();
                    if (claimLbl != null && manager != null)
                    {
                        claimLbl.text = manager.Get("ui.common.claim");
                        ApplyStyle(claimLbl);
                    }
                }

                if (view.goButton != null)
                {
                    view.goButton.gameObject.SetActive(!isDone);
                    var goLbl = view.goButton.GetComponentInChildren<TMP_Text>();
                    if (goLbl != null && manager != null)
                    {
                        goLbl.text = manager.Get("ui.common.go");
                        ApplyStyle(goLbl);
                    }
                }
            }

            RefreshStreakUI(daily, animateBar: false);
            if (IsVisible)
            {
                StartStreakAnimations(daily);
                if (_starFlyRunning == 0)
                    StartMilestoneChestAnimations(daily);
            }
        }

        private void ApplyStarMilestoneVisuals(DailyTaskService daily, int shownPoints, int maxPoints, bool animateSlider)
        {
            if (daily == null) return;
            var manager = LocalizationManager.Instance;
            float targetFill = maxPoints > 0 ? Mathf.Clamp01((float)shownPoints / maxPoints) : 0f;

            if (overallSlider != null)
            {
                _overallFillTween?.Kill();
                if (animateSlider && Application.isPlaying)
                {
                    _overallFillTween = DOTween.To(
                        () => overallSlider != null ? overallSlider.fillAmount : targetFill,
                        v => { if (overallSlider != null) overallSlider.fillAmount = v; },
                        targetFill,
                        0.15f)
                        .SetEase(Ease.OutCubic)
                        .SetUpdate(true);
                }
                else
                {
                    _overallFillTween = null;
                    overallSlider.fillAmount = targetFill;
                }
            }

            if (overallProgressLabel != null)
            {
                overallProgressLabel.text = shownPoints.ToString();
                if (manager != null) manager.ApplyFontAndMaterial(overallProgressLabel);
            }

            Sprite closedSpr = milestoneChestClosedSprite != null
                ? milestoneChestClosedSprite
                : (streakGiftClosedSprite != null ? streakGiftClosedSprite : bonusGiftClosedSprite);
            Sprite openSpr = milestoneChestOpenSprite != null
                ? milestoneChestOpenSprite
                : (streakGiftOpenSprite != null ? streakGiftOpenSprite : bonusGiftOpenSprite);

            int chestCount = milestoneChestImages != null ? milestoneChestImages.Length : 0;
            if (milestoneChestButtons != null && milestoneChestButtons.Length > chestCount)
                chestCount = milestoneChestButtons.Length;

            for (int m = 0; m < chestCount; m++)
            {
                var mc = daily.GetMilestone(m);
                bool reached = shownPoints >= mc.requiredPoints;
                bool mClaimed = daily.IsMilestoneClaimed(m);
                bool canClaim = reached && !mClaimed;

                if (milestoneChestImages != null && m < milestoneChestImages.Length && milestoneChestImages[m] != null)
                {
                    var img = milestoneChestImages[m];
                    if (closedSpr != null || openSpr != null)
                        img.sprite = mClaimed ? (openSpr != null ? openSpr : closedSpr) : (closedSpr != null ? closedSpr : openSpr);
                    img.preserveAspect = true;
                    img.color = (reached || mClaimed) ? Color.white : new Color(0.76f, 0.84f, 0.94f, 0.92f);
                }

                if (milestoneChestGlows != null && m < milestoneChestGlows.Length && milestoneChestGlows[m] != null)
                {
                    milestoneChestGlows[m].SetActive(canClaim);
                }

                if (milestoneChestImages != null && m < milestoneChestImages.Length && milestoneChestImages[m] != null)
                {
                    var mdTr = milestoneChestImages[m].transform.Find("MagicDust");
                    if (mdTr != null) mdTr.gameObject.SetActive(!mClaimed);
                }

                if (milestoneChestLabels != null && m < milestoneChestLabels.Length && milestoneChestLabels[m] != null)
                {
                    milestoneChestLabels[m].text = mc.requiredPoints.ToString();
                    if (manager != null) manager.ApplyFontAndMaterial(milestoneChestLabels[m]);
                }

                if (milestoneChestButtons != null && m < milestoneChestButtons.Length && milestoneChestButtons[m] != null)
                {
                    milestoneChestButtons[m].interactable = true;
                }
            }
        }

        private void RefreshStreakUI(DailyTaskService daily, bool animateBar)
        {
            if (daily == null || streakBannerRoot == null) return;

            var manager = LocalizationManager.Instance;
            void ApplyStyle(TMP_Text t, bool useOutline)
            {
                if (t != null && manager != null) manager.ApplyFontAndMaterial(t, useOutline);
            }

            int streak = daily.WinStreak;
            int cycleTarget = daily.StreakWinsPerChest;
            int cycleProgress = daily.StreakProgressInCurrentCycle;
            int nextChestIdx = daily.NextStreakChestIndex;
            int m1 = daily.NextStreakChestTargetWins;
            int m2 = (nextChestIdx + 1) * cycleTarget;
            int g1 = daily.GetStreakChestGemReward(nextChestIdx);
            int g2 = daily.GetStreakChestGemReward(nextChestIdx + 1);
            int tier = daily.CurrentStreakTier;
            _streakTier = tier;

            if (streakTitleLabel != null && manager != null)
            {
                streakTitleLabel.text = manager.GetWithFallback("ui.daily.streak_title", "WIN STREAK");
                ApplyStyle(streakTitleLabel, true);
            }

            if (streakCountLabel != null)
            {
                streakCountLabel.text = streak.ToString();
                ApplyStyle(streakCountLabel, true);
            }

            if (streakSubtitleLabel != null && manager != null)
            {
                if (daily.CanClaimWinStreakChest)
                {
                    streakSubtitleLabel.text = manager.GetWithFallback(
                        "ui.daily.streak_sub_claim",
                        "Chest ready! Claim +{0} Gems now!",
                        g1);
                }
                else
                {
                    streakSubtitleLabel.text = manager.GetWithFallback(
                        "ui.daily.streak_sub_cyclic",
                        "Win {0} more for +{1} Gems! Rewards grow +5 Gems each chest.",
                        daily.WinsRemainingForNextStreakChest,
                        g1);
                }
                ApplyStyle(streakSubtitleLabel, false);
            }

            if (streakProgressText != null)
            {
                streakProgressText.text = $"{cycleProgress}/{cycleTarget}";
                ApplyStyle(streakProgressText, true);
            }

            if (streakFillBarImg != null)
            {
                streakFillBarImg.color = tier >= 2
                    ? new Color(1f, 0.35f, 0.08f, 1f)
                    : (tier == 1 ? new Color(1f, 0.48f, 0.08f, 1f) : new Color(1f, 0.58f, 0.12f, 1f));
            }

            _targetFill = cycleTarget > 0 ? Mathf.Clamp01((float)cycleProgress / cycleTarget) : 0f;
            _barFillTween?.Kill();
            if (animateBar && _targetFill > 0f)
            {
                _displayedFill = 0f;
                _barFillTween = DOTween.To(
                    () => _displayedFill,
                    v =>
                    {
                        _displayedFill = v;
                        ApplyStreakBarGeometry();
                    },
                    _targetFill,
                    0.5f)
                    .SetEase(Ease.OutCubic)
                    .SetUpdate(true);
            }
            else
            {
                _displayedFill = _targetFill;
                ApplyStreakBarGeometry();
            }

            if (streakFireParticles != null)
            {
                for (int i = 0; i < streakFireParticles.Length; i++)
                {
                    var ps = streakFireParticles[i];
                    if (ps == null) continue;
                    var main = ps.main;
                    main.useUnscaledTime = true;
                    if (!ps.isPlaying) ps.Play(true);
                }
            }

            RefreshMilestoneNode(
                tier: 1,
                reached: daily.CanClaimWinStreakChest,
                claimed: false,
                canClaim: daily.CanClaimWinStreakChest,
                gemReward: g1,
                targetWins: m1,
                btn: milestone1Btn,
                giftImg: milestone1GiftImg,
                closedSprite: streakGiftClosedSprite,
                openSprite: streakGiftOpenSprite,
                glow: milestone1Glow,
                glowImg: milestone1GlowImg,
                badge: milestone1Badge,
                bonusLabel: milestone1BonusLabel,
                targetLabel: milestone1TargetLabel,
                applyStyle: t => ApplyStyle(t, true));

            RefreshMilestoneNode(
                tier: 2,
                reached: false,
                claimed: false,
                canClaim: false,
                gemReward: g2,
                targetWins: m2,
                btn: milestone2Btn,
                giftImg: milestone2GiftImg,
                closedSprite: streakGiftClosedSprite,
                openSprite: streakGiftOpenSprite,
                glow: milestone2Glow,
                glowImg: milestone2GlowImg,
                badge: milestone2Badge,
                bonusLabel: milestone2BonusLabel,
                targetLabel: milestone2TargetLabel,
                applyStyle: t => ApplyStyle(t, true));
        }

        private static void RefreshMilestoneNode(
            int tier,
            bool reached,
            bool claimed,
            bool canClaim,
            int gemReward,
            int targetWins,
            Button btn,
            Image giftImg,
            Sprite closedSprite,
            Sprite openSprite,
            GameObject glow,
            Image glowImg,
            GameObject badge,
            TMP_Text bonusLabel,
            TMP_Text targetLabel,
            Action<TMP_Text> applyStyle)
        {
            if (bonusLabel != null)
            {
                bonusLabel.text = $"+{gemReward}";
                bonusLabel.color = canClaim
                    ? new Color(1f, 0.92f, 0.35f, 1f)
                    : (reached ? new Color(1f, 0.85f, 0.45f, 1f) : new Color(0.86f, 0.94f, 1f, 0.95f));
                applyStyle(bonusLabel);
            }
            if (targetLabel != null)
            {
                targetLabel.text = $"{targetWins}";
                applyStyle(targetLabel);
            }

            if (giftImg != null)
            {
                if (closedSprite != null || openSprite != null)
                    giftImg.sprite = claimed ? (openSprite != null ? openSprite : closedSprite) : closedSprite;

                giftImg.color = reached
                    ? Color.white
                    : new Color(0.76f, 0.84f, 0.94f, 0.92f);
            }

            if (glow != null) glow.SetActive(canClaim || reached);
            if (badge != null) badge.SetActive(canClaim);
            if (glowImg != null)
            {
                if (canClaim)
                    glowImg.color = new Color(1f, 0.82f, 0.16f, 0.92f);
                else if (reached)
                    glowImg.color = tier >= 2
                        ? new Color(1f, 0.35f, 0.08f, 0.78f)
                        : new Color(1f, 0.62f, 0.14f, 0.72f);
            }

            // Keep gift boxes clickable at all times so players can preview locked or claimed milestone rewards.
            if (btn != null) btn.interactable = true;
        }

        private void ApplyStreakBarGeometry()
        {
            if (streakBarTrackRt == null || streakFillClipRt == null) return;
            float clampedFill = Mathf.Clamp01(_displayedFill);
            float barW = streakBarTrackRt.rect.width > 10f ? streakBarTrackRt.rect.width : 336f;
            float fillW = barW * clampedFill;

            streakFillClipRt.anchorMin = Vector2.zero;
            streakFillClipRt.anchorMax = new Vector2(clampedFill, 1f);
            streakFillClipRt.anchoredPosition = Vector2.zero;
            streakFillClipRt.sizeDelta = Vector2.zero;

            if (streakFillBarRt != null)
            {
                streakFillBarRt.anchorMin = Vector2.zero;
                streakFillBarRt.anchorMax = new Vector2(0f, 1f);
                streakFillBarRt.pivot = new Vector2(0f, 0.5f);
                streakFillBarRt.anchoredPosition = Vector2.zero;
                streakFillBarRt.sizeDelta = new Vector2(barW, 0f);
            }

            bool showComet = clampedFill > 0.015f;
            if (streakCometHeadRt != null)
            {
                streakCometHeadRt.gameObject.SetActive(showComet);
                streakCometHeadRt.anchoredPosition = new Vector2(fillW, _cometHeadBaseY);
            }
        }

        private void UpdateStreakEnergyVfx(float dt)
        {
            if (streakBarTrackRt == null || streakFillClipRt == null) return;
            if (dt <= 0f) return;
            dt = Mathf.Min(dt, 0.05f);
            _vfxClock += dt;

            if (_barFillTween == null || !_barFillTween.IsActive())
            {
                if (!Mathf.Approximately(_displayedFill, _targetFill))
                    _displayedFill = Mathf.MoveTowards(_displayedFill, _targetFill, dt * 2.5f);
            }

            ApplyStreakBarGeometry();

            float barW = streakBarTrackRt.rect.width > 10f ? streakBarTrackRt.rect.width : 336f;
            float fillW = barW * Mathf.Clamp01(_displayedFill);
            if (_displayedFill <= 0.01f)
            {
                if (streakSparkRts != null)
                {
                    for (int i = 0; i < streakSparkRts.Length; i++)
                        if (streakSparkRts[i] != null) streakSparkRts[i].gameObject.SetActive(false);
                }
                return;
            }

            if (streakCometHeadRt != null)
            {
                float pulse = 1f + 0.12f * Mathf.Sin(_vfxClock * 9f);
                streakCometHeadRt.localScale = Vector3.one;
                if (streakCometHeadImg != null)
                {
                    float glowA = 0.78f + 0.2f * Mathf.Sin(_vfxClock * 11f);
                    streakCometHeadImg.color = _streakTier >= 2
                        ? new Color(1f, 0.44f, 0.12f, glowA)
                        : new Color(1f, 0.68f, 0.22f, glowA);
                }
                if (streakCometCoreImg != null)
                {
                    float coreScaleY = 0.92f + 0.16f * Mathf.Sin(_vfxClock * 13f);
                    streakCometCoreImg.rectTransform.localScale = new Vector3(pulse, coreScaleY * pulse, 1f);
                    streakCometCoreImg.color = new Color(1f, 1f, 1f, 0.98f);
                }
            }

            if (streakSparkRts != null)
            {
                for (int i = 0; i < streakSparkRts.Length; i++)
                {
                    var rt = streakSparkRts[i];
                    if (rt == null) continue;
                    if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);

                    float dx;
                    float dy;
                    switch (i)
                    {
                        case 0: dx = -6f; dy = 8f; break;
                        case 1: dx = -5f; dy = -7f; break;
                        case 2: dx = 7f; dy = 2f; break;
                        default: dx = -2f; dy = 10f; break;
                    }
                    rt.anchoredPosition = new Vector2(fillW + dx, dy);

                    float twinkle = 0.5f + 0.5f * Mathf.Sin(_vfxClock * (7f + i * 2.3f) + i * 1.5f);
                    float s = 0.55f + 0.65f * twinkle;
                    rt.localScale = new Vector3(s, s, 1f);

                    if (streakSparkImgs != null && i < streakSparkImgs.Length && streakSparkImgs[i] != null)
                    {
                        float alpha = 0.35f + 0.65f * twinkle;
                        streakSparkImgs[i].color = new Color(1f, 0.98f, 0.9f, alpha);
                    }
                }
            }
        }

        private void StartStreakAnimations(DailyTaskService daily)
        {
            if (daily == null || streakBannerRoot == null) return;

            KillStreakTweens(resetTransforms: true);

            int tier = daily.CurrentStreakTier;
            float targetScale = tier >= 2 ? 1.07f : (tier == 1 ? 1.05f : 1.03f);
            float pulseDur = tier >= 2 ? 0.55f : (tier == 1 ? 0.72f : 0.95f);

            if (streakFlameIconRt != null)
            {
                _flamePulseTween = streakFlameIconRt
                    .DOScale(targetScale, pulseDur)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }

            if (streakFlameGlow != null)
            {
                float minA = tier >= 2 ? 0.55f : (tier == 1 ? 0.42f : 0.25f);
                float maxA = tier >= 2 ? 0.92f : (tier == 1 ? 0.78f : 0.48f);
                Color baseColor = tier >= 2
                    ? new Color(1f, 0.30f, 0.06f, minA)
                    : new Color(1f, 0.54f, 0.10f, minA);
                streakFlameGlow.color = baseColor;
                _glowPulseTween = streakFlameGlow
                    .DOFade(maxA, pulseDur)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }

            if (milestone1NodeRt != null && daily.CanClaimWinStreakChest)
            {
                _m1PulseTween = milestone1NodeRt
                    .DOScale(1.13f, 0.42f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
                milestone1NodeRt.localEulerAngles = new Vector3(0f, 0f, -5f);
                _m1RockTween = milestone1NodeRt
                    .DOLocalRotate(new Vector3(0f, 0f, 5f), 0.32f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }
        }

        private void KillStreakTweens(bool resetTransforms, bool includeFillTween = false)
        {
            _flamePulseTween?.Kill(); _flamePulseTween = null;
            _glowPulseTween?.Kill(); _glowPulseTween = null;
            if (includeFillTween)
            {
                _barFillTween?.Kill(); _barFillTween = null;
            }
            _m1PulseTween?.Kill(); _m1PulseTween = null;
            _m1RockTween?.Kill(); _m1RockTween = null;
            _m2PulseTween?.Kill(); _m2PulseTween = null;
            _m2RockTween?.Kill(); _m2RockTween = null;

            if (resetTransforms)
            {
                if (streakFlameIconRt != null)
                    streakFlameIconRt.localScale = Vector3.one;
                if (milestone1NodeRt != null)
                {
                    milestone1NodeRt.localScale = Vector3.one;
                    milestone1NodeRt.localEulerAngles = Vector3.zero;
                }
                if (milestone2NodeRt != null)
                {
                    milestone2NodeRt.localScale = Vector3.one;
                    milestone2NodeRt.localEulerAngles = Vector3.zero;
                }
            }
        }

        private void StartMilestoneChestAnimations(DailyTaskService daily)
        {
            if (daily == null || milestoneChestImages == null) return;
            KillMilestoneChestTweens(resetTransforms: true);

            int n = milestoneChestImages.Length;
            _milestonePulseTweens = new Tween[n];
            _milestoneRockTweens = new Tween[n];

            for (int m = 0; m < n; m++)
            {
                var img = milestoneChestImages[m];
                if (img == null || !daily.CanClaimMilestone(m)) continue;
                var rt = img.rectTransform;
                _milestonePulseTweens[m] = rt
                    .DOScale(1.12f, 0.44f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
                rt.localEulerAngles = new Vector3(0f, 0f, -6f);
                _milestoneRockTweens[m] = rt
                    .DOLocalRotate(new Vector3(0f, 0f, 6f), 0.34f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo)
                    .SetUpdate(true);
            }
        }

        private void KillMilestoneChestTweens(bool resetTransforms)
        {
            if (_milestonePulseTweens != null)
            {
                for (int i = 0; i < _milestonePulseTweens.Length; i++)
                {
                    _milestonePulseTweens[i]?.Kill();
                    _milestonePulseTweens[i] = null;
                }
            }
            if (_milestoneRockTweens != null)
            {
                for (int i = 0; i < _milestoneRockTweens.Length; i++)
                {
                    _milestoneRockTweens[i]?.Kill();
                    _milestoneRockTweens[i] = null;
                }
            }
            if (resetTransforms && milestoneChestImages != null)
            {
                for (int i = 0; i < milestoneChestImages.Length; i++)
                {
                    var img = milestoneChestImages[i];
                    if (img == null) continue;
                    img.rectTransform.localScale = Vector3.one;
                    img.rectTransform.localEulerAngles = Vector3.zero;
                }
            }
        }

        private void OnStreakMilestoneClicked(int tier)
        {
            var daily = Services.Get<DailyTaskService>();
            if (daily == null) return;

            if (tier == 1 && daily.CanClaimWinStreakChest)
            {
                OnClaimStreakMilestone(tier);
                return;
            }

            int chestIdx = daily.NextStreakChestIndex + (tier - 1);
            int targetWins = chestIdx * daily.StreakWinsPerChest;
            int giftGems = daily.GetStreakChestGemReward(chestIdx);

            Sfx.Play(SfxId.UiClick);
            var nodeRt = tier == 1 ? milestone1NodeRt : milestone2NodeRt;
            if (nodeRt != null)
            {
                nodeRt.DOKill();
                nodeRt.localScale = Vector3.one;
                nodeRt.DOPunchScale(Vector3.one * 0.18f, 0.28f, 6, 0.7f).SetUpdate(true);
            }

            var loc = LocalizationManager.Instance;
            string msg = loc != null
                ? loc.GetWithFallback("ui.daily.streak_chest_info_fmt", "Reach {0} Win Streak\n+{1} Gems", targetWins, giftGems)
                : $"Reach {targetWins} Win Streak\n+{giftGems} Gems";

            ShowStreakInfoBubble(nodeRt, msg);
        }

        private void ShowStreakInfoBubble(RectTransform anchorNode, string message)
        {
            if (streakInfoBubbleCg == null || streakInfoBubbleText == null) return;

            _infoBubbleTween?.Kill();
            streakInfoBubbleText.text = message;
            LocalizationManager.Instance?.ApplyFontAndMaterial(streakInfoBubbleText, true);

            if (streakInfoBubbleRt != null && anchorNode != null)
            {
                float x = Mathf.Clamp(anchorNode.anchoredPosition.x, -110f, 155f);
                streakInfoBubbleRt.anchoredPosition = new Vector2(x, _infoBubbleBaseY);
                streakInfoBubbleRt.localScale = new Vector3(0.92f, 0.92f, 1f);
            }

            streakInfoBubbleCg.gameObject.SetActive(true);
            streakInfoBubbleCg.alpha = 0f;

            var seq = DOTween.Sequence().SetUpdate(true);
            seq.Append(streakInfoBubbleCg.DOFade(1f, 0.14f));
            if (streakInfoBubbleRt != null)
                seq.Join(streakInfoBubbleRt.DOScale(Vector3.one, 0.16f).SetEase(Ease.OutBack));
            seq.AppendInterval(2.4f);
            seq.Append(streakInfoBubbleCg.DOFade(0f, 0.24f));
            seq.OnComplete(() =>
            {
                if (streakInfoBubbleCg != null) streakInfoBubbleCg.gameObject.SetActive(false);
            });
            _infoBubbleTween = seq;
        }

        private void HideStreakInfoBubbleImmediate()
        {
            _infoBubbleTween?.Kill();
            _infoBubbleTween = null;
            if (streakInfoBubbleCg != null)
            {
                streakInfoBubbleCg.alpha = 0f;
                streakInfoBubbleCg.gameObject.SetActive(false);
            }
        }

        private void OnClaimStreakMilestone(int tier)
        {
            var daily = Services.Get<DailyTaskService>();
            if (daily == null) return;
            if (!daily.ClaimNextWinStreakChest(out var reward)) return;

            HideStreakInfoBubbleImmediate();
            Sfx.Play(SfxId.Reward);

            var nodeRt = tier == 1 ? milestone1NodeRt : milestone2NodeRt;
            if (nodeRt != null)
            {
                nodeRt.DOKill();
                nodeRt.localScale = Vector3.one;
                nodeRt.DOPunchScale(Vector3.one * 0.25f, 0.35f, 8, 0.8f).SetUpdate(true);
            }

            Refresh();
            var title = LocalizationManager.Instance?.GetWithFallback("ui.daily.streak_reward_title", "STREAK REWARD!");
            ShowRewardPopup(reward, title);
        }

        private Vector3 GetTaskStarOrigin(int index)
        {
            if (items != null && index >= 0 && index < items.Length && items[index] != null)
            {
                var item = items[index];
                if (item.rewardIcon != null) return item.rewardIcon.rectTransform.position;
                if (item.claimButton != null) return item.claimButton.transform.position;
                if (item.root != null) return item.root.transform.position;
            }
            return transform.position;
        }

        private void OnClaimTask(int index)
        {
            var daily = Services.Get<DailyTaskService>();
            if (daily == null) return;
            if (_shownDate != SaveService.Today)
            {
                Refresh();
                return;
            }
            if (UsesStarMilestones)
            {
                Vector3 fromWorld = GetTaskStarOrigin(index);
                int startPoints = _starFlyRunning > 0 ? _displayedStarPoints : daily.DailyPoints;
                _displayedStarPoints = startPoints;
                _holdingStarPoints = true;
                bool claimed = daily.ClaimStars(index, out int starsEarned);
                _holdingStarPoints = false;

                if (!claimed)
                {
                    Refresh();
                    return;
                }

                if (Application.isPlaying && starBadgeRt != null && starsEarned > 0)
                {
                    _starFlyRunning++;
                    Refresh();
                    Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);

                    _starFlyLayer = StarFlyFx.EnsureLayer(transform);
                    Sprite flySpr = starSprite != null
                        ? starSprite
                        : (items != null && index >= 0 && index < items.Length && items[index]?.rewardIcon != null
                            ? items[index].rewardIcon.sprite
                            : starBadgeRt.GetComponent<Image>()?.sprite);

                    bool playedMilestoneSfx = false;
                    StarFlyFx.Play(
                        _starFlyLayer,
                        fromWorld,
                        starBadgeRt,
                        flySpr,
                        starsEarned,
                        onStarLanded: (stepPts, landedIdx, totalVis) =>
                        {
                            if (this == null || !IsVisible) return;
                            var d = Services.Get<DailyTaskService>();
                            if (d == null) return;

                            int before = _displayedStarPoints;
                            _displayedStarPoints = Mathf.Min(d.DailyPoints, _displayedStarPoints + stepPts);
                            ApplyStarMilestoneVisuals(d, _displayedStarPoints, d.MaxDailyPoints, animateSlider: true);

                            if (starBadgeRt != null)
                            {
                                starBadgeRt.DOKill();
                                starBadgeRt.localScale = Vector3.one;
                                starBadgeRt.DOPunchScale(Vector3.one * 0.24f, 0.22f, 5, 0.7f).SetUpdate(true);
                            }

                            int mCount = d.MilestoneCount;
                            for (int m = 0; m < mCount; m++)
                            {
                                if (d.IsMilestoneClaimed(m)) continue;
                                int req = d.GetMilestone(m).requiredPoints;
                                if (before < req && _displayedStarPoints >= req)
                                {
                                    if (milestoneChestImages != null && m < milestoneChestImages.Length && milestoneChestImages[m] != null)
                                    {
                                        var cRt = milestoneChestImages[m].rectTransform;
                                        cRt.DOKill();
                                        cRt.localScale = Vector3.one;
                                        cRt.DOPunchScale(Vector3.one * 0.26f, 0.32f, 6, 0.7f).SetUpdate(true);
                                    }
                                    Sfx.Play(SfxId.Reward);
                                    playedMilestoneSfx = true;
                                }
                            }
                        },
                        onComplete: () =>
                        {
                            _starFlyRunning = Mathf.Max(0, _starFlyRunning - 1);
                            if (this == null || !IsVisible) return;
                            if (_starFlyRunning == 0)
                            {
                                _displayedStarPoints = Services.Get<DailyTaskService>()?.DailyPoints ?? _displayedStarPoints;
                                if (!playedMilestoneSfx) Sfx.Play(SfxId.Reward);
                                Refresh();
                            }
                        });
                }
                else
                {
                    _displayedStarPoints = daily.DailyPoints;
                    Refresh();
                    Sfx.Play(SfxId.Reward);
                    if (starBadgeRt != null)
                    {
                        starBadgeRt.DOKill();
                        starBadgeRt.localScale = Vector3.one;
                        starBadgeRt.DOPunchScale(Vector3.one * 0.28f, 0.35f, 6, 0.7f).SetUpdate(true);
                    }
                }
                return;
            }

            bool legacyClaimed = daily.Claim(index, out var reward);
            Refresh();
            if (legacyClaimed) ShowRewardPopup(reward);
        }

        private void OnMilestoneChestClicked(int index)
        {
            var daily = Services.Get<DailyTaskService>();
            if (daily == null) return;
            if (_shownDate != SaveService.Today)
            {
                Refresh();
                return;
            }

            var chestImg = (milestoneChestImages != null && index >= 0 && index < milestoneChestImages.Length)
                ? milestoneChestImages[index]
                : null;

            if (daily.CanClaimMilestone(index))
            {
                if (!daily.ClaimMilestone(index, out var reward)) return;

                Sfx.Play(SfxId.Reward);
                Refresh();
                if (chestImg != null)
                {
                    var rt = chestImg.rectTransform;
                    rt.DOKill();
                    rt.localScale = Vector3.one;
                    rt.localEulerAngles = Vector3.zero;
                    rt.DOPunchScale(Vector3.one * 0.25f, 0.35f, 8, 0.8f).SetUpdate(true);
                }

                ShowRewardPopup(reward);
                return;
            }

            Sfx.Play(SfxId.UiClick);
            if (chestImg != null)
            {
                var rt = chestImg.rectTransform;
                rt.DOKill();
                rt.localScale = Vector3.one;
                rt.localEulerAngles = Vector3.zero;
                rt.DOPunchScale(Vector3.one * 0.16f, 0.25f, 6, 0.7f).SetUpdate(true);
            }

            if (daily.IsMilestoneClaimed(index))
            {
                Toast.Show(LocalizationManager.Instance?.GetWithFallback("ui.common.claimed", "Claimed!") ?? "Claimed!");
            }
            else
            {
                var mc = daily.GetMilestone(index);
                var mgr = LocalizationManager.Instance;
                string bName = mc.reward.IsBooster && mgr != null
                    ? mgr.Get(mc.reward.Booster.ToString())
                    : mc.reward.Booster.ToString();
                string rewText = mc.reward.IsBooster
                    ? $"×{mc.reward.amount} {bName}"
                    : (mgr != null ? mgr.Get("ui.sanctuary.reward_gems_fmt", mc.reward.amount) : $"+{mc.reward.amount} Gems");
                Toast.Show("ui.daily.milestone_toast_fmt", mc.requiredPoints, rewText);
            }
        }

        private void OnGoTask(int index)
        {
            var daily = Services.Get<DailyTaskService>();
            var task = daily != null && index >= 0 && index < daily.Count ? daily.Get(index) : null;
            Close();

            var home = Router?.Get<HomeScreen>();
            if (task != null && task.type == DailyTaskType.SpinWheel)
            {
                if (home != null && !home.IsFeatureUnlocked(FeatureId.LuckySpin))
                {
                    home.ShowFeatureLockedToast(FeatureId.LuckySpin);
                    return;
                }
                Router?.Show<LuckySpinPopup>();
                return;
            }

            if (task != null && task.type == DailyTaskType.WatchAds)
            {
                var spinSvc = Services.Get<LuckySpinService>();
                if ((home == null || home.IsFeatureUnlocked(FeatureId.LuckySpin)) && spinSvc != null && spinSvc.AdSpinsLeft > 0)
                {
                    Router?.Show<LuckySpinPopup>();
                    return;
                }
                if (home != null)
                {
                    home.SwitchTab("Shop");
                    return;
                }
            }

            // Start current level for gameplay/booster tasks
            var eco = Services.Get<EconomyService>();
            if (eco != null && !eco.HasPlayableHeart)
            {
                Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_TAB_LOCKED);
                CurrencyView.TryShowHeartRefillOrToast(Router, isOutOfHearts: true);
                return;
            }
            var prog = Services.Get<ProgressService>();
            var def = prog?.CurrentDefinition;
            var ctrl = Services.Get<Gameplay.GameController>();
            if (ctrl != null && def != null)
            {
                Router.Hide<HomeScreen>();
                ctrl.StartLevel(def);
                Router.Show<GameHUD>();
            }
        }

        private void OnBonusClicked()
        {
            var daily = Services.Get<DailyTaskService>();
            // ClaimBonus handles save, reward grant and events in one place.
            if (daily != null && daily.ClaimBonus())
            {
                Refresh();
                ShowRewardPopup(daily.Bonus);
            }
        }

        private void ShowRewardPopup(Reward reward, string title = null)
        {
            var view = Router?.Show<RewardInfoPopup>();
            view?.Setup(reward, title);
        }

        private Sprite GetRewardSprite(Reward reward)
        {
            if (reward.IsBooster)
            {
                if (useV4VisualStyle)
                {
                    Sprite v4 = reward.Booster switch
                    {
                        BoosterId.DragonStorm => v4AscendSprite,
                        BoosterId.RainbowFish => v4RainbowSprite,
                        BoosterId.Vortex => v4ShuffleSprite,
                        _ => null,
                    };
                    if (v4 != null) return v4;
                }

                var boosters = GameServices.Config != null ? GameServices.Config.boosters : null;
                if (boosters != null)
                {
                    var def = boosters.Get(reward.Booster);
                    if (def != null && def.icon != null) return def.icon;
                }
            }

            return gemSprite;
        }

        private void OnDailyTasksChanged(DailyTasksChangedEvent e) => Refresh();
    }
}
