using Guardou.Application.Spaces;
using Guardou.Application.Tasks;
using Guardou.Domain.Files;
using Guardou.Domain.Tasks;

namespace Guardou.Application.Files;

internal sealed class DeduplicationTaskHandler(
    BlobLocks locks,
    IBlobCatalog catalog,
    IBlobStore blobs,
    ContentKeys keys,
    BlobSettlement settlement) : ITaskHandler
{
    public TaskKind Kind => TaskKind.Deduplication;

    public async Task ExecuteAsync(QueuedTask task, CancellationToken cancellationToken)
    {
        if (await catalog.ReferenceAsync(task.ItemId, cancellationToken) is not { Source: null } reference)
        {
            return;
        }

        using IDisposable lease = await locks.AcquireAsync(reference, cancellationToken);
        string key = reference.Key;
        if (await catalog.ReferenceAsync(task.ItemId, cancellationToken) != reference
            || await catalog.FindAsync(key, cancellationToken) is not { Hash: null }
            || !blobs.Exists(key))
        {
            return;
        }

        try
        {
            StoredBlob blob = await keys.BlobAsync(key, cancellationToken);
            await settlement.SettleAsync(key, await settlement.HashAsync(blob, blob.Encryption, reference.Size, cancellationToken), cancellationToken);
        }
        catch (SpaceLockedException)
        {
        }
    }
}
