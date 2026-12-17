using System.Security.Cryptography;

namespace Guardou.Infrastructure.Encryption;

internal sealed class DecryptingStream : Stream
{
    private readonly Stream _inner;
    private readonly AesGcm _aes;
    private readonly long _segments;
    private readonly long _bodyLength;
    private readonly byte[] _sealed = new byte[ContentCipher.SealedSegmentLength];
    private readonly byte[] _plain = new byte[ContentCipher.SegmentLength];
    private long _loadedSegment = -1;
    private int _plainLength;
    private long _position;

    public DecryptingStream(Stream inner, AesGcm aes)
    {
        _inner = inner;
        _aes = aes;
        _bodyLength = inner.Length - ContentCipher.HeaderLength;
        _segments = Math.Max(1, (_bodyLength + ContentCipher.SealedSegmentLength - 1) / ContentCipher.SealedSegmentLength);
        Length = _bodyLength - (_segments * ContentCipher.TagLength);
        if (_bodyLength - ((_segments - 1) * ContentCipher.SealedSegmentLength) < ContentCipher.TagLength)
        {
            throw new InvalidDataException("The encrypted content is truncated.");
        }
    }

    public override bool CanRead => true;

    public override bool CanSeek => true;

    public override bool CanWrite => false;

    public override long Length { get; }

    public override long Position
    {
        get => _position;
        set => _position = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        if (_position >= Length || buffer.IsEmpty)
        {
            return 0;
        }

        long segment = _position / ContentCipher.SegmentLength;
        if (segment != _loadedSegment)
        {
            _inner.Position = SealedOffset(segment);
            _inner.ReadExactly(_sealed, 0, SealedLength(segment));
            Decrypt(segment);
        }

        return CopyTo(buffer);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_position >= Length || buffer.IsEmpty)
        {
            return 0;
        }

        long segment = _position / ContentCipher.SegmentLength;
        if (segment != _loadedSegment)
        {
            _inner.Position = SealedOffset(segment);
            await _inner.ReadExactlyAsync(_sealed.AsMemory(0, SealedLength(segment)), cancellationToken);
            Decrypt(segment);
        }

        return CopyTo(buffer.Span);
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        Position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => Length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin)),
        };
        return _position;
    }

    public override void Flush()
    {
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
            _aes.Dispose();
        }

        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await _inner.DisposeAsync();
        _aes.Dispose();
        await base.DisposeAsync();
    }

    private void Decrypt(long segment)
    {
        int sealedLength = SealedLength(segment);
        ContentCipher.Open(_aes, segment, segment == _segments - 1, _sealed.AsSpan(0, sealedLength), _plain);
        _plainLength = sealedLength - ContentCipher.TagLength;
        _loadedSegment = segment;
    }

    private int CopyTo(Span<byte> buffer)
    {
        int offset = (int)(_position - (_loadedSegment * ContentCipher.SegmentLength));
        int count = Math.Min(buffer.Length, _plainLength - offset);
        _plain.AsSpan(offset, count).CopyTo(buffer);
        _position += count;
        return count;
    }

    private static long SealedOffset(long segment)
    {
        return ContentCipher.HeaderLength + (segment * ContentCipher.SealedSegmentLength);
    }

    private int SealedLength(long segment)
    {
        return (int)Math.Min(ContentCipher.SealedSegmentLength, _bodyLength - (segment * ContentCipher.SealedSegmentLength));
    }
}
