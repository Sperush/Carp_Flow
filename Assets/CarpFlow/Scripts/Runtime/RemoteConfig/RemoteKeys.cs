using CarpFlow.Core;

namespace CarpFlow.RemoteConfig
{
    /// <summary>
    /// Registry of every remotely tunable value: Firebase key + code/ScriptableObject fallback + Inspector tooltip.
    /// Add a key: one line here, then read <c>RemoteKeys.X.Value</c>. It appears in the RemoteConfig asset Inspector automatically.
    /// Remove a key: delete the line; the compiler shows every usage.
    /// Firebase console keys must match the strings below exactly.
    /// </summary>
    public static class RemoteKeys
    {
        private static GameConfig Cfg
        {
            get
            {
                var cfg = GameServices.Config;
#if UNITY_EDITOR
                // Outside Play Mode the services are not initialized: read the asset so the Inspector shows real defaults.
                if (cfg == null) cfg = UnityEditor.AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/CarpFlow/Data/GameConfig.asset");
#endif
                return cfg;
            }
        }

        // ---------------------------------------------------------------- Ads
        public static readonly RemoteInt InterstitialEveryLevels = new("inter_every_levels",
            () => Cfg != null ? Cfg.economy.interstitialEveryLevels : 2,
            "Hiện interstitial sau mỗi N level thắng (0 = tắt).");

        public static readonly RemoteInt InterstitialFromLevel = new("inter_from_level",
            () => Cfg != null ? Cfg.economy.interstitialFromLevel : 5,
            "Bắt đầu hiện interstitial từ level này.");

        public static readonly RemoteFloat InterstitialCooldownSeconds = new("inter_cooldown_sec",
            () => 45f,
            "Thời gian hồi tối thiểu (giây) giữa 2 lần hiện interstitial.");

        public static readonly RemoteBool BannerEnabled = new("banner_enabled",
            () => true,
            "Bật/tắt banner ad trong gameplay.");

        // ---------------------------------------------------------------- Level rewards
        public static readonly RemoteInt RewardNormal = new("reward_normal",
            () => Cfg != null ? Cfg.economy.rewardNormal : 8, "Gem thưởng level Normal (khi level không có rewardGems riêng).");

        public static readonly RemoteInt RewardHard = new("reward_hard",
            () => Cfg != null ? Cfg.economy.rewardHard : 14, "Gem thưởng level Hard.");

        public static readonly RemoteInt RewardSuperHard = new("reward_super_hard",
            () => Cfg != null ? Cfg.economy.rewardSuperHard : 25, "Gem thưởng level Super Hard.");

        public static readonly RemoteInt RewardBonus = new("reward_bonus",
            () => Cfg != null ? Cfg.economy.rewardBonus : 15, "Gem thưởng level Bonus.");

        public static readonly RemoteFloat RewardMultiplier = new("reward_multiplier",
            () => 1f, "Hệ số nhân mọi phần thưởng level (kể cả rewardGems riêng). 1 = giữ nguyên.");

        // ---------------------------------------------------------------- Continue / revive
        public static readonly RemoteInt PlayOnExtraCapacity = new("play_on_extra_capacity",
            () => Cfg != null ? Cfg.economy.playOnExtraCapacity : 3, "Số ô hồ được cộng thêm khi Play On (xem quảng cáo).");

        // ---------------------------------------------------------------- Misc
        public static readonly RemoteInt RateUsAfterLevel = new("rate_us_after_level",
            () => Cfg != null ? Cfg.economy.rateUsAfterLevel : 6, "Hiện popup đánh giá sau khi thắng level này.");

        // ---------------------------------------------------------------- Level curve (A/B)
        public static readonly RemoteString LevelCurve = new("level_curve",
            () => Meta.LevelCurveService.DefaultId,
            "Id level curve (\"default\" hoặc id trong GameConfig > Level Curves). Id sai → default.",
            CurveIds);

        public static readonly RemoteBool LevelCurveSticky = new("level_curve_sticky",
            () => true, "true: giữ curve đã gán lần đầu cho người chơi. false: luôn theo giá trị server.");

        // ---------------------------------------------------------------- Analytics
        public static readonly RemoteBool ActionLogEnabled = new("action_log_enabled",
            () => true, "Gửi event action_log (toàn bộ thao tác của mỗi lượt chơi) để phân tích / mô phỏng lại.");

        public static readonly RemoteBool TutorialEnabled = new("tutorial_enabled",
            () => Cfg == null || Cfg.tutorials == null || Cfg.tutorials.enabled, "Bật / tắt toàn bộ tutorial.");

        // ---------------------------------------------------------------- Weekly Challenge
        public static readonly RemoteInt ChallengeSeed = new("challenge_seed",
            () => 0,
            "Seed chung cho Weekly Challenge từ server (>0: toàn bộ client gen chung 1 bộ level theo seed này; 0: tự động theo số tuần/season).");

        public static readonly RemoteString ChallengeStageSeeds = new("challenge_stage_seeds",
            () => "",
            "Danh sách seed riêng từng màn Challenge cách nhau bởi dấu phẩy (vd: 101,202,303,404,505; 0 hoặc trống = dùng challenge_seed/season).");

        public static readonly RemoteInt ChallengeSpotlight = new("challenge_spotlight",
            () => -1,
            "Ép mechanic spotlight của tuần (-1: tự động theo seed/season, 0: Mist & Cavern, 1: Lock & Sluice, 2: Spirit School).");

        // ---------------------------------------------------------------- LiveOps Level Codes (CF1)
        public static readonly RemoteString LevelCodeOverrides = new("level_code_overrides",
            () => "",
            "Ghi đè level tuyến chính bằng mã CF1 (vd: 10:CF1...,60:CF1... hoặc JSON {\"10\":\"CF1...\"}). Trống = dùng asset gốc.");

        public static readonly RemoteString ChallengeLevelCodes = new("challenge_level_codes",
            () => "",
            "Danh sách mã CF1 cho từng chặng Weekly Challenge (cách nhau bởi dấu phẩy/xuống dòng; trống = dùng seed).");

        private static string[] CurveIds()
        {
            var ids = new System.Collections.Generic.List<string> { Meta.LevelCurveService.DefaultId };
            var cfg = Cfg;
            if (cfg != null && cfg.levelCurves != null)
                foreach (var c in cfg.levelCurves)
                    if (c != null && !string.IsNullOrEmpty(c.id) && !ids.Contains(c.id)) ids.Add(c.id);
            return ids.ToArray();
        }

        public static int RewardFor(LevelDifficulty d) => d switch
        {
            LevelDifficulty.Hard => RewardHard.Value,
            LevelDifficulty.SuperHard => RewardSuperHard.Value,
            LevelDifficulty.Bonus => RewardBonus.Value,
            _ => RewardNormal.Value,
        };

        /// <summary>Forces static initialization so every key is registered in <see cref="Remote.All"/>.</summary>
        public static void EnsureRegistered() => System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(RemoteKeys).TypeHandle);
    }
}
