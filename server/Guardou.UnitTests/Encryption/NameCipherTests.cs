using System.Security.Cryptography;
using Guardou.Domain.Files;
using Guardou.Infrastructure.Encryption;

namespace Guardou.UnitTests.Encryption;

public sealed class NameCipherTests
{
    private static readonly Guid Parent = Guid.CreateVersion7();

    [Fact]
    public void DecryptsWhatItEncrypts()
    {
        ContentKey key = ContentKey.Generate();
        string name = new('ã', ItemName.MaximumLength);

        string stored = NameCipher.Encrypt(key, Parent, name);

        Assert.True(NameCipher.IsEncrypted(stored));
        Assert.True(stored.Length <= NameCipher.MaximumLength);
        Assert.Equal(name, NameCipher.Decrypt(key, Parent, stored));
    }

    [Fact]
    public void GivesTheSameNameInTheSameFolderOnly()
    {
        ContentKey key = ContentKey.Generate();

        string first = NameCipher.Encrypt(key, Parent, "report.pdf");
        string second = NameCipher.Encrypt(key, Parent, "report.pdf");
        string otherFolder = NameCipher.Encrypt(key, Guid.CreateVersion7(), "report.pdf");

        Assert.Equal(first, second);
        Assert.NotEqual(first, otherFolder);
        Assert.False(NameCipher.IsEncrypted("report.pdf"));
    }

    [Fact]
    public void RefusesAnotherKeyOrFolder()
    {
        ContentKey key = ContentKey.Generate();
        string stored = NameCipher.Encrypt(key, Parent, "report.pdf");

        Assert.ThrowsAny<CryptographicException>(() => NameCipher.Decrypt(ContentKey.Generate(), Parent, stored));
        Assert.ThrowsAny<CryptographicException>(() => NameCipher.Decrypt(key, Guid.CreateVersion7(), stored));
    }
}
