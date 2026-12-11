using Guardou.Application.Settings;
using Guardou.Application.Shares;
using Guardou.Application.Spaces;
using Guardou.Domain.Files;
using Guardou.Domain.Settings;

namespace Guardou.Application.Files;

public sealed class TrashService
{
    private readonly IItemStore _store;
    private readonly OwnedItems _owned;
    private readonly WritableItems _items;
    private readonly SpaceAccess _spaces;
    private readonly ItemPlacement _placement;
    private readonly ItemRemover _remover;
    private readonly ShareCleanup _shares;
    private readonly ItemEntryFactory _entries;
    private readonly EffectiveSettings<ServerSettings> _settings;
    private readonly TimeProvider _time;

    internal TrashService(
        IItemStore store,
        OwnedItems owned,
        WritableItems items,
        SpaceAccess spaces,
        ItemPlacement placement,
        ItemRemover remover,
        ShareCleanup shares,
        ItemEntryFactory entries,
        EffectiveSettings<ServerSettings> settings,
        TimeProvider time)
    {
        _store = store;
        _owned = owned;
        _items = items;
        _spaces = spaces;
        _placement = placement;
        _remover = remover;
        _shares = shares;
        _entries = entries;
        _settings = settings;
        _time = time;
    }

    public async Task MoveToTrashAsync(string userId, IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _time.GetUtcNow();
        HashSet<string> owners = [];
        foreach (string id in ids)
        {
            ItemPath path = await _items.FindModifiableAsync(userId, id, cancellationToken);
            path.Item.Trash(now);
            owners.Add(path.Item.OwnerId);
        }

        await _store.SaveAsync(cancellationToken);
        foreach (string ownerId in owners)
        {
            await _shares.RemoveInactiveAsync(ownerId, cancellationToken);
        }
    }

    public async Task<IReadOnlyList<TrashEntry>> ListAsync(string userId, string? spaceId, CancellationToken cancellationToken)
    {
        IReadOnlyList<Item> items = await _store.TrashedAsync(await TreeAsync(userId, spaceId, cancellationToken), cancellationToken);
        TrashPolicy policy = await PolicyAsync(cancellationToken);
        List<TrashEntry> entries = [];
        foreach (Item item in items.OrderByDescending(item => item.Trashed))
        {
            entries.Add(await ToEntryAsync(item, userId, policy, cancellationToken));
        }

        return entries;
    }

    public async Task<IReadOnlyList<ItemEntry>> RestoreAsync(
        string userId,
        IReadOnlyList<string> ids,
        CancellationToken cancellationToken)
    {
        List<ItemEntry> restored = [];
        foreach (string id in ids)
        {
            Item item = await _items.FindTrashedAsync(userId, id, cancellationToken);
            Item parent = await RestoreParentAsync(item, cancellationToken);
            string name = await _placement.ResolveNameAsync(parent, item.Name, ConflictPolicy.Rename, null, cancellationToken) ?? item.Name;
            item.Restore(parent, name);
            await _store.SaveAsync(cancellationToken);
            restored.Add(await _entries.CreateAsync(item, userId, cancellationToken));
        }

        return restored;
    }

    public async Task DeleteAsync(string userId, IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        List<Item> items = [];
        foreach (string id in ids)
        {
            items.Add(await _items.FindTrashedAsync(userId, id, cancellationToken));
        }

        await _remover.RemoveAsync(items, cancellationToken);
    }

    public async Task EmptyAsync(string userId, string? spaceId, CancellationToken cancellationToken)
    {
        string ownerId = await TreeAsync(userId, spaceId, cancellationToken);
        await _remover.RemoveAsync(await _store.TrashedAsync(ownerId, cancellationToken), cancellationToken);
    }

    private async Task<string> TreeAsync(string userId, string? spaceId, CancellationToken cancellationToken)
    {
        return spaceId is null ? userId : (await _spaces.FindMemberSpaceAsync(userId, spaceId, cancellationToken)).Id;
    }

    public async Task PurgeExpiredAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset cutoff = (await PolicyAsync(cancellationToken)).Cutoff(_time.GetUtcNow());
        await _remover.RemoveAsync(await _store.TrashedBeforeAsync(cutoff, cancellationToken), cancellationToken);
    }

    private async Task<TrashPolicy> PolicyAsync(CancellationToken cancellationToken)
    {
        return (await _settings.GetAsync(cancellationToken)).Trash();
    }

    private async Task<TrashEntry> ToEntryAsync(Item item, string userId, TrashPolicy policy, CancellationToken cancellationToken)
    {
        DateTimeOffset trashed = item.Trashed.GetValueOrDefault();
        return new TrashEntry(await _entries.CreateAsync(item, userId, cancellationToken), trashed, policy.ExpiresAt(trashed));
    }

    private async Task<Item> RestoreParentAsync(Item item, CancellationToken cancellationToken)
    {
        ItemPath? parent = item.ParentId is { } parentId
            ? await _owned.TryFindActiveAsync(item.OwnerId, parentId, cancellationToken)
            : null;
        return parent is { Item.IsFolder: true } ? parent.Item : await _owned.RootAsync(item.OwnerId, cancellationToken);
    }
}
