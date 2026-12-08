using CarpFlow.Core;
using CarpFlow.Gameplay;
using CarpFlow.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CarpFlow.UI
{
    /// <summary>
    /// Failed popup: shows gem and rewarded ad revive options, and Restart.
    /// </summary>
    public class FailedPopup : UIPopup
    {
        [SerializeField] private Button playOnButton;
        [SerializeField] private Button adReviveButton;
        [SerializeField] private TMP_Text gemPriceText;
        [SerializeField] private Button restartButton;

        protected override void Awake()
        {
            base.Awake();
            if (playOnButton != null) playOnButton.onClick.AddListener(OnGemReviveClicked);
            if (adReviveButton != null) adReviveButton.onClick.AddListener(OnPlayOnClicked);
            if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);
        }

        protected override void OnShow()
        {
            base.OnShow();
            int cost = Services.Get<GameController>()?.GemReviveCost ?? 0;
            if (playOnButton != null) playOnButton.gameObject.SetActive(cost > 0);
            if (gemPriceText != null) gemPriceText.text = cost.ToString();
        }

        private void OnGemReviveClicked()
        {
            var ctrl = Services.Get<GameController>();
            if (ctrl == null || ctrl.GemReviveCost <= 0) return;
            if (!ctrl.TryContinueWithGems(RemoteConfig.RemoteKeys.PlayOnExtraCapacity.Value))
            {
                Toast.Show("ui.hud.not_enough_gems");
                var shop = Services.Get<ShopService>();
                if (shop != null && !shop.StarterPackPurchased && Router?.Get<StarterPackPopup>() != null)
                {
                    Router.Show<StarterPackPopup>();
                }
                else if (shop != null && !shop.PassActive && Router?.Get<DragonPassPopup>() != null)
                {
                    Router.Show<DragonPassPopup>();
                }
                return;
            }
            Close();
            Router.Show<GameHUD>();
        }

        private void OnPlayOnClicked()
        {
            var ads = Services.Get<AdService>();
            var ctrl = Services.Get<GameController>();
            if (ctrl == null || ctrl.State != GameState.Lost) return;
            int attempt = ctrl.Attempt;
            int continues = ctrl.ContinuesUsed;
            if (ads != null && ads.IsRewardedReady)
            {
                ads.ShowRewarded(Placements.ReviveAd, () =>
                {
                    if (ctrl.Attempt != attempt || ctrl.ContinuesUsed != continues || ctrl.State != GameState.Lost) return;
                    ctrl.Continue(RemoteConfig.RemoteKeys.PlayOnExtraCapacity.Value);
                    Close();
                    Router.Show<GameHUD>();
                }, () => Toast.Show("Ad not ready, try Restart!"));
            }
            else
            {
                if (ads != null) EventBus<AdNotReadyEvent>.Raise(new AdNotReadyEvent { format = "rewarded", placement = Placements.ReviveAd });
                Toast.Show("Ad not ready, try Restart!");
            }
        }

        private void OnRestartClicked()
        {
            Close();
            var ctrl = Services.Get<GameController>();
            ctrl?.TryDeductHeartForAttempt(Placements.LevelFail);
            Services.Get<DailyTaskService>()?.ResetWinStreak();

            var eco = Services.Get<EconomyService>();
            if (eco != null && !eco.HasPlayableHeart)
            {
                ctrl?.ClearBoard();
                Router.Hide<GameHUD>();
                Router.Show<HomeScreen>();
                CurrencyView.TryShowHeartRefillOrToast(Router, isOutOfHearts: true);
                return;
            }

            ctrl?.Restart();
            Router.Show<GameHUD>();
        }
    }
}
