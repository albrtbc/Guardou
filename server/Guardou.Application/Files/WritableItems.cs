using Guardou.Application.Spaces;
using Guardou.Domain.Files;

namespace Guardou.Application.Files;

internal sealed class WritableItems(IItemStore store, OwnedItems owned, ISpaceStore spaces)
{
    public async Task<ItemPath> FindActiveAsync(string userId, string reference, CancellationToken cancellationToken)
    {
        if (reference == OwnedItems.RootAlias)
        {
            return await owned.FindActiveAsync(userId, reference, cancellationToken);
        }

        return await TryFindActiveAsync(userId, OwnedItems.ParseId(reference), cancellationToken)
            ?? throw OwnedItems.NotFound(reference);
    }

    public async Task<ItemPath?> TryFindActiveAsync(string userId, Guid id, CancellationToken cancellationToken)
    {
        if (await owned.TryFindActiveAsync(userId, id, cancellationToken) is { } path)
        {
            return path;
        }

        return await FindInSpaceAsync(userId, id, cancellationToken) is { } item
            ? await owned.TryFindActiveAsync(item.OwnerId, id, cancellationToken)
            : null;
    }

    public async Task<ItemPath> FindActiveFolderAsync(string userId, string reference, CancellationToken cancellationToken)
    {
        return OwnedItems.Folder(await FindActiveAsync(userId, reference, cancellationToken));
    }

    public async Task<ItemPath> FindModifiableAsync(string userId, string reference, CancellationToken cancellationToken)
    {
        return OwnedItems.Modifiable(await FindActiveAsync(userId, reference, cancellationToken));
    }

    public async Task<Item> FindTrashedAsync(string userId, string reference, CancellationToken cancellationToken)
    {
        Guid id = OwnedItems.ParseId(reference);
        Item? item = await store.FindAsync(userId, id, cancellationToken) ?? await FindInSpaceAsync(userId, id, cancellationToken);
        return item is { Trashed: not null } ? item : throw OwnedItems.NotFound(reference);
    }

    private async Task<Item?> FindInSpaceAsync(string userId, Guid id, CancellationToken cancellationToken)
    {
        Item? item = await store.FindAnyAsync(id, cancellationToken);
        return item is not null && await spaces.FindAsync(item.OwnerId, cancellationToken) is { } space && space.HasAccess(userId)
            ? item
            : null;
    }
}
