using Guardou.Application.Files;
using Guardou.Domain.Files;

namespace Guardou.Application.Search;

internal sealed class EncryptedItemSearch(IItemStore store, IItemIndex index, IMimeTypeMap mimeTypes)
{
    public async Task<IReadOnlyList<Item>> SearchAsync(
        IReadOnlyCollection<Guid> subtrees,
        SearchQuery query,
        IReadOnlyCollection<Guid>? starred,
        int limit,
        CancellationToken cancellationToken)
    {
        List<Item> items = [];
        foreach (Guid rootId in subtrees)
        {
            items.AddRange((await store.ActiveSubtreeAsync(rootId, cancellationToken)).Where(item => item.Id != rootId));
        }

        List<Guid> folderIds = items.Where(item => item.IsFolder).Select(item => item.Id).ToList();
        IReadOnlyDictionary<Guid, long> folderSizes = await index.FolderSizesAsync(folderIds, cancellationToken);
        return items
            .Where(item => Matches(item, folderSizes.GetValueOrDefault(item.Id, item.Size), query, starred))
            .OrderByDescending(item => item.Modified)
            .ThenBy(item => item.Name, StringComparer.Ordinal)
            .Take(limit)
            .ToList();
    }

    private bool Matches(Item item, long size, SearchQuery query, IReadOnlyCollection<Guid>? starred)
    {
        return query.Terms.All(term => item.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
            && (query.Types.Count == 0 || query.Types.Contains(ItemTypes.Of(item, mimeTypes)))
            && (query.ModifiedFrom is not { } from || item.Modified >= from)
            && (query.ModifiedBefore is not { } before || item.Modified < before)
            && (query.LargerThan is not { } larger || size > larger)
            && (query.SmallerThan is not { } smaller || size < smaller)
            && (starred is null || starred.Contains(item.Id));
    }
}
