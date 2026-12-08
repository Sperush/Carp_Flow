namespace CarpFlow
{
    /// <summary>
    /// Every "where did this happen" value sent with currency / booster / ad tracking.
    /// Keep them here (never inline strings) so dashboards stay consistent; adding a new source = one line.
    /// </summary>
    public static class Placements
    {
        // Gameplay
        public const string Level = "level";
        public const string LevelWin = "level_win";
        public const string ChallengeWin = "challenge_win";
        public const string ChallengeChest = "challenge_chest";
        public const string Revive = "revive";
        public const string ReviveAd = "revive_ad";
        public const string LevelFail = "level_fail";
        public const string LevelFailInter = "level_fail_inter";
        public const string LevelQuit = "level_quit";
        public const string HudBoosterAd = "hud_booster_ad";
        public const string HudBoosterGem = "hud_booster_gem";

        // Meta
        public const string Shop = "shop";
        public const string ShopBooster = "shop_booster";
        public const string ShopChest = "shop_chest";
        public const string FreeChestAd = "free_chest_ad";
        public const string DailyGift = "daily_gift";
        public const string DragonPass = "dragon_pass";
        public const string StarterPack = "starter_pack";
        public const string Iap = "iap";
        public const string DailyTask = "daily_task";
        public const string DailyTaskBonus = "daily_task_bonus";
        public const string LuckySpin = "lucky_spin";
        public const string LuckySpinBonus = "lucky_spin_bonus";
        public const string LeagueSeasonReward = "league_season_reward";
        public const string GlobalSeasonReward = "global_season_reward";
        public const string HeartRefillGems = "heart_refill_gems";
        public const string FishClaim = "fish_claim";
        public const string FishGraft = "fish_graft";
        public const string ShopFood = "shop_food";
        public const string DailyFreeFood = "daily_free_food";
        public const string ShopTheme = "shop_theme";
        public const string ShopSoundPack = "shop_sound_pack";
        public const string SoundDailyTrial = "sound_daily_trial";
        public const string ChapterOfferBasic = "chapter_offer_basic";
        public const string ChapterOfferBundle = "chapter_offer_bundle";
        public const string AvatarUnlock = "avatar_unlock";
        public const string FrameUnlock = "frame_unlock";
        public const string BoosterUnlock = "booster_unlock";
        public const string Tutorial = "tutorial";

        public const string Unknown = "unknown";

        public static string OrUnknown(string placement) => string.IsNullOrEmpty(placement) ? Unknown : placement;
    }
}

