using Guardou.Application.Files;
using Guardou.Application.Spaces;
using Guardou.Application.Tasks;
using Guardou.Domain.Files;
using Guardou.Domain.Previews;
using Guardou.Domain.Tasks;

namespace Guardou.Application.Previews;

internal sealed class PreviewTaskHandler(IItemStore items, IPreviewRenderer renderer, IPreviewCache cache, ContentKeys keys) : ITaskHandler
{
    public TaskKind Kind => TaskKind.Preview;

    public async Task ExecuteAsync(QueuedTask task, CancellationToken cancellationToken)
    {
        if (await items.FindAnyAsync(task.ItemId, cancellationToken) is not { StorageKey: { } key } item
            || item.IsCopying
            || cache.Contains(item.OwnerId, item.Id))
        {
            return;
        }

        try
        {
            await RenderAsync(item, key, cancellationToken);
        }
        catch (SpaceLockedException)
        {
        }
    }

    private async Task RenderAsync(Item item, string key, CancellationToken cancellationToken)
    {
        StoredBlob blob = await keys.BlobAsync(key, cancellationToken);
        IReadOnlyDictionary<PreviewSize, byte[]> previews;
        try
        {
            previews = await renderer.RenderAsync(blob, item.Name, cancellationToken);
        }
        catch (Exception) when (blob.Encryption is not null && !cancellationToken.IsCancellationRequested)
        {
            throw new InvalidDataException("The encrypted file could not be previewed.");
        }

        foreach ((PreviewSize size, byte[] preview) in previews)
        {
            await cache.WriteAsync(item.OwnerId, item.Id, size, preview, blob.Encryption, cancellationToken);
        }
    }
}
