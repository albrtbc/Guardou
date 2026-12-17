using System.Security.Cryptography;
using Guardou.Domain.Files;
using Guardou.Infrastructure.Encryption;

namespace Guardou.UnitTests.Encryption;

public sealed class AesGcmMessageCipherTests
{
    private readonly AesGcmMessageCipher _cipher = new();
    private readonly ContentKey _key = ContentKey.Generate();

    [Fact]
    public void OpensTheSealedText()
    {
        string sealedText = _cipher.Seal(_key, "space", "Olá, mundo");

        Assert.Equal("Olá, mundo", _cipher.Open(_key, "space", sealedText));
    }

    [Fact]
    public void UsesARandomNonce()
    {
        Assert.NotEqual(_cipher.Seal(_key, "space", "same"), _cipher.Seal(_key, "space", "same"));
    }

    [Fact]
    public void RefusesAnotherSpaceOrKey()
    {
        string sealedText = _cipher.Seal(_key, "space", "secret");

        Assert.ThrowsAny<CryptographicException>(() => _cipher.Open(_key, "other", sealedText));
        Assert.ThrowsAny<CryptographicException>(() => _cipher.Open(ContentKey.Generate(), "space", sealedText));
    }
}
