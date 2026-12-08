using UnityEngine;

namespace CarpFlow
{
    [CreateAssetMenu(menuName = "CarpFlow/Economy Config", fileName = "EconomyConfig")]
    public class EconomyConfig : ScriptableObject
    {
        [Header("Wallet")]
        public int startGems = 80;
        [Min(1)] public int maxHearts = 5;
        [Min(1)] public int heartRegenMinutes = 30;
        [Min(0)] public int heartRefillGemCost = 60;

        [Header("Level rewards")]
        public int rewardNormal = 8;
        public int rewardHard = 14;
        public int rewardSuperHard = 25;
        public int rewardBonus = 15;

        [Header("Star Time Thresholds (seconds)")]
        [Min(1f)] public float normalThreeStarSeconds = 60f;
        [Min(1f)] public float normalTwoStarSeconds = 120f;
        [Min(1f)] public float bonusThreeStarSeconds = 75f;
        [Min(1f)] public float bonusTwoStarSeconds = 150f;
        [Min(1f)] public float hardThreeStarSeconds = 90f;
        [Min(1f)] public float hardTwoStarSeconds = 180f;
        [Min(1f)] public float superHardThreeStarSeconds = 120f;
        [Min(1f)] public float superHardTwoStarSeconds = 240f;

        [Header("Continue")]
        [Tooltip("Extra pond capacity granted by 'Play On'.")]
        public int firstGemReviveCost = 90;
        public int secondGemReviveCost = 160;
        public int playOnExtraCapacity = 3;
        public int maxPlayOnPerLevel = 2;

        [Header("Ads")]
        [Tooltip("Show an interstitial every N completed levels (0 = never). Starts after 'interstitialFromLevel'.")]
        public int interstitialEveryLevels = 2;
        public int interstitialFromLevel = 5;

        [Header("Misc")]
        public int rateUsAfterLevel = 6;
        public string privacyUrl = "https://example.com/privacy";
        public string supportEmail = "support@example.com";
        public string storeUrl = "market://details?id=com.carpflow.koi";

        public int RewardFor(LevelDifficulty d) => d switch
        {
            LevelDifficulty.Hard => rewardHard,
            LevelDifficulty.SuperHard => rewardSuperHard,
            LevelDifficulty.Bonus => rewardBonus,
            _ => rewardNormal,
        };

        /// <summary>Gets the 3-star and 2-star completion time cutoffs (in seconds) for <paramref name="d"/>.</summary>
        public void GetStarTimeThresholds(LevelDifficulty d, out float threeStarSeconds, out float twoStarSeconds)
        {
            GetDefaultStarTimeThresholds(d, out float defThree, out float defTwo);
            switch (d)
            {
                case LevelDifficulty.Bonus:
                    threeStarSeconds = bonusThreeStarSeconds > 0f ? bonusThreeStarSeconds : defThree;
                    twoStarSeconds = bonusTwoStarSeconds > 0f ? bonusTwoStarSeconds : defTwo;
                    break;
                case LevelDifficulty.Hard:
                    threeStarSeconds = hardThreeStarSeconds > 0f ? hardThreeStarSeconds : defThree;
                    twoStarSeconds = hardTwoStarSeconds > 0f ? hardTwoStarSeconds : defTwo;
                    break;
                case LevelDifficulty.SuperHard:
                    threeStarSeconds = superHardThreeStarSeconds > 0f ? superHardThreeStarSeconds : defThree;
                    twoStarSeconds = superHardTwoStarSeconds > 0f ? superHardTwoStarSeconds : defTwo;
                    break;
                default:
                    threeStarSeconds = normalThreeStarSeconds > 0f ? normalThreeStarSeconds : defThree;
                    twoStarSeconds = normalTwoStarSeconds > 0f ? normalTwoStarSeconds : defTwo;
                    break;
            }
            if (twoStarSeconds < threeStarSeconds) twoStarSeconds = threeStarSeconds;
        }

        /// <summary>Evaluates 1..3 stars earned from elapsed level time and difficulty.</summary>
        public int EvaluateStars(LevelDifficulty d, float elapsedSeconds)
        {
            GetStarTimeThresholds(d, out float threeStar, out float twoStar);
            return elapsedSeconds <= threeStar ? 3 : (elapsedSeconds <= twoStar ? 2 : 1);
        }

        /// <summary>Fallback star evaluation using default difficulty cutoffs when no EconomyConfig is loaded.</summary>
        public static int EvaluateStarsDefault(LevelDifficulty d, float elapsedSeconds)
        {
            GetDefaultStarTimeThresholds(d, out float threeStar, out float twoStar);
            return elapsedSeconds <= threeStar ? 3 : (elapsedSeconds <= twoStar ? 2 : 1);
        }

        private static void GetDefaultStarTimeThresholds(LevelDifficulty d, out float threeStarSeconds, out float twoStarSeconds)
        {
            switch (d)
            {
                case LevelDifficulty.Bonus:
                    threeStarSeconds = 75f;
                    twoStarSeconds = 150f;
                    break;
                case LevelDifficulty.Hard:
                    threeStarSeconds = 90f;
                    twoStarSeconds = 180f;
                    break;
                case LevelDifficulty.SuperHard:
                    threeStarSeconds = 120f;
                    twoStarSeconds = 240f;
                    break;
                default:
                    threeStarSeconds = 60f;
                    twoStarSeconds = 120f;
                    break;
            }
        }
    }
}
