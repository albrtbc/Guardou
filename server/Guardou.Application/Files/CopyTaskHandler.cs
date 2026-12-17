using Guardou.Application.Previews;
using Guardou.Application.Spaces;
using Guardou.Application.Tasks;
using Guardou.Domain.Files;
using Guardou.Domain.Tasks;

namespace Guardou.Application.Files;

internal sealed class CopyTaskHandler(
    IItemStore items,
    IBlobStore blobs,
    ContentKeys keys,
    BlobSettlement settlement,
    PreviewTasks previews,
    TrashService trash) : ITaskHandler
{
    public TaskKind Kind => TaskKind.Copy;

    public async Task ExecuteAsync(QueuedTask task, CancellationToken cancellationToken)
    {
        if (await items.FindAnyAsync(task.ItemId, cancellationToken) is not { CopySourceKey: { } sourceKey, StorageKey: { } key } copy)
        {
            return;
        }

        if (!blobs.Exists(sourceKey))
        {
            await TrashAsync(copy, cancellationToken);
            return;
        }

        StoredBlob source = await keys.BlobAsync(sourceKey, cancellationToken);
        StoredBlob target = await keys.BlobAsync(key, cancellationToken);
        byte[] hash = await settlement.HashAsync(source, target.Encryption, cancellationToken);
        IReadOnlyList<Item> copies = await settlement.TryLinkAsync(key, hash, cancellationToken)
            ?? await WriteAsync(source, target, hash, cancellationToken);
        await previews.EnqueueAsync(copies, TaskPriority.Normal, cancellationToken);
    }

    private async Task<IReadOnlyList<Item>> WriteAsync(StoredBlob source, StoredBlob target, byte[] hash, CancellationToken cancellationToken)
    {
        await blobs.CopyAsync(source, target, cancellationToken);
        return await settlement.SettleAsync(target.Key, hash, cancellationToken);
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
