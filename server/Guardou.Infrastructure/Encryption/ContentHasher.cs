using System.Security.Cryptography;
using Guardou.Application.Files;
using Guardou.Domain.Files;

namespace Guardou.Infrastructure.Encryption;

internal sealed class ContentHasher : IContentHasher
{
    private static readonly byte[] KeyInfo = "guardou content hash"u8.ToArray();

    public async Task<byte[]> HashAsync(Stream content, ContentKey? encryption, CancellationToken cancellationToken)
    {
        return encryption is { } key
            ? await HMACSHA256.HashDataAsync(HashKey(key), content, cancellationToken)
            : await SHA256.HashDataAsync(content, cancellationToken);
    }

    private static byte[] HashKey(ContentKey key)
    {
        return HKDF.Expand(HashAlgorithmName.SHA256, key.Bytes.ToArray(), ContentKey.Length, KeyInfo);
    }
}
