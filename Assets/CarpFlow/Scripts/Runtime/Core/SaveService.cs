using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using CarpFlow.Internal;
using UnityEngine;

namespace CarpFlow.Core
{
    public class SaveService
    {
        private const uint SaveBuildSalt = 0x53415632u;
        private static readonly byte[] SaveDomainTag = { 0x63, 0x66, 0x5F, 0x73, 0x61, 0x76, 0x5F, 0x76, 0x32 };

        // Obfuscated PlayerPrefs store key ("cf.lut.cache.02") and legacy key ("carpflow.save.v1")
        private static readonly ushort[] StoreKeyTokens =
        {
            0xA52B, 0xAF2E, 0x84EC, 0x2329, 0xAB90, 0xA978, 0xB971, 0xCFAE,
            0x927C, 0xF007, 0xE180, 0xE860, 0x5107, 0xCF30, 0x5693
        };
        private static readonly ushort[] LegacyKeyTokens =
        {
            0x7C90, 0xBE17, 0xCE7C, 0x0E49, 0x5DEC, 0xA830, 0xB42C, 0xABE7,
            0x9901, 0xE9CF, 0x930E, 0x1A33, 0xBF67, 0x3438, 0x865F, 0xAB16
        };

        private static string StoreKey => PondFluidLutSynthesizer.DecodeLutSymbol(StoreKeyTokens, 0x6B219C04u);
        private static string LegacyKey => PondFluidLutSynthesizer.DecodeLutSymbol(LegacyKeyTokens, 0x4190E273u);

        private readonly ShadowStateLedger _ledger = new ShadowStateLedger();
        private byte[] _cachedDeviceSalt;
        private static string _cachedToday;
        private static float _nextTodayCheckRealtime = -1f;

        public PlayerData Data { get; private set; }

        public static string Today
        {
            get
            {
                float now = Time.realtimeSinceStartup;
                if (_cachedToday == null || now >= _nextTodayCheckRealtime)
                {
                    _cachedToday = DateTime.Now.ToString("yyyy-MM-dd");
                    _nextTodayCheckRealtime = now + 2f;
                }
                return _cachedToday;
            }
        }

        internal ShadowStateLedger Ledger => _ledger;

        private byte[] GetDeviceSalt()
        {
            if (_cachedDeviceSalt != null) return _cachedDeviceSalt;
            string id = SystemInfo.deviceUniqueIdentifier;
            _cachedDeviceSalt = string.IsNullOrEmpty(id)
                ? SaveDomainTag
                : Encoding.UTF8.GetBytes(id + "|cf_v2");
            return _cachedDeviceSalt;
        }

        public void Load(int startGems)
        {
#if UNITY_EDITOR
            Data = PlayerData.Instance;
            if (Data != null && Data.saveType == SaveType.PlayerPrefs)
#endif
            {
                // The bundled asset can contain editor play-test progress.
                Data = ScriptableObject.CreateInstance<PlayerData>();
                Data.saveType = SaveType.PlayerPrefs;
            }
            if (Data == null) return;

            bool loaded = false;
            bool migratedFromLegacy = false;

            if (Data.saveType == SaveType.PlayerPrefs)
            {
                string storeKey = StoreKey;
                string encryptedEnvelope = PlayerPrefs.GetString(storeKey, string.Empty);

                if (!string.IsNullOrEmpty(encryptedEnvelope))
                {
                    if (TryUnsealSaveJson(encryptedEnvelope, GetDeviceSalt(), out string json))
                    {
                        try
                        {
                            JsonUtility.FromJsonOverwrite(json, Data);
                            Data.saveType = SaveType.PlayerPrefs;
                            Data._vipReceiptOverride = false;
                            Data._debugUnlimitedWallet = 0;
                            loaded = true;
                        }
                        catch (Exception e)
                        {
                            Debug.LogWarning($"[Save] Could not parse decrypted save: {e.Message}");
                        }
                    }
                    else
                    {
                        SecurityRuntimeShield.ReportTamper("save_hmac_fail");
                    }
                }
                else
                {
                    string legacyKey = LegacyKey;
                    string legacyJson = PlayerPrefs.GetString(legacyKey, string.Empty);
                    if (!string.IsNullOrEmpty(legacyJson))
                    {
                        try
                        {
                            JsonUtility.FromJsonOverwrite(legacyJson, Data);
                            Data.saveType = SaveType.PlayerPrefs;
                            Data._vipReceiptOverride = false;
                            Data._debugUnlimitedWallet = 0;
                            loaded = true;
                            migratedFromLegacy = true;
                        }
                        catch (Exception e)
                        {
                            Debug.LogWarning($"[Save] Could not migrate legacy save: {e.Message}");
                        }
                    }
                }
            }

            EnsureArrays();
            if (loaded)
            {
                if (!Data.hasLaunchedFirstLevel && (Data.level > 1 || Data.levelsWon > 0))
                    Data.hasLaunchedFirstLevel = true;
                if (!Data.hasCompletedInitialNameSetup && (PlayerProfileStore.HasCustomLocalProfile || Data.level > 1 || Data.levelsWon > 0))
                    Data.hasCompletedInitialNameSetup = true;
            }
            _ledger.SyncFromAuthorized(Data);

            if (migratedFromLegacy)
            {
                PlayerPrefs.DeleteKey(LegacyKey);
                CommitAuthorizedMutation();
            }

            if (Data.walletInitialized) return;
            if (!loaded && Data.level <= 1 && Data.gems == 0) Data.gems = startGems;
            Data.walletInitialized = true;
            CommitAuthorizedMutation();
        }

        private void EnsureArrays()
        {
            int n = Enum.GetValues(typeof(BoosterId)).Length;
            if (Data.boosters == null || Data.boosters.Length < n) Array.Resize(ref Data.boosters, n);
            if (Data.boosterUnlocked == null || Data.boosterUnlocked.Length < n) Array.Resize(ref Data.boosterUnlocked, n);
            if (Data.fishClaimed == null || Data.fishClaimed.Length < 29) Array.Resize(ref Data.fishClaimed, 29);
            if (Data.fishUnlockSeen == null || Data.fishUnlockSeen.Length < 29) Array.Resize(ref Data.fishUnlockSeen, 29);
            if (Data.fishGrafted == null || Data.fishGrafted.Length < 29) Array.Resize(ref Data.fishGrafted, 29);
            if (Data.fishBlessingSteps == null || Data.fishBlessingSteps.Length < 29) Array.Resize(ref Data.fishBlessingSteps, 29);
            if (Data.fishSummoned == null || Data.fishSummoned.Length < 29) Array.Resize(ref Data.fishSummoned, 29);
            if (Data.fishLevels == null || Data.fishLevels.Length < 29) Array.Resize(ref Data.fishLevels, 29);
            if (Data.fishExp == null || Data.fishExp.Length < 29) Array.Resize(ref Data.fishExp, 29);
            Data.foodIds ??= new List<string>();
            Data.foodCounts ??= new List<int>();
            Data.unlockedThemeIds ??= new List<string>();
            Data.chapterOfferTriggered ??= new List<int>();
            Data.chapterOfferPurchased ??= new List<int>();
            Data.activeOfferChapters ??= new List<int>();
            Data.activeOfferExpiryUtcTicksList ??= new List<long>();
            Data.dailyMilestonesClaimed ??= Array.Empty<bool>();
            Data.levelBestStars ??= Array.Empty<int>();
            Data.unlockedSoundPackIds ??= new List<string>();
            Data.soundTrialHistoryPackIds ??= new List<string>();
            Data.soundTrialHistoryCounts ??= new List<int>();
            while (Data.soundTrialHistoryCounts.Count < Data.soundTrialHistoryPackIds.Count)
                Data.soundTrialHistoryCounts.Add(0);
            if (Data.soundTrialHistoryCounts.Count > Data.soundTrialHistoryPackIds.Count)
                Data.soundTrialHistoryCounts.RemoveRange(
                    Data.soundTrialHistoryPackIds.Count,
                    Data.soundTrialHistoryCounts.Count - Data.soundTrialHistoryPackIds.Count);
            if (Data.challengeStage < 1) Data.challengeStage = 1;
            if (Data.challengeBestStars == null || Data.challengeBestStars.Length < 5) Array.Resize(ref Data.challengeBestStars, 5);
            Data.rareFishExpiryUtcTicks ??= new List<long>();
            if (Data.rareRainbowFish > 0 && Data.rareFishExpiryUtcTicks.Count == 0)
            {
                long defaultExpiry = DateTime.UtcNow.AddDays(3).Ticks;
                for (int i = 0; i < Data.rareRainbowFish; i++) Data.rareFishExpiryUtcTicks.Add(defaultExpiry);
            }
            else
            {
                long nowTicks = DateTime.UtcNow.Ticks;
                Data.rareFishExpiryUtcTicks.RemoveAll(t => t <= nowTicks);
                Data.rareRainbowFish = Data.rareFishExpiryUtcTicks.Count;
            }
            if (!Data.audioVolumeInitialized)
            {
                Data.musicVolume = 1f;
                Data.sfxVolume = 1f;
                Data.audioVolumeInitialized = true;
            }
        }

        public int PurgeExpiredRareFish()
        {
            if (Data == null) return 0;
            Data.rareFishExpiryUtcTicks ??= new List<long>();
            long nowTicks = DateTime.UtcNow.Ticks;
            Data.rareFishExpiryUtcTicks.RemoveAll(t => t <= nowTicks);
            int active = Data.rareFishExpiryUtcTicks.Count;
            if (Data.rareRainbowFish != active)
            {
                VerifyIntegrity();
                Data.rareRainbowFish = active;
                CommitAuthorizedMutation();
            }
            return active;
        }

        public bool VerifyIntegrity()
        {
            if (Data == null) return true;
            if (!_ledger.VerifyAndRepair(Data, out string violation))
            {
                SecurityRuntimeShield.ReportTamper(violation);
                return false;
            }
            return true;
        }

        public void CommitAuthorizedMutation()
        {
            if (Data == null) return;
            _ledger.SyncFromAuthorized(Data);
            PersistInternal();
        }

        public void Save()
        {
            if (Data == null) return;
            VerifyIntegrity();
            PersistInternal();
        }

        private void PersistInternal()
        {
            Data._monotonicSaveSeq++;
            Data._lastTrustedUtcTicks = DateTime.UtcNow.Ticks;

            if (Data.saveType == SaveType.PlayerData)
            {
#if UNITY_EDITOR
                UnityEditor.EditorUtility.SetDirty(Data);
#endif
            }
            else // SaveType.PlayerPrefs
            {
                string json = JsonUtility.ToJson(Data);
                string sealedEnvelope = SealSaveJson(json, GetDeviceSalt());
                PlayerPrefs.SetString(StoreKey, sealedEnvelope);
                PlayerPrefs.Save();
            }
        }

        public void ResetAll(int startGems)
        {
            if (Data == null) Data = PlayerData.Instance;

            Data.version = 1;
            Data.level = 1;
            Data.levelCurve = "";
            Data.gems = startGems;
            Data.walletInitialized = true;
            int boosterCount = Enum.GetValues(typeof(BoosterId)).Length;
            Data.boosters = new int[boosterCount];
            Data.boosterUnlocked = new bool[boosterCount];
            Data.music = true;
            Data.sound = true;
            Data.haptic = true;
            Data.musicVolume = 1f;
            Data.sfxVolume = 1f;
            Data.audioVolumeInitialized = true;
            Data.colorblindGlyphs = false;
            Data.noAds = false;
            Data.rated = false;
            Data.languageCode = "en";
            Data.themeId = "";
            Data.lastCatalogDefaultThemeId = "";
            Data.soundPackId = "";
            Data.unlockedSoundPackIds?.Clear();
            Data.dailyDate = "";
            Data.dailyTaskIds = Array.Empty<int>();
            Data.dailyTaskRewards = Array.Empty<Reward>();
            Data.dailyProgress = Array.Empty<int>();
            Data.dailyClaimed = Array.Empty<bool>();
            Data.dailyBonusClaimed = false;
            Data.dailyMilestonesClaimed = Array.Empty<bool>();
            Data.winStreak = 0;
            Data.bestWinStreak = 0;
            Data.winStreakChestsClaimed = 0;
            Data.streakMilestone1Claimed = false;
            Data.streakMilestone2Claimed = false;
            Data.spinDate = "";
            Data.freeSpinsUsed = 0;
            Data.adSpinsUsed = 0;
            Data.gemSpinsUsed = 0;
            Data.spinBonusProgress = 0;
            Data.spinBonusClaimedToday = false;
            Data.rareRainbowFish = 0;
            Data.rareFishExpiryUtcTicks?.Clear();
            Data.infiniteHeartsExpiryUtcTicks = 0;
            Data.hearts = -1;
            Data.lastHeartRegenUtcTicks = 0;
            Data.hudBoosterAdDate = "";
            Data.hudBoosterAdClaims = 0;
            Data.giftDate = "";
            Data.chestDate = "";
            Data.chestAdClaims = 0;
            Data.passActive = false;
            Data.passExpiresUtcTicks = 0;
            Data.passDaysClaimed = 0;
            Data.passFreeAdsLeft = 0;
            Data.freeAdSkipsLeft = 0;
            Data.passClaimDate = "";
            Data.starterPackPurchased = false;
            Data.levelsWon = 0;
            Data.levelsPlayedSinceInterstitial = 0;
            Data.levelBestStars = Array.Empty<int>();
            Data.lastSeenFeatureUnlockLevel = 0;
            Data.challengeStage = 1;
            Data.challengeBestStars = new int[5];
            Data.challengeChestClaimed = false;
            Data.challengeBonusScore = 0;
            Data.challengeSeasonId = 0;
            Data.totalChallengeStars = 0;
            Data.lastKnownLeagueRank = 0;
            Data.pendingLeagueRewardGems = 0;
            Data.pendingLeagueRewardRank = 0;
            Data.pendingLeagueRewardSeason = 0;
            Data.globalSeasonId = 0;
            Data.monthlyChallengeStars = 0;
            Data.lastKnownGlobalRank = 0;
            Data.pendingGlobalRewardGems = 0;
            Data.pendingGlobalRewardRank = 0;
            Data.pendingGlobalRewardSeason = 0;
            Data.lastSettledWeeklyRewardSeason = 0;
            Data.lastSettledMonthlyRewardSeason = 0;
            Data.tutorialsDone?.Clear();
            Data.hasLaunchedFirstLevel = false;
            Data.hasCompletedInitialNameSetup = false;
            Data.fishClaimed = new bool[29];
            Data.fishUnlockSeen = new bool[29];
            Data.fishGrafted = new bool[29];
            Data.fishBlessingSteps = new int[29];
            Data.fishSummoned = new bool[29];
            Data.lastViewedFishIndex = 0;
            Data.foodIds?.Clear();
            Data.foodCounts?.Clear();
            Data.selectedFoodId = "pellets";
            Data.dailyFreeFoodDate = "";
            Data.dailyFreeFoodClaims = 0;
            Data.fishLevels = new int[29];
            Data.fishExp = new int[29];
            Data.unlockedThemeIds?.Clear();
            Data.equippedThemeOverrideId = "";
            Data.chapterOfferTriggered?.Clear();
            Data.chapterOfferPurchased?.Clear();
            Data.activeOfferChapter = 0;
            Data.activeOfferExpiryUtcTicks = 0;
            Data.activeOfferChapters?.Clear();
            Data.activeOfferExpiryUtcTicksList?.Clear();
            Data.soundTrialDate = "";
            Data.soundTrialAdsUsed = 0;
            Data.activeTrialSoundPackId = "";
            Data.preTrialSoundPackId = "";
            Data.dailyTrialSoundPackId = "";
            Data.lastDailyTrialSoundPackId = "";
            Data.soundTrialHistoryPackIds?.Clear();
            Data.soundTrialHistoryCounts?.Clear();
            Data._vipReceiptOverride = false;
            Data._debugUnlimitedWallet = 0;
            Data._monotonicSaveSeq = 0;
            Data._lastTrustedUtcTicks = 0;

            PlayerPrefs.DeleteKey(StoreKey);
            PlayerPrefs.DeleteKey(LegacyKey);
            PlayerPrefs.DeleteKey("cf_sp_prompt_date");
            PlayerProfileStore.ResetAllProfile();
            PlayerPrefs.Save();

            EnsureArrays();
            CommitAuthorizedMutation();
        }

        internal static string SealSaveJson(string json, ReadOnlySpan<byte> deviceSalt)
        {
            byte[] utf8 = Encoding.UTF8.GetBytes(json ?? "{}");
            byte[] compressed;
            using (var ms = new MemoryStream())
            {
                using (var ds = new DeflateStream(ms, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
                {
                    ds.Write(utf8, 0, utf8.Length);
                }
                compressed = ms.ToArray();
            }

            Span<uint> table8 = stackalloc uint[8];
            PondFluidLutSynthesizer.ResolveHarmonicTable(table8, SaveBuildSalt, deviceSalt);

            Span<byte> nonceBytes = stackalloc byte[12];
            PondFluidLutSynthesizer.FillRandomBytes(nonceBytes);
            Span<uint> nonce3 = stackalloc uint[3];
            nonce3[0] = PondFluidLutSynthesizer.ReadUInt32LE(nonceBytes.Slice(0, 4));
            nonce3[1] = PondFluidLutSynthesizer.ReadUInt32LE(nonceBytes.Slice(4, 4));
            nonce3[2] = PondFluidLutSynthesizer.ReadUInt32LE(nonceBytes.Slice(8, 4));

            PondFluidLutSynthesizer.TransformWaveSpan(compressed.AsSpan(), table8, nonce3, 0);

            byte[] envelope = new byte[PondFluidLutSynthesizer.HeaderSize + compressed.Length];
            PondFluidLutSynthesizer.WriteHeader(
                envelope.AsSpan(0, PondFluidLutSynthesizer.HeaderSize),
                SaveBuildSalt,
                nonce3,
                compressed.Length,
                1u,
                table8,
                compressed,
                SaveDomainTag);

            Buffer.BlockCopy(compressed, 0, envelope, PondFluidLutSynthesizer.HeaderSize, compressed.Length);
            return Convert.ToBase64String(envelope);
        }

        internal static bool TryUnsealSaveJson(string encodedEnvelope, ReadOnlySpan<byte> deviceSalt, out string json)
        {
            json = null;
            if (string.IsNullOrEmpty(encodedEnvelope)) return false;

            byte[] envelope;
            try
            {
                envelope = Convert.FromBase64String(encodedEnvelope);
            }
            catch
            {
                return false;
            }

            if (envelope.Length < PondFluidLutSynthesizer.HeaderSize) return false;

            if (!PondFluidLutSynthesizer.TryParseHeader(
                    envelope.AsSpan(0, PondFluidLutSynthesizer.HeaderSize),
                    envelope.Length,
                    out uint buildSalt,
                    out uint n0,
                    out uint n1,
                    out uint n2,
                    out int payloadLen,
                    out uint flags))
            {
                return false;
            }

            if (buildSalt != SaveBuildSalt || flags != 1u) return false;

            Span<uint> table8 = stackalloc uint[8];
            PondFluidLutSynthesizer.ResolveHarmonicTable(table8, buildSalt, deviceSalt);

            ReadOnlySpan<byte> cipherSpan = envelope.AsSpan(PondFluidLutSynthesizer.HeaderSize, payloadLen);
            Span<byte> expectedTag = stackalloc byte[PondFluidLutSynthesizer.TagSize];
            PondFluidLutSynthesizer.ComputeWaveNormalTag(
                envelope.AsSpan(0, 32),
                cipherSpan,
                table8,
                SaveDomainTag,
                expectedTag);

            if (!PondFluidLutSynthesizer.VerifyTag(
                    envelope.AsSpan(32, PondFluidLutSynthesizer.TagSize),
                    expectedTag))
            {
                return false;
            }

            byte[] plainCompressed = new byte[payloadLen];
            Buffer.BlockCopy(envelope, PondFluidLutSynthesizer.HeaderSize, plainCompressed, 0, payloadLen);

            Span<uint> nonce3 = stackalloc uint[3];
            nonce3[0] = n0;
            nonce3[1] = n1;
            nonce3[2] = n2;
            PondFluidLutSynthesizer.TransformWaveSpan(plainCompressed.AsSpan(), table8, nonce3, 0);

            try
            {
                using (var inMs = new MemoryStream(plainCompressed))
                using (var ds = new DeflateStream(inMs, CompressionMode.Decompress))
                using (var outMs = new MemoryStream())
                {
                    ds.CopyTo(outMs);
                    json = Encoding.UTF8.GetString(outMs.ToArray());
                    return !string.IsNullOrEmpty(json);
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
