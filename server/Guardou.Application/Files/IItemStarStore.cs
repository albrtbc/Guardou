namespace Guardou.Application.Files;

public interface IItemStarStore
{
    Task<IReadOnlySet<Guid>> StarredAmongAsync(string userId, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> StarredAsync(string userId, CancellationToken cancellationToken);

    Task StarAsync(string userId, IReadOnlyCollection<Guid> itemIds, DateTimeOffset now, CancellationToken cancellationToken);

    Task UnstarAsync(string userId, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken);
}
