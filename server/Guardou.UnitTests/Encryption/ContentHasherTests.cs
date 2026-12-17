using System.Security.Cryptography;
using Guardou.Domain.Files;
using Guardou.Infrastructure.Encryption;

namespace Guardou.UnitTests.Encryption;

public sealed class ContentHasherTests
{
    private static readonly byte[] Content = "hello"u8.ToArray();

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task HashesPlainContentWithSha256()
    {
        Assert.Equal(SHA256.HashData(Content), await HashAsync(null));
    }

    [Fact]
    public async Task KeyedHashesDependOnTheKey()
    {
        ContentKey key = ContentKey.Generate();

        byte[] first = await HashAsync(key);

        Assert.Equal(first, await HashAsync(key));
        Assert.NotEqual(first, await HashAsync(ContentKey.Generate()));
        Assert.NotEqual(SHA256.HashData(Content), first);
    }

    private static async Task<byte[]> HashAsync(ContentKey? key)
    {
        using MemoryStream content = new(Content);
        return await new ContentHasher().HashAsync(content, key, CancellationToken);
    }
}
