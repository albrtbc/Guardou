using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

public interface ISpaceStore
{
    Task<Space?> FindAsync(string id, CancellationToken cancellationToken);

    Task<IReadOnlyList<Space>> FindManyAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken);

    Task<IReadOnlyList<Space>> OfUserAsync(string userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Space>> OwnedByAsync(string userId, CancellationToken cancellationToken);

    void Add(Space space);

    void Remove(Space space);

    Task SaveAsync(CancellationToken cancellationToken);
}
