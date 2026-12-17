using System.Security.Cryptography;

namespace Guardou.Domain.Files;

public sealed class ContentKey
{
    public const int Length = 32;

    private readonly byte[] _bytes;

    private ContentKey(byte[] bytes)
    {
        _bytes = bytes;
    }

    public ReadOnlySpan<byte> Bytes => _bytes;

    public static ContentKey Generate()
    {
        return new ContentKey(RandomNumberGenerator.GetBytes(Length));
    }

    public static ContentKey From(ReadOnlySpan<byte> bytes)
    {
        return bytes.Length == Length
            ? new ContentKey(bytes.ToArray())
            : throw new ArgumentException($"A content key has {Length} bytes.", nameof(bytes));
    }
}
