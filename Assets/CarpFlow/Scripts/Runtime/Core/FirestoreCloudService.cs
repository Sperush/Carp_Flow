using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
using UnityEngine;

namespace CarpFlow.Core
{
    public sealed class CloudPlayerProfile
    {
        public string DisplayName;
        public string AvatarId;
        public string FrameId;
        public long Coins;
        public long Gems;
        public int HighestLevel;
        public int TotalStars;
    }

    public sealed class CloudLevelProgress
    {
        public int LevelNumber;
        public int Stars;
        public long BestScore;
        public int? BestTimeSeconds;
        public int Attempts;
    }

    public sealed class CloudLeaderboardEntry
    {
        public string Uid;
        public string DisplayName;
        public string AvatarId;
        public string FrameId;
        public int HighestLevel;
        public long Score;
    }

    public sealed class CloudInboxReward
    {
        public string RewardId;
        public string Kind;
        public string SeasonId;
        public int SeasonNumber;
        public int Rank;
        public int Score;
        public int Gems;
        public bool Claimed;
    }

    /// <summary>
    /// Lazy-initialized Firebase Auth (Anonymous) and Cloud Firestore client service.
    /// Enforces the exact field names, types, bounds, and server timestamps required by firestore.rules.
    /// </summary>
    public sealed class FirestoreCloudService
    {
        private const string PendingCloudResetPrefKey = "carpflow.cloud.pending_reset";

        private readonly object _lock = new object();
        private Task<bool> _firebaseReadyTask;
        private Task<bool> _initTask;
        private bool _resetInFlight;

        public bool IsReady { get; private set; }
        public string CurrentUid { get; private set; }
        public string ShortPlayerId => IsReady && !string.IsNullOrEmpty(CurrentUid)
            ? "#" + CurrentUid.Substring(0, Mathf.Min(6, CurrentUid.Length)).ToUpperInvariant()
            : null;

        public static bool HasPendingCloudReset => PlayerPrefs.GetInt(PendingCloudResetPrefKey, 0) == 1;

        public static void MarkPendingCloudReset()
        {
            PlayerPrefs.SetInt(PendingCloudResetPrefKey, 1);
            PlayerPrefs.Save();
        }

        public event Action CloudStateChanged;

        private FirebaseAuth _auth;
        private FirebaseFirestore _db;

        private SaveService _save;
        private Func<int> _getLevel;
        private Func<int> _getTotalStars;
        private Func<bool, int> _computeScore;
        private bool _bound;
        private bool _suppressProfileSync;

        public static bool? ForceOnlineForTests;

        public static bool IsNetworkAvailable()
        {
            if (ForceOnlineForTests.HasValue) return ForceOnlineForTests.Value;
            if (!Application.isPlaying) return true;
            return Application.internetReachability != NetworkReachability.NotReachable;
        }

        public async Task RetryConnectIfNeededSafeAsync()
        {
            if (!Application.isPlaying || !IsNetworkAvailable()) return;
            if (!IsReady || !Meta.ProgressService.IsServerClockSynced)
            {
                await BootstrapAndSyncSafeAsync();
            }
        }

        public static string FormatAvatarId(int avatarIndex) => $"avatar_{Mathf.Max(0, avatarIndex)}";
        public static string FormatFrameId(int frameIndex) =>
            $"frame_{Mathf.Clamp(frameIndex, 0, Mathf.Max(0, PlayerProfileStore.FrameCount - 1))}";

        public static int ParseAvatarIndex(string avatarId, int fallback = 0)
        {
            if (string.IsNullOrWhiteSpace(avatarId)) return fallback;
            string s = avatarId.Trim();
            if (s.StartsWith("avatar_", StringComparison.OrdinalIgnoreCase))
                s = s.Substring("avatar_".Length);
            if (int.TryParse(s, out int idx))
            {
                int maxIdx = Mathf.Max(0, PlayerProfileStore.AvatarCount - 1);
                return Mathf.Clamp(idx, 0, maxIdx);
            }
            return fallback;
        }

        public static int ParseFrameIndex(string frameId, int fallback = 0)
        {
            if (string.IsNullOrWhiteSpace(frameId)) return fallback;
            string s = frameId.Trim();
            if (s.StartsWith("frame_", StringComparison.OrdinalIgnoreCase))
                s = s.Substring("frame_".Length);
            if (int.TryParse(s, out int idx))
            {
                int maxIdx = Mathf.Max(0, PlayerProfileStore.FrameCount - 1);
                return Mathf.Clamp(idx, 0, maxIdx);
            }
            return fallback;
        }

        public static string GetSeasonId(bool isGlobal, MetaProgressionConfig cfg)
        {
            if (isGlobal)
            {
                int monthId = Meta.ProgressService.GetCurrentMonthlySeasonId();
                return $"global_m{monthId}";
            }
            int season = Meta.ProgressService.GetCurrentWeeklySeasonNumber();
            return $"league_w{season}";
        }

        /// <summary>Binds gameplay state providers, subscribes to local profile edits, and runs initial cloud sync.</summary>
        public void BindGameplayServices(
            SaveService save,
            Func<int> getLevel,
            Func<int> getTotalStars,
            Func<bool, int> computeScore)
        {
            _save = save;
            _getLevel = getLevel;
            _getTotalStars = getTotalStars;
            _computeScore = computeScore;

            if (!Application.isPlaying) return;

            if (!_bound)
            {
                _bound = true;
                EventBus<ProfileChangedEvent>.Subscribe(OnProfileChanged);
            }

            _ = BootstrapAndSyncSafeAsync();
        }

        private void OnProfileChanged(ProfileChangedEvent evt)
        {
            if (_suppressProfileSync || HasPendingCloudReset || !Application.isPlaying) return;
            _ = SyncProfileAndLeaderboardsSafeAsync();
        }

        /// <summary>
        /// Signs out the current anonymous Firebase user and creates a fresh UID so Reset switches to a
        /// brand-new player account while preserving the previous player's profile and leaderboard entries.
        /// </summary>
        public async Task<bool> ResetCloudPlayerDataAndRotateAccountAsync()
        {
            UI.DragonLeagueTabView.ClearCloudCache();

            if (!Application.isPlaying || !IsNetworkAvailable())
            {
                CloudStateChanged?.Invoke();
                return false;
            }

            lock (_lock)
            {
                if (_resetInFlight) return false;
                _resetInFlight = true;
            }

            try
            {
                if (!await EnsureFirebaseReadyAsync())
                {
                    CloudStateChanged?.Invoke();
                    return false;
                }

                _auth ??= FirebaseAuth.DefaultInstance;
                _db ??= FirebaseFirestore.DefaultInstance;

                try
                {
                    _auth?.SignOut();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[FirestoreCloud] SignOut after reset failed: {ex.Message}");
                }

                lock (_lock)
                {
                    IsReady = false;
                    CurrentUid = null;
                    _initTask = null;
                }

                PlayerPrefs.DeleteKey(PendingCloudResetPrefKey);
                PlayerPrefs.Save();

                await EnsureInitializedAsync();
                UI.DragonLeagueTabView.ClearCloudCache();
                CloudStateChanged?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[FirestoreCloud] Cloud reset failed: {ex.Message}");
                CloudStateChanged?.Invoke();
                return false;
            }
            finally
            {
                lock (_lock)
                {
                    _resetInFlight = false;
                }
            }
        }

        private async Task BootstrapAndSyncSafeAsync()
        {
            try
            {
                if (HasPendingCloudReset)
                {
                    bool resetDone = await ResetCloudPlayerDataAndRotateAccountAsync();
                    if (!resetDone) return;
                }

                if (!await EnsureInitializedAsync()) return;

                await FetchServerSeasonClockMetadataAsync();

                var cloudProfile = await LoadPlayerProfileAsync();
                bool canHydrateCloudProfile = cloudProfile != null
                    && !PlayerProfileStore.HasCustomLocalProfile
                    && !HasPendingCloudReset
                    && (_save?.Data?.hasCompletedInitialNameSetup == true);
                if (canHydrateCloudProfile)
                {
                    _suppressProfileSync = true;
                    try
                    {
                        int avatarIdx = ParseAvatarIndex(cloudProfile.AvatarId, PlayerProfileStore.AvatarIndex);
                        int frameIdx = ParseFrameIndex(cloudProfile.FrameId, PlayerProfileStore.FrameIndex);
                        PlayerProfileStore.Save(cloudProfile.DisplayName, avatarIdx, frameIdx);
                    }
                    finally
                    {
                        _suppressProfileSync = false;
                    }
                }

                await SyncProfileAndLeaderboardsCoreAsync();
                CloudStateChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[FirestoreCloud] Startup sync skipped (offline or unavailable): {ex.Message}");
            }
        }

        public async Task SyncProfileAndLeaderboardsSafeAsync()
        {
            if (!Application.isPlaying || _save?.Data == null) return;
            try
            {
                await SyncProfileAndLeaderboardsCoreAsync();
                CloudStateChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[FirestoreCloud] Profile/leaderboard sync failed: {ex.Message}");
            }
        }

        public async Task SyncLevelCompletionSafeAsync(int levelNumber, int stars, int bestScore)
        {
            if (!Application.isPlaying || _save?.Data == null) return;
            try
            {
                if (!await EnsureInitializedAsync()) return;
                await SaveLevelProgressAsync(levelNumber, stars, bestScore, null, 1);
                await SyncProfileAndLeaderboardsCoreAsync();
                CloudStateChanged?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[FirestoreCloud] Level completion sync failed: {ex.Message}");
            }
        }

        private async Task SyncProfileAndLeaderboardsCoreAsync()
        {
            if (_save?.Data == null || HasPendingCloudReset) return;
            if (!await EnsureInitializedAsync()) return;

            string displayName = PlayerProfileStore.PlayerName;
            string avatarId = FormatAvatarId(PlayerProfileStore.AvatarIndex);
            string frameId = FormatFrameId(PlayerProfileStore.FrameIndex);
            long gems = _save.Data.gems;
            int highestLevel = Mathf.Max(1, _getLevel != null ? _getLevel() : _save.Data.level);
            int totalStars = Mathf.Max(0, _getTotalStars != null ? _getTotalStars() : 0);

            await SavePlayerProfileAsync(displayName, avatarId, 0L, gems, highestLevel, totalStars, frameId);

            var metaCfg = GameServices.Config != null ? GameServices.Config.metaProgression : null;
            int leagueScore = _computeScore != null ? _computeScore(false) : 0;
            int globalScore = _computeScore != null ? _computeScore(true) : 0;

            if (leagueScore > 0)
            {
                await SubmitLeaderboardScoreAsync(GetSeasonId(false, metaCfg), displayName, avatarId, highestLevel, leagueScore, frameId);
            }
            if (globalScore > 0)
            {
                await SubmitLeaderboardScoreAsync(GetSeasonId(true, metaCfg), displayName, avatarId, highestLevel, globalScore, frameId);
            }
        }

        /// <summary>Ensures Firebase dependencies are resolved so public Firestore reads can run.</summary>
        public Task<bool> EnsureFirebaseReadyAsync()
        {
            lock (_lock)
            {
                if (_firebaseReadyTask == null)
                    _firebaseReadyTask = CheckDependenciesInternalAsync();
                return _firebaseReadyTask;
            }
        }

        private async Task<bool> CheckDependenciesInternalAsync()
        {
            try
            {
                var status = await FirebaseApp.CheckAndFixDependenciesAsync();
                if (status != DependencyStatus.Available)
                {
                    Debug.LogError($"[FirestoreCloud] Firebase dependencies unavailable: {status}");
                    ResetFirebaseReadyTask();
                    return false;
                }
                _db ??= FirebaseFirestore.DefaultInstance;
                return _db != null;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[FirestoreCloud] Dependency check failed: {ex.Message}");
                ResetFirebaseReadyTask();
                return false;
            }
        }

        private void ResetFirebaseReadyTask()
        {
            lock (_lock)
            {
                _firebaseReadyTask = null;
            }
        }

        /// <summary>Resolves Firebase, signs in anonymously if needed, and prepares authenticated Firestore access.</summary>
        public Task<bool> EnsureInitializedAsync()
        {
            lock (_lock)
            {
                if (IsReady && _auth?.CurrentUser != null && _db != null)
                    return Task.FromResult(true);

                if (_initTask == null)
                    _initTask = InitializeInternalAsync();
                return _initTask;
            }
        }

        private async Task<bool> InitializeInternalAsync()
        {
            try
            {
                if (!await EnsureFirebaseReadyAsync())
                    return false;

                _auth ??= FirebaseAuth.DefaultInstance;
                _db ??= FirebaseFirestore.DefaultInstance;
                if (_auth == null || _db == null)
                    return false;

                if (_auth.CurrentUser == null)
                {
                    var authResult = await _auth.SignInAnonymouslyAsync();
                    CurrentUid = authResult?.User?.UserId;
                }
                else
                {
                    CurrentUid = _auth.CurrentUser.UserId;
                }

                IsReady = !string.IsNullOrEmpty(CurrentUid);
                return IsReady;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[FirestoreCloud] Initialization failed: {ex.Message}");
                IsReady = false;
                CurrentUid = null;
                return false;
            }
            finally
            {
                if (!IsReady)
                {
                    lock (_lock)
                    {
                        _initTask = null;
                    }
                }
            }
        }

        public async Task<bool> SavePlayerProfileAsync(
            string displayName,
            string avatarId,
            long coins,
            long gems,
            int highestLevel,
            int totalStars,
            string frameId = null)
        {
            if (!await EnsureInitializedAsync()) return false;

            string cleanName = SanitizeDisplayName(displayName);
            string cleanAvatar = SanitizeAvatarId(avatarId);
            string cleanFrame = SanitizeFrameId(frameId ?? FormatFrameId(PlayerProfileStore.FrameIndex));
            long clampedCoins = ClampLong(coins, 0L, 100_000_000L);
            long clampedGems = ClampLong(gems, 0L, 100_000_000L);
            long clampedLevel = ClampLong(highestLevel, 1L, 100_000L);
            long clampedStars = ClampLong(totalStars, 0L, 300_000L);

            var docRef = _db.Collection("players").Document(CurrentUid);
            var snapshot = await docRef.GetSnapshotAsync();

            if (!snapshot.Exists)
            {
                var createData = new Dictionary<string, object>
                {
                    { "displayName", cleanName },
                    { "avatarId", cleanAvatar },
                    { "frameId", cleanFrame },
                    { "coins", clampedCoins },
                    { "gems", clampedGems },
                    { "highestLevel", clampedLevel },
                    { "totalStars", clampedStars },
                    { "createdAt", FieldValue.ServerTimestamp },
                    { "updatedAt", FieldValue.ServerTimestamp }
                };
                await docRef.SetAsync(createData);
            }
            else
            {
                var updateData = new Dictionary<string, object>
                {
                    { "displayName", cleanName },
                    { "avatarId", cleanAvatar },
                    { "frameId", cleanFrame },
                    { "coins", clampedCoins },
                    { "gems", clampedGems },
                    { "highestLevel", clampedLevel },
                    { "totalStars", clampedStars },
                    { "updatedAt", FieldValue.ServerTimestamp }
                };
                await docRef.UpdateAsync(updateData);
            }

            if (!Meta.ProgressService.IsServerClockSynced)
            {
                try
                {
                    var fresh = await docRef.GetSnapshotAsync();
                    if (fresh.Exists && fresh.TryGetValue<Timestamp>("updatedAt", out var serverTs))
                    {
                        Meta.ProgressService.SyncServerUtcTime(serverTs.ToDateTime());
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[FirestoreCloud] Server timestamp sync skipped: {ex.Message}");
                }
            }

            return true;
        }

        public async Task<CloudPlayerProfile> LoadPlayerProfileAsync()
        {
            if (!await EnsureInitializedAsync()) return null;

            var snapshot = await _db.Collection("players").Document(CurrentUid).GetSnapshotAsync();
            if (!snapshot.Exists) return null;

            return new CloudPlayerProfile
            {
                DisplayName = GetString(snapshot, "displayName", "Player"),
                AvatarId = GetString(snapshot, "avatarId", "avatar_0"),
                FrameId = GetString(snapshot, "frameId", string.Empty),
                Coins = GetLong(snapshot, "coins", 0L),
                Gems = GetLong(snapshot, "gems", 0L),
                HighestLevel = (int)GetLong(snapshot, "highestLevel", 1L),
                TotalStars = (int)GetLong(snapshot, "totalStars", 0L)
            };
        }

        public async Task<bool> SaveLevelProgressAsync(
            int levelNumber,
            int stars,
            long bestScore,
            int? bestTimeSeconds,
            int attempts)
        {
            if (!await EnsureInitializedAsync()) return false;

            long clampedLevel = ClampLong(levelNumber, 1L, 100_000L);
            long clampedStars = ClampLong(stars, 0L, 3L);
            long clampedScore = ClampLong(bestScore, 0L, 100_000_000L);
            long clampedAttempts = ClampLong(attempts, 1L, 1_000_000L);
            object bestTimeObj = bestTimeSeconds.HasValue
                ? ClampLong(bestTimeSeconds.Value, 0L, 86_400L)
                : null;

            var data = new Dictionary<string, object>
            {
                { "levelNumber", clampedLevel },
                { "stars", clampedStars },
                { "bestScore", clampedScore },
                { "bestTimeSeconds", bestTimeObj },
                { "attempts", clampedAttempts },
                { "updatedAt", FieldValue.ServerTimestamp }
            };

            string levelId = clampedLevel.ToString();
            await _db.Collection("players")
                .Document(CurrentUid)
                .Collection("levelProgress")
                .Document(levelId)
                .SetAsync(data);

            return true;
        }

        public async Task<List<CloudLevelProgress>> LoadAllLevelProgressAsync()
        {
            var results = new List<CloudLevelProgress>();
            if (!await EnsureInitializedAsync()) return results;

            var querySnapshot = await _db.Collection("players")
                .Document(CurrentUid)
                .Collection("levelProgress")
                .GetSnapshotAsync();

            foreach (var doc in querySnapshot.Documents)
            {
                results.Add(new CloudLevelProgress
                {
                    LevelNumber = (int)GetLong(doc, "levelNumber", 1L),
                    Stars = (int)GetLong(doc, "stars", 0L),
                    BestScore = GetLong(doc, "bestScore", 0L),
                    BestTimeSeconds = GetNullableInt(doc, "bestTimeSeconds"),
                    Attempts = (int)GetLong(doc, "attempts", 1L)
                });
            }

            return results;
        }

        public async Task<bool> SubmitLeaderboardScoreAsync(
            string seasonId,
            string displayName,
            string avatarId,
            int highestLevel,
            long score,
            string frameId = null)
        {
            if (string.IsNullOrWhiteSpace(seasonId)) return false;
            string trimmedSeason = seasonId.Trim();
            long maxScore = 1_000_000_000L;
            if (trimmedSeason.StartsWith("league_w", StringComparison.Ordinal))
            {
                if (score <= 0L) return false;
                maxScore = 15L;
            }
            else if (trimmedSeason.StartsWith("global_m", StringComparison.Ordinal))
            {
                if (score <= 0L) return false;
                maxScore = 75L;
            }

            if (!await EnsureInitializedAsync()) return false;

            var data = new Dictionary<string, object>
            {
                { "uid", CurrentUid },
                { "displayName", SanitizeDisplayName(displayName) },
                { "avatarId", SanitizeAvatarId(avatarId) },
                { "frameId", SanitizeFrameId(frameId ?? FormatFrameId(PlayerProfileStore.FrameIndex)) },
                { "highestLevel", ClampLong(highestLevel, 1L, 100_000L) },
                { "score", ClampLong(score, 1L, maxScore) },
                { "updatedAt", FieldValue.ServerTimestamp }
            };

            await _db.Collection("leaderboards")
                .Document(trimmedSeason)
                .Collection("entries")
                .Document(CurrentUid)
                .SetAsync(data);

            return true;
        }

        public async Task<bool> FetchServerSeasonClockMetadataAsync()
        {
            if (!await EnsureFirebaseReadyAsync()) return false;

            try
            {
                var snap = await _db.Collection("system").Document("seasonClock").GetSnapshotAsync();
                if (!snap.Exists) return false;

                if (snap.TryGetValue<Timestamp>("serverTime", out var serverTs))
                    Meta.ProgressService.SyncServerUtcTime(serverTs.ToDateTime());

                int settledWeekly = (int)GetLong(snap, "lastSettledWeeklySeason", 0L);
                int settledMonthly = (int)GetLong(snap, "lastSettledMonthlySeason", 0L);
                Meta.ProgressService.UpdateServerSettledSeasons(settledWeekly, settledMonthly);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[FirestoreCloud] Server season clock read failed: {ex.Message}");
                return false;
            }
        }

        public async Task<List<CloudInboxReward>> FetchUnclaimedInboxRewardsAsync(int limit = 20)
        {
            var results = new List<CloudInboxReward>();
            if (!await EnsureInitializedAsync()) return results;

            int clampedLimit = Mathf.Clamp(limit, 1, 50);
            var snap = await _db.Collection("players")
                .Document(CurrentUid)
                .Collection("inbox")
                .WhereEqualTo("claimed", false)
                .Limit(clampedLimit)
                .GetSnapshotAsync();

            foreach (var doc in snap.Documents)
            {
                results.Add(new CloudInboxReward
                {
                    RewardId = GetString(doc, "rewardId", doc.Id),
                    Kind = GetString(doc, "kind", string.Empty),
                    SeasonId = GetString(doc, "seasonId", doc.Id),
                    SeasonNumber = (int)GetLong(doc, "seasonNumber", 0L),
                    Rank = (int)GetLong(doc, "rank", 1L),
                    Score = (int)GetLong(doc, "score", 0L),
                    Gems = (int)GetLong(doc, "gems", 0L),
                    Claimed = doc.TryGetValue<bool>("claimed", out var c) && c
                });
            }

            return results;
        }

        public async Task<bool> MarkInboxRewardClaimedAsync(string rewardId)
        {
            if (string.IsNullOrWhiteSpace(rewardId)) return false;
            if (!await EnsureInitializedAsync()) return false;

            var patch = new Dictionary<string, object>
            {
                { "claimed", true },
                { "claimedAt", FieldValue.ServerTimestamp }
            };

            await _db.Collection("players")
                .Document(CurrentUid)
                .Collection("inbox")
                .Document(rewardId.Trim())
                .UpdateAsync(patch);

            return true;
        }

        public async Task<List<CloudInboxReward>> ClaimServerInboxRewardsAsync(Meta.ProgressService progress)
        {
            var credited = new List<CloudInboxReward>();
            if (progress == null || !Application.isPlaying) return credited;

            try
            {
                var unclaimed = await FetchUnclaimedInboxRewardsAsync(20);
                for (int i = 0; i < unclaimed.Count; i++)
                {
                    var item = unclaimed[i];
                    if (item == null || item.Claimed || item.Gems <= 0) continue;

                    try
                    {
                        if (!await MarkInboxRewardClaimedAsync(item.RewardId)) continue;
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[FirestoreCloud] Skipping inbox reward {item.RewardId}: {ex.Message}");
                        continue;
                    }

                    bool isGlobal = string.Equals(item.Kind, "global_monthly", StringComparison.OrdinalIgnoreCase);
                    if (progress.ApplyServerInboxReward(isGlobal, item.SeasonNumber, item.Rank, item.Gems))
                    {
                        credited.Add(item);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[FirestoreCloud] Inbox claim skipped: {ex.Message}");
            }

            return credited;
        }

        public async Task<List<CloudLeaderboardEntry>> GetSeasonLeaderboardAsync(string seasonId, int limit = 50)
        {
            if (string.IsNullOrWhiteSpace(seasonId)) return new List<CloudLeaderboardEntry>();
            if (!await EnsureFirebaseReadyAsync()) return new List<CloudLeaderboardEntry>();

            int clampedLimit = Mathf.Clamp(limit, 1, 100);
            var querySnapshot = await _db.Collection("leaderboards")
                .Document(seasonId.Trim())
                .Collection("entries")
                .OrderByDescending("score")
                .OrderBy("updatedAt")
                .Limit(clampedLimit)
                .GetSnapshotAsync();

            return ParseLeaderboardSnapshot(querySnapshot);
        }

        /// <summary>Subscribes to realtime leaderboard updates for <paramref name="seasonId"/> (max 100 entries).</summary>
        public async Task<ListenerRegistration> ListenSeasonLeaderboardAsync(
            string seasonId,
            int limit,
            Action<List<CloudLeaderboardEntry>> onUpdated,
            Action<Exception> onError = null)
        {
            if (string.IsNullOrWhiteSpace(seasonId) || onUpdated == null) return null;
            if (!await EnsureFirebaseReadyAsync()) return null;

            int clampedLimit = Mathf.Clamp(limit, 1, 100);
            Query query = _db.Collection("leaderboards")
                .Document(seasonId.Trim())
                .Collection("entries")
                .OrderByDescending("score")
                .OrderBy("updatedAt")
                .Limit(clampedLimit);

            return query.Listen(snapshot =>
            {
                try
                {
                    if (snapshot == null) return;
                    onUpdated(ParseLeaderboardSnapshot(snapshot));
                }
                catch (Exception ex)
                {
                    onError?.Invoke(ex);
                }
            });
        }

        private static List<CloudLeaderboardEntry> ParseLeaderboardSnapshot(QuerySnapshot querySnapshot)
        {
            var results = new List<CloudLeaderboardEntry>();
            if (querySnapshot == null) return results;

            foreach (var doc in querySnapshot.Documents)
            {
                string rawName = GetString(doc, "displayName", "Player");
                results.Add(new CloudLeaderboardEntry
                {
                    Uid = GetString(doc, "uid", doc.Id),
                    DisplayName = PlayerNameValidator.NormalizeUnicode(rawName),
                    AvatarId = GetString(doc, "avatarId", "avatar_0"),
                    FrameId = GetString(doc, "frameId", string.Empty),
                    HighestLevel = (int)GetLong(doc, "highestLevel", 1L),
                    Score = GetLong(doc, "score", 0L)
                });
            }

            return results;
        }

        /// <summary>Pushes the player's current local SaveService/PlayerProfileStore state to Firestore.</summary>
        public async Task<bool> SyncCurrentLocalStateAsync(
            SaveService save,
            string seasonId = null,
            long? seasonScore = null)
        {
            if (save?.Data == null) return false;

            string displayName = PlayerProfileStore.PlayerName;
            string avatarId = $"avatar_{PlayerProfileStore.AvatarIndex}";
            string frameId = FormatFrameId(PlayerProfileStore.FrameIndex);
            long gems = save.Data.gems;
            int highestLevel = Mathf.Max(1, save.Data.level);

            bool ok = await SavePlayerProfileAsync(
                displayName,
                avatarId,
                0L,
                gems,
                highestLevel,
                0,
                frameId);

            if (ok && !string.IsNullOrWhiteSpace(seasonId) && seasonScore.HasValue)
            {
                ok = await SubmitLeaderboardScoreAsync(
                    seasonId,
                    displayName,
                    avatarId,
                    highestLevel,
                    seasonScore.Value,
                    frameId);
            }

            return ok;
        }

        private static string SanitizeDisplayName(string raw)
        {
            return PlayerNameValidator.SanitizeOrFallback(raw, "Player", 64);
        }

        private static string SanitizeAvatarId(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            string trimmed = raw.Trim();
            return trimmed.Length > 64 ? trimmed.Substring(0, 64) : trimmed;
        }

        private static string SanitizeFrameId(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string trimmed = raw.Trim();
            if (trimmed.StartsWith("frame_", StringComparison.OrdinalIgnoreCase))
            {
                string numPart = trimmed.Substring("frame_".Length);
                if (int.TryParse(numPart, out int idx) && idx >= 0 && idx < PlayerProfileStore.FrameCount)
                    return $"frame_{idx}";
            }
            return string.Empty;
        }

        private static long ClampLong(long value, long min, long max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        private static string GetString(DocumentSnapshot doc, string field, string fallback)
        {
            return doc.TryGetValue<string>(field, out var val) && val != null ? val : fallback;
        }

        private static long GetLong(DocumentSnapshot doc, string field, long fallback)
        {
            return doc.TryGetValue<long>(field, out var val) ? val : fallback;
        }

        private static int? GetNullableInt(DocumentSnapshot doc, string field)
        {
            if (!doc.ContainsField(field)) return null;
            object raw = doc.GetValue<object>(field);
            if (raw == null) return null;
            if (raw is long l) return (int)l;
            if (raw is int i) return i;
            return null;
        }
    }
}
