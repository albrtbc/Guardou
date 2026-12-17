using System.Security.Cryptography;
using Guardou.Domain.Files;
using Guardou.Domain.Spaces;
using Guardou.Infrastructure.Encryption;

namespace Guardou.UnitTests.Encryption;

public sealed class ContentCipherTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(ContentCipher.SegmentLength)]
    [InlineData(ContentCipher.SegmentLength + 1)]
    [InlineData((3 * ContentCipher.SegmentLength) + 17)]
    public async Task DecryptsWhatItEncrypts(int length)
    {
        byte[] content = RandomNumberGenerator.GetBytes(length);
        ContentKey key = ContentKey.Generate();

        byte[] encrypted = await ContentCipher.EncryptAsync(content, key, CancellationToken);
        await using Stream decrypted = ContentCipher.OpenRead(new MemoryStream(encrypted), key);
        using MemoryStream output = new();
        await decrypted.CopyToAsync(output, CancellationToken);

        Assert.Equal(ContentCipher.EncryptedLength(length), encrypted.LongLength);
        Assert.Equal(length, decrypted.Length);
        Assert.Equal(content, output.ToArray());
    }

    [Fact]
    public async Task ReadsFromAnyPosition()
    {
        byte[] content = RandomNumberGenerator.GetBytes((2 * ContentCipher.SegmentLength) + 100);
        ContentKey key = ContentKey.Generate();
        byte[] encrypted = await ContentCipher.EncryptAsync(content, key, CancellationToken);
        await using Stream decrypted = ContentCipher.OpenRead(new MemoryStream(encrypted), key);
        byte[] buffer = new byte[200];

        decrypted.Seek(ContentCipher.SegmentLength - 100, SeekOrigin.Begin);
        await decrypted.ReadExactlyAsync(buffer, CancellationToken);

        Assert.Equal(content.AsSpan(ContentCipher.SegmentLength - 100, 200).ToArray(), buffer);
    }

    [Fact]
    public async Task RefusesAnotherKey()
    {
        byte[] encrypted = await ContentCipher.EncryptAsync([1, 2, 3], ContentKey.Generate(), CancellationToken);
        await using Stream decrypted = ContentCipher.OpenRead(new MemoryStream(encrypted), ContentKey.Generate());

        Assert.ThrowsAny<CryptographicException>(() => decrypted.ReadByte());
    }

    [Fact]
    public async Task RefusesATruncatedContent()
    {
        byte[] content = RandomNumberGenerator.GetBytes(2 * ContentCipher.SegmentLength);
        ContentKey key = ContentKey.Generate();
        byte[] encrypted = await ContentCipher.EncryptAsync(content, key, CancellationToken);
        byte[] truncated = encrypted[..(ContentCipher.HeaderLength + ContentCipher.SealedSegmentLength)];
        await using Stream decrypted = ContentCipher.OpenRead(new MemoryStream(truncated), key);

        Assert.ThrowsAny<CryptographicException>(() => decrypted.ReadByte());
    }

    [Fact]
    public void ProtectsTheSpaceKeyWithThePassphrase()
    {
        Pbkdf2SpaceKeyProtector protector = new();
        ContentKey key = ContentKey.Generate();

        SpaceKeyEnvelope envelope = protector.Protect(key, "correct horse");

        Assert.Equal(key.Bytes.ToArray(), protector.TryUnprotect(envelope, "correct horse")?.Bytes.ToArray());
        Assert.Null(protector.TryUnprotect(envelope, "wrong horse"));
    }
}
