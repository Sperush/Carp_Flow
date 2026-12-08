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
    /// <summary>Gem and heart counter pills with count-up animation.</summary>
    public class CurrencyView : MonoBehaviour
    {
        [Header("Gems Pill")]
        [SerializeField] private TMP_Text label;
        [SerializeField] private Transform icon;
        [SerializeField] private Button gemsPlusButton;

        [Header("Hearts Pill")]
        [SerializeField] private TMP_Text heartsLabel;
        [SerializeField] private TMP_Text heartsTimerLabel;
        [SerializeField] private Button heartsPlusButton;
        [SerializeField] private Transform heartIcon;

        private int _shown;
        private float _heartTickTimer;
        private Material _defaultHeartMat;
        private float _defaultHeartFontSize;
        private bool _heartStyleCaptured;

        private static readonly List<CurrencyView> Active = new();
        private static int _holdDepth;

        /// <summary>Fly target for coin effects.</summary>
        public Transform Icon => icon != null ? icon : transform;

        public bool HasInteractiveButtons => gemsPlusButton != null || heartsPlusButton != null;

        public Sprite IconSprite
        {
            get
            {
                var img = icon != null ? icon.GetComponent<Image>() : null;
                return img != null ? img.sprite : null;
            }
        }

        private void Awake()
        {
            if (gemsPlusButton != null) gemsPlusButton.onClick.AddListener(OnGemsPlusClicked);
            if (heartsPlusButton != null) heartsPlusButton.onClick.AddListener(OnHeartsPlusClicked);
        }

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            EventBus<GemsChangedEvent>.Subscribe(OnGems);
            EventBus<HeartsChangedEvent>.Subscribe(OnHeartsChanged);
            LocalizationManager.OnLanguageChanged += OnLanguageChanged;
            var eco = Services.Get<EconomyService>();
            SetShown(eco?.Gems ?? 0);
            RefreshHearts();
            _heartTickTimer = 0.5f;
        }

        private void OnDisable()
        {
            Active.Remove(this);
            EventBus<GemsChangedEvent>.Unsubscribe(OnGems);
            EventBus<HeartsChangedEvent>.Unsubscribe(OnHeartsChanged);
            LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
            DOTween.Kill(this);
        }

        private void OnLanguageChanged(string _) => RefreshHearts();

        private void Update()
        {
            if (heartsLabel == null && heartsTimerLabel == null) return;
            _heartTickTimer -= Time.unscaledDeltaTime;
            if (_heartTickTimer > 0f) return;
            _heartTickTimer = 0.5f;
            RefreshHearts();
        }

        private void OnGems(GemsChangedEvent e)
        {
            // While a coin-fly is running the counter is driven by the coins instead.
            if (_holdDepth > 0) return;
            AnimateTo(e.value, e.delta > 0);
        }

        private void OnHeartsChanged(HeartsChangedEvent _) => RefreshHearts();

        public void RefreshHearts()
            => ApplyHeartCountLabel(heartsLabel, heartsTimerLabel, ref _defaultHeartMat, ref _defaultHeartFontSize, ref _heartStyleCaptured);

        internal static void ApplyHeartCountLabel(
            TMP_Text countLabel,
            TMP_Text timerLabel,
            ref Material defaultMat,
            ref float defaultFontSize,
            ref bool styleCaptured)
        {
            var eco = Services.Get<EconomyService>();
            if (countLabel != null && !styleCaptured)
            {
                defaultMat = countLabel.fontSharedMaterial;
                defaultFontSize = countLabel.fontSizeMax > 0f ? countLabel.fontSizeMax : countLabel.fontSize;
                styleCaptured = true;
            }

            if (eco != null && eco.HasInfiniteHearts)
            {
                if (countLabel != null)
                {
                    countLabel.text = "∞";
                    countLabel.fontStyle = FontStyles.Bold;
                    countLabel.fontSizeMax = 48f;
                    countLabel.fontSize = 48f;
                    if (countLabel.font != null && countLabel.font.material != null)
                        countLabel.fontSharedMaterial = countLabel.font.material;
                }
                if (timerLabel != null) timerLabel.text = EconomyService.FormatHeartTimer(eco.InfiniteHeartsRemaining);
            }
            else
            {
                var cfg = GameServices.Config;
                int fallbackMax = cfg?.economy != null ? Mathf.Max(1, cfg.economy.maxHearts) : 5;
                int currentHearts = eco != null ? eco.Hearts : fallbackMax;
                int maxHearts = eco != null ? eco.MaxHearts : fallbackMax;
                if (countLabel != null)
                {
                    countLabel.text = currentHearts.ToString();
                    countLabel.fontStyle = FontStyles.Normal;
                    if (styleCaptured)
                    {
                        countLabel.fontSizeMax = defaultFontSize;
                        countLabel.fontSize = defaultFontSize;
                        if (defaultMat != null)
                            countLabel.fontSharedMaterial = defaultMat;
                    }
                }
                if (timerLabel != null)
                {
                    if (eco != null && currentHearts < maxHearts)
                    {
                        timerLabel.text = EconomyService.FormatHeartTimer(eco.TimeUntilNextHeart);
                    }
                    else
                    {
                        var mgr = LocalizationManager.Instance;
                        timerLabel.text = mgr != null ? mgr.GetWithFallback("ui.currency.full", "FULL") : "FULL";
                        mgr?.ApplyFontAndMaterial(timerLabel);
                    }
                }
            }
        }

        private void OnGemsPlusClicked()
        {
            var router = Services.Get<UIRouter>();
            if (router == null) return;
            var spin = router.Get<LuckySpinPopup>();
            if (spin != null && spin.IsVisible && spin.IsSpinning) return;
            var rewardPopup = router.Get<RewardInfoPopup>();
            if (rewardPopup != null && rewardPopup.IsVisible) return;

            if (spin != null && spin.IsVisible) spin.Close();
            var home = router.Get<HomeScreen>();
            if (home != null)
            {
                if (!home.IsVisible) router.Show<HomeScreen>();
                home.SwitchTab("Shop");
            }
        }

        private void OnHeartsPlusClicked()
        {
            Image heartImg = heartIcon != null ? heartIcon.GetComponent<Image>() : null;
            Sprite spr = heartImg != null ? heartImg.sprite : null;
            TryShowHeartRefillOrToast(Services.Get<UIRouter>(), spr, isOutOfHearts: false);
        }

        public static void TryShowHeartRefillOrToast(UIRouter router, Sprite heartSprite = null, bool isOutOfHearts = false)
        {
            var eco = Services.Get<EconomyService>();
            if (eco == null) return;
            if (eco.HasInfiniteHearts)
            {
                Toast.Show("ui.currency.infinite_hearts_active");
                return;
            }
            if (eco.IsHeartsFull)
            {
                Toast.Show("ui.currency.hearts_full");
                return;
            }

            string timerStr = EconomyService.FormatHeartTimer(eco.TimeUntilNextHeart);
            var activeRouter = router != null ? router : Services.Get<UIRouter>();
            var confirm = activeRouter != null ? activeRouter.Get<ConfirmPurchasePopup>() : null;
            if (confirm == null)
            {
                Toast.Show("ui.currency.no_hearts_fmt", timerStr);
                return;
            }

            if (heartSprite == null)
            {
                for (int i = 0; i < Active.Count; i++)
                {
                    if (Active[i] != null && Active[i].heartIcon != null)
                    {
                        var img = Active[i].heartIcon.GetComponent<Image>();
                        if (img != null && img.sprite != null)
                        {
                            heartSprite = img.sprite;
                            break;
                        }
                    }
                }
            }
            if (heartSprite == null && GameServices.Config != null && GameServices.Config.luckySpin != null)
            {
                heartSprite = GameServices.Config.luckySpin.heartIcon;
            }
            if (heartSprite == null)
            {
                var allViews = FindObjectsByType<CurrencyView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < allViews.Length; i++)
                {
                    if (allViews[i] != null && allViews[i].heartIcon != null)
                    {
                        var img = allViews[i].heartIcon.GetComponent<Image>();
                        if (img != null && img.sprite != null)
                        {
                            heartSprite = img.sprite;
                            break;
                        }
                    }
                }
            }

            var mgr = LocalizationManager.Instance;
            int maxHearts = eco.MaxHearts;
            int cost = eco.HeartRefillGemCost;
            string title = mgr != null ? mgr.GetWithFallback("ui.currency.refill_title", "REFILL HEARTS") : "REFILL HEARTS";
            string itemName = mgr != null ? mgr.GetWithFallback("ui.currency.refill_name", $"Full Hearts ({maxHearts})", maxHearts) : $"Full Hearts ({maxHearts})";
            string question = mgr != null
                ? mgr.GetWithFallback("ui.currency.refill_question", $"Refill all {maxHearts} Hearts for {cost} Gems?\nNext free heart in {timerStr}", maxHearts, cost, timerStr)
                : $"Refill all {maxHearts} Hearts for {cost} Gems?\nNext free heart in {timerStr}";

            if (isOutOfHearts) Toast.Show("ui.currency.no_hearts_fmt", timerStr);
            confirm.Setup(heartSprite, itemName, cost, () =>
            {
                eco.RefillHeartsFull(Placements.HeartRefillGems);
                Toast.Show("ui.currency.hearts_refilled");
            }, question, title, Placements.HeartRefillGems);
            activeRouter.Show<ConfirmPurchasePopup>();
        }

        public void AnimateTo(int value, bool punch)
        {
            DOTween.Kill(this);
            DOVirtual.Int(_shown, value, 0.6f, v =>
            {
                _shown = v;
                if (label != null) label.text = v.ToString();
            }).SetUpdate(true).SetTarget(this);
            if (punch) Punch();
        }

        /// <summary>Sets the displayed value instantly (no tween).</summary>
        public void SetShown(int value)
        {
            DOTween.Kill(this);
            _shown = value;
            if (label != null) label.text = value.ToString();
        }

        public void Punch()
        {
            if (icon == null) return;
            icon.DOKill(true);
            icon.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6).SetUpdate(true);
        }

        /// <summary>Freezes all counters (they ignore GemsChangedEvent) until <see cref="Release"/>.</summary>
        public static void Hold() => _holdDepth++;

        public static void Release()
        {
            _holdDepth = Mathf.Max(0, _holdDepth - 1);
            if (_holdDepth > 0) return;
            int gems = Services.Get<EconomyService>()?.Gems ?? 0;
            for (int i = Active.Count - 1; i >= 0; i--)
                if (Active[i] != null) Active[i].AnimateTo(gems, false);
        }
    }
}
