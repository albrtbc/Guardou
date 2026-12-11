using Guardou.Domain.Files;

namespace Guardou.Application.Files;

public sealed class ItemStars
{
    private readonly IItemStarStore _stars;
    private readonly WritableItems _items;
    private readonly ItemEntryFactory _entries;
    private readonly TimeProvider _time;

    internal ItemStars(IItemStarStore stars, WritableItems items, ItemEntryFactory entries, TimeProvider time)
    {
        _stars = stars;
        _items = items;
        _entries = entries;
        _time = time;
    }

    public async Task StarAsync(string userId, IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        await _stars.StarAsync(userId, await FindAsync(userId, ids, cancellationToken), _time.GetUtcNow(), cancellationToken);
    }

    public async Task UnstarAsync(string userId, IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        await _stars.UnstarAsync(userId, await FindAsync(userId, ids, cancellationToken), cancellationToken);
    }

    public async Task<IReadOnlyList<ItemEntry>> ListAsync(string userId, CancellationToken cancellationToken)
    {
        List<Item> active = [];
        foreach (Guid id in await _stars.StarredAsync(userId, cancellationToken))
        {
            if (await _items.TryFindActiveAsync(userId, id, cancellationToken) is { } path)
            {
                active.Add(path.Item);
            }
        }

        return await _entries.CreateAsync(active, userId, cancellationToken);
    }

    private async Task<List<Guid>> FindAsync(string userId, IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        List<Guid> found = [];
        foreach (string id in ids)
        {
            found.Add((await _items.FindModifiableAsync(userId, id, cancellationToken)).Item.Id);
        }

        return found;
    }
}
