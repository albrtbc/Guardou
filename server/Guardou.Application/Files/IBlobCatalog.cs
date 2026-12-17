using Guardou.Domain.Files;

namespace Guardou.Application.Files;

public interface IBlobCatalog
{
    Task<bool> CanDiscardAsync(string key);

    Task<BlobReference?> ReferenceAsync(Guid itemId, CancellationToken cancellationToken);

    Task RedirectSourcesAsync(string oldKey, string newKey, CancellationToken cancellationToken);

    Task<bool> ContainsAllAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken);

    Task<Blob?> FindAsync(string key, CancellationToken cancellationToken);

    Task<Blob?> FindByHashAsync(string ownerId, byte[] hash, CancellationToken cancellationToken);

    Task<IReadOnlyList<Blob>> UnreferencedAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> UnidentifiedFileIdsAsync(bool missingOnly, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> KeysAsync(string ownerId, CancellationToken cancellationToken);

    void Add(Blob blob);

    void Remove(Blob blob);
}

public sealed record BlobReference(string Key, string? Source, long Size);
