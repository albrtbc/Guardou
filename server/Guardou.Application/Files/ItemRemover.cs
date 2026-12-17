using Guardou.Application.Persistence;
using Guardou.Application.Previews;
using Guardou.Domain.Files;

namespace Guardou.Application.Files;

internal sealed class ItemRemover(
    IItemStore store,
    IBlobCatalog catalog,
    IBlobStore blobs,
    IPreviewCache previews,
    ItemTree tree,
    IWriteTransactions transactions)
{
    public async Task RemoveAsync(IEnumerable<Item> items, CancellationToken cancellationToken)
    {
        Removal removal = await transactions.RunAsync(() => RemoveInTransactionAsync(items, cancellationToken), cancellationToken);
        CleanUp(removal);
    }

    public void CleanUp(Removal removal)
    {
        foreach (string key in removal.BlobKeys)
        {
            blobs.Delete(key);
        }

        foreach (Item file in removal.Files)
        {
            previews.Delete(file.OwnerId, file.Id);
        }
    }

    public async Task<Removal> RemoveInTransactionAsync(IEnumerable<Item> items, CancellationToken cancellationToken)
    {
        List<Item> files = [];
        foreach (Item item in items)
        {
            foreach (Item removed in (await tree.SubtreeAsync(item, cancellationToken)).Reverse())
            {
                store.Remove(removed);
                if (!removed.IsFolder)
                {
                    files.Add(removed);
                }
            }
        }

        await store.SaveAsync(cancellationToken);
        List<string> keys = files.Select(file => file.StorageKey).OfType<string>().Distinct().ToList();
        IReadOnlyList<Blob> unreferenced = await catalog.UnreferencedAsync(keys, cancellationToken);
        foreach (Blob blob in unreferenced)
        {
            catalog.Remove(blob);
        }

        await store.SaveAsync(cancellationToken);
        return new Removal(files.DistinctBy(file => file.Id).ToList(), unreferenced.Select(blob => blob.Key).ToList());
    }

    public sealed record Removal(IReadOnlyList<Item> Files, IReadOnlyList<string> BlobKeys);
}
