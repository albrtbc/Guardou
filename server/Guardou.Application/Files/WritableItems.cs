using Guardou.Application.Spaces;
using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Files;

internal sealed class WritableItems(IItemStore store, OwnedItems owned, SpaceAccess spaces)
{
    public async Task<ItemPath> FindActiveAsync(string userId, string reference, CancellationToken cancellationToken)
    {
        if (reference == OwnedItems.RootAlias)
        {
            return await owned.FindActiveAsync(userId, reference, cancellationToken);
        }

        Guid id = OwnedItems.ParseId(reference);
        return await TryFindActiveAsync(userId, id, cancellationToken)
            ?? throw await MissingAsync(userId, id, reference, cancellationToken);
    }

    public async Task<ItemPath?> TryFindActiveAsync(string userId, Guid id, CancellationToken cancellationToken)
    {
        if (await owned.TryFindActiveAsync(userId, id, cancellationToken) is { } path)
        {
            return path;
        }

        return await FindInOpenSpaceAsync(userId, id, cancellationToken) is { } item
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
        Item? item = await store.FindAsync(userId, id, cancellationToken) ?? await FindInOpenSpaceAsync(userId, id, cancellationToken);
        return item is { Trashed: not null } ? item : throw await MissingAsync(userId, id, reference, cancellationToken);
    }

    public async Task<Exception> MissingAsync(string userId, Guid id, string reference, CancellationToken cancellationToken)
    {
        return await FindInSpaceAsync(userId, id, cancellationToken) is ({ } space, _) && !spaces.IsOpen(userId, space)
            ? new SpaceLockedException(space.Id)
            : OwnedItems.NotFound(reference);
    }

    private async Task<Item?> FindInOpenSpaceAsync(string userId, Guid id, CancellationToken cancellationToken)
    {
        return await FindInSpaceAsync(userId, id, cancellationToken) is ({ } space, { } item) && spaces.IsOpen(userId, space)
            ? item
            : null;
    }

    private async Task<(Space? Space, Item? Item)> FindInSpaceAsync(string userId, Guid id, CancellationToken cancellationToken)
    {
        Item? item = await store.FindAnyAsync(id, cancellationToken);
        Space? space = item is null ? null : await spaces.TryFindMemberSpaceAsync(userId, item.OwnerId, cancellationToken);
        return (space, item);
    }
}
