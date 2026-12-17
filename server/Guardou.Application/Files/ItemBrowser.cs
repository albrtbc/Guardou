using Guardou.Application.Quotas;
using Guardou.Application.Spaces;
using Guardou.Domain.Files;
using Guardou.Domain.Users;

namespace Guardou.Application.Files;

public sealed class ItemBrowser
{
    private readonly IItemStore _store;
    private readonly IBlobStore _blobs;
    private readonly AccessibleItems _items;
    private readonly ItemEntryFactory _entries;
    private readonly IStorageQuotaStore _quotas;
    private readonly StorageReservations _reservations;
    private readonly ISpaceStore _spaces;
    private readonly ContentKeys _keys;

    internal ItemBrowser(
        IItemStore store,
        IBlobStore blobs,
        AccessibleItems items,
        ItemEntryFactory entries,
        IStorageQuotaStore quotas,
        StorageReservations reservations,
        ISpaceStore spaces,
        ContentKeys keys)
    {
        _store = store;
        _blobs = blobs;
        _items = items;
        _entries = entries;
        _quotas = quotas;
        _reservations = reservations;
        _spaces = spaces;
        _keys = keys;
    }

    public async Task<ItemDetails> GetAsync(string userId, ItemDetailsRequest request, CancellationToken cancellationToken)
    {
        ItemAccess access = await _items.FindActiveAsync(userId, request.Id, cancellationToken);
        return await DetailsAsync(access, request.Content, cancellationToken);
    }

    public async Task<IReadOnlyList<ItemEntry>> GetChildrenAsync(
        string userId,
        string id,
        ItemFilter? only,
        CancellationToken cancellationToken)
    {
        ItemAccess folder = await _items.FindActiveFolderAsync(userId, id, cancellationToken);
        IReadOnlyList<Item> children = await VisibleChildrenAsync(folder.Item, cancellationToken);
        return await _entries.CreateAsync(children.Where(child => Matches(child, only)), folder, cancellationToken);
    }

    internal async Task<ItemDetails> DetailsAsync(ItemAccess access, bool content, CancellationToken cancellationToken)
    {
        Item item = access.Item;
        ItemEntry entry = (await _entries.CreateAsync([item], access, cancellationToken)).Single();
        bool shared = access.ShareRootId is not null;
        SpaceSummary? space = shared ? null : await SpaceOfAsync(item, cancellationToken);
        if (item.IsFolder)
        {
            IReadOnlyList<Item> children = await VisibleChildrenAsync(item, cancellationToken);
            IReadOnlyList<ItemEntry> entries = await _entries.CreateAsync(children, access, cancellationToken);
            return new ItemDetails(entry, access.Breadcrumbs, entries, Content: null, shared, space);
        }

        string? text = content ? await ReadTextAsync(item, cancellationToken) : null;
        return new ItemDetails(entry, access.Breadcrumbs, Items: null, text, shared, space);
    }

    private async Task<IReadOnlyList<Item>> VisibleChildrenAsync(Item folder, CancellationToken cancellationToken)
    {
        IReadOnlyList<Item> children = await _store.ChildrenAsync(folder.Id, cancellationToken);
        Guid? chatFolderId = folder.IsRoot ? (await _spaces.FindAsync(folder.OwnerId, cancellationToken))?.ChatFolderId : null;
        return children.Where(child => child.Id != chatFolderId).ToList();
    }

    private async Task<SpaceSummary?> SpaceOfAsync(Item item, CancellationToken cancellationToken)
    {
        return await _spaces.FindAsync(item.OwnerId, cancellationToken) is { } space ? SpaceSummary.Of(space) : null;
    }

    public async Task<StorageUsage> GetUsageAsync(string ownerId, CancellationToken cancellationToken)
    {
        StorageQuota quota = await _quotas.FindAsync(ownerId, cancellationToken);
        return new StorageUsage(
            quota.UsedBytes,
            _blobs.TotalBytes(),
            quota.LimitBytes,
            await _reservations.FreeBytesAsync(cancellationToken));
    }

    private static bool Matches(Item item, ItemFilter? only)
    {
        return only switch
        {
            ItemFilter.Files => item.Kind == ItemKind.File,
            ItemFilter.Folders => item.Kind == ItemKind.Folder,
            _ => true,
        };
    }

    private async Task<string?> ReadTextAsync(Item item, CancellationToken cancellationToken)
    {
        if (item.Size > TextContentReader.SizeLimit || item.IsCopying || item.StorageKey is not { } key)
        {
            return null;
        }

        await using Stream stream = _blobs.OpenRead(await _keys.BlobAsync(key, cancellationToken));
        return await TextContentReader.ReadAsync(stream, cancellationToken);
    }
}
