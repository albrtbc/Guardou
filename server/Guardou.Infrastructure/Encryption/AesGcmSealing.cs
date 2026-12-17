using System.Security.Cryptography;

namespace Guardou.Infrastructure.Encryption;

internal static class AesGcmSealing
{
    public const int NonceLength = 12;
    public const int TagLength = 16;

    public static void Seal(byte[] key, ReadOnlySpan<byte> plaintext, Span<byte> sealedOutput)
    {
        Span<byte> nonce = sealedOutput[..NonceLength];
        RandomNumberGenerator.Fill(nonce);
        using AesGcm aes = new(key, TagLength);
        aes.Encrypt(nonce, plaintext, sealedOutput.Slice(NonceLength, plaintext.Length), sealedOutput[(NonceLength + plaintext.Length)..]);
    }

    public static bool TryOpen(byte[] key, ReadOnlySpan<byte> sealedInput, Span<byte> plaintext)
    {
        if (sealedInput.Length != NonceLength + plaintext.Length + TagLength)
        {
            return false;
        }

        using AesGcm aes = new(key, TagLength);
        try
        {
            aes.Decrypt(sealedInput[..NonceLength], sealedInput.Slice(NonceLength, plaintext.Length), sealedInput[^TagLength..], plaintext);
            return true;
        }
        catch (AuthenticationTagMismatchException)
        {
            return false;
        }
    }
}
