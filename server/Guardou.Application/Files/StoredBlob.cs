using Guardou.Domain.Files;

namespace Guardou.Application.Files;

public sealed record StoredBlob(string Key, ContentKey? Encryption)
{
    internal static StoredBlob Create(string ownerId, Guid id, string name, DateTimeOffset date, ContentKey? encryption)
    {
        return new StoredBlob(StorageKey.For(ownerId, id, encryption is null ? name : null, date), encryption);
    }
}
