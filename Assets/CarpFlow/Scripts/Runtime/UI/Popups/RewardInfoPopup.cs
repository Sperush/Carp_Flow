using System;
using CarpFlow.Core;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Popup displaying single reward won from Lucky Spin, Daily Task, Daily Gift, etc.
    /// </summary>
    public class RewardInfoPopup : UIPopup
    {
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private Image rewardIcon;
        [SerializeField] private TMP_Text countText;
        [SerializeField] private Button claimButton;
        [SerializeField] private GameObject sparkleVfx;
        [SerializeField] private GameObject magicDustVfx;
        [SerializeField] private Sprite gemSprite;

        private Action _onClaim;
        private int _gemAmount;
        private Reward _reward;
        private bool _hasReward;
        private string _customName;
        private string _customAmountText;

        protected override void Awake()
        {
            base.Awake();
            if (claimButton != null)
            {
                claimButton.onClick.AddListener(OnClaimClicked);
            }
            AutoWireIfMissing();
        }

        private void OnEnable()
        {
            Localization.LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
            RefreshTexts();
        }

        private void OnDisable()
        {
            Localization.LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void HandleLanguageChanged(string code)
        {
            RefreshTexts();
        }

        private void AutoWireIfMissing()
        {
            if (titleText == null)
            {
                var t = transform.Find("name") ?? transform.Find("Name") ?? transform.Find("Text (TMP)") ?? transform.Find("Title");
                if (t != null) titleText = t.GetComponent<TMP_Text>();
            }
            if (countText == null)
            {
                var t = transform.Find("count") ?? transform.Find("Count");
                if (t != null) countText = t.GetComponent<TMP_Text>();
            }
            if (rewardIcon == null)
            {
                var t = transform.Find("icon") ?? transform.Find("Icon");
                if (t != null) rewardIcon = t.GetComponent<Image>();
            }
            if (claimButton == null)
            {
                var t = transform.Find("Claim") ?? transform.Find("ClaimButton");
                if (t != null)
                {
                    claimButton = t.GetComponent<Button>();
                    claimButton.onClick.RemoveListener(OnClaimClicked);
                    claimButton.onClick.AddListener(OnClaimClicked);
                }
            }
            if (sparkleVfx == null)
            {
                var t = transform.Find("ItemSparkleYellow");
                if (t != null) sparkleVfx = t.gameObject;
            }
            if (magicDustVfx == null)
            {
                var t = transform.Find("MagicDust");
                if (t != null) magicDustVfx = t.gameObject;
            }
            if (gemSprite == null)
            {
                gemSprite = Resources.Load<Sprite>("coins") ?? Resources.Load<Sprite>("coins1");
            }
        }

        public void Setup(Reward reward, string title = null, Action onClaim = null)
        {
            _onClaim = onClaim;
            _reward = reward;
            _hasReward = true;
            _customName = title;
            _gemAmount = reward.type == RewardType.Gems ? reward.amount : 0;
            AutoWireIfMissing();
            RefreshTexts();

            Sprite icon = gemSprite;
            Material mat = null;
            if (reward.type == RewardType.RareRainbowFish)
            {
                icon = GameServices.Config?.luckySpin?.rareFishIcon
                    ?? GameServices.Config?.boosters?.Get(BoosterId.RainbowFish)?.icon;
                mat = GameServices.Config?.luckySpin?.rareFishMaterial;
            }
            else if (reward.type == RewardType.InfiniteHearts)
            {
                icon = GameServices.Config?.luckySpin?.heartIcon;
            }
            else if (reward.IsBooster)
            {
                var boosters = GameServices.Config != null ? GameServices.Config.boosters : null;
                if (boosters != null)
                {
                    var def = boosters.Get(reward.Booster);
                    if (def != null && def.icon != null) icon = def.icon;
                }
            }

            if (rewardIcon != null)
            {
                rewardIcon.sprite = icon;
                rewardIcon.material = mat;
                rewardIcon.enabled = icon != null;
                rewardIcon.preserveAspect = true;
            }
        }

        public void Setup(Sprite icon, string amountText, string title = null, Action onClaim = null, int gemAmount = 0)
        {
            _onClaim = onClaim;
            _gemAmount = gemAmount;
            _hasReward = false;
            _customName = title;
            _customAmountText = amountText;
            AutoWireIfMissing();
            RefreshTexts();

            if (rewardIcon != null)
            {
                rewardIcon.sprite = icon;
                rewardIcon.material = null;
                rewardIcon.enabled = icon != null;
                rewardIcon.preserveAspect = true;
            }
        }

        public void RefreshTexts()
        {
            var manager = Localization.LocalizationManager.Instance;

            var headerTitle = transform.Find("Panel/Header/Title")?.GetComponent<TMP_Text>();
            if (headerTitle != null && manager != null)
            {
                headerTitle.text = manager.GetWithFallback("ui.reward.header_title", "REWARD!");
                manager.ApplyFontAndMaterial(headerTitle);
            }

            if (titleText != null)
            {
                titleText.text = GetItemRewardName();
                manager?.ApplyFontAndMaterial(titleText);
            }

            if (countText != null)
            {
                bool hideCount = _hasReward && _reward.type == RewardType.RareRainbowFish;
                countText.gameObject.SetActive(!hideCount);
                if (!hideCount)
                {
                    if (_hasReward)
                    {
                        countText.text = _reward.type == RewardType.InfiniteHearts
                            ? (manager != null ? manager.GetWithFallback("ui.spin.minutes_short", "{0}m", _reward.amount) : $"{_reward.amount}m")
                            : (_reward.type == RewardType.Gems ? $"+{_reward.amount}" : $"x{_reward.amount}");
                    }
                    else if (!string.IsNullOrEmpty(_customAmountText))
                    {
                        countText.text = _customAmountText;
                    }
                    manager?.ApplyFontAndMaterial(countText);
                }
            }

            if (claimButton != null)
            {
                var lbl = claimButton.GetComponentInChildren<TMP_Text>();
                if (lbl != null)
                {
                    lbl.text = manager != null ? manager.Get("ui.common.claim_upper", "CLAIM") : "CLAIM";
                    manager?.ApplyFontAndMaterial(lbl);
                }
            }
        }

        private string GetItemRewardName()
        {
            var manager = Localization.LocalizationManager.Instance;
            if (_hasReward)
            {
                if (_reward.type == RewardType.RareRainbowFish)
                    return manager?.GetWithFallback("ui.spin.rare_fish", "Rare Rainbow Fish") ?? "Rare Rainbow Fish";
                if (_reward.type == RewardType.InfiniteHearts)
                    return manager?.GetWithFallback("ui.spin.infinite_hearts", "Infinite Hearts") ?? "Infinite Hearts";
                if (_reward.IsBooster)
                {
                    var boosters = GameServices.Config != null ? GameServices.Config.boosters : null;
                    if (boosters != null)
                    {
                        var def = boosters.Get(_reward.Booster);
                        if (def != null && !string.IsNullOrEmpty(def.displayName))
                        {
                            return manager != null ? manager.Get(def.displayName) : def.displayName;
                        }
                    }
                    string bName = _reward.Booster switch
                    {
                        BoosterId.DragonStorm => "Dragon Storm",
                        BoosterId.RainbowFish => "Rainbow Fish",
                        BoosterId.Vortex => "Vortex",
                        _ => _reward.Booster.ToString()
                    };
                    return manager != null ? manager.Get(bName) : bName;
                }
                else
                {
                    // Gems
                    return manager != null ? manager.Get("Gems") : "Gems";
                }
            }

            if (!string.IsNullOrEmpty(_customName) && !IsGenericPopupTitle(_customName))
            {
                return manager != null ? manager.Get(_customName) : _customName;
            }

            if (_gemAmount > 0)
            {
                return manager != null ? manager.Get("Gems") : "Gems";
            }

            return string.Empty;
        }

        private static bool IsGenericPopupTitle(string s)
        {
            if (string.IsNullOrEmpty(s)) return true;
            return s.Equals("CONGRATULATIONS!", StringComparison.OrdinalIgnoreCase) ||
                   s.Equals("TASK REWARD!", StringComparison.OrdinalIgnoreCase) ||
                   s.Equals("LUCKY SPIN REWARD!", StringComparison.OrdinalIgnoreCase) ||
                   s.Equals("ALL TASKS COMPLETED!", StringComparison.OrdinalIgnoreCase);
        }

        protected override void OnShow()
        {
            base.OnShow();
            RefreshTexts();
            Services.Get<IFeedbackService>()?.Play(FeedbackId.SFX_META_REWARD_POPUP);

            if (sparkleVfx != null)
            {
                sparkleVfx.SetActive(true);
                var ps = sparkleVfx.GetComponent<ParticleSystem>();
                if (ps != null) { ps.Clear(); ps.Play(); }
            }
            if (magicDustVfx != null)
            {
                magicDustVfx.SetActive(true);
                var ps = magicDustVfx.GetComponent<ParticleSystem>();
                if (ps != null) { ps.Clear(); ps.Play(); }
            }
        }

        protected override void AnimateIn()
        {
            base.AnimateIn();
            if (rewardIcon != null)
            {
                var t = rewardIcon.transform;
                t.DOKill();
                t.localScale = Vector3.one * 0.3f;
                t.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetUpdate(true);
            }
            if (countText != null)
            {
                var t = countText.transform;
                t.DOKill();
                t.localScale = Vector3.one * 0.3f;
                t.DOScale(1f, 0.45f).SetEase(Ease.OutBack).SetDelay(0.05f).SetUpdate(true);
            }
            if (claimButton != null)
            {
                var t = claimButton.transform;
                t.DOKill();
                t.localScale = Vector3.one * 0.3f;
                t.DOScale(1f, 0.35f).SetEase(Ease.OutBack).SetDelay(0.12f).SetUpdate(true);
            }
        }

        private void OnClaimClicked()
        {
            var cb = _onClaim;
            _onClaim = null;
            int gems = _gemAmount;
            _gemAmount = 0;
            Vector3 from = rewardIcon != null ? rewardIcon.transform.position : transform.position;

            Services.Get<IFeedbackService>()?.Play(FeedbackId.UI_BTN_TAP);
            Close();
            cb?.Invoke();
            if (gems > 0) CoinFlyFx.Play(from, gems);
        }

        protected override void OnHide()
        {
            var cb = _onClaim;
            _onClaim = null;
            cb?.Invoke();
            if (sparkleVfx != null) sparkleVfx.SetActive(false);
            if (magicDustVfx != null) magicDustVfx.SetActive(false);
            base.OnHide();
        }
    }
}

