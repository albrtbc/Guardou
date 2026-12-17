using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Guardou.Domain.Files;

namespace Guardou.Infrastructure.Encryption;

internal static class ContentCipher
{
    public const int SegmentLength = 64 * 1024;
    public const int TagLength = AesGcmSealing.TagLength;
    public const int SealedSegmentLength = SegmentLength + TagLength;
    public const int HeaderLength = 4 + SaltLength;

    private const int SaltLength = 32;
    private const int NonceLength = AesGcmSealing.NonceLength;

    private static readonly byte[] Magic = "GDE1"u8.ToArray();
    private static readonly byte[] KeyInfo = Encoding.ASCII.GetBytes("guardou content");

    public static long EncryptedLength(long length)
    {
        long segments = length == 0 ? 1 : 1 + ((length - 1) / SegmentLength);
        return checked(HeaderLength + length + (segments * TagLength));
    }

    public static async Task EncryptAsync(Stream source, Stream target, ContentKey key, CancellationToken cancellationToken)
    {
        byte[] header = [.. Magic, .. RandomNumberGenerator.GetBytes(SaltLength)];
        await target.WriteAsync(header, cancellationToken);
        using AesGcm aes = CreateAes(key, header);
        byte[] current = new byte[SegmentLength];
        byte[] next = new byte[SegmentLength];
        byte[] output = new byte[SealedSegmentLength];
        int currentLength = await source.ReadAtLeastAsync(current, SegmentLength, throwOnEndOfStream: false, cancellationToken);
        for (long index = 0; ; index++)
        {
            int nextLength = currentLength == SegmentLength
                ? await source.ReadAtLeastAsync(next, SegmentLength, throwOnEndOfStream: false, cancellationToken)
                : 0;
            bool final = nextLength == 0;
            int sealedLength = Seal(aes, index, final, current.AsSpan(0, currentLength), output);
            await target.WriteAsync(output.AsMemory(0, sealedLength), cancellationToken);
            if (final)
            {
                return;
            }

            (current, next) = (next, current);
            currentLength = nextLength;
        }
    }

    public static async Task<byte[]> EncryptAsync(byte[] content, ContentKey key, CancellationToken cancellationToken)
    {
        using MemoryStream source = new(content, writable: false);
        using MemoryStream target = new();
        await EncryptAsync(source, target, key, cancellationToken);
        return target.ToArray();
    }

    public static Stream OpenRead(Stream encrypted, ContentKey key)
    {
        byte[] header = new byte[HeaderLength];
        encrypted.Position = 0;
        encrypted.ReadExactly(header);
        return header.AsSpan(0, Magic.Length).SequenceEqual(Magic)
            ? new DecryptingStream(encrypted, CreateAes(key, header))
            : throw new InvalidDataException("The content is not encrypted.");
    }

    public static void Open(AesGcm aes, long index, bool final, ReadOnlySpan<byte> sealedSegment, Span<byte> plaintext)
    {
        int length = sealedSegment.Length - TagLength;
        aes.Decrypt(Nonce(index, final), sealedSegment[..length], sealedSegment[length..], plaintext[..length]);
    }

    private static int Seal(AesGcm aes, long index, bool final, ReadOnlySpan<byte> plaintext, Span<byte> output)
    {
        aes.Encrypt(Nonce(index, final), plaintext, output[..plaintext.Length], output.Slice(plaintext.Length, TagLength));
        return plaintext.Length + TagLength;
    }

    private static byte[] Nonce(long index, bool final)
    {
        byte[] nonce = new byte[NonceLength];
        BinaryPrimitives.WriteInt64BigEndian(nonce, index);
        nonce[^1] = final ? (byte)1 : (byte)0;
        return nonce;
    }

    private static AesGcm CreateAes(ContentKey key, byte[] header)
    {
        byte[] fileKey = HKDF.DeriveKey(HashAlgorithmName.SHA256, key.Bytes.ToArray(), ContentKey.Length, header[Magic.Length..], KeyInfo);
        return new AesGcm(fileKey, TagLength);
    }
}
