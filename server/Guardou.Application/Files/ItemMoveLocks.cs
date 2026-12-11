using System.Collections.Concurrent;
using Guardou.Domain.Files;

namespace Guardou.Application.Files;

internal sealed class ItemMoveLocks
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);

    public SemaphoreSlim For(string ownerId)
    {
        return _locks.GetOrAdd(ownerId, _ => new SemaphoreSlim(1, 1));
    }

    public async Task<SemaphoreSlim> ForTreeAsync(IItemStore store, string userId, string reference, CancellationToken cancellationToken)
    {
        return reference != OwnedItems.RootAlias && ItemId.TryParse(reference, out Guid id)
            ? await ForTreeAsync(store, userId, id, cancellationToken)
            : For(userId);
    }

    public async Task<SemaphoreSlim> ForTreeAsync(IItemStore store, string userId, Guid id, CancellationToken cancellationToken)
    {
        return For(await store.OwnerOfAsync(id, cancellationToken) ?? userId);
    }
}
