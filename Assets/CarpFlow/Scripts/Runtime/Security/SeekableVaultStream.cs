using System;
using System.IO;
using Unity.Collections;
using UnityEngine;

namespace CarpFlow.Internal
{
    /// <summary>
    /// Zero-copy seekable read-only stream backed by a Unity TextAsset's NativeArray&lt;byte&gt;
    /// (or a managed byte[] buffer). Decrypts only the requested window in-place via
    /// <see cref="PondFluidLutSynthesizer"/> without copying the whole vault onto the managed heap.
    /// </summary>
    internal sealed class SeekableVaultStream : Stream
    {
        private readonly NativeArray<byte> _nativeData;
        private readonly bool _hasNativeData;
        private readonly byte[] _managedData;
        private readonly int _payloadOffset;
        private readonly int _payloadLength;
        private readonly uint[] _table8 = new uint[8];
        private readonly uint[] _nonce3 = new uint[3];
        private long _position;
        private bool _disposed;

        internal uint BuildSalt { get; }
        internal uint Flags { get; }

        internal SeekableVaultStream(TextAsset asset, ReadOnlySpan<byte> domainSalt)
        {
            if (asset == null) throw new ArgumentNullException(nameof(asset));

            _nativeData = asset.GetData<byte>();
            _hasNativeData = true;
            int totalLen = _nativeData.Length;

            if (totalLen < PondFluidLutSynthesizer.HeaderSize)
                throw new InvalidDataException("Vault buffer too small.");

            Span<byte> header = stackalloc byte[PondFluidLutSynthesizer.HeaderSize];
            for (int i = 0; i < PondFluidLutSynthesizer.HeaderSize; i++)
                header[i] = _nativeData[i];

            if (!PondFluidLutSynthesizer.TryParseHeader(
                    header,
                    totalLen,
                    out uint buildSalt,
                    out uint n0,
                    out uint n1,
                    out uint n2,
                    out int payloadLen,
                    out uint flags))
            {
                throw new InvalidDataException("Invalid vault header.");
            }

            BuildSalt = buildSalt;
            Flags = flags;
            _payloadOffset = PondFluidLutSynthesizer.HeaderSize;
            _payloadLength = payloadLen;
            _nonce3[0] = n0;
            _nonce3[1] = n1;
            _nonce3[2] = n2;

            PondFluidLutSynthesizer.ResolveHarmonicTable(_table8, buildSalt, domainSalt);
        }

        internal SeekableVaultStream(byte[] rawBytes, ReadOnlySpan<byte> domainSalt)
        {
            if (rawBytes == null) throw new ArgumentNullException(nameof(rawBytes));
            if (rawBytes.Length < PondFluidLutSynthesizer.HeaderSize)
                throw new InvalidDataException("Vault buffer too small.");

            _managedData = rawBytes;
            _hasNativeData = false;

            if (!PondFluidLutSynthesizer.TryParseHeader(
                    rawBytes.AsSpan(0, PondFluidLutSynthesizer.HeaderSize),
                    rawBytes.Length,
                    out uint buildSalt,
                    out uint n0,
                    out uint n1,
                    out uint n2,
                    out int payloadLen,
                    out uint flags))
            {
                throw new InvalidDataException("Invalid vault header.");
            }

            BuildSalt = buildSalt;
            Flags = flags;
            _payloadOffset = PondFluidLutSynthesizer.HeaderSize;
            _payloadLength = payloadLen;
            _nonce3[0] = n0;
            _nonce3[1] = n1;
            _nonce3[2] = n2;

            PondFluidLutSynthesizer.ResolveHarmonicTable(_table8, buildSalt, domainSalt);
        }

        public override bool CanRead => !_disposed;
        public override bool CanSeek => !_disposed;
        public override bool CanWrite => false;
        public override long Length => _payloadLength;

        public override long Position
        {
            get => _position;
            set
            {
                if (value < 0 || value > _payloadLength)
                    throw new ArgumentOutOfRangeException(nameof(value));
                _position = value;
            }
        }

        public override void Flush() { }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(SeekableVaultStream));
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (offset < 0 || count < 0 || offset + count > buffer.Length)
                throw new ArgumentOutOfRangeException();

            long remaining = _payloadLength - _position;
            if (remaining <= 0 || count == 0) return 0;

            int toRead = (int)Math.Min(count, remaining);
            int srcIndex = _payloadOffset + (int)_position;

            if (_hasNativeData)
            {
                NativeArray<byte>.Copy(_nativeData, srcIndex, buffer, offset, toRead);
            }
            else
            {
                Buffer.BlockCopy(_managedData, srcIndex, buffer, offset, toRead);
            }

            PondFluidLutSynthesizer.TransformWaveSpan(buffer.AsSpan(offset, toRead), _table8, _nonce3, _position);
            _position += toRead;
            return toRead;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            if (_disposed) throw new ObjectDisposedException(nameof(SeekableVaultStream));

            long next = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => _position + offset,
                SeekOrigin.End => _payloadLength + offset,
                _ => throw new ArgumentOutOfRangeException(nameof(origin))
            };

            if (next < 0 || next > _payloadLength)
                throw new ArgumentOutOfRangeException(nameof(offset));

            _position = next;
            return _position;
        }

        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                Array.Clear(_table8, 0, _table8.Length);
                Array.Clear(_nonce3, 0, _nonce3.Length);
                _disposed = true;
            }
            base.Dispose(disposing);
        }
    }
}
