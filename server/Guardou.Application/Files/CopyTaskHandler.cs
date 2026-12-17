using Guardou.Application.Previews;
using Guardou.Application.Spaces;
using Guardou.Application.Tasks;
using Guardou.Domain.Files;
using Guardou.Domain.Tasks;

namespace Guardou.Application.Files;

internal sealed class CopyTaskHandler(
    IItemStore items,
    IBlobCatalog catalog,
    BlobLocks locks,
    IBlobStore blobs,
    ContentKeys keys,
    BlobSettlement settlement,
    PreviewTasks previews,
    TrashService trash) : ITaskHandler
{
    public TaskKind Kind => TaskKind.Copy;

    public async Task ExecuteAsync(QueuedTask task, CancellationToken cancellationToken)
    {
        while (await catalog.ReferenceAsync(task.ItemId, cancellationToken) is { Source: { } sourceKey } reference)
        {
            using IDisposable lease = await locks.AcquireAsync(reference, cancellationToken);
            if (await catalog.ReferenceAsync(task.ItemId, cancellationToken) != reference)
            {
                continue;
            }

            await CopyAsync(task.ItemId, sourceKey, reference.Key, reference.Size, cancellationToken);
            return;
        }
    }

    private async Task CopyAsync(Guid itemId, string sourceKey, string key, long size, CancellationToken cancellationToken)
    {
        if (!blobs.Exists(sourceKey))
        {
            if (blobs.Exists(key))
            {
                throw new InvalidDataException("Cannot verify the completed copy without its source.");
            }

            if (await items.FindAnyAsync(itemId, cancellationToken) is { } copy)
            {
                await TrashAsync(copy, cancellationToken);
            }

            return;
        }

        StoredBlob source = await keys.BlobAsync(sourceKey, cancellationToken);
        StoredBlob target = await keys.BlobAsync(key, cancellationToken);
        byte[] hash = await settlement.HashAsync(source, target.Encryption, size, cancellationToken);
        IReadOnlyList<Item>? copies = null;
        if (blobs.Exists(key))
        {
            byte[] existing = await settlement.HashAsync(target, target.Encryption, size, cancellationToken);
            if (!hash.AsSpan().SequenceEqual(existing))
            {
                throw new InvalidDataException("The stored copy does not match its source.");
            }
        }
        else
        {
            copies = await settlement.TryLinkAsync(key, hash, cancellationToken);
            if (copies is null)
            {
                await blobs.CopyAsync(source, target, cancellationToken);
            }
        }

        copies ??= await settlement.SettleAsync(key, hash, cancellationToken);
        await previews.EnqueueAsync(copies, TaskPriority.Normal, cancellationToken);
    }

    private async Task TrashAsync(Item copy, CancellationToken cancellationToken)
    {
        try
        {
            await trash.MoveToTrashAsync(copy.OwnerId, [ItemId.Format(copy.Id)], cancellationToken);
        }
        catch (ItemNotFoundException)
        {
        }
    }
}
