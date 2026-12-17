using Guardou.Domain.Files;

namespace Guardou.Application.Files;

public interface IBlobCatalog
{
    Task<bool> ContainsAllAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken);

    Task<Blob?> FindAsync(string key, CancellationToken cancellationToken);

    Task<Blob?> FindByHashAsync(string ownerId, byte[] hash, CancellationToken cancellationToken);

    Task<IReadOnlyList<Blob>> UnreferencedAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> UnidentifiedFileIdsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> KeysAsync(string ownerId, CancellationToken cancellationToken);

    void Add(Blob blob);

    void Remove(Blob blob);
}
