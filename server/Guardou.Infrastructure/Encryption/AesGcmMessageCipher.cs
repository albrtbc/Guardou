using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Guardou.Application.Chat;
using Guardou.Domain.Files;

namespace Guardou.Infrastructure.Encryption;

internal sealed class AesGcmMessageCipher : IMessageCipher
{
    private const int NonceLength = AesGcmSealing.NonceLength;
    private const int TagLength = AesGcmSealing.TagLength;

    private static readonly byte[] KeyInfo = Encoding.ASCII.GetBytes("guardou messages");

    public string Seal(ContentKey key, string spaceId, string text)
    {
        byte[] plaintext = Encoding.UTF8.GetBytes(text);
        byte[] output = new byte[NonceLength + plaintext.Length + TagLength];
        Span<byte> nonce = output.AsSpan(0, NonceLength);
        RandomNumberGenerator.Fill(nonce);
        using AesGcm aes = new(DeriveKey(key), TagLength);
        aes.Encrypt(nonce, plaintext, output.AsSpan(NonceLength, plaintext.Length), output.AsSpan(NonceLength + plaintext.Length), Context(spaceId));
        return Base64Url.EncodeToString(output);
    }

    public string Open(ContentKey key, string spaceId, string sealedText)
    {
        byte[] input = Base64Url.DecodeFromChars(sealedText);
        if (input.Length < NonceLength + TagLength)
        {
            throw new CryptographicException("The encrypted message is too short.");
        }

        byte[] plaintext = new byte[input.Length - NonceLength - TagLength];
        using AesGcm aes = new(DeriveKey(key), TagLength);
        aes.Decrypt(
            input.AsSpan(0, NonceLength),
            input.AsSpan(NonceLength, plaintext.Length),
            input.AsSpan(NonceLength + plaintext.Length),
            plaintext,
            Context(spaceId));
        return Encoding.UTF8.GetString(plaintext);
    }

    private static byte[] DeriveKey(ContentKey key)
    {
        return HKDF.DeriveKey(HashAlgorithmName.SHA256, key.Bytes.ToArray(), ContentKey.Length, [], KeyInfo);
    }

    private static byte[] Context(string spaceId)
    {
        return Encoding.UTF8.GetBytes(spaceId);
    }
}
