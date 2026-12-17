using System.Security.Cryptography;
using Guardou.Application.Spaces;
using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Infrastructure.Encryption;

internal sealed class Pbkdf2SpaceKeyProtector : ISpaceKeyProtector
{
    private const int Iterations = 600_000;

    private const int SaltLength = 16;

    public SpaceKeyEnvelope Protect(ContentKey key, string passphrase)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(SaltLength);
        byte[] wrapped = new byte[AesGcmSealing.NonceLength + ContentKey.Length + AesGcmSealing.TagLength];
        AesGcmSealing.Seal(DeriveKey(passphrase, salt, Iterations), key.Bytes, wrapped);
        return new SpaceKeyEnvelope(Iterations, salt, wrapped);
    }

    public ContentKey? TryUnprotect(SpaceKeyEnvelope envelope, string passphrase)
    {
        byte[] key = new byte[ContentKey.Length];
        byte[] keyEncryptionKey = DeriveKey(passphrase, envelope.Salt, envelope.Iterations);
        return AesGcmSealing.TryOpen(keyEncryptionKey, envelope.WrappedKey, key) ? ContentKey.From(key) : null;
    }

    private static byte[] DeriveKey(string passphrase, byte[] salt, int iterations)
    {
        return Rfc2898DeriveBytes.Pbkdf2(passphrase, salt, iterations, HashAlgorithmName.SHA256, ContentKey.Length);
    }
}
