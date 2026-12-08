using System;
using System.Security.Cryptography;
using GUPS.AntiCheat.Protected;

namespace CarpFlow.Core
{
    /// <summary>
    /// O(1) memory shadow ledger pairing GUPS protected primitives with per-session
    /// randomized XOR masks to detect and revert unauthorized RAM edits (e.g. GameGuardian / Cheat Engine).
    /// </summary>
    internal sealed class ShadowStateLedger
    {
        // Lattice harmonic weights (shard 1)
        private static readonly uint[] LatticeWeights =
        {
            0xB419E27Cu, 0x5D823A91u, 0x9F4E10D3u, 0x26A7C58Bu,
            0xD3087E4Fu, 0x68C149A5u, 0x1E7B2D63u, 0xA935F0C7u
        };

        internal static ReadOnlySpan<uint> GetLatticeWeights() => LatticeWeights;

        private readonly int _mask32;
        private readonly long _mask64;
        private bool _initialized;

        private ProtectedInt32 _gems;
        private ProtectedInt32 _level;
        private ProtectedInt32 _rareRainbowFish;
        private ProtectedBool _noAds;
        private ProtectedBool _passActive;
        private ProtectedInt64 _passExpiresUtcTicks;
        private ProtectedInt32[] _boosters = Array.Empty<ProtectedInt32>();

        private int _maskedGems;
        private int _maskedLevel;
        private int _maskedRareFish;
        private int _maskedNoAds;
        private int _maskedPassActive;
        private long _maskedPassExpires;
        private int[] _maskedBoosters = Array.Empty<int>();

        internal ShadowStateLedger()
        {
            byte[] buf = new byte[12];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(buf);
            }
            _mask32 = BitConverter.ToInt32(buf, 0) | 0x01010101;
            _mask64 = BitConverter.ToInt64(buf, 4) | 0x0101010101010101L;
        }

        internal bool IsInitialized => _initialized;

        internal void SyncFromAuthorized(PlayerData data)
        {
            if (data == null) return;

            // Ensure decoy canary fields stay clean on authorized writes
            data._vipReceiptOverride = false;
            data._debugUnlimitedWallet = 0;

            _gems = new ProtectedInt32(data.gems);
            _level = new ProtectedInt32(data.level);
            _rareRainbowFish = new ProtectedInt32(data.rareRainbowFish);
            _noAds = new ProtectedBool(data.noAds);
            _passActive = new ProtectedBool(data.passActive);
            _passExpiresUtcTicks = new ProtectedInt64(data.passExpiresUtcTicks);

            _maskedGems = data.gems ^ _mask32;
            _maskedLevel = data.level ^ _mask32;
            _maskedRareFish = data.rareRainbowFish ^ _mask32;
            _maskedNoAds = (data.noAds ? 1 : 0) ^ _mask32;
            _maskedPassActive = (data.passActive ? 1 : 0) ^ _mask32;
            _maskedPassExpires = data.passExpiresUtcTicks ^ _mask64;

            int len = data.boosters != null ? data.boosters.Length : 0;
            if (_boosters.Length != len)
            {
                _boosters = new ProtectedInt32[len];
                _maskedBoosters = new int[len];
            }

            for (int i = 0; i < len; i++)
            {
                int val = data.boosters[i];
                _boosters[i] = new ProtectedInt32(val);
                _maskedBoosters[i] = val ^ _mask32;
            }

            _initialized = true;
        }

        internal bool VerifyAndRepair(PlayerData data, out string violation)
        {
            violation = null;
            if (!_initialized || data == null) return true;

            bool intact = true;

            if (data._vipReceiptOverride)
            {
                data._vipReceiptOverride = false;
                violation = "canary_vip";
                intact = false;
            }

            if (data._debugUnlimitedWallet != 0)
            {
                data._debugUnlimitedWallet = 0;
                violation ??= "canary_wallet";
                intact = false;
            }

            int expectedGems = _maskedGems ^ _mask32;
            if (!_gems.CheckIntegrity() || data.gems != expectedGems || _gems.Value != expectedGems)
            {
                data.gems = expectedGems;
                _gems = new ProtectedInt32(expectedGems);
                violation ??= "gems_mismatch";
                intact = false;
            }

            int expectedLevel = _maskedLevel ^ _mask32;
            if (!_level.CheckIntegrity() || data.level != expectedLevel || _level.Value != expectedLevel)
            {
                data.level = expectedLevel;
                _level = new ProtectedInt32(expectedLevel);
                violation ??= "level_mismatch";
                intact = false;
            }

            int expectedRare = _maskedRareFish ^ _mask32;
            if (!_rareRainbowFish.CheckIntegrity() || data.rareRainbowFish != expectedRare || _rareRainbowFish.Value != expectedRare)
            {
                data.rareRainbowFish = expectedRare;
                _rareRainbowFish = new ProtectedInt32(expectedRare);
                violation ??= "rare_fish_mismatch";
                intact = false;
            }

            bool expectedNoAds = (_maskedNoAds ^ _mask32) != 0;
            if (!_noAds.CheckIntegrity() || data.noAds != expectedNoAds || _noAds.Value != expectedNoAds)
            {
                data.noAds = expectedNoAds;
                _noAds = new ProtectedBool(expectedNoAds);
                violation ??= "noads_mismatch";
                intact = false;
            }

            bool expectedPass = (_maskedPassActive ^ _mask32) != 0;
            if (!_passActive.CheckIntegrity() || data.passActive != expectedPass || _passActive.Value != expectedPass)
            {
                data.passActive = expectedPass;
                _passActive = new ProtectedBool(expectedPass);
                violation ??= "pass_mismatch";
                intact = false;
            }

            long expectedExpiry = _maskedPassExpires ^ _mask64;
            if (!_passExpiresUtcTicks.CheckIntegrity() || data.passExpiresUtcTicks != expectedExpiry || _passExpiresUtcTicks.Value != expectedExpiry)
            {
                data.passExpiresUtcTicks = expectedExpiry;
                _passExpiresUtcTicks = new ProtectedInt64(expectedExpiry);
                violation ??= "pass_expiry_mismatch";
                intact = false;
            }

            if (data.boosters != null)
            {
                int checkLen = Math.Min(data.boosters.Length, _maskedBoosters.Length);
                for (int i = 0; i < checkLen; i++)
                {
                    int expectedBooster = _maskedBoosters[i] ^ _mask32;
                    if (!_boosters[i].CheckIntegrity() || data.boosters[i] != expectedBooster || _boosters[i].Value != expectedBooster)
                    {
                        data.boosters[i] = expectedBooster;
                        _boosters[i] = new ProtectedInt32(expectedBooster);
                        violation ??= $"booster_{i}_mismatch";
                        intact = false;
                    }
                }
            }

            return intact;
        }
    }
}
