using CarpFlow;
using CarpFlow.Core;
using CarpFlow.RemoteConfig;

namespace CarpFlow.Meta
{
    /// <summary>Level progression, rewards, booster unlocks and interstitial pacing.</summary>
    public class ProgressService
    {
        private readonly SaveService _save;
        private readonly GameConfig _cfg;
        private readonly EconomyService _eco;
        private readonly LevelCurveService _curves;
        private readonly System.Collections.Generic.Dictionary<(int season, int stage, int seedOverride, int stageSeedOverride, int spotlightOverride), LevelDefinition> _challengeDefCache = new();
        private PlayerData D => _save.Data;

        public ProgressService(SaveService save, GameConfig cfg, EconomyService eco, LevelCurveService curves)
        {
            _save = save;
            _cfg = cfg;
            _eco = eco;
            _curves = curves;
        }

        public int CurrentLevel => D.level;
        public LevelDefinition CurrentDefinition => _curves != null ? _curves.Get(D.level) : _cfg.levels.Get(D.level);

        public int RewardFor(LevelDefinition def)
        {
            int baseReward = def.rewardGems > 0 ? def.rewardGems : RemoteKeys.RewardFor(def.difficulty);
            float collectionMult = Services.Get<FishCollectionService>()?.GetGemBonusMultiplier() ?? 1f;
            float streakMult = Services.Get<DailyTaskService>()?.GetWinStreakGemMultiplier() ?? 1f;
            float raw = baseReward * RemoteKeys.RewardMultiplier.Value * collectionMult * streakMult;
            return (collectionMult > 1f || streakMult > 1f)
                ? UnityEngine.Mathf.Max(0, UnityEngine.Mathf.CeilToInt(raw - 0.0001f))
                : UnityEngine.Mathf.Max(0, UnityEngine.Mathf.RoundToInt(raw));
        }

        public void CompleteLevel(int gems) => CompleteLevel(D.level, 3, gems);

        /// <summary>Completes <paramref name="levelNumber"/>, records the highest star rating (1..3), advances progression when needed, and grants gems.</summary>
        public void CompleteLevel(int levelNumber, int stars, int gems)
        {
            _save.VerifyIntegrity();
            RecordBestStarsInternal(levelNumber, stars);
            if (levelNumber >= D.level)
                D.level++;
            D.levelsWon++;
            D.levelsPlayedSinceInterstitial++;
            // Commit D.level before AddGems so AddGems' VerifyIntegrity check sees the authorized level increment.
            _save.CommitAuthorizedMutation();
            if (gems > 0) _eco.AddGems(gems, Placements.ChallengeWin);
            if (UnityEngine.Application.isPlaying)
            {
                int levelScore = UnityEngine.Mathf.Max(0, stars * 100 + gems * 10);
                _ = Services.Get<FirestoreCloudService>()?.SyncLevelCompletionSafeAsync(levelNumber, stars, levelScore);
            }
        }

        /// <summary>Returns the highest saved star rating (1..3) for <paramref name="levelNumber"/>, or 0 if not yet cleared.</summary>
        public int GetBestStars(int levelNumber)
        {
            if (levelNumber <= 0) return 0;
            int idx = levelNumber - 1;
            if (D.levelBestStars != null && idx < D.levelBestStars.Length && D.levelBestStars[idx] > 0)
                return UnityEngine.Mathf.Clamp(D.levelBestStars[idx], 1, 3);
            return levelNumber < D.level ? 3 : 0;
        }

        /// <summary>Returns the sum of highest earned stars across all cleared levels.</summary>
        public int GetTotalBestStars()
        {
            int maxLv = UnityEngine.Mathf.Max(D.level - 1, D.levelBestStars != null ? D.levelBestStars.Length : 0);
            int total = 0;
            for (int lv = 1; lv <= maxLv; lv++)
                total += GetBestStars(lv);
            return total;
        }

        private void RecordBestStarsInternal(int levelNumber, int stars)
        {
            if (levelNumber <= 0) return;
            int clamped = UnityEngine.Mathf.Clamp(stars, 1, 3);
            int idx = levelNumber - 1;
            if (D.levelBestStars == null || D.levelBestStars.Length <= idx)
                System.Array.Resize(ref D.levelBestStars, idx + 1);
            if (clamped > D.levelBestStars[idx])
                D.levelBestStars[idx] = clamped;
        }

        // ── Weekly Challenge & Leaderboard ─────────────────────────────────────

        private static readonly System.DateTime SeasonEpochUtc = new System.DateTime(2026, 1, 5, 0, 0, 0, System.DateTimeKind.Utc);

        private static bool _hasServerUtc;
        private static System.DateTime _serverUtcAnchor;
        private static float _serverAnchorRealtime;
        private static int _serverLastSettledWeeklySeason;
        private static int _serverLastSettledMonthlySeason;

        public static bool IsServerClockSynced => _hasServerUtc;

        public static void SyncServerUtcTime(System.DateTime serverUtc)
        {
            System.DateTime utc = serverUtc.Kind == System.DateTimeKind.Utc
                ? serverUtc
                : serverUtc.ToUniversalTime();
            _serverUtcAnchor = utc;
            _serverAnchorRealtime = UnityEngine.Time.realtimeSinceStartup;
            _hasServerUtc = true;
        }

        public static void UpdateServerSettledSeasons(int weeklySeason, int monthlySeason)
        {
            if (weeklySeason > _serverLastSettledWeeklySeason)
                _serverLastSettledWeeklySeason = weeklySeason;
            if (monthlySeason > _serverLastSettledMonthlySeason)
                _serverLastSettledMonthlySeason = monthlySeason;
        }

        public static void ResetServerClockForTests()
        {
            _hasServerUtc = false;
            _serverUtcAnchor = default;
            _serverAnchorRealtime = 0f;
            _serverLastSettledWeeklySeason = 0;
            _serverLastSettledMonthlySeason = 0;
        }

        public static System.DateTime GetServerUtcNow()
        {
            if (!_hasServerUtc) return System.DateTime.UtcNow;
            double elapsed = System.Math.Max(0.0, UnityEngine.Time.realtimeSinceStartup - _serverAnchorRealtime);
            return _serverUtcAnchor.AddSeconds(elapsed);
        }

        public static int GetCurrentWeeklySeasonNumber(System.DateTime? utcNow = null)
        {
            System.DateTime now = utcNow ?? GetServerUtcNow();
            int weeks = (int)System.Math.Floor((now - SeasonEpochUtc).TotalDays / 7.0);
            return System.Math.Max(1, weeks + 1);
        }

        public static System.TimeSpan GetCurrentSeasonTimeRemaining(System.DateTime? utcNow = null)
        {
            System.DateTime now = utcNow ?? GetServerUtcNow();
            int s = GetCurrentWeeklySeasonNumber(now);
            System.TimeSpan rem = SeasonEpochUtc.AddDays(s * 7.0) - now;
            return rem > System.TimeSpan.Zero ? rem : System.TimeSpan.Zero;
        }

        public static string FormatSeasonTimeRemaining(System.TimeSpan rem, Localization.LocalizationManager loc = null)
        {
            if (rem <= System.TimeSpan.Zero) rem = System.TimeSpan.FromMinutes(1);
            int d = (int)rem.TotalDays;
            int h = rem.Hours;
            int m = rem.Minutes;
            if (d > 0)
                return loc != null ? loc.GetWithFallback("ui.common.duration_dh_fmt", $"{d}d {h}h", d, h) : $"{d}d {h}h";
            if (h > 0)
                return loc != null ? loc.GetWithFallback("ui.common.duration_hm_fmt", $"{h}h {m}m", h, m) : $"{h}h {m}m";
            int mins = System.Math.Max(1, m);
            return loc != null ? loc.GetWithFallback("ui.common.duration_m_fmt", $"{mins}m", mins) : $"{mins}m";
        }

        public static int GetWeeklyLeagueGemReward(int rank) => rank switch
        {
            1 => 600,
            2 => 350,
            3 => 200,
            <= 5 => 150,
            <= 10 => 100,
            <= 25 => 50,
            <= 50 => 25,
            _ => 15,
        };

        public static int GetCurrentMonthlySeasonId(System.DateTime? utcNow = null)
        {
            System.DateTime now = utcNow ?? GetServerUtcNow();
            return now.Year * 100 + now.Month;
        }

        public static System.TimeSpan GetCurrentMonthlySeasonTimeRemaining(System.DateTime? utcNow = null)
        {
            System.DateTime now = utcNow ?? GetServerUtcNow();
            System.DateTime nextMonthStart = new System.DateTime(now.Year, now.Month, 1, 0, 0, 0, System.DateTimeKind.Utc).AddMonths(1);
            System.TimeSpan rem = nextMonthStart - now;
            return rem > System.TimeSpan.Zero ? rem : System.TimeSpan.Zero;
        }

        public static int GetMonthlyGlobalGemReward(int rank) => rank switch
        {
            1 => 1500,
            2 => 900,
            3 => 550,
            <= 5 => 350,
            <= 10 => 200,
            <= 25 => 100,
            <= 50 => 50,
            _ => 25,
        };

        public static void GetLeagueTierInfo(
            int totalChallengeStars,
            out int tierIndex,
            out string locKey,
            out string fallbackUpper,
            out string fallbackShort,
            out int nextThreshold)
        {
            int s = System.Math.Max(0, totalChallengeStars);
            if (s < 6)
            {
                tierIndex = 0; locKey = "ui.league.tier_bronze"; fallbackUpper = "BRONZE"; fallbackShort = "Bronze"; nextThreshold = 6;
            }
            else if (s < 15)
            {
                tierIndex = 1; locKey = "ui.league.tier_silver"; fallbackUpper = "SILVER"; fallbackShort = "Silver"; nextThreshold = 15;
            }
            else if (s < 30)
            {
                tierIndex = 2; locKey = "ui.league.tier_gold"; fallbackUpper = "GOLD"; fallbackShort = "Gold"; nextThreshold = 30;
            }
            else if (s < 60)
            {
                tierIndex = 3; locKey = "ui.league.tier_diamond"; fallbackUpper = "DIAMOND"; fallbackShort = "Diamond"; nextThreshold = 60;
            }
            else
            {
                tierIndex = 4; locKey = "ui.league.tier_legend"; fallbackUpper = "LEGEND"; fallbackShort = "Legend"; nextThreshold = 0;
            }
        }

        public int ChallengeStageCount =>
            _cfg?.metaProgression != null && _cfg.metaProgression.challengeStageCount > 0
                ? _cfg.metaProgression.challengeStageCount
                : 5;

        public int CurrentChallengeSeason => GetCurrentWeeklySeasonNumber();

        public int CurrentChallengeStage
        {
            get
            {
                EnsureChallengeSeasonCurrent();
                return UnityEngine.Mathf.Max(1, D.challengeStage);
            }
        }

        public int ChallengeClearedCount =>
            UnityEngine.Mathf.Clamp(CurrentChallengeStage - 1, 0, ChallengeStageCount);

        public bool IsChallengeChestClaimed
        {
            get
            {
                EnsureChallengeSeasonCurrent();
                return D.challengeChestClaimed;
            }
        }

        public int WeeklyChallengeStars
        {
            get
            {
                EnsureChallengeSeasonCurrent();
                return SumChallengeBestStarsRaw();
            }
        }

        public int MonthlyChallengeStars
        {
            get
            {
                EnsureChallengeSeasonCurrent();
                return D != null ? D.monthlyChallengeStars : 0;
            }
        }

        public int TotalChallengeStars
        {
            get
            {
                EnsureChallengeSeasonCurrent();
                return UnityEngine.Mathf.Max(D.totalChallengeStars, SumChallengeBestStarsRaw());
            }
        }

        public int ChallengeBonusScore => WeeklyChallengeStars;

        private int SumChallengeBestStarsRaw()
        {
            if (D == null || D.challengeBestStars == null) return 0;
            int n = System.Math.Min(D.challengeBestStars.Length, ChallengeStageCount);
            int sum = 0;
            for (int i = 0; i < n; i++)
            {
                if (D.challengeBestStars[i] > 0)
                    sum += UnityEngine.Mathf.Clamp(D.challengeBestStars[i], 1, 3);
            }
            return sum;
        }

        public bool IsChallengeStageCleared(int stage)
        {
            EnsureChallengeSeasonCurrent();
            int count = ChallengeStageCount;
            if (stage < 1 || stage > count) return false;
            int idx = stage - 1;
            if (D.challengeBestStars != null && idx < D.challengeBestStars.Length && D.challengeBestStars[idx] > 0)
                return true;
            return stage < D.challengeStage;
        }

        public bool IsChallengeSeasonAllCleared => ChallengeClearedCount >= ChallengeStageCount;

        public bool CanPlayChallengeStage(int stage)
        {
            EnsureChallengeSeasonCurrent();
            int count = ChallengeStageCount;
            if (stage < 1 || stage > count) return false;
            return stage == UnityEngine.Mathf.Max(1, D.challengeStage) && !IsChallengeStageCleared(stage);
        }

        public bool EnsureChallengeSeasonCurrent()
        {
            if (D == null) return false;
            int curSeason = GetCurrentWeeklySeasonNumber();
            int curMonth = GetCurrentMonthlySeasonId();

            bool verified = false;
            bool needsCommit = false;
            bool weeklyRolled = false;
            bool monthlyRolled = false;

            if (D.challengeSeasonId <= 0)
            {
                _save.VerifyIntegrity();
                verified = true;
                D.challengeSeasonId = curSeason;
                int existingStars = SumChallengeBestStarsRaw();
                if (D.totalChallengeStars < existingStars) D.totalChallengeStars = existingStars;
                D.challengeBonusScore = existingStars;
                needsCommit = true;
            }
            else if (D.challengeSeasonId < curSeason)
            {
                _save.VerifyIntegrity();
                verified = true;
                int prevSeason = D.challengeSeasonId;
                int prevStars = SumChallengeBestStarsRaw();

                if (prevStars > 0 &&
                    prevSeason > D.lastSettledWeeklyRewardSeason &&
                    _serverLastSettledWeeklySeason < prevSeason)
                {
                    int settledRank = D.lastKnownLeagueRank > 0
                        ? D.lastKnownLeagueRank
                        : System.Math.Max(1, 51 - prevStars * 3);
                    D.pendingLeagueRewardGems = GetWeeklyLeagueGemReward(settledRank);
                    D.pendingLeagueRewardRank = settledRank;
                    D.pendingLeagueRewardSeason = prevSeason;
                }

                int count = ChallengeStageCount;
                D.challengeSeasonId = curSeason;
                D.challengeStage = 1;
                D.challengeBestStars = new int[count];
                D.challengeChestClaimed = false;
                D.challengeBonusScore = 0;
                D.lastKnownLeagueRank = 0;
                weeklyRolled = true;
                needsCommit = true;
            }

            if (D.globalSeasonId <= 0)
            {
                if (!verified) { _save.VerifyIntegrity(); verified = true; }
                D.globalSeasonId = curMonth;
                int existingStars = SumChallengeBestStarsRaw();
                if (D.monthlyChallengeStars < existingStars)
                    D.monthlyChallengeStars = existingStars;
                needsCommit = true;
            }
            else if (D.globalSeasonId < curMonth)
            {
                if (!verified) { _save.VerifyIntegrity(); verified = true; }
                int prevMonth = D.globalSeasonId;
                int prevMonthlyStars = D.monthlyChallengeStars;

                if (prevMonthlyStars > 0 &&
                    prevMonth > D.lastSettledMonthlyRewardSeason &&
                    _serverLastSettledMonthlySeason < prevMonth)
                {
                    int settledRank = D.lastKnownGlobalRank > 0
                        ? D.lastKnownGlobalRank
                        : System.Math.Max(1, 101 - prevMonthlyStars * 2);
                    D.pendingGlobalRewardGems = GetMonthlyGlobalGemReward(settledRank);
                    D.pendingGlobalRewardRank = settledRank;
                    D.pendingGlobalRewardSeason = prevMonth;
                }

                D.globalSeasonId = curMonth;
                D.monthlyChallengeStars = 0;
                D.lastKnownGlobalRank = 0;
                monthlyRolled = true;
                needsCommit = true;
            }

            if (needsCommit) _save.CommitAuthorizedMutation();
            return weeklyRolled || monthlyRolled;
        }

        public bool HasPendingSeasonReward => D != null && D.pendingLeagueRewardGems > 0;
        public bool HasPendingGlobalReward => D != null && D.pendingGlobalRewardGems > 0;

        public bool TryClaimPendingSeasonReward(out int seasonNum, out int rank, out int gems)
        {
            seasonNum = 0;
            rank = 0;
            gems = 0;
            if (D == null || D.pendingLeagueRewardGems <= 0) return false;

            seasonNum = D.pendingLeagueRewardSeason;
            rank = System.Math.Max(1, D.pendingLeagueRewardRank);
            gems = D.pendingLeagueRewardGems;

            bool alreadySettled = seasonNum > 0 && seasonNum <= D.lastSettledWeeklyRewardSeason;
            _save.VerifyIntegrity();
            D.pendingLeagueRewardGems = 0;
            D.pendingLeagueRewardRank = 0;
            D.pendingLeagueRewardSeason = 0;
            if (!alreadySettled && seasonNum > D.lastSettledWeeklyRewardSeason)
                D.lastSettledWeeklyRewardSeason = seasonNum;
            _save.CommitAuthorizedMutation();

            if (alreadySettled)
            {
                seasonNum = 0;
                rank = 0;
                gems = 0;
                return false;
            }

            if (gems > 0) _eco.AddGems(gems, Placements.LeagueSeasonReward);
            EventBus<LeagueRewardClaimedEvent>.Raise(new LeagueRewardClaimedEvent
            {
                board = "weekly", seasonId = seasonNum, rank = rank, gems = gems
            });
            return true;
        }

        public bool TryClaimPendingGlobalReward(out int seasonId, out int rank, out int gems)
        {
            seasonId = 0;
            rank = 0;
            gems = 0;
            if (D == null || D.pendingGlobalRewardGems <= 0) return false;

            seasonId = D.pendingGlobalRewardSeason;
            rank = System.Math.Max(1, D.pendingGlobalRewardRank);
            gems = D.pendingGlobalRewardGems;

            bool alreadySettled = seasonId > 0 && seasonId <= D.lastSettledMonthlyRewardSeason;
            _save.VerifyIntegrity();
            D.pendingGlobalRewardGems = 0;
            D.pendingGlobalRewardRank = 0;
            D.pendingGlobalRewardSeason = 0;
            if (!alreadySettled && seasonId > D.lastSettledMonthlyRewardSeason)
                D.lastSettledMonthlyRewardSeason = seasonId;
            _save.CommitAuthorizedMutation();

            if (alreadySettled)
            {
                seasonId = 0;
                rank = 0;
                gems = 0;
                return false;
            }

            if (gems > 0) _eco.AddGems(gems, Placements.GlobalSeasonReward);
            EventBus<LeagueRewardClaimedEvent>.Raise(new LeagueRewardClaimedEvent
            {
                board = "global", seasonId = seasonId, rank = rank, gems = gems
            });
            return true;
        }

        public bool ApplyServerInboxReward(bool isGlobal, int seasonNumber, int rank, int gems)
        {
            if (D == null || gems <= 0) return false;

            if (!isGlobal)
            {
                if (seasonNumber > 0 && seasonNumber <= D.lastSettledWeeklyRewardSeason)
                    return false;

                _save.VerifyIntegrity();
                if (seasonNumber > D.lastSettledWeeklyRewardSeason)
                    D.lastSettledWeeklyRewardSeason = seasonNumber;
                if (D.pendingLeagueRewardSeason == seasonNumber)
                {
                    D.pendingLeagueRewardGems = 0;
                    D.pendingLeagueRewardRank = 0;
                    D.pendingLeagueRewardSeason = 0;
                }
                _save.CommitAuthorizedMutation();
                _eco.AddGems(gems, Placements.LeagueSeasonReward);
                EventBus<LeagueRewardClaimedEvent>.Raise(new LeagueRewardClaimedEvent
                {
                    board = "weekly", seasonId = seasonNumber, rank = rank, gems = gems
                });
                return true;
            }
            else
            {
                if (seasonNumber > 0 && seasonNumber <= D.lastSettledMonthlyRewardSeason)
                    return false;

                _save.VerifyIntegrity();
                if (seasonNumber > D.lastSettledMonthlyRewardSeason)
                    D.lastSettledMonthlyRewardSeason = seasonNumber;
                if (D.pendingGlobalRewardSeason == seasonNumber)
                {
                    D.pendingGlobalRewardGems = 0;
                    D.pendingGlobalRewardRank = 0;
                    D.pendingGlobalRewardSeason = 0;
                }
                _save.CommitAuthorizedMutation();
                _eco.AddGems(gems, Placements.GlobalSeasonReward);
                EventBus<LeagueRewardClaimedEvent>.Raise(new LeagueRewardClaimedEvent
                {
                    board = "global", seasonId = seasonNumber, rank = rank, gems = gems
                });
                return true;
            }
        }

        public void RecordObservedLeagueRank(int rank)
        {
            if (D == null || rank <= 0 || D.lastKnownLeagueRank == rank) return;
            _save.VerifyIntegrity();
            D.lastKnownLeagueRank = rank;
            _save.CommitAuthorizedMutation();
        }

        public void RecordObservedGlobalRank(int rank)
        {
            if (D == null || rank <= 0 || D.lastKnownGlobalRank == rank) return;
            _save.VerifyIntegrity();
            D.lastKnownGlobalRank = rank;
            _save.CommitAuthorizedMutation();
        }

        public int GetChallengeBestStars(int stage)
        {
            EnsureChallengeSeasonCurrent();
            int count = ChallengeStageCount;
            int clampedStage = UnityEngine.Mathf.Clamp(stage, 1, count);
            int idx = clampedStage - 1;
            if (D.challengeBestStars != null && idx < D.challengeBestStars.Length && D.challengeBestStars[idx] > 0)
                return UnityEngine.Mathf.Clamp(D.challengeBestStars[idx], 1, 3);
            return clampedStage < D.challengeStage ? 3 : 0;
        }

        public static void ResolveChallengeRemoteConfig(
            int stage,
            out int seedOverride,
            out int stageSeedOverride,
            out int spotlightOverride)
        {
            int rawSeed = RemoteKeys.ChallengeSeed.Value;
            seedOverride = rawSeed > 0 ? rawSeed : 0;

            string csv = RemoteKeys.ChallengeStageSeeds.Value;
            stageSeedOverride = ChallengeLevelGenerator.TryParseStageSeed(csv, stage, out int parsedStageSeed)
                ? parsedStageSeed
                : 0;

            int rawSpotlight = RemoteKeys.ChallengeSpotlight.Value;
            spotlightOverride = (rawSpotlight >= 0 && rawSpotlight <= 2) ? rawSpotlight : -1;
        }

        public void ClearChallengeDefinitionCache() => _challengeDefCache.Clear();

        public LevelDefinition GetChallengeDefinition(int stage)
        {
            EnsureChallengeSeasonCurrent();
            int total = ChallengeStageCount;
            int clampedStage = UnityEngine.Mathf.Clamp(stage, 1, total);
            if (RemoteConfig.LevelCodeRemoteResolver.TryGetChallengeOverride(clampedStage, out var remoteDef))
                return remoteDef;

            int season = CurrentChallengeSeason;
            ResolveChallengeRemoteConfig(clampedStage, out int seedOverride, out int stageSeedOverride, out int spotlightOverride);
            var key = (season, clampedStage, seedOverride, stageSeedOverride, spotlightOverride);
            if (_challengeDefCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var generated = ChallengeLevelGenerator.Generate(
                season,
                clampedStage,
                total,
                seedOverride,
                stageSeedOverride,
                spotlightOverride);
            _challengeDefCache[key] = generated;
            return generated;
        }

        public void CompleteChallengeStage(int stage, int stars, int gems)
        {
            EnsureChallengeSeasonCurrent();
            int count = ChallengeStageCount;
            int clampedStage = UnityEngine.Mathf.Clamp(stage, 1, count);
            int idx = clampedStage - 1;

            // Strict 1-clear-only per weekly season: replaying a cleared stage never grants extra stars.
            if (D.challengeBestStars != null && idx < D.challengeBestStars.Length && D.challengeBestStars[idx] > 0)
                return;

            _save.VerifyIntegrity();
            int clampedStars = UnityEngine.Mathf.Clamp(stars, 1, 3);

            if (D.challengeBestStars == null || D.challengeBestStars.Length < count)
                System.Array.Resize(ref D.challengeBestStars, count);
            D.challengeBestStars[idx] = clampedStars;

            if (clampedStage >= D.challengeStage && D.challengeStage <= count)
                D.challengeStage = UnityEngine.Mathf.Min(clampedStage + 1, count + 1);

            D.monthlyChallengeStars += clampedStars;
            D.totalChallengeStars += clampedStars;
            D.challengeBonusScore = SumChallengeBestStarsRaw();
            D.levelsWon++;
            D.levelsPlayedSinceInterstitial++;
            _save.CommitAuthorizedMutation();
            if (gems > 0) _eco.AddGems(gems, Placements.ChallengeWin);
            if (UnityEngine.Application.isPlaying)
            {
                _ = Services.Get<FirestoreCloudService>()?.SyncProfileAndLeaderboardsSafeAsync();
            }
        }

        public bool TryClaimChallengeChest(out int rewardGems)
        {
            rewardGems = 0;
            if (ChallengeClearedCount < ChallengeStageCount || D.challengeChestClaimed)
                return false;

            rewardGems = _cfg?.metaProgression != null ? _cfg.metaProgression.challengeChestRewardGems : 200;
            D.challengeChestClaimed = true;
            _save.CommitAuthorizedMutation();
            if (rewardGems > 0) _eco.AddGems(rewardGems, Placements.ChallengeChest);
            EventBus<ChallengeChestClaimedEvent>.Raise(new ChallengeChestClaimedEvent
            {
                seasonId = CurrentChallengeSeason, gems = rewardGems
            });
            return true;
        }

        public bool IsBoosterUnlocked(BoosterId id)
        {
            var def = _cfg.boosters.Get(id);
            return def == null || D.level >= def.unlockLevel;
        }

        public int GetFeatureUnlockLevel(FeatureId feature)
        {
            if (_cfg != null && _cfg.metaProgression != null)
                return _cfg.metaProgression.GetUnlockLevel(feature);
            return feature switch
            {
                FeatureId.Map => 4,
                FeatureId.DailyTask => 6,
                FeatureId.LuckySpin => 8,
                FeatureId.KoiDex => 12,
                FeatureId.League => 16,
                _ => 1
            };
        }

        public bool IsFeatureUnlocked(FeatureId feature) => D.level >= GetFeatureUnlockLevel(feature);

        /// <summary>
        /// Returns newly unlocked FTUE features since the last check and updates <see cref="PlayerData.lastSeenFeatureUnlockLevel"/>.
        /// Initializes mid-game saves silently on first run so existing players are not spammed.
        /// </summary>
        public System.Collections.Generic.List<FeatureId> ConsumeNewlyUnlockedFeatures()
        {
            int curLv = UnityEngine.Mathf.Max(1, D.level);
            if (D.lastSeenFeatureUnlockLevel <= 0)
            {
                D.lastSeenFeatureUnlockLevel = curLv;
                _save.Save();
                return null;
            }
            if (curLv < D.lastSeenFeatureUnlockLevel)
            {
                D.lastSeenFeatureUnlockLevel = curLv;
                _save.Save();
                return null;
            }
            if (curLv == D.lastSeenFeatureUnlockLevel) return null;

            int prevLv = D.lastSeenFeatureUnlockLevel;
            var unlocked = new System.Collections.Generic.List<FeatureId>();
            FeatureId[] order = { FeatureId.Map, FeatureId.DailyTask, FeatureId.LuckySpin, FeatureId.KoiDex, FeatureId.League };
            for (int i = 0; i < order.Length; i++)
            {
                int req = GetFeatureUnlockLevel(order[i]);
                if (req > prevLv && req <= curLv)
                    unlocked.Add(order[i]);
            }

            D.lastSeenFeatureUnlockLevel = curLv;
            _save.Save();
            for (int i = 0; i < unlocked.Count; i++)
            {
                var f = unlocked[i];
                string fname = f == FeatureId.KoiDex ? "collection" : f.ToString().ToLowerInvariant();
                EventBus<FeatureUnlockedEvent>.Raise(new FeatureUnlockedEvent { feature = fname, level = curLv });
            }
            return unlocked.Count > 0 ? unlocked : null;
        }

        /// <summary>Returns a booster that becomes unlocked at the current level and grants its gift once.</summary>
        public BoosterDefinition ClaimPendingUnlock()
        {
            foreach (var b in _cfg.boosters.boosters)
            {
                if (D.level < b.unlockLevel || D.boosterUnlocked[(int)b.id]) continue;
                D.boosterUnlocked[(int)b.id] = true;
                _eco.AddBooster(b.id, b.unlockGift, Placements.BoosterUnlock);
                return b;
            }
            return null;
        }

        public bool ShouldShowInterstitial()
        {
            int every = RemoteKeys.InterstitialEveryLevels.Value;
            if (D.noAds || every <= 0 || D.level < RemoteKeys.InterstitialFromLevel.Value) return false;
            if (D.levelsPlayedSinceInterstitial < every) return false;
            D.levelsPlayedSinceInterstitial = 0;
            _save.Save();
            return true;
        }

        public bool ShouldAskRating()
        {
            if (D.rated || D.level != RemoteKeys.RateUsAfterLevel.Value + 1) return false;
            return true;
        }

        public void MarkRated()
        {
            D.rated = true;
            _save.Save();
        }
    }
}
