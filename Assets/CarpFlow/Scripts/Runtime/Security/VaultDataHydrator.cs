using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using CarpFlow.Data;
using CarpFlow.Gameplay;
using CarpFlow.Localization;
using UnityEngine;

namespace CarpFlow.Internal
{
    /// <summary>
    /// Encrypts, authenticates, and hydrates serialized balance tables, level graphs,
    /// fish registries, and localization catalogs from compact binary LUT vaults.
    /// </summary>
    internal static class VaultDataHydrator
    {
        private const uint VaultMagic = 0x43464434u; // "CFD4"
        private const ushort VaultFormatVersion = 1;
        private const uint VaultFlags = 1u;

        // Harmonic lattice coefficients (shard 2)
        private static readonly uint[] FluxCoefficients =
        {
            0x6C4E29B1u, 0xD3917A85u, 0x28F0B64Eu, 0x9E5AC317u,
            0x4B831DF2u, 0xA720E569u, 0x51D9843Cu, 0xE63F4B0Au
        };

        // Obfuscated Resources token for "Data/lib_icu_brk_v4" (seed 0x7E4A11B9u)
        private static readonly ushort[] VaultPathTokens =
        {
            0xFFB8, 0x7F3C, 0x5923, 0x69F6, 0x8D0C, 0x0CAC, 0x38B8, 0x373D, 0x5F61, 0xA640,
            0x8E6E, 0xAD74, 0x4CE5, 0x6EC3, 0xD0F8, 0xE7E9, 0x2533, 0xDDA0, 0x2488
        };

        private static readonly byte[] DataDomainTag =
        {
            0x63, 0x66, 0x5F, 0x64, 0x61, 0x74, 0x5F, 0x76, 0x34
        };

        private static bool _vaultLookupAttempted;
        private static byte[] _cachedPlainPayload;
        private static int _cachedPlainLength;
        private static bool _configHydrated;
        private static bool _locHydrated;

        internal static ReadOnlySpan<uint> GetFluxCoefficients() => FluxCoefficients;

        internal static void EnsureHydrated(GameConfig cfg)
        {
            if (cfg == null || _configHydrated) return;

            byte[] plain = EnsureCachedPlainPayload(out int plainLen);
            if (plain == null) return;

            if (HydrateFromPlainPayload(plain, plainLen, cfg, null))
            {
                _configHydrated = true;
                ReleaseCachedPayloadIfDone();
            }
        }

        internal static void EnsureLocalizationHydrated(LocalizationDatabase locDb)
        {
            if (locDb == null || _locHydrated) return;

            byte[] plain = EnsureCachedPlainPayload(out int plainLen);
            if (plain == null) return;

            if (HydrateFromPlainPayload(plain, plainLen, null, locDb))
            {
                _locHydrated = true;
                ReleaseCachedPayloadIfDone();
            }
        }

        private static byte[] EnsureCachedPlainPayload(out int plainLen)
        {
            if (_cachedPlainPayload != null)
            {
                plainLen = _cachedPlainLength;
                return _cachedPlainPayload;
            }
            if (_vaultLookupAttempted)
            {
                plainLen = 0;
                return null;
            }

            _vaultLookupAttempted = true;
            string path = PondFluidLutSynthesizer.DecodeLutSymbol(VaultPathTokens, 0x7E4A11B9u);
            TextAsset asset = Resources.Load<TextAsset>(path);
            if (asset == null)
            {
                plainLen = 0;
                return null;
            }

            var nativeBytes = asset.GetData<byte>();
            _cachedPlainPayload = DecryptAndDecompress(nativeBytes, out _cachedPlainLength);
            plainLen = _cachedPlainLength;
            return _cachedPlainPayload;
        }

        private static void ReleaseCachedPayloadIfDone()
        {
            if (_configHydrated && _locHydrated)
            {
                _cachedPlainPayload = null;
                _cachedPlainLength = 0;
            }
        }

        internal static byte[] PackToEncryptedVault(GameConfig cfg, LocalizationDatabase locDb, uint buildSalt)
        {
            byte[] raw = SerializePlainPayload(cfg, locDb);
            byte[] payload;
            using (var ms = new MemoryStream())
            {
                using (var ds = new DeflateStream(ms, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
                {
                    ds.Write(raw, 0, raw.Length);
                }
                payload = ms.ToArray();
            }

            Span<uint> table8 = stackalloc uint[8];
            PondFluidLutSynthesizer.ResolveHarmonicTable(table8, buildSalt, DataDomainTag);

            Span<byte> nonceBytes = stackalloc byte[12];
            PondFluidLutSynthesizer.FillRandomBytes(nonceBytes);
            Span<uint> nonce3 = stackalloc uint[3];
            nonce3[0] = PondFluidLutSynthesizer.ReadUInt32LE(nonceBytes.Slice(0, 4));
            nonce3[1] = PondFluidLutSynthesizer.ReadUInt32LE(nonceBytes.Slice(4, 4));
            nonce3[2] = PondFluidLutSynthesizer.ReadUInt32LE(nonceBytes.Slice(8, 4));

            PondFluidLutSynthesizer.TransformWaveSpan(payload.AsSpan(), table8, nonce3, 0);

            byte[] envelope = new byte[PondFluidLutSynthesizer.HeaderSize + payload.Length];
            PondFluidLutSynthesizer.WriteHeader(
                envelope.AsSpan(0, PondFluidLutSynthesizer.HeaderSize),
                buildSalt,
                nonce3,
                payload.Length,
                VaultFlags,
                table8,
                payload,
                DataDomainTag);

            Buffer.BlockCopy(payload, 0, envelope, PondFluidLutSynthesizer.HeaderSize, payload.Length);
            return envelope;
        }

        internal static bool TryHydrateFromEncryptedBytes(ReadOnlySpan<byte> rawVault, GameConfig cfg, LocalizationDatabase locDb)
        {
            return TryHydrateFromEncryptedBytes(rawVault, cfg, locDb, out _, out _);
        }

        internal static bool TryHydrateFromEncryptedBytes(
            ReadOnlySpan<byte> rawVault,
            GameConfig cfg,
            LocalizationDatabase locDb,
            out double decryptDecompressMs,
            out double parseHydrateMs)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            byte[] plain = DecryptAndDecompress(rawVault, out int plainLen);
            sw.Stop();
            decryptDecompressMs = sw.Elapsed.TotalMilliseconds;

            if (plain == null)
            {
                parseHydrateMs = 0.0;
                return false;
            }

            sw.Restart();
            bool ok = HydrateFromPlainPayload(plain, plainLen, cfg, locDb);
            sw.Stop();
            parseHydrateMs = sw.Elapsed.TotalMilliseconds;
            return ok;
        }

        private static byte[] DecryptAndDecompress(ReadOnlySpan<byte> rawVault, out int plainLength)
        {
            plainLength = 0;
            if (rawVault.Length < PondFluidLutSynthesizer.HeaderSize) return null;

            if (!PondFluidLutSynthesizer.TryParseHeader(
                    rawVault.Slice(0, PondFluidLutSynthesizer.HeaderSize),
                    rawVault.Length,
                    out uint buildSalt,
                    out uint n0,
                    out uint n1,
                    out uint n2,
                    out int payloadLength,
                    out uint flags))
            {
                return null;
            }

            if (flags != VaultFlags) return null;

            Span<uint> table8 = stackalloc uint[8];
            PondFluidLutSynthesizer.ResolveHarmonicTable(table8, buildSalt, DataDomainTag);

            ReadOnlySpan<byte> cipherSpan = rawVault.Slice(PondFluidLutSynthesizer.HeaderSize, payloadLength);
            byte[] compressed = new byte[payloadLength];
            cipherSpan.CopyTo(compressed);

            Span<byte> expectedTag = stackalloc byte[PondFluidLutSynthesizer.TagSize];
            PondFluidLutSynthesizer.ComputeWaveNormalTag(
                rawVault.Slice(0, 32),
                compressed,
                0,
                payloadLength,
                table8,
                DataDomainTag,
                expectedTag);

            if (!PondFluidLutSynthesizer.VerifyTag(
                    rawVault.Slice(32, PondFluidLutSynthesizer.TagSize),
                    expectedTag))
            {
                return null;
            }

            Span<uint> nonce3 = stackalloc uint[3];
            nonce3[0] = n0;
            nonce3[1] = n1;
            nonce3[2] = n2;
            PondFluidLutSynthesizer.TransformWaveSpan(compressed.AsSpan(), table8, nonce3, 0);

            try
            {
                using (var inMs = new MemoryStream(compressed))
                using (var ds = new DeflateStream(inMs, CompressionMode.Decompress))
                using (var outMs = new MemoryStream(Math.Max(65536, payloadLength * 8)))
                {
                    ds.CopyTo(outMs);
                    if (outMs.TryGetBuffer(out ArraySegment<byte> seg) && seg.Offset == 0)
                    {
                        plainLength = seg.Count;
                        return seg.Array;
                    }

                    byte[] exact = outMs.ToArray();
                    plainLength = exact.Length;
                    return exact;
                }
            }
            catch
            {
                plainLength = 0;
                return null;
            }
        }

        private static byte[] SerializePlainPayload(GameConfig cfg, LocalizationDatabase locDb)
        {
            using (var ms = new MemoryStream(65536))
            using (var bw = new BinaryWriter(ms, System.Text.Encoding.UTF8))
            {
                bw.Write(VaultMagic);
                bw.Write(VaultFormatVersion);
                bw.Write(0); // Placeholder for localization offset (byte 6)

                WriteGameConfigScalars(bw, cfg);
                WritePalette(bw, cfg != null ? cfg.palette : null);
                WriteEconomy(bw, cfg != null ? cfg.economy : null);
                WriteShopCatalog(bw, cfg != null ? cfg.shop : null);
                WriteLuckySpin(bw, cfg != null ? cfg.luckySpin : null);
                WriteDailyTasks(bw, cfg != null ? cfg.dailyTasks : null);
                WriteBoosters(bw, cfg != null ? cfg.boosters : null);
                WriteFishCollection(bw, cfg != null ? cfg.fishCollection : null);
                WriteProfile(bw, cfg != null ? cfg.profile : null);
                WriteMetaProgression(bw, cfg != null ? cfg.metaProgression : null);
                WriteLevelDatabase(bw, cfg != null ? cfg.levels : null);

                int curveCount = cfg != null && cfg.levelCurves != null ? cfg.levelCurves.Count : 0;
                bw.Write(curveCount);
                for (int i = 0; i < curveCount; i++)
                {
                    var c = cfg.levelCurves[i];
                    WriteSafeString(bw, c != null ? c.id : string.Empty);
                    WriteLevelDatabase(bw, c != null ? c.database : null);
                }

                bw.Flush();
                int locOffset = (int)ms.Position;
                WriteLocalization(bw, locDb);
                bw.Flush();

                ms.Position = 6;
                bw.Write(locOffset);
                bw.Flush();
                ms.Position = ms.Length;
                return ms.ToArray();
            }
        }

        private static bool HydrateFromPlainPayload(byte[] plain, int plainLength, GameConfig cfg, LocalizationDatabase locDb)
        {
            if (plain == null || plainLength < 10) return false;

            try
            {
                var br = new FastVaultReader(plain, plainLength);

                if (br.ReadUInt32() != VaultMagic) return false;
                if (br.ReadUInt16() != VaultFormatVersion) return false;
                int locOffset = br.ReadInt32();

                // O(1) seek when only localization hydration is requested
                if (cfg == null && locDb != null && locOffset > 0 && locOffset < plainLength)
                {
                    br.Position = locOffset;
                    ReadLocalization(br, locDb);
                    return true;
                }

                ReadGameConfigScalars(br, cfg);
                ReadPalette(br, cfg != null ? cfg.palette : null);
                ReadEconomy(br, cfg != null ? cfg.economy : null);
                ReadShopCatalog(br, cfg != null ? cfg.shop : null);
                ReadLuckySpin(br, cfg != null ? cfg.luckySpin : null);
                ReadDailyTasks(br, cfg != null ? cfg.dailyTasks : null);
                ReadBoosters(br, cfg != null ? cfg.boosters : null);
                ReadFishCollection(br, cfg != null ? cfg.fishCollection : null);
                ReadProfile(br, cfg != null ? cfg.profile : null);
                ReadMetaProgression(br, cfg != null ? cfg.metaProgression : null);
                ReadLevelDatabase(br, cfg != null ? cfg.levels : null);

                int curveCount = br.ReadInt32();
                if (cfg != null && cfg.levelCurves == null && curveCount > 0)
                {
                    cfg.levelCurves = new List<LevelCurve>(curveCount);
                }

                for (int i = 0; i < curveCount; i++)
                {
                    string curveId = br.ReadString();
                    LevelDatabase curveDb = null;

                    if (cfg != null)
                    {
                        curveDb = FindOrCreateLevelCurveDb(cfg, curveId, i);
                    }

                    ReadLevelDatabase(br, curveDb);
                }

                ReadLocalization(br, locDb);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[VaultDataHydrator] Failed to hydrate vault: {e.Message}");
                return false;
            }
        }

        private static LevelDatabase FindOrCreateLevelCurveDb(GameConfig cfg, string curveId, int indexHint)
        {
            for (int i = 0; i < cfg.levelCurves.Count; i++)
            {
                var c = cfg.levelCurves[i];
                if (c != null && c.id == curveId)
                {
                    if (c.database == null) c.database = ScriptableObject.CreateInstance<LevelDatabase>();
                    return c.database;
                }
            }

            if (indexHint < cfg.levelCurves.Count && cfg.levelCurves[indexHint] != null)
            {
                var existing = cfg.levelCurves[indexHint];
                existing.id = curveId;
                if (existing.database == null) existing.database = ScriptableObject.CreateInstance<LevelDatabase>();
                return existing.database;
            }

            var added = new LevelCurve
            {
                id = curveId,
                database = ScriptableObject.CreateInstance<LevelDatabase>()
            };
            cfg.levelCurves.Add(added);
            return added.database;
        }

        // ── Section Writers / Readers ────────────────────────────────────────

        private static void WriteGameConfigScalars(BinaryWriter bw, GameConfig cfg)
        {
            bw.Write(cfg != null);
            if (cfg == null) return;
            bw.Write(cfg.challengeUnlockLevel);
            WriteSafeString(bw, cfg.appVersion);
            bw.Write(cfg.durationLoading);
        }

        private static void ReadGameConfigScalars(FastVaultReader br, GameConfig cfg)
        {
            if (!br.ReadBoolean()) return;
            int unlockLvl = br.ReadInt32();
            string ver = br.ReadString();
            float dur = br.ReadSingle();
            if (cfg == null) return;
            cfg.challengeUnlockLevel = unlockLvl;
            cfg.appVersion = ver;
            cfg.durationLoading = dur;
        }

        private static void WritePalette(BinaryWriter bw, KoiPalette pal)
        {
            bw.Write(pal != null);
            if (pal == null) return;
            WriteColor(bw, pal.hiddenColor);
            int count = pal.entries != null ? pal.entries.Length : 0;
            bw.Write(count);
            for (int i = 0; i < count; i++)
            {
                var e = pal.entries[i];
                WriteSafeString(bw, e != null ? e.name : string.Empty);
                WriteColor(bw, e != null ? e.color : Color.white);
            }
        }

        private static void ReadPalette(FastVaultReader br, KoiPalette pal)
        {
            if (!br.ReadBoolean()) return;
            Color hidden = ReadColor(br);
            int count = br.ReadInt32();
            var entries = new KoiPalette.Entry[count];
            for (int i = 0; i < count; i++)
            {
                entries[i] = new KoiPalette.Entry
                {
                    name = br.ReadString(),
                    color = ReadColor(br)
                };
            }
            if (pal == null) return;
            pal.hiddenColor = hidden;
            pal.entries = entries;
        }

        private static void WriteEconomy(BinaryWriter bw, EconomyConfig eco)
        {
            bw.Write(eco != null);
            if (eco == null) return;
            bw.Write(eco.startGems);
            bw.Write(eco.maxHearts);
            bw.Write(eco.heartRegenMinutes);
            bw.Write(eco.heartRefillGemCost);
            bw.Write(eco.rewardNormal);
            bw.Write(eco.rewardHard);
            bw.Write(eco.rewardSuperHard);
            bw.Write(eco.rewardBonus);
            bw.Write(eco.firstGemReviveCost);
            bw.Write(eco.secondGemReviveCost);
            bw.Write(eco.playOnExtraCapacity);
            bw.Write(eco.maxPlayOnPerLevel);
            bw.Write(eco.interstitialEveryLevels);
            bw.Write(eco.interstitialFromLevel);
            bw.Write(eco.rateUsAfterLevel);
            WriteSafeString(bw, eco.privacyUrl);
            WriteSafeString(bw, eco.supportEmail);
            WriteSafeString(bw, eco.storeUrl);
        }

        private static void ReadEconomy(FastVaultReader br, EconomyConfig eco)
        {
            if (!br.ReadBoolean()) return;
            int startGems = br.ReadInt32();
            int maxHearts = br.ReadInt32();
            int heartRegenMinutes = br.ReadInt32();
            int heartRefillGemCost = br.ReadInt32();
            int rewardNormal = br.ReadInt32();
            int rewardHard = br.ReadInt32();
            int rewardSuperHard = br.ReadInt32();
            int rewardBonus = br.ReadInt32();
            int firstRevive = br.ReadInt32();
            int secondRevive = br.ReadInt32();
            int playOnExtra = br.ReadInt32();
            int maxPlayOn = br.ReadInt32();
            int interEvery = br.ReadInt32();
            int interFrom = br.ReadInt32();
            int rateUs = br.ReadInt32();
            string privacyUrl = br.ReadString();
            string supportEmail = br.ReadString();
            string storeUrl = br.ReadString();

            if (eco == null) return;
            eco.startGems = startGems;
            eco.maxHearts = Mathf.Max(1, maxHearts);
            eco.heartRegenMinutes = Mathf.Max(1, heartRegenMinutes);
            eco.heartRefillGemCost = Mathf.Max(0, heartRefillGemCost);
            eco.rewardNormal = rewardNormal;
            eco.rewardHard = rewardHard;
            eco.rewardSuperHard = rewardSuperHard;
            eco.rewardBonus = rewardBonus;
            eco.firstGemReviveCost = firstRevive;
            eco.secondGemReviveCost = secondRevive;
            eco.playOnExtraCapacity = playOnExtra;
            eco.maxPlayOnPerLevel = maxPlayOn;
            eco.interstitialEveryLevels = interEvery;
            eco.interstitialFromLevel = interFrom;
            eco.rateUsAfterLevel = rateUs;
            eco.privacyUrl = privacyUrl;
            eco.supportEmail = supportEmail;
            eco.storeUrl = storeUrl;
        }

        private static void WriteShopCatalog(BinaryWriter bw, ShopCatalog shop)
        {
            bw.Write(shop != null);
            if (shop == null) return;

            int packCount = shop.gemPacks != null ? shop.gemPacks.Length : 0;
            bw.Write(packCount);
            for (int i = 0; i < packCount; i++)
            {
                var p = shop.gemPacks[i];
                WriteSafeString(bw, p != null ? p.title : string.Empty);
                WriteSafeString(bw, p != null ? p.productId : string.Empty);
                bw.Write(p != null ? p.gems : 0);
                WriteSafeString(bw, p != null ? p.priceLabel : string.Empty);
            }

            int offerCount = shop.boosterOffers != null ? shop.boosterOffers.Length : 0;
            bw.Write(offerCount);
            for (int i = 0; i < offerCount; i++)
            {
                var o = shop.boosterOffers[i];
                bw.Write(o != null ? (int)o.booster : 0);
                bw.Write(o != null ? o.amount : 0);
                bw.Write(o != null ? o.gemCost : 0);
            }

            int chestCount = shop.chests != null ? shop.chests.Length : 0;
            bw.Write(chestCount);
            for (int i = 0; i < chestCount; i++)
            {
                var c = shop.chests[i];
                WriteSafeString(bw, c != null ? c.title : string.Empty);
                bw.Write(c != null ? c.gemCost : 0);
                bw.Write(c != null ? c.adClaimsPerDay : 0);
                WriteRewardArray(bw, c != null ? c.rewards : null);
            }

            WriteSafeString(bw, shop.noAdsProductId);
            WriteSafeString(bw, shop.noAdsPriceLabel);
            WriteSafeString(bw, shop.dragonPassProductId);
            WriteSafeString(bw, shop.dragonPassPriceLabel);
            WriteReward(bw, shop.dragonPassDaily);
            bw.Write(shop.dragonPassDays);
            bw.Write(shop.dragonPassFreeAds);
            bw.Write(shop.dragonPassInstantGems);
            bw.Write(shop.dragonPassMaxHeartsBonus);
            bw.Write(shop.hudBoosterAdsPerDay);
            WriteRewardArray(bw, shop.dailyGiftRewards);
            WriteReward(bw, shop.dailyFreeGift);
            WriteSafeString(bw, shop.starterPackProductId);
            WriteSafeString(bw, shop.starterPackPriceLabel);
            WriteSafeString(bw, shop.starterPackOldPriceLabel);
            bw.Write(shop.starterPackDiscountPercent);
            bw.Write(shop.starterPackFreeAds);
            bw.Write(shop.starterPackGems);
            bw.Write(shop.starterPackBoosterEach);
            bw.Write(shop.starterPackIncludesNoAds);
        }

        private static void ReadShopCatalog(FastVaultReader br, ShopCatalog shop)
        {
            if (!br.ReadBoolean()) return;

            int packCount = br.ReadInt32();
            var packs = new ShopCatalog.GemPack[packCount];
            for (int i = 0; i < packCount; i++)
            {
                packs[i] = new ShopCatalog.GemPack
                {
                    title = br.ReadString(),
                    productId = br.ReadString(),
                    gems = br.ReadInt32(),
                    priceLabel = br.ReadString()
                };
            }

            int offerCount = br.ReadInt32();
            var offers = new ShopCatalog.BoosterOffer[offerCount];
            for (int i = 0; i < offerCount; i++)
            {
                offers[i] = new ShopCatalog.BoosterOffer
                {
                    booster = (BoosterId)br.ReadInt32(),
                    amount = br.ReadInt32(),
                    gemCost = br.ReadInt32()
                };
            }

            int chestCount = br.ReadInt32();
            var chests = new ShopCatalog.Chest[chestCount];
            for (int i = 0; i < chestCount; i++)
            {
                chests[i] = new ShopCatalog.Chest
                {
                    title = br.ReadString(),
                    gemCost = br.ReadInt32(),
                    adClaimsPerDay = br.ReadInt32(),
                    rewards = ReadRewardArray(br)
                };
            }

            string noAdsId = br.ReadString();
            string noAdsPrice = br.ReadString();
            string passId = br.ReadString();
            string passPrice = br.ReadString();
            Reward passDaily = ReadReward(br);
            int passDays = br.ReadInt32();
            int passFreeAds = br.ReadInt32();
            int passInstantGems = br.ReadInt32();
            int passMaxHeartsBonus = br.ReadInt32();
            int hudAds = br.ReadInt32();
            Reward[] dailyGifts = ReadRewardArray(br);
            Reward freeGift = ReadReward(br);
            string starterPid = br.ReadString();
            string starterPrice = br.ReadString();
            string starterOldPrice = br.ReadString();
            int starterDisc = br.ReadInt32();
            int starterFreeAds = br.ReadInt32();
            int starterGems = br.ReadInt32();
            int starterBoostEach = br.ReadInt32();
            bool starterNoAds = br.ReadBoolean();

            if (shop == null) return;
            shop.gemPacks = packs;
            shop.boosterOffers = offers;
            shop.chests = chests;
            shop.noAdsProductId = noAdsId;
            shop.noAdsPriceLabel = noAdsPrice;
            shop.dragonPassProductId = passId;
            shop.dragonPassPriceLabel = passPrice;
            shop.dragonPassDaily = passDaily;
            shop.dragonPassDays = passDays;
            shop.dragonPassFreeAds = passFreeAds;
            shop.dragonPassInstantGems = passInstantGems;
            shop.dragonPassMaxHeartsBonus = passMaxHeartsBonus;
            shop.hudBoosterAdsPerDay = hudAds;
            shop.dailyGiftRewards = dailyGifts;
            shop.dailyFreeGift = freeGift;
            shop.starterPackProductId = starterPid;
            shop.starterPackPriceLabel = starterPrice;
            shop.starterPackOldPriceLabel = starterOldPrice;
            shop.starterPackDiscountPercent = starterDisc;
            shop.starterPackFreeAds = starterFreeAds;
            shop.starterPackGems = starterGems;
            shop.starterPackBoosterEach = starterBoostEach;
            shop.starterPackIncludesNoAds = starterNoAds;
        }

        private static void WriteLuckySpin(BinaryWriter bw, LuckySpinConfig spin)
        {
            bw.Write(spin != null);
            if (spin == null) return;

            int segCount = spin.segments != null ? spin.segments.Length : 0;
            bw.Write(segCount);
            for (int i = 0; i < segCount; i++)
            {
                var s = spin.segments[i];
                WriteReward(bw, s != null ? s.reward : default);
                bw.Write(s != null ? s.weight : 1f);
            }

            bw.Write(spin.freeSpinsPerDay);
            bw.Write(spin.adSpinsPerDay);
            bw.Write(spin.gemSpinsPerDay);
            bw.Write(spin.gemSpinCost);
            bw.Write(spin.rareFishBuffDays);
            bw.Write(spin.spinDuration);
            bw.Write(spin.extraTurns);
            bw.Write(spin.bonusChestSpinsRequired);
            bw.Write(spin.bonusChestRepeatable);
            WriteSafeString(bw, spin.bonusChestTitle);
            WriteRewardArray(bw, spin.bonusChestRewards);
            bw.Write(spin.v4GemBagMinAmount);
        }

        private static void ReadLuckySpin(FastVaultReader br, LuckySpinConfig spin)
        {
            if (!br.ReadBoolean()) return;

            int segCount = br.ReadInt32();
            var segs = new LuckySpinConfig.Segment[segCount];
            for (int i = 0; i < segCount; i++)
            {
                segs[i] = new LuckySpinConfig.Segment
                {
                    reward = ReadReward(br),
                    weight = br.ReadSingle()
                };
            }

            int freeSpins = br.ReadInt32();
            int adSpins = br.ReadInt32();
            int gemSpins = br.ReadInt32();
            int gemCost = br.ReadInt32();
            int buffDays = Mathf.Max(1, br.ReadInt32());
            float spinDur = br.ReadSingle();
            int extraTurns = br.ReadInt32();
            int bonusReq = Mathf.Max(1, br.ReadInt32());
            bool bonusRep = br.ReadBoolean();
            string bonusTitle = br.ReadString();
            Reward[] bonusRewards = ReadRewardArray(br);
            int bagMin = br.ReadInt32();

            if (spin == null) return;
            spin.segments = segs;
            spin.freeSpinsPerDay = freeSpins;
            spin.adSpinsPerDay = adSpins;
            spin.gemSpinsPerDay = gemSpins;
            spin.gemSpinCost = gemCost;
            spin.rareFishBuffDays = buffDays;
            spin.spinDuration = spinDur;
            spin.extraTurns = extraTurns;
            spin.bonusChestSpinsRequired = bonusReq;
            spin.bonusChestRepeatable = bonusRep;
            spin.bonusChestTitle = bonusTitle;
            spin.bonusChestRewards = bonusRewards;
            spin.v4GemBagMinAmount = bagMin;
        }

        private static void WriteDailyTasks(BinaryWriter bw, DailyTaskConfig daily)
        {
            bw.Write(daily != null);
            if (daily == null) return;

            WriteRewardArray(bw, daily.rewardPool);
            bw.Write(daily.tasksPerDay);

            int poolCount = daily.pool != null ? daily.pool.Length : 0;
            bw.Write(poolCount);
            for (int i = 0; i < poolCount; i++)
            {
                var t = daily.pool[i];
                bw.Write(t != null ? (int)t.type : 0);
                WriteSafeString(bw, t != null ? t.title : string.Empty);
                bw.Write(t != null ? t.target : 0);
                WriteReward(bw, t != null ? t.reward : default);
                bw.Write(t != null ? t.starPoints : 20);
            }

            WriteReward(bw, daily.completionBonus);
            bw.Write(daily.streakMilestone1);
            bw.Write(daily.streakBonusPercent1);
            WriteReward(bw, daily.streakMilestone1Reward);
            bw.Write(daily.streakMilestone2);
            bw.Write(daily.streakBonusPercent2);
            WriteReward(bw, daily.streakMilestone2Reward);

            int mcCount = daily.milestoneChests != null ? daily.milestoneChests.Length : 0;
            bw.Write(mcCount);
            for (int i = 0; i < mcCount; i++)
            {
                var mc = daily.milestoneChests[i];
                bw.Write(mc != null ? mc.requiredPoints : (i + 1) * 20);
                WriteReward(bw, mc != null ? mc.reward : default);
            }

            bw.Write(daily.streakWinsPerChest);
            bw.Write(daily.streakBaseGemReward);
            bw.Write(daily.streakGemRewardStep);
            bw.Write(daily.streakMaxGemReward);
        }

        private static void ReadDailyTasks(FastVaultReader br, DailyTaskConfig daily)
        {
            if (!br.ReadBoolean()) return;

            Reward[] rewardPool = ReadRewardArray(br);
            int tasksPerDay = br.ReadInt32();
            int poolCount = br.ReadInt32();
            var pool = new DailyTaskConfig.TaskTemplate[poolCount];
            for (int i = 0; i < poolCount; i++)
            {
                pool[i] = new DailyTaskConfig.TaskTemplate
                {
                    type = (DailyTaskType)br.ReadInt32(),
                    title = br.ReadString(),
                    target = br.ReadInt32(),
                    reward = ReadReward(br),
                    starPoints = br.ReadInt32()
                };
            }

            Reward completion = ReadReward(br);
            int m1 = br.ReadInt32();
            int bp1 = br.ReadInt32();
            Reward mr1 = ReadReward(br);
            int m2 = br.ReadInt32();
            int bp2 = br.ReadInt32();
            Reward mr2 = ReadReward(br);

            int mcCount = br.ReadInt32();
            var milestoneChests = new DailyTaskConfig.MilestoneChest[mcCount];
            for (int i = 0; i < mcCount; i++)
            {
                milestoneChests[i] = new DailyTaskConfig.MilestoneChest
                {
                    requiredPoints = br.ReadInt32(),
                    reward = ReadReward(br)
                };
            }

            int streakWinsPerChest = br.ReadInt32();
            int streakBaseGemReward = br.ReadInt32();
            int streakGemRewardStep = br.ReadInt32();
            int streakMaxGemReward = br.ReadInt32();

            if (daily == null) return;
            daily.rewardPool = rewardPool;
            daily.tasksPerDay = tasksPerDay;
            daily.pool = pool;
            daily.completionBonus = completion;
            daily.streakMilestone1 = m1;
            daily.streakBonusPercent1 = bp1;
            daily.streakMilestone1Reward = mr1;
            daily.streakMilestone2 = m2;
            daily.streakBonusPercent2 = bp2;
            daily.streakMilestone2Reward = mr2;
            daily.milestoneChests = milestoneChests;
            daily.streakWinsPerChest = streakWinsPerChest;
            daily.streakBaseGemReward = streakBaseGemReward;
            daily.streakGemRewardStep = streakGemRewardStep;
            daily.streakMaxGemReward = streakMaxGemReward;
        }

        private static void WriteBoosters(BinaryWriter bw, BoosterConfig boosters)
        {
            bw.Write(boosters != null);
            if (boosters == null) return;

            bw.Write(boosters.rainbowFishCount);
            int count = boosters.boosters != null ? boosters.boosters.Length : 0;
            bw.Write(count);
            for (int i = 0; i < count; i++)
            {
                var b = boosters.boosters[i];
                bw.Write(b != null ? (int)b.id : 0);
                WriteSafeString(bw, b != null ? b.displayName : string.Empty);
                WriteSafeString(bw, b != null ? b.description : string.Empty);
                bw.Write(b != null ? b.unlockLevel : 0);
                bw.Write(b != null ? b.gemPrice : 0);
                bw.Write(b != null ? b.unlockGift : 0);
                bw.Write(b != null ? (int)b.targetKind : 0);
                bw.Write(b != null ? b.targetCount : 1);
            }
        }

        private static void ReadBoosters(FastVaultReader br, BoosterConfig boosters)
        {
            if (!br.ReadBoolean()) return;

            int rainbowCount = br.ReadInt32();
            int count = br.ReadInt32();
            var parsed = new BoosterDefinition[count];
            for (int i = 0; i < count; i++)
            {
                parsed[i] = new BoosterDefinition
                {
                    id = (BoosterId)br.ReadInt32(),
                    displayName = br.ReadString(),
                    description = br.ReadString(),
                    unlockLevel = br.ReadInt32(),
                    gemPrice = br.ReadInt32(),
                    unlockGift = br.ReadInt32(),
                    targetKind = (BoosterTargetKind)br.ReadInt32(),
                    targetCount = br.ReadInt32()
                };
            }

            if (boosters == null) return;

            // Preserve existing Sprite references matched by id or index
            var oldDefs = boosters.boosters;
            if (oldDefs != null)
            {
                for (int i = 0; i < parsed.Length; i++)
                {
                    BoosterDefinition matched = null;
                    for (int j = 0; j < oldDefs.Length; j++)
                    {
                        if (oldDefs[j] != null && oldDefs[j].id == parsed[i].id)
                        {
                            matched = oldDefs[j];
                            break;
                        }
                    }
                    if (matched == null && i < oldDefs.Length) matched = oldDefs[i];
                    if (matched != null)
                    {
                        parsed[i].icon = matched.icon;
                        parsed[i].banner = matched.banner;
                    }
                }
            }

            boosters.rainbowFishCount = rainbowCount;
            boosters.boosters = parsed;
        }

        private static void WriteFishCollection(BinaryWriter bw, FishCollectionConfig fishCfg)
        {
            bw.Write(fishCfg != null);
            if (fishCfg == null) return;

            bw.Write(fishCfg.maxBlessingSteps);
            bw.Write(fishCfg.maxSummonedFish);
            bw.Write(fishCfg.gemBonusPercentPerFish);
            bw.Write(fishCfg.maxTotalGemBonusPercent);

            int count = fishCfg.fishList != null ? fishCfg.fishList.Count : 0;
            bw.Write(count);
            for (int i = 0; i < count; i++)
            {
                var f = fishCfg.fishList[i];
                bw.Write(f != null ? f.id : i);
                WriteSafeString(bw, f != null ? f.code : string.Empty);
                WriteSafeString(bw, f != null ? f.combo : string.Empty);
                WriteSafeString(bw, f != null ? f.rainbowPalette : string.Empty);
                WriteSafeString(bw, f != null ? f.displayName : string.Empty);
                WriteSafeString(bw, f != null ? f.title : string.Empty);
                bw.Write(f != null ? f.koiColor.a : (byte)0);
                bw.Write(f != null ? f.koiColor.b : (byte)0);
                bw.Write(f != null ? f.unlockLevel : 1);
                WriteSafeString(bw, f != null ? f.description : string.Empty);
                bw.Write(f != null ? f.rewardGems : 0);
                bw.Write(f != null ? f.graftingRate : 50);
                bw.Write(f != null ? f.graftingCostGems : 0);
            }
        }

        private static void ReadFishCollection(FastVaultReader br, FishCollectionConfig fishCfg)
        {
            if (!br.ReadBoolean()) return;

            int maxBlessSteps = Mathf.Max(1, br.ReadInt32());
            int maxSummoned = Mathf.Max(1, br.ReadInt32());
            int gemPerFish = Mathf.Max(0, br.ReadInt32());
            int maxTotalGem = Mathf.Max(0, br.ReadInt32());
            int count = br.ReadInt32();
            var list = new List<FishDefinition>(count);
            for (int i = 0; i < count; i++)
            {
                var def = new FishDefinition
                {
                    id = br.ReadInt32(),
                    code = br.ReadString(),
                    combo = br.ReadString(),
                    rainbowPalette = br.ReadString(),
                    displayName = br.ReadString(),
                    title = br.ReadString(),
                    koiColor = new KoiColor { a = br.ReadByte(), b = br.ReadByte() },
                    unlockLevel = br.ReadInt32(),
                    description = br.ReadString(),
                    rewardGems = br.ReadInt32(),
                    graftingRate = br.ReadInt32(),
                    graftingCostGems = br.ReadInt32()
                };
                list.Add(def);
            }

            if (fishCfg == null) return;

            // Preserve customSprite references matched by id
            if (fishCfg.fishList != null && fishCfg.fishList.Count > 0)
            {
                var existingSprites = new Dictionary<int, Sprite>(fishCfg.fishList.Count);
                for (int i = 0; i < fishCfg.fishList.Count; i++)
                {
                    var old = fishCfg.fishList[i];
                    if (old != null && old.customSprite != null)
                    {
                        existingSprites[old.id] = old.customSprite;
                    }
                }

                for (int i = 0; i < list.Count; i++)
                {
                    if (existingSprites.TryGetValue(list[i].id, out var spr))
                    {
                        list[i].customSprite = spr;
                    }
                }
            }

            fishCfg.maxBlessingSteps = maxBlessSteps;
            fishCfg.maxSummonedFish = maxSummoned;
            fishCfg.gemBonusPercentPerFish = gemPerFish;
            fishCfg.maxTotalGemBonusPercent = maxTotalGem;
            fishCfg.fishList = list;
            fishCfg.InvalidateCache();
        }

        private static void WriteProfile(BinaryWriter bw, ProfileConfig profile)
        {
            bw.Write(profile != null);
            if (profile == null) return;

            WriteSafeString(bw, profile.supportId);
            bw.Write(profile.maxNameLength);
            WriteSafeString(bw, profile.defaultPlayerName);
            int count = profile.avatars != null ? profile.avatars.Length : 0;
            bw.Write(count);
            for (int i = 0; i < count; i++)
            {
                var a = profile.avatars[i];
                bw.Write(a != null ? a.index : i);
                WriteSafeString(bw, a != null ? a.displayName : string.Empty);
                bw.Write(a != null ? (int)a.lockKind : 0);
                bw.Write(a != null ? a.gemCost : 0);
            }
        }

        private static void ReadProfile(FastVaultReader br, ProfileConfig profile)
        {
            if (!br.ReadBoolean()) return;

            string supportId = br.ReadString();
            int maxLen = Mathf.Max(4, br.ReadInt32());
            string defName = br.ReadString();
            int count = br.ReadInt32();
            var avatars = new ProfileConfig.AvatarEntry[count];
            for (int i = 0; i < count; i++)
            {
                avatars[i] = new ProfileConfig.AvatarEntry
                {
                    index = br.ReadInt32(),
                    displayName = br.ReadString(),
                    lockKind = (CarpFlow.Core.AvatarLockKind)br.ReadInt32(),
                    gemCost = br.ReadInt32()
                };
            }

            if (profile == null) return;
            profile.supportId = supportId;
            profile.maxNameLength = maxLen;
            profile.defaultPlayerName = defName;
            profile.avatars = avatars;
        }

        private static void WriteMetaProgression(BinaryWriter bw, MetaProgressionConfig meta)
        {
            bw.Write(meta != null);
            if (meta == null) return;

            bw.Write(meta.levelsPerChapter);
            int chCount = meta.chapterNames != null ? meta.chapterNames.Length : 0;
            bw.Write(chCount);
            for (int i = 0; i < chCount; i++) WriteSafeString(bw, meta.chapterNames[i]);

            WriteSafeString(bw, meta.leagueTitle);
            WriteSafeString(bw, meta.leagueSubtitle);
            WriteSafeString(bw, meta.globalTitle);
            WriteSafeString(bw, meta.globalSubtitle);
            bw.Write(meta.leagueTopCount);
            bw.Write(meta.globalTopCount);
            bw.Write(meta.challengeStageCount);
            bw.Write(meta.challengeChestRewardGems);
            bw.Write(meta.mapUnlockLevel);
            bw.Write(meta.dailyTaskUnlockLevel);
            bw.Write(meta.luckySpinUnlockLevel);
            bw.Write(meta.koiDexUnlockLevel);
            bw.Write(meta.leagueUnlockLevel);
        }

        private static void ReadMetaProgression(FastVaultReader br, MetaProgressionConfig meta)
        {
            if (!br.ReadBoolean()) return;

            int levelsPerChapter = Mathf.Max(1, br.ReadInt32());
            int chCount = br.ReadInt32();
            var chNames = new string[chCount];
            for (int i = 0; i < chCount; i++) chNames[i] = br.ReadString();

            string leagueTitle = br.ReadString();
            string leagueSubtitle = br.ReadString();
            string globalTitle = br.ReadString();
            string globalSubtitle = br.ReadString();
            int leagueTopCount = Mathf.Max(10, br.ReadInt32());
            int globalTopCount = Mathf.Max(10, br.ReadInt32());
            int challengeStageCount = Mathf.Max(1, br.ReadInt32());
            int challengeChestRewardGems = Mathf.Max(0, br.ReadInt32());
            int mapUnlockLevel = Mathf.Max(1, br.ReadInt32());
            int dailyTaskUnlockLevel = Mathf.Max(1, br.ReadInt32());
            int luckySpinUnlockLevel = Mathf.Max(1, br.ReadInt32());
            int koiDexUnlockLevel = Mathf.Max(1, br.ReadInt32());
            int leagueUnlockLevel = Mathf.Max(1, br.ReadInt32());

            if (meta == null) return;
            meta.levelsPerChapter = levelsPerChapter;
            meta.chapterNames = chNames;
            meta.leagueTitle = leagueTitle;
            meta.leagueSubtitle = leagueSubtitle;
            meta.globalTitle = globalTitle;
            meta.globalSubtitle = globalSubtitle;
            meta.leagueTopCount = leagueTopCount;
            meta.globalTopCount = globalTopCount;
            meta.challengeStageCount = challengeStageCount;
            meta.challengeChestRewardGems = challengeChestRewardGems;
            meta.mapUnlockLevel = mapUnlockLevel;
            meta.dailyTaskUnlockLevel = dailyTaskUnlockLevel;
            meta.luckySpinUnlockLevel = luckySpinUnlockLevel;
            meta.koiDexUnlockLevel = koiDexUnlockLevel;
            meta.leagueUnlockLevel = leagueUnlockLevel;
        }

        private static void WriteLevelDatabase(BinaryWriter bw, LevelDatabase db)
        {
            bw.Write(db != null);
            if (db == null) return;

            bw.Write(db.endlessTemplateRange.x);
            bw.Write(db.endlessTemplateRange.y);

            int levelCount = db.levels != null ? db.levels.Count : 0;
            bw.Write(levelCount);
            for (int i = 0; i < levelCount; i++)
            {
                WriteLevelDefinition(bw, db.levels[i]);
            }
        }

        private static void ReadLevelDatabase(FastVaultReader br, LevelDatabase db)
        {
            if (!br.ReadBoolean()) return;

            int rangeX = br.ReadInt32();
            int rangeY = br.ReadInt32();
            int levelCount = br.ReadInt32();

            var oldLevels = db != null && db.levels != null ? db.levels : null;
            var hydratedLevels = db != null ? new List<LevelDefinition>(levelCount) : null;

            for (int i = 0; i < levelCount; i++)
            {
                LevelDefinition target = null;
                if (db != null)
                {
                    target = (oldLevels != null && i < oldLevels.Count && oldLevels[i] != null)
                        ? oldLevels[i]
                        : ScriptableObject.CreateInstance<LevelDefinition>();
                    hydratedLevels.Add(target);
                }

                ReadLevelDefinition(br, target);
            }

            if (db == null) return;
            db.endlessTemplateRange = new Vector2Int(rangeX, rangeY);
            db.levels = hydratedLevels;
        }

        private static void WriteLevelDefinition(BinaryWriter bw, LevelDefinition def)
        {
            bw.Write(def != null);
            if (def == null) return;

            bw.Write(def.levelNumber);
            bw.Write((int)def.difficulty);
            bw.Write(def.pondCapacity);
            bw.Write(def.slotCount);
            bw.Write(def.rewardGems);
            WriteSafeString(bw, def.designNote);

            int taskCount = def.tasks != null ? def.tasks.Count : 0;
            bw.Write(taskCount);
            for (int i = 0; i < taskCount; i++)
            {
                var t = def.tasks[i];
                bw.Write(t != null ? t.color.a : (byte)0);
                bw.Write(t != null ? t.color.b : (byte)0);
                bw.Write(t != null ? t.count : 0);
            }

            int laneCount = def.lanes != null ? def.lanes.Count : 0;
            bw.Write(laneCount);
            for (int i = 0; i < laneCount; i++)
            {
                var lane = def.lanes[i];
                bw.Write(lane != null ? lane.caveCount : 0);
                bw.Write(lane != null ? lane.caveFrontCount : 0);
                bw.Write(lane != null ? lane.bambooTask : -1);
                bw.Write(lane != null ? lane.jadeSluiceState : 0);

                int fishCount = lane != null && lane.fish != null ? lane.fish.Count : 0;
                bw.Write(fishCount);
                for (int f = 0; f < fishCount; f++)
                {
                    var spec = lane.fish[f];
                    bw.Write(spec != null ? spec.color.a : (byte)0);
                    bw.Write(spec != null ? spec.color.b : (byte)0);
                    bw.Write(spec != null && spec.cloud);
                    bw.Write(spec != null ? spec.magneticSchoolCount : 0);
                    bw.Write(spec != null && spec.resonanceBubble);
                }
            }

            var gen = def.gen ?? new LevelGenParams();
            bw.Write(gen.seed);
            bw.Write(gen.fishCount);
            bw.Write(gen.slots);
            bw.Write(gen.lanes);
            bw.Write(gen.monoColors);
            bw.Write(gen.biColorKinds);
            bw.Write(gen.biColorShare);
            bw.Write(gen.taskMin);
            bw.Write(gen.taskMax);
            bw.Write(gen.noise);
            bw.Write(gen.maxWait);
            bw.Write(gen.clouds);
            bw.Write(gen.caves);
            bw.Write(gen.caveSize);
            bw.Write(gen.bamboos);
            bw.Write(gen.magneticSchools);
            bw.Write(gen.jadeSluices);
            bw.Write(gen.resonanceBubbles);
            bw.Write(gen.capacity);
        }

        private static void ReadLevelDefinition(FastVaultReader br, LevelDefinition target)
        {
            if (!br.ReadBoolean()) return;

            int levelNumber = br.ReadInt32();
            LevelDifficulty difficulty = (LevelDifficulty)br.ReadInt32();
            int pondCapacity = br.ReadInt32();
            int slotCount = br.ReadInt32();
            int rewardGems = br.ReadInt32();
            string designNote = br.ReadString();

            int taskCount = br.ReadInt32();
            var tasks = target != null ? new List<TaskSpec>(taskCount) : null;
            for (int i = 0; i < taskCount; i++)
            {
                byte ca = br.ReadByte();
                byte cb = br.ReadByte();
                int cnt = br.ReadInt32();
                if (tasks != null)
                {
                    tasks.Add(new TaskSpec
                    {
                        color = new KoiColor { a = ca, b = cb },
                        count = cnt
                    });
                }
            }

            int laneCount = br.ReadInt32();
            var lanes = target != null ? new List<LaneSpec>(laneCount) : null;
            for (int i = 0; i < laneCount; i++)
            {
                int caveCount = br.ReadInt32();
                int caveFrontCount = br.ReadInt32();
                int bambooTask = br.ReadInt32();
                int jadeSluice = br.ReadInt32();
                int fishCount = br.ReadInt32();
                var fishList = target != null ? new List<FishSpec>(fishCount) : null;

                for (int f = 0; f < fishCount; f++)
                {
                    byte fa = br.ReadByte();
                    byte fb = br.ReadByte();
                    bool cloud = br.ReadBoolean();
                    int mag = br.ReadInt32();
                    bool res = br.ReadBoolean();
                    if (fishList != null)
                    {
                        fishList.Add(new FishSpec
                        {
                            color = new KoiColor { a = fa, b = fb },
                            cloud = cloud,
                            magneticSchoolCount = mag,
                            resonanceBubble = res
                        });
                    }
                }

                if (lanes != null)
                {
                    lanes.Add(new LaneSpec
                    {
                        caveCount = caveCount,
                        caveFrontCount = caveFrontCount,
                        bambooTask = bambooTask,
                        jadeSluiceState = jadeSluice,
                        fish = fishList
                    });
                }
            }

            var gen = new LevelGenParams
            {
                seed = br.ReadInt32(),
                fishCount = br.ReadInt32(),
                slots = br.ReadInt32(),
                lanes = br.ReadInt32(),
                monoColors = br.ReadInt32(),
                biColorKinds = br.ReadInt32(),
                biColorShare = br.ReadSingle(),
                taskMin = br.ReadInt32(),
                taskMax = br.ReadInt32(),
                noise = br.ReadSingle(),
                maxWait = br.ReadInt32(),
                clouds = br.ReadInt32(),
                caves = br.ReadInt32(),
                caveSize = br.ReadInt32(),
                bamboos = br.ReadInt32(),
                magneticSchools = br.ReadInt32(),
                jadeSluices = br.ReadInt32(),
                resonanceBubbles = br.ReadInt32(),
                capacity = br.ReadInt32()
            };

            if (target == null) return;
            target.levelNumber = levelNumber;
            target.difficulty = difficulty;
            target.pondCapacity = pondCapacity;
            target.slotCount = slotCount;
            target.rewardGems = rewardGems;
            target.designNote = designNote;
            target.tasks = tasks;
            target.lanes = lanes;
            target.gen = gen;
        }

        private static void WriteLocalization(BinaryWriter bw, LocalizationDatabase locDb)
        {
            bw.Write(locDb != null);
            if (locDb == null) return;

            WriteSafeString(bw, locDb.DefaultLanguage);
            var entries = locDb.Entries;
            int count = entries != null ? entries.Count : 0;
            bw.Write(count);

            for (int i = 0; i < count; i++)
            {
                var entry = entries[i];
                WriteSafeString(bw, entry != null ? entry.key : string.Empty);
                int transCount = entry != null && entry.translations != null ? entry.translations.Count : 0;
                bw.Write(transCount);
                for (int t = 0; t < transCount; t++)
                {
                    var pair = entry.translations[t];
                    WriteSafeString(bw, pair != null ? pair.code : string.Empty);
                    WriteSafeString(bw, pair != null ? pair.text : string.Empty);
                }
            }
        }

        private static void ReadLocalization(FastVaultReader br, LocalizationDatabase locDb)
        {
            if (!br.ReadBoolean()) return;

            string defaultLang = br.ReadString();
            int count = br.ReadInt32();
            var hydrated = locDb != null ? new List<LocalizedStringEntry>(count) : null;

            for (int i = 0; i < count; i++)
            {
                string key = br.ReadString();
                int transCount = br.ReadInt32();
                var pairs = locDb != null ? new List<LanguageTextPair>(transCount) : null;

                for (int t = 0; t < transCount; t++)
                {
                    string code = br.ReadLangCode();
                    string text = br.ReadString();
                    if (pairs != null)
                    {
                        pairs.Add(new LanguageTextPair { code = code, text = text });
                    }
                }

                if (hydrated != null)
                {
                    hydrated.Add(new LocalizedStringEntry { key = key, translations = pairs });
                }
            }

            if (locDb != null)
            {
                locDb.ReplaceEntriesForVault(hydrated, defaultLang);
            }
        }

        // ── Primitive Helpers ────────────────────────────────────────────────

        private static void WriteSafeString(BinaryWriter bw, string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                bw.Write(0);
                return;
            }
            byte[] utf8 = System.Text.Encoding.UTF8.GetBytes(value);
            bw.Write(utf8.Length);
            bw.Write(utf8);
        }

        private static void WriteColor(BinaryWriter bw, Color c)
        {
            bw.Write(c.r);
            bw.Write(c.g);
            bw.Write(c.b);
            bw.Write(c.a);
        }

        private static Color ReadColor(FastVaultReader br)
        {
            return new Color(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        }

        private static void WriteReward(BinaryWriter bw, Reward r)
        {
            bw.Write((int)r.type);
            bw.Write(r.amount);
            bw.Write(r.weight);
        }

        private static Reward ReadReward(FastVaultReader br)
        {
            return new Reward((RewardType)br.ReadInt32(), br.ReadInt32(), br.ReadSingle());
        }

        private static void WriteRewardArray(BinaryWriter bw, Reward[] rewards)
        {
            int count = rewards != null ? rewards.Length : 0;
            bw.Write(count);
            for (int i = 0; i < count; i++)
            {
                WriteReward(bw, rewards[i]);
            }
        }

        private static Reward[] ReadRewardArray(FastVaultReader br)
        {
            int count = br.ReadInt32();
            if (count <= 0) return Array.Empty<Reward>();
            var arr = new Reward[count];
            for (int i = 0; i < count; i++)
            {
                arr[i] = ReadReward(br);
            }
            return arr;
        }

        private sealed class FastVaultReader
        {
            private readonly byte[] _buf;
            private readonly int _limit;
            internal int Position;

            internal FastVaultReader(byte[] buf, int length)
            {
                _buf = buf;
                _limit = length;
                Position = 0;
            }

            internal byte ReadByte() => _buf[Position++];
            internal bool ReadBoolean() => _buf[Position++] != 0;

            internal ushort ReadUInt16()
            {
                int p = Position;
                Position = p + 2;
                return (ushort)(_buf[p] | (_buf[p + 1] << 8));
            }

            internal int ReadInt32()
            {
                int p = Position;
                Position = p + 4;
                return _buf[p] | (_buf[p + 1] << 8) | (_buf[p + 2] << 16) | (_buf[p + 3] << 24);
            }

            internal uint ReadUInt32() => (uint)ReadInt32();
            internal float ReadSingle() => BitConverter.Int32BitsToSingle(ReadInt32());

            internal string ReadString()
            {
                int len = ReadInt32();
                if (len == 0) return string.Empty;
                int p = Position;
                Position = p + len;
                if (len < 0 || p + len > _limit) throw new EndOfStreamException();
                return System.Text.Encoding.UTF8.GetString(_buf, p, len);
            }

            internal string ReadLangCode()
            {
                int len = ReadInt32();
                if (len == 0) return string.Empty;
                int p = Position;
                Position = p + len;
                if (len < 0 || p + len > _limit) throw new EndOfStreamException();

                if (len == 2)
                {
                    byte b0 = _buf[p];
                    byte b1 = _buf[p + 1];
                    if (b0 == (byte)'e' && b1 == (byte)'n') return "en";
                    if (b0 == (byte)'v' && b1 == (byte)'i') return "vi";
                    if (b0 == (byte)'k' && b1 == (byte)'o') return "ko";
                    if (b0 == (byte)'j' && b1 == (byte)'a') return "ja";
                    if (b0 == (byte)'z' && b1 == (byte)'h') return "zh";
                }

                return System.Text.Encoding.UTF8.GetString(_buf, p, len);
            }
        }
    }
}
