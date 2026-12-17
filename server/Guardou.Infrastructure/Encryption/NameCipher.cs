using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Guardou.Domain.Files;

namespace Guardou.Infrastructure.Encryption;

internal static class NameCipher
{
    private const char Marker = '/';
    private const int NonceLength = AesGcmSealing.NonceLength;
    private const int TagLength = AesGcmSealing.TagLength;
    private const int KeyLength = 32;
    private const int MaximumUtf8BytesPerChar = 3;

    private static readonly byte[] KeyInfo = Encoding.ASCII.GetBytes("guardou names");

    public static int MaximumLength { get; } =
        1 + Base64Url.GetEncodedLength(NonceLength + (ItemName.MaximumLength * MaximumUtf8BytesPerChar) + TagLength);

    public static bool IsEncrypted(string storedName)
    {
        return storedName.StartsWith(Marker);
    }

    public static string Encrypt(ContentKey key, Guid parentId, string name)
    {
        (byte[] macKey, byte[] encryptionKey) = DeriveKeys(key);
        byte[] context = parentId.ToByteArray();
        byte[] plaintext = Encoding.UTF8.GetBytes(name);
        byte[] output = new byte[NonceLength + plaintext.Length + TagLength];
        Span<byte> nonce = output.AsSpan(0, NonceLength);
        SyntheticNonce(macKey, context, plaintext).CopyTo(nonce);
        using AesGcm aes = new(encryptionKey, TagLength);
        aes.Encrypt(nonce, plaintext, output.AsSpan(NonceLength, plaintext.Length), output.AsSpan(NonceLength + plaintext.Length), context);
        return Marker + Base64Url.EncodeToString(output);
    }

    public static string Decrypt(ContentKey key, Guid parentId, string storedName)
    {
        (byte[] macKey, byte[] encryptionKey) = DeriveKeys(key);
        byte[] context = parentId.ToByteArray();
        byte[] input = Base64Url.DecodeFromChars(storedName.AsSpan(1));
        if (input.Length < NonceLength + TagLength)
        {
            throw new CryptographicException("The encrypted name is too short.");
        }

        ReadOnlySpan<byte> nonce = input.AsSpan(0, NonceLength);
        byte[] plaintext = new byte[input.Length - NonceLength - TagLength];
        using AesGcm aes = new(encryptionKey, TagLength);
        aes.Decrypt(nonce, input.AsSpan(NonceLength, plaintext.Length), input.AsSpan(NonceLength + plaintext.Length), plaintext, context);
        return SyntheticNonce(macKey, context, plaintext).SequenceEqual(nonce)
            ? Encoding.UTF8.GetString(plaintext)
            : throw new CryptographicException("The encrypted name is not valid.");
    }

    private static (byte[] MacKey, byte[] EncryptionKey) DeriveKeys(ContentKey key)
    {
        byte[] keys = HKDF.DeriveKey(HashAlgorithmName.SHA256, key.Bytes.ToArray(), 2 * KeyLength, [], KeyInfo);
        return (keys[..KeyLength], keys[KeyLength..]);
    }

    private static ReadOnlySpan<byte> SyntheticNonce(byte[] macKey, byte[] context, byte[] plaintext)
    {
        byte[] message = [.. context, .. plaintext];
        return HMACSHA256.HashData(macKey, message).AsSpan(0, NonceLength);
    }
}
