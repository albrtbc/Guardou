using System.Runtime.CompilerServices;
using Guardou.Application.Files;
using Guardou.Application.Shares;
using Guardou.Application.Spaces;
using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Search;

public sealed class ItemSearch
{
    public const int DefaultLimit = 50;
    public const int MaximumLimit = 200;

    private readonly IItemIndex _index;
    private readonly EncryptedItemSearch _encrypted;
    private readonly OwnedItems _owned;
    private readonly AccessibleItems _items;
    private readonly IDirectShareStore _shares;
    private readonly ISpaceStore _spaces;
    private readonly SpaceAccess _spaceAccess;
    private readonly IItemStore _store;
    private readonly IItemStarStore _stars;
    private readonly ItemEntryFactory _entries;
    private readonly SearchQueryParser _parser;

    internal ItemSearch(
        IItemIndex index,
        EncryptedItemSearch encrypted,
        OwnedItems owned,
        AccessibleItems items,
        IDirectShareStore shares,
        ISpaceStore spaces,
        SpaceAccess spaceAccess,
        IItemStore store,
        IItemStarStore stars,
        ItemEntryFactory entries,
        TimeProvider time)
    {
        _index = index;
        _encrypted = encrypted;
        _owned = owned;
        _items = items;
        _shares = shares;
        _spaces = spaces;
        _spaceAccess = spaceAccess;
        _store = store;
        _stars = stars;
        _entries = entries;
        _parser = new SearchQueryParser(time);
    }

    public async Task<IAsyncEnumerable<ItemEntry>> SearchAsync(
        string userId,
        string? text,
        string? folderId,
        int limit,
        CancellationToken cancellationToken)
    {
        SearchQuery query = _parser.Parse(text);
        if (query.IsEmpty)
        {
            return AsyncEnumerable.Empty<ItemEntry>();
        }

        IReadOnlyCollection<Guid>? starred = query.Starred ? await _stars.StarredAsync(userId, cancellationToken) : null;
        SearchTargets targets = await TargetsAsync(userId, folderId, cancellationToken);
        IReadOnlyList<Item> encrypted = await _encrypted.SearchAsync(targets.EncryptedSubtrees, query, starred, limit, cancellationToken);
        return ResultsAsync(userId, targets.Indexed with { Starred = starred }, query, encrypted, limit, cancellationToken);
    }

    private async IAsyncEnumerable<ItemEntry> ResultsAsync(
        string userId,
        SearchScope scope,
        SearchQuery query,
        IReadOnlyList<Item> encrypted,
        int limit,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        List<ItemAccess> encryptedAccess = await AccessibleAsync(userId, encrypted.Select(item => item.Id).ToAsyncEnumerable(), cancellationToken).ToListAsync(cancellationToken);
        IAsyncEnumerable<ItemAccess> indexed = AccessibleAsync(userId, _index.SearchAsync(scope, query, limit, cancellationToken), cancellationToken);
        await foreach (ItemAccess access in NewestFirstAsync(indexed, encryptedAccess, limit, cancellationToken))
        {
            yield return (await _entries.CreateAsync([access.Item], access, cancellationToken)).Single();
        }
    }

    private async IAsyncEnumerable<ItemAccess> AccessibleAsync(
        string userId,
        IAsyncEnumerable<Guid> ids,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (Guid id in ids.WithCancellation(cancellationToken))
        {
            if (await _items.TryFindActiveAsync(userId, id, cancellationToken) is { } access)
            {
                yield return access;
            }
        }
    }

    private static async IAsyncEnumerable<ItemAccess> NewestFirstAsync(
        IAsyncEnumerable<ItemAccess> indexed,
        List<ItemAccess> encrypted,
        int limit,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        int next = 0;
        int count = 0;
        await foreach (ItemAccess access in indexed.WithCancellation(cancellationToken))
        {
            for (; next < encrypted.Count && count < limit && encrypted[next].Item.Modified > access.Item.Modified; next++, count++)
            {
                yield return encrypted[next];
            }

            if (count == limit)
            {
                yield break;
            }

            count++;
            yield return access;
        }

        foreach (ItemAccess access in encrypted.Skip(next).Take(limit - count))
        {
            yield return access;
        }
    }

    private async Task<SearchTargets> TargetsAsync(string userId, string? folderId, CancellationToken cancellationToken)
    {
        if (folderId is not null)
        {
            Item folder = (await _items.FindActiveFolderAsync(userId, folderId, cancellationToken)).Item;
            return await _spaces.FindAsync(folder.OwnerId, cancellationToken) is { IsEncrypted: true }
                ? new SearchTargets(Indexed([], []), [folder.Id])
                : new SearchTargets(Indexed([folder.Id], [folder.Id]), []);
        }

        Guid rootId = (await _owned.RootAsync(userId, cancellationToken)).Id;
        IReadOnlyList<Space> spaces = await _spaces.OfUserAsync(userId, cancellationToken);
        List<string> plainIds = spaces.Where(space => !space.IsEncrypted).Select(space => space.Id).ToList();
        List<string> openEncryptedIds = spaces.Where(space => space.IsEncrypted && _spaceAccess.IsOpen(userId, space)).Select(space => space.Id).ToList();
        List<Guid> roots = [rootId, .. await RootIdsAsync(plainIds, cancellationToken)];
        IEnumerable<Guid> shared = (await _shares.OfUserAsync(userId, cancellationToken)).Select(share => share.ItemId);
        return new SearchTargets(Indexed([.. roots, .. shared], roots), await RootIdsAsync(openEncryptedIds, cancellationToken));
    }

    private async Task<List<Guid>> RootIdsAsync(List<string> ownerIds, CancellationToken cancellationToken)
    {
        return ownerIds.Count == 0 ? [] : (await _store.RootsOfAsync(ownerIds, cancellationToken)).Select(root => root.Id).ToList();
    }

    private static SearchScope Indexed(IReadOnlyCollection<Guid> subtrees, IReadOnlyCollection<Guid> excluded)
    {
        return new SearchScope(subtrees, excluded, Starred: null);
    }

    private sealed record SearchTargets(SearchScope Indexed, IReadOnlyList<Guid> EncryptedSubtrees);
}
