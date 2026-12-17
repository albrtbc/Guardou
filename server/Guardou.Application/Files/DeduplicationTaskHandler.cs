using Guardou.Application.Spaces;
using Guardou.Application.Tasks;
using Guardou.Domain.Files;
using Guardou.Domain.Tasks;

namespace Guardou.Application.Files;

internal sealed class DeduplicationTaskHandler(
    IItemStore items,
    IBlobCatalog catalog,
    IBlobStore blobs,
    ContentKeys keys,
    BlobSettlement settlement) : ITaskHandler
{
    public TaskKind Kind => TaskKind.Deduplication;

    public async Task ExecuteAsync(QueuedTask task, CancellationToken cancellationToken)
    {
        if (await items.FindAnyAsync(task.ItemId, cancellationToken) is not { IsCopying: false, StorageKey: { } key }
            || await catalog.FindAsync(key, cancellationToken) is not { Hash: null }
            || !blobs.Exists(key))
        {
            return;
        }

        try
        {
            StoredBlob blob = await keys.BlobAsync(key, cancellationToken);
            await settlement.SettleAsync(key, await settlement.HashAsync(blob, blob.Encryption, cancellationToken), cancellationToken);
        }
        catch (SpaceLockedException)
        {
        }
    }
}
