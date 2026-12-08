using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace CarpFlow.Internal
{
    /// <summary>
    /// Procedural 2D pond wave harmonic synthesizer and normal-map LUT sampler.
    /// Generates deterministic sub-pixel phase perturbations for fluid surface look-up tables.
    /// </summary>
    internal static class PondFluidLutSynthesizer
    {
        internal const int HeaderSize = 64;
        internal const int TagSize = 32;

        // Harmonic lattice coefficients (shard 0) for wave advection field
        private static readonly uint[] HarmonicWeightsA =
        {
            0x7A4D91E3u, 0xC28B5F17u, 0x39E6A40Du, 0xF1528C6Bu,
            0x8D07E3A9u, 0x46B912F5u, 0xE5C37821u, 0x1F9A64D7u
        };

        /// <summary>
        /// Derives an 8-word harmonic coefficient vector from split wave-table shards and domain context.
        /// </summary>
        internal static void ResolveHarmonicTable(Span<uint> tableOut8, uint contextSalt, ReadOnlySpan<byte> domainSalt)
        {
            ReadOnlySpan<uint> shardA = HarmonicWeightsA;
            ReadOnlySpan<uint> shardB = CarpFlow.Core.ShadowStateLedger.GetLatticeWeights();
            ReadOnlySpan<uint> shardC = VaultDataHydrator.GetFluxCoefficients();

            Span<uint> mix = stackalloc uint[16];
            mix[0] = 0xA83B14C2u ^ 0xC94B6CA7u;
            mix[1] = 0x7F129803u ^ 0x4C32FC6Du;
            mix[2] = 0x5184D309u ^ 0x28E6FE3Bu;
            mix[3] = 0x9247B1E6u ^ 0xF967D492u;

            for (int i = 0; i < 8; i++)
            {
                uint combined = shardA[i] ^ RotateLeft(shardB[i], (i * 5 + 3) & 31);
                combined = unchecked(combined + RotateLeft(shardC[i], (i * 11 + 7) & 31));
                mix[4 + i] = combined ^ unchecked(contextSalt * (uint)(0x9E3779B1u + i * 0x85EBCA77u));
            }

            uint d0 = 0x5F3759DFu;
            uint d1 = 0x243F6A88u;
            uint d2 = 0x85A308D3u;
            uint d3 = contextSalt ^ 0x13198A2Eu;

            for (int i = 0; i < domainSalt.Length; i++)
            {
                uint b = domainSalt[i];
                switch (i & 3)
                {
                    case 0: d0 = RotateLeft(d0 ^ (b * 0x01000193u), 7); break;
                    case 1: d1 = unchecked(d1 + (b * 0x9E3779B9u)); d1 = RotateLeft(d1, 11); break;
                    case 2: d2 = RotateLeft(d2 ^ unchecked(b * 0x85EBCA6Bu), 13); break;
                    case 3: d3 = unchecked(d3 ^ (b * 0xC2B2AE35u)); d3 = RotateLeft(d3, 17); break;
                }
            }

            mix[12] = d0;
            mix[13] = d1;
            mix[14] = d2;
            mix[15] = d3;

            Span<uint> working = stackalloc uint[16];
            mix.CopyTo(working);

            for (int r = 0; r < 6; r++)
            {
                StepAdvectionQuarter(ref working[0], ref working[4], ref working[8], ref working[12]);
                StepAdvectionQuarter(ref working[1], ref working[5], ref working[9], ref working[13]);
                StepAdvectionQuarter(ref working[2], ref working[6], ref working[10], ref working[14]);
                StepAdvectionQuarter(ref working[3], ref working[7], ref working[11], ref working[15]);
                StepAdvectionQuarter(ref working[0], ref working[5], ref working[10], ref working[15]);
                StepAdvectionQuarter(ref working[1], ref working[6], ref working[11], ref working[12]);
                StepAdvectionQuarter(ref working[2], ref working[7], ref working[8], ref working[13]);
                StepAdvectionQuarter(ref working[3], ref working[4], ref working[9], ref working[14]);
            }

            for (int i = 0; i < 8; i++)
            {
                tableOut8[i] = unchecked(working[i] + working[i + 8] + mix[4 + i]);
            }
        }

        /// <summary>
        /// Zero-allocation bidirectional counter-mode stream transform supporting random byte-offset seeking.
        /// </summary>
        internal static void TransformWaveSpan(Span<byte> data, ReadOnlySpan<uint> table8, ReadOnlySpan<uint> phaseNonce3, long byteOffset, uint baseCounter = 1u)
        {
            if (data.IsEmpty) return;

            const uint c0 = 0xA83B14C2u ^ 0xC94B6CA7u;
            const uint c1 = 0x7F129803u ^ 0x4C32FC6Du;
            const uint c2 = 0x5184D309u ^ 0x28E6FE3Bu;
            const uint c3 = 0x9247B1E6u ^ 0xF967D492u;

            uint k0 = table8[0], k1 = table8[1], k2 = table8[2], k3 = table8[3];
            uint k4 = table8[4], k5 = table8[5], k6 = table8[6], k7 = table8[7];
            uint n0 = phaseNonce3[0], n1 = phaseNonce3[1], n2 = phaseNonce3[2];

            long cursor = byteOffset;
            int dataPos = 0;

            if (BitConverter.IsLittleEndian && (cursor & 63) == 0 && data.Length >= 64)
            {
                int alignedBlocks = data.Length >> 6;
                int alignedBytes = alignedBlocks << 6;
                Span<uint> allWords = MemoryMarshal.Cast<byte, uint>(data.Slice(0, alignedBytes));
                for (int b = 0; b < alignedBlocks; b++)
                {
                    uint counter = unchecked(baseCounter + (uint)(cursor >> 6));
                    TransformBlockWordsXor(c0, c1, c2, c3, k0, k1, k2, k3, k4, k5, k6, k7, counter, n0, n1, n2, allWords.Slice(b << 4, 16));
                    dataPos += 64;
                    cursor += 64;
                }
            }

            if (dataPos >= data.Length) return;

            Span<uint> ksWords = stackalloc uint[16];
            Span<byte> blockBytes = stackalloc byte[64];

            while (dataPos < data.Length)
            {
                uint counter = unchecked(baseCounter + (uint)(cursor >> 6));
                int intra = (int)(cursor & 63);

                ComputeBlockWords(c0, c1, c2, c3, k0, k1, k2, k3, k4, k5, k6, k7, counter, n0, n1, n2, ksWords);

                if (BitConverter.IsLittleEndian && intra == 0 && (data.Length - dataPos) >= 64)
                {
                    Span<uint> dstWords = MemoryMarshal.Cast<byte, uint>(data.Slice(dataPos, 64));
                    dstWords[0] ^= ksWords[0]; dstWords[1] ^= ksWords[1];
                    dstWords[2] ^= ksWords[2]; dstWords[3] ^= ksWords[3];
                    dstWords[4] ^= ksWords[4]; dstWords[5] ^= ksWords[5];
                    dstWords[6] ^= ksWords[6]; dstWords[7] ^= ksWords[7];
                    dstWords[8] ^= ksWords[8]; dstWords[9] ^= ksWords[9];
                    dstWords[10] ^= ksWords[10]; dstWords[11] ^= ksWords[11];
                    dstWords[12] ^= ksWords[12]; dstWords[13] ^= ksWords[13];
                    dstWords[14] ^= ksWords[14]; dstWords[15] ^= ksWords[15];
                    dataPos += 64;
                    cursor += 64;
                }
                else
                {
                    if (BitConverter.IsLittleEndian)
                    {
                        MemoryMarshal.AsBytes(ksWords).CopyTo(blockBytes);
                    }
                    else
                    {
                        for (int w = 0; w < 16; w++) WriteUInt32LE(blockBytes.Slice(w * 4, 4), ksWords[w]);
                    }

                    int take = Math.Min(64 - intra, data.Length - dataPos);
                    for (int i = 0; i < take; i++)
                    {
                        data[dataPos + i] ^= blockBytes[intra + i];
                    }

                    dataPos += take;
                    cursor += take;
                }
            }
        }

        /// <summary>
        /// Computes a 32-byte authenticated wave normal tag over header and payload slices.
        /// </summary>
        internal static void ComputeWaveNormalTag(ReadOnlySpan<byte> headerSlice, ReadOnlySpan<byte> payloadSlice, ReadOnlySpan<uint> table8, ReadOnlySpan<byte> domainTag, Span<byte> tagOut32)
        {
            byte[] payloadArr = !payloadSlice.IsEmpty ? payloadSlice.ToArray() : Array.Empty<byte>();
            ComputeWaveNormalTag(headerSlice, payloadArr, 0, payloadArr.Length, table8, domainTag, tagOut32);
        }

        internal static void ComputeWaveNormalTag(ReadOnlySpan<byte> headerSlice, byte[] payloadBytes, int payloadOffset, int payloadLength, ReadOnlySpan<uint> table8, ReadOnlySpan<byte> domainTag, Span<byte> tagOut32)
        {
            Span<byte> macKey = stackalloc byte[32];
            for (int i = 0; i < 8; i++)
            {
                WriteUInt32LE(macKey.Slice(i * 4, 4), table8[i] ^ 0x5C36A17Bu);
            }

            // Use byte[] key for IncrementalHash.CreateHMAC compatibility across .NET Standard 2.1
            byte[] keyArr = macKey.ToArray();
            try
            {
                using (var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, keyArr))
                {
                    if (!domainTag.IsEmpty) hmac.AppendData(domainTag.ToArray());
                    if (!headerSlice.IsEmpty) hmac.AppendData(headerSlice.ToArray());
                    if (payloadBytes != null && payloadLength > 0) hmac.AppendData(payloadBytes, payloadOffset, payloadLength);

                    byte[] digest = hmac.GetHashAndReset();
                    digest.AsSpan(0, TagSize).CopyTo(tagOut32);
                }
            }
            finally
            {
                Array.Clear(keyArr, 0, keyArr.Length);
            }
        }

        /// <summary>
        /// Constant-time comparison of two wave normal tags.
        /// </summary>
        internal static bool VerifyTag(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
        {
            int diff = a.Length ^ b.Length;
            int len = Math.Min(a.Length, b.Length);
            for (int i = 0; i < len; i++)
            {
                diff |= a[i] ^ b[i];
            }
            return diff == 0;
        }

        internal static void WriteHeader(
            Span<byte> header64,
            uint buildSalt,
            ReadOnlySpan<uint> nonce3,
            int payloadLength,
            uint flags,
            ReadOnlySpan<uint> table8,
            ReadOnlySpan<byte> payloadCipher,
            ReadOnlySpan<byte> domainTag)
        {
            // OpenType CFF font magic ("OTTO") + plausible sfnt table directory prefix
            header64[0] = 0x4F;
            header64[1] = 0x54;
            header64[2] = 0x54;
            header64[3] = 0x4F;
            header64[4] = 0x00;
            header64[5] = 0x06;
            header64[6] = 0x00;
            header64[7] = 0x20;

            WriteUInt32LE(header64.Slice(8, 4), buildSalt);
            WriteUInt32LE(header64.Slice(12, 4), nonce3[0]);
            WriteUInt32LE(header64.Slice(16, 4), nonce3[1]);
            WriteUInt32LE(header64.Slice(20, 4), nonce3[2]);
            WriteUInt32LE(header64.Slice(24, 4), (uint)payloadLength);
            WriteUInt32LE(header64.Slice(28, 4), flags ^ buildSalt);

            ComputeWaveNormalTag(header64.Slice(0, 32), payloadCipher, table8, domainTag, header64.Slice(32, TagSize));
        }

        internal static bool TryParseHeader(
            ReadOnlySpan<byte> header64,
            int totalLength,
            out uint buildSalt,
            out uint nonce0,
            out uint nonce1,
            out uint nonce2,
            out int payloadLength,
            out uint flags)
        {
            buildSalt = 0;
            nonce0 = 0;
            nonce1 = 0;
            nonce2 = 0;
            payloadLength = 0;
            flags = 0;

            if (header64.Length < HeaderSize) return false;
            if (header64[0] != 0x4F || header64[1] != 0x54 || header64[2] != 0x54 || header64[3] != 0x4F)
                return false;

            buildSalt = ReadUInt32LE(header64.Slice(8, 4));
            nonce0 = ReadUInt32LE(header64.Slice(12, 4));
            nonce1 = ReadUInt32LE(header64.Slice(16, 4));
            nonce2 = ReadUInt32LE(header64.Slice(20, 4));
            uint rawLen = ReadUInt32LE(header64.Slice(24, 4));
            flags = ReadUInt32LE(header64.Slice(28, 4)) ^ buildSalt;

            if (rawLen > (uint)(totalLength - HeaderSize)) return false;
            payloadLength = (int)rawLen;
            return true;
        }

        /// <summary>
        /// Decodes an obfuscated internal LUT identifier symbol without storing plain strings in metadata.
        /// </summary>
        internal static string DecodeLutSymbol(ReadOnlySpan<ushort> encoded, uint seed)
        {
            if (encoded.IsEmpty) return string.Empty;
            char[] chars = new char[encoded.Length];
            uint state = seed ^ 0xA5A55A5Au;
            for (int i = 0; i < encoded.Length; i++)
            {
                state = unchecked(state * 0x45D9F3Bu + 0x9E3779B9u + (uint)i);
                ushort mask = (ushort)((state >> 16) ^ (state & 0xFFFFu));
                chars[i] = (char)(encoded[i] ^ mask);
            }
            return new string(chars);
        }

#if UNITY_EDITOR
        internal static ushort[] EncodeLutSymbol(string plain, uint seed)
        {
            if (string.IsNullOrEmpty(plain)) return Array.Empty<ushort>();
            ushort[] encoded = new ushort[plain.Length];
            uint state = seed ^ 0xA5A55A5Au;
            for (int i = 0; i < plain.Length; i++)
            {
                state = unchecked(state * 0x45D9F3Bu + 0x9E3779B9u + (uint)i);
                ushort mask = (ushort)((state >> 16) ^ (state & 0xFFFFu));
                encoded[i] = (ushort)(plain[i] ^ mask);
            }
            return encoded;
        }
#endif

        internal static void FillRandomBytes(Span<byte> dst)
        {
            byte[] tmp = new byte[dst.Length];
            using (var rng = RandomNumberGenerator.Create())
            {
                rng.GetBytes(tmp);
            }
            tmp.AsSpan().CopyTo(dst);
        }

        internal static uint ReadUInt32LE(ReadOnlySpan<byte> src)
        {
            return (uint)src[0]
                 | ((uint)src[1] << 8)
                 | ((uint)src[2] << 16)
                 | ((uint)src[3] << 24);
        }

        internal static void WriteUInt32LE(Span<byte> dst, uint value)
        {
            dst[0] = (byte)value;
            dst[1] = (byte)(value >> 8);
            dst[2] = (byte)(value >> 16);
            dst[3] = (byte)(value >> 24);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ComputeBlockWords(
            uint i0, uint i1, uint i2, uint i3,
            uint i4, uint i5, uint i6, uint i7,
            uint i8, uint i9, uint i10, uint i11,
            uint i12, uint i13, uint i14, uint i15,
            Span<uint> outWords16)
        {
            uint x0 = i0, x1 = i1, x2 = i2, x3 = i3;
            uint x4 = i4, x5 = i5, x6 = i6, x7 = i7;
            uint x8 = i8, x9 = i9, x10 = i10, x11 = i11;
            uint x12 = i12, x13 = i13, x14 = i14, x15 = i15;

            unchecked
            {
                for (int r = 0; r < 10; r++)
                {
                    // Column rounds
                    x0 += x4; x12 ^= x0; x12 = (x12 << 16) | (x12 >> 16);
                    x8 += x12; x4 ^= x8; x4 = (x4 << 12) | (x4 >> 20);
                    x0 += x4; x12 ^= x0; x12 = (x12 << 8) | (x12 >> 24);
                    x8 += x12; x4 ^= x8; x4 = (x4 << 7) | (x4 >> 25);

                    x1 += x5; x13 ^= x1; x13 = (x13 << 16) | (x13 >> 16);
                    x9 += x13; x5 ^= x9; x5 = (x5 << 12) | (x5 >> 20);
                    x1 += x5; x13 ^= x1; x13 = (x13 << 8) | (x13 >> 24);
                    x9 += x13; x5 ^= x9; x5 = (x5 << 7) | (x5 >> 25);

                    x2 += x6; x14 ^= x2; x14 = (x14 << 16) | (x14 >> 16);
                    x10 += x14; x6 ^= x10; x6 = (x6 << 12) | (x6 >> 20);
                    x2 += x6; x14 ^= x2; x14 = (x14 << 8) | (x14 >> 24);
                    x10 += x14; x6 ^= x10; x6 = (x6 << 7) | (x6 >> 25);

                    x3 += x7; x15 ^= x3; x15 = (x15 << 16) | (x15 >> 16);
                    x11 += x15; x7 ^= x11; x7 = (x7 << 12) | (x7 >> 20);
                    x3 += x7; x15 ^= x3; x15 = (x15 << 8) | (x15 >> 24);
                    x11 += x15; x7 ^= x11; x7 = (x7 << 7) | (x7 >> 25);

                    // Diagonal rounds
                    x0 += x5; x15 ^= x0; x15 = (x15 << 16) | (x15 >> 16);
                    x10 += x15; x5 ^= x10; x5 = (x5 << 12) | (x5 >> 20);
                    x0 += x5; x15 ^= x0; x15 = (x15 << 8) | (x15 >> 24);
                    x10 += x15; x5 ^= x10; x5 = (x5 << 7) | (x5 >> 25);

                    x1 += x6; x12 ^= x1; x12 = (x12 << 16) | (x12 >> 16);
                    x11 += x12; x6 ^= x11; x6 = (x6 << 12) | (x6 >> 20);
                    x1 += x6; x12 ^= x1; x12 = (x12 << 8) | (x12 >> 24);
                    x11 += x12; x6 ^= x11; x6 = (x6 << 7) | (x6 >> 25);

                    x2 += x7; x13 ^= x2; x13 = (x13 << 16) | (x13 >> 16);
                    x8 += x13; x7 ^= x8; x7 = (x7 << 12) | (x7 >> 20);
                    x2 += x7; x13 ^= x2; x13 = (x13 << 8) | (x13 >> 24);
                    x8 += x13; x7 ^= x8; x7 = (x7 << 7) | (x7 >> 25);

                    x3 += x4; x14 ^= x3; x14 = (x14 << 16) | (x14 >> 16);
                    x9 += x14; x4 ^= x9; x4 = (x4 << 12) | (x4 >> 20);
                    x3 += x4; x14 ^= x3; x14 = (x14 << 8) | (x14 >> 24);
                    x9 += x14; x4 ^= x9; x4 = (x4 << 7) | (x4 >> 25);
                }

                outWords16[0] = x0 + i0; outWords16[1] = x1 + i1; outWords16[2] = x2 + i2; outWords16[3] = x3 + i3;
                outWords16[4] = x4 + i4; outWords16[5] = x5 + i5; outWords16[6] = x6 + i6; outWords16[7] = x7 + i7;
                outWords16[8] = x8 + i8; outWords16[9] = x9 + i9; outWords16[10] = x10 + i10; outWords16[11] = x11 + i11;
                outWords16[12] = x12 + i12; outWords16[13] = x13 + i13; outWords16[14] = x14 + i14; outWords16[15] = x15 + i15;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void TransformBlockWordsXor(
            uint i0, uint i1, uint i2, uint i3,
            uint i4, uint i5, uint i6, uint i7,
            uint i8, uint i9, uint i10, uint i11,
            uint i12, uint i13, uint i14, uint i15,
            Span<uint> dstWords16)
        {
            uint x0 = i0, x1 = i1, x2 = i2, x3 = i3;
            uint x4 = i4, x5 = i5, x6 = i6, x7 = i7;
            uint x8 = i8, x9 = i9, x10 = i10, x11 = i11;
            uint x12 = i12, x13 = i13, x14 = i14, x15 = i15;

            unchecked
            {
                for (int r = 0; r < 10; r++)
                {
                    x0 += x4; x12 ^= x0; x12 = (x12 << 16) | (x12 >> 16);
                    x8 += x12; x4 ^= x8; x4 = (x4 << 12) | (x4 >> 20);
                    x0 += x4; x12 ^= x0; x12 = (x12 << 8) | (x12 >> 24);
                    x8 += x12; x4 ^= x8; x4 = (x4 << 7) | (x4 >> 25);

                    x1 += x5; x13 ^= x1; x13 = (x13 << 16) | (x13 >> 16);
                    x9 += x13; x5 ^= x9; x5 = (x5 << 12) | (x5 >> 20);
                    x1 += x5; x13 ^= x1; x13 = (x13 << 8) | (x13 >> 24);
                    x9 += x13; x5 ^= x9; x5 = (x5 << 7) | (x5 >> 25);

                    x2 += x6; x14 ^= x2; x14 = (x14 << 16) | (x14 >> 16);
                    x10 += x14; x6 ^= x10; x6 = (x6 << 12) | (x6 >> 20);
                    x2 += x6; x14 ^= x2; x14 = (x14 << 8) | (x14 >> 24);
                    x10 += x14; x6 ^= x10; x6 = (x6 << 7) | (x6 >> 25);

                    x3 += x7; x15 ^= x3; x15 = (x15 << 16) | (x15 >> 16);
                    x11 += x15; x7 ^= x11; x7 = (x7 << 12) | (x7 >> 20);
                    x3 += x7; x15 ^= x3; x15 = (x15 << 8) | (x15 >> 24);
                    x11 += x15; x7 ^= x11; x7 = (x7 << 7) | (x7 >> 25);

                    x0 += x5; x15 ^= x0; x15 = (x15 << 16) | (x15 >> 16);
                    x10 += x15; x5 ^= x10; x5 = (x5 << 12) | (x5 >> 20);
                    x0 += x5; x15 ^= x0; x15 = (x15 << 8) | (x15 >> 24);
                    x10 += x15; x5 ^= x10; x5 = (x5 << 7) | (x5 >> 25);

                    x1 += x6; x12 ^= x1; x12 = (x12 << 16) | (x12 >> 16);
                    x11 += x12; x6 ^= x11; x6 = (x6 << 12) | (x6 >> 20);
                    x1 += x6; x12 ^= x1; x12 = (x12 << 8) | (x12 >> 24);
                    x11 += x12; x6 ^= x11; x6 = (x6 << 7) | (x6 >> 25);

                    x2 += x7; x13 ^= x2; x13 = (x13 << 16) | (x13 >> 16);
                    x8 += x13; x7 ^= x8; x7 = (x7 << 12) | (x7 >> 20);
                    x2 += x7; x13 ^= x2; x13 = (x13 << 8) | (x13 >> 24);
                    x8 += x13; x7 ^= x8; x7 = (x7 << 7) | (x7 >> 25);

                    x3 += x4; x14 ^= x3; x14 = (x14 << 16) | (x14 >> 16);
                    x9 += x14; x4 ^= x9; x4 = (x4 << 12) | (x4 >> 20);
                    x3 += x4; x14 ^= x3; x14 = (x14 << 8) | (x14 >> 24);
                    x9 += x14; x4 ^= x9; x4 = (x4 << 7) | (x4 >> 25);
                }

                dstWords16[0] ^= x0 + i0; dstWords16[1] ^= x1 + i1; dstWords16[2] ^= x2 + i2; dstWords16[3] ^= x3 + i3;
                dstWords16[4] ^= x4 + i4; dstWords16[5] ^= x5 + i5; dstWords16[6] ^= x6 + i6; dstWords16[7] ^= x7 + i7;
                dstWords16[8] ^= x8 + i8; dstWords16[9] ^= x9 + i9; dstWords16[10] ^= x10 + i10; dstWords16[11] ^= x11 + i11;
                dstWords16[12] ^= x12 + i12; dstWords16[13] ^= x13 + i13; dstWords16[14] ^= x14 + i14; dstWords16[15] ^= x15 + i15;
            }
        }

        private static void StepAdvectionQuarter(ref uint a, ref uint b, ref uint c, ref uint d)
        {
            a = unchecked(a + b); d = RotateLeft(d ^ a, 16);
            c = unchecked(c + d); b = RotateLeft(b ^ c, 12);
            a = unchecked(a + b); d = RotateLeft(d ^ a, 8);
            c = unchecked(c + d); b = RotateLeft(b ^ c, 7);
        }

        private static uint RotateLeft(uint value, int bits)
        {
            return (value << bits) | (value >> (32 - bits));
        }

        internal static byte[] GetUtf8Bytes(string s) => string.IsNullOrEmpty(s) ? Array.Empty<byte>() : Encoding.UTF8.GetBytes(s);
    }
}
