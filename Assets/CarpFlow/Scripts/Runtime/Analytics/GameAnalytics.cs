using CarpFlow.Core;
using CarpFlow.Meta;
using UnityEngine;

namespace CarpFlow.Analytics
{
    /// <summary>
    /// Turns meta / economy / UI game events (EventBus) into analytics calls.
    /// Level attempts (level_track + action log) live in <see cref="LevelSessionTracker"/>.
    /// Gameplay / UI never call analytics directly: they raise events they already need.
    /// To add tracking: subscribe in <see cref="Bind"/> + write one handler. To remove: delete both lines.
    /// </summary>
    public sealed class GameAnalytics
    {
        private const string GemCurrency = "gem";
        private const string HeartCurrency = "heart";

        private readonly ITrackingBackend _backend;
        private readonly AnalyticsConfig _cfg;

        // Batch rapid Koi pond feed ticks into a single koi_feed summary event
        private string _pendingFeedFoodId;
        private int _pendingFeedCount;
        private int _pendingFeedExp;
        private int _pendingFeedFishMax;
        private float _pendingFeedExpiresAt;

        public GameAnalytics(ITrackingBackend backend, AnalyticsConfig cfg = null)
        {
            _backend = backend ?? new ConsoleTrackingBackend();
            _cfg = cfg;
            Bind();
            SyncInitialUserProperties();
        }

        private void SyncInitialUserProperties()
        {
            var save = Services.Get<SaveService>()?.Data;
            if (save == null) return;
            _backend.SetUserProperty("level", save.level.ToString());
            _backend.SetUserProperty("no_ads", save.noAds ? "1" : "0");
            bool passActive = save.passActive && save.passExpiresUtcTicks > System.DateTime.UtcNow.Ticks;
            _backend.SetUserProperty("dragon_pass", passActive ? "1" : "0");
            if (!string.IsNullOrEmpty(save.languageCode))
                _backend.SetUserProperty("language", save.languageCode);
            if (!string.IsNullOrEmpty(save.equippedThemeOverrideId))
                _backend.SetUserProperty("active_theme", save.equippedThemeOverrideId);
        }

        private void Bind()
        {
            // Economy
            EventBus<GemsChangedEvent>.Subscribe(e => _backend.Currency(GemCurrency, e.delta, Placements.OrUnknown(e.placement)));
            EventBus<HeartsChangedEvent>.Subscribe(e =>
            {
                if (e.track && e.delta != 0)
                    _backend.Currency(HeartCurrency, e.delta, Placements.OrUnknown(e.placement));
            });
            EventBus<BoosterCountChangedEvent>.Subscribe(e => _backend.Booster(BoosterName(e.id), e.delta, Placements.OrUnknown(e.placement)));
            EventBus<IapPurchaseEvent>.Subscribe(e => _backend.Custom("iap_purchase",
                ("product_id", e.productId), ("success", e.success), ("message", e.message)));

            // Ads & Rewards
            EventBus<RewardedAdWatchedEvent>.Subscribe(e => _backend.Custom("ad_reward",
                ("placement", Placements.OrUnknown(e.placement)), ("via_pass_skip", e.viaPassSkip)));
            EventBus<AdInterstitialEvent>.Subscribe(e => _backend.Custom("ad_interstitial",
                ("placement", Placements.OrUnknown(e.placement)), ("shown", e.shown), ("reason", Placements.OrUnknown(e.reason))));
            EventBus<AdNotReadyEvent>.Subscribe(e => _backend.Custom("ad_not_ready",
                ("format", string.IsNullOrEmpty(e.format) ? Placements.Unknown : e.format), ("placement", Placements.OrUnknown(e.placement))));
            EventBus<ChestOpenedEvent>.Subscribe(e => _backend.Custom("chest_open",
                ("chest", e.chest), ("method", e.viaAd ? "ads" : "gem"), ("reward", RewardName(e.reward)), ("amount", e.reward.amount)));
            EventBus<LuckySpinUsedEvent>.Subscribe(e => _backend.Custom("lucky_spin",
                ("method", e.viaAd ? "ads" : e.viaGems ? "gem" : "free"), ("segment", e.segment)));
            EventBus<DailyTaskClaimedEvent>.Subscribe(e => _backend.Custom("daily_task_claim",
                ("task", e.task), ("bonus", e.bonus), ("reward", RewardName(e.reward)), ("amount", e.reward.amount)));
            EventBus<DailyGiftClaimedEvent>.Subscribe(e => _backend.Custom("daily_gift_claim",
                ("reward", RewardName(e.reward)), ("amount", e.reward.amount)));
            EventBus<DragonPassClaimedEvent>.Subscribe(e =>
            {
                _backend.SetUserProperty("dragon_pass", "1");
                _backend.Custom("dragon_pass_claim",
                    ("day", e.day), ("reward", RewardName(e.reward)), ("amount", e.reward.amount));
            });

            // Challenge & Leaderboard
            EventBus<ChallengeChestClaimedEvent>.Subscribe(e => _backend.Custom("challenge_chest_claim",
                ("season_id", e.seasonId), ("gems", e.gems)));
            EventBus<LeagueRewardClaimedEvent>.Subscribe(e => _backend.Custom("league_reward_claim",
                ("board", e.board ?? "weekly"), ("season_id", e.seasonId), ("rank", e.rank), ("gems", e.gems)));

            // Collection, Koi Food & Cosmetics
            EventBus<FishCollectionActionEvent>.Subscribe(e => _backend.Custom("fish_collection",
                ("action", e.action), ("fish_id", e.fishId)));
            EventBus<KoiFoodAcquiredEvent>.Subscribe(e => _backend.Custom("koi_food_acquire",
                ("food_id", e.foodId ?? ""), ("amount", e.amount), ("method", e.method ?? "gem")));
            EventBus<KoiFedEvent>.Subscribe(OnKoiFed);
            EventBus<KoiUpgradedEvent>.Subscribe(e =>
            {
                FlushPendingKoiFeed();
                int pct = Services.Get<KoiFeedService>()?.GetFishGemBonusPercent(e.fishId) ?? 0;
                _backend.Custom("koi_upgrade",
                    ("fish_id", e.fishId), ("new_level", e.newLevel), ("gem_bonus_pct", pct));
            });
            EventBus<ChapterOfferTrackedEvent>.Subscribe(e => _backend.Custom("chapter_offer",
                ("action", e.action ?? "trigger"), ("chapter", e.chapter), ("tier", e.tier ?? ""), ("theme_id", e.themeId ?? "")));
            EventBus<CosmeticTrackedEvent>.Subscribe(e => _backend.Custom("cosmetic_action",
                ("type", e.type ?? "theme"), ("action", e.action ?? "equip"), ("item_id", e.itemId ?? "")));

            // Progression, Tutorial & Rating
            EventBus<TutorialCompletedEvent>.Subscribe(e => _backend.Custom("tutorial_complete",
                ("tutorial_id", e.id), ("skipped", e.skipped), ("level", CurrentSavedLevel)));
            EventBus<FeatureUnlockedEvent>.Subscribe(e => _backend.Custom("feature_unlock",
                ("feature", e.feature ?? ""), ("level", e.level)));
            EventBus<RateUsSubmittedEvent>.Subscribe(e => _backend.Custom("rate_us",
                ("stars", e.stars), ("redirected_store", e.redirectedStore)));

            // UI (clicks inside a level are also inside the action log; GatedTrackingBackend dedups & skips in-level UI clicks)
            EventBus<UiButtonClickedEvent>.Subscribe(e => _backend.UiClick(e.button, e.screen));
            EventBus<ScreenShownEvent>.Subscribe(e =>
            {
                FlushPendingKoiFeed();
                _backend.Custom("screen_view", ("screen_name", e.screen));
            });

            // Batch flush hooks for Koi Feed
            EventBus<HomeFeedModeChangedEvent>.Subscribe(e => { if (!e.feedMode) FlushPendingKoiFeed(); });
            EventBus<AppPausedEvent>.Subscribe(e => { if (e.paused) FlushPendingKoiFeed(); });
            EventBus<LevelStartedEvent>.Subscribe(_ => FlushPendingKoiFeed());

            // User properties
            EventBus<NoAdsChangedEvent>.Subscribe(e => _backend.SetUserProperty("no_ads", e.noAds ? "1" : "0"));
            EventBus<LanguageChangedEvent>.Subscribe(e => _backend.SetUserProperty("language", e.languageCode));
            EventBus<ThemeChangedEvent>.Subscribe(e => _backend.SetUserProperty("active_theme", e.themeId ?? "default"));

            // Level curve (A/B): user property segments every event; the custom event marks assignment / switch.
            EventBus<LevelCurveChangedEvent>.Subscribe(OnLevelCurveChanged);
        }

        private void OnKoiFed(KoiFedEvent e)
        {
            string food = string.IsNullOrEmpty(e.foodId) ? "pellets" : e.foodId;
            float window = _cfg != null ? Mathf.Max(0.5f, _cfg.koiFeedBatchWindowSeconds) : 8f;
            float now = Time.realtimeSinceStartup;

            if (_pendingFeedCount > 0 && (!string.Equals(_pendingFeedFoodId, food, System.StringComparison.Ordinal) || now >= _pendingFeedExpiresAt))
            {
                FlushPendingKoiFeed();
            }

            if (_pendingFeedCount == 0)
            {
                _pendingFeedFoodId = food;
                _pendingFeedExpiresAt = now + window;
            }

            _pendingFeedCount++;
            _pendingFeedExp += e.expTotal;
            if (e.fishCount > _pendingFeedFishMax) _pendingFeedFishMax = e.fishCount;
        }

        /// <summary>Flushes any accumulated Koi pond feeding events into a single summary request.</summary>
        public void FlushPendingKoiFeed()
        {
            if (_pendingFeedCount <= 0) return;
            _backend.Custom("koi_feed",
                ("food_id", _pendingFeedFoodId ?? "pellets"),
                ("feeds", _pendingFeedCount),
                ("exp_total", _pendingFeedExp),
                ("fish_count", _pendingFeedFishMax));
            _pendingFeedFoodId = null;
            _pendingFeedCount = 0;
            _pendingFeedExp = 0;
            _pendingFeedFishMax = 0;
            _pendingFeedExpiresAt = 0f;
        }

        private void OnLevelCurveChanged(LevelCurveChangedEvent e)
        {
            _backend.SetUserProperty("level_curve", e.to);
            _backend.Custom(e.from == null ? "level_curve_assigned" : "level_curve_changed",
                ("curve", e.to), ("from", e.from ?? ""), ("level", CurrentSavedLevel));
        }

        // ------------------------------------------------------------------ helpers
        private static int CurrentSavedLevel => Services.Get<SaveService>()?.Data?.level ?? 0;

        private static string BoosterName(BoosterId id) => id.ToString().ToLowerInvariant();

        private static string RewardName(Reward r) =>
            r.type == RewardType.Gems ? GemCurrency
            : r.IsBooster ? BoosterName(r.Booster)
            : r.type == RewardType.InfiniteHearts ? "infinite_hearts"
            : "rare_rainbow_fish";
    }
}
