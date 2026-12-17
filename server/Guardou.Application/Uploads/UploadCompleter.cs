using Guardou.Application.Files;
using Guardou.Application.Persistence;
using Guardou.Application.Previews;
using Guardou.Application.Quotas;
using Guardou.Application.Spaces;
using Guardou.Domain.Files;
using Guardou.Domain.Tasks;

namespace Guardou.Application.Uploads;

public sealed class UploadCompleter
{
    private readonly IUploadStore _uploads;
    private readonly IUploadContent _content;
    private readonly OwnedUploads _owned;
    private readonly IItemStore _store;
    private readonly IBlobStore _blobs;
    private readonly IBlobCatalog _catalog;
    private readonly IContentHasher _hasher;
    private readonly IWriteTransactions _transactions;
    private readonly WritableItems _items;
    private readonly ItemPlacement _placement;
    private readonly ItemMoveLocks _moveLocks;
    private readonly ItemEntryFactory _entries;
    private readonly PreviewTasks _previews;
    private readonly ContentKeys _keys;
    private readonly StorageReservations _reservations;
    private readonly TimeProvider _time;

    internal UploadCompleter(
        IUploadStore uploads,
        IUploadContent content,
        OwnedUploads owned,
        IItemStore store,
        IBlobStore blobs,
        IBlobCatalog catalog,
        IContentHasher hasher,
        IWriteTransactions transactions,
        WritableItems items,
        ItemPlacement placement,
        ItemMoveLocks moveLocks,
        ItemEntryFactory entries,
        PreviewTasks previews,
        ContentKeys keys,
        StorageReservations reservations,
        TimeProvider time)
    {
        _uploads = uploads;
        _content = content;
        _owned = owned;
        _store = store;
        _blobs = blobs;
        _catalog = catalog;
        _hasher = hasher;
        _transactions = transactions;
        _items = items;
        _placement = placement;
        _moveLocks = moveLocks;
        _entries = entries;
        _previews = previews;
        _reservations = reservations;
        _time = time;
        _keys = keys;
    }

    public async Task<ItemEntry?> CompleteAsync(string userId, string id, ConflictPolicy conflict, CancellationToken cancellationToken)
    {
        Upload upload = await _owned.FindAsync(userId, id, cancellationToken);
        if (!await _content.IsCompleteAsync(upload.Id, cancellationToken))
        {
            throw new InvalidItemRequestException("The upload is not complete.");
        }

        Item folder = await EnsureFoldersWithinDepthAsync(userId, upload, cancellationToken);
        string? placedName = conflict == ConflictPolicy.Replace
            ? upload.Name
            : await _placement.ResolveNameAsync(folder, upload.Name, conflict, null, cancellationToken);
        Item? item = placedName is null ? null : await StoreAsync(folder, upload, placedName, conflict, cancellationToken);
        await ForgetAsync(upload, cancellationToken);
        if (item is null)
        {
            return null;
        }

        await _previews.EnqueueAsync([item], TaskPriority.Normal, cancellationToken);
        return await _entries.CreateAsync(item, userId, cancellationToken);
    }

    private async Task<Item> EnsureFoldersWithinDepthAsync(string userId, Upload upload, CancellationToken cancellationToken)
    {
        SemaphoreSlim treeLock = await _moveLocks.ForTreeAsync(_store, userId, upload.FolderId, cancellationToken);
        await treeLock.WaitAsync(cancellationToken);
        try
        {
            ItemPath target = await _items.FindActiveAsync(userId, ItemId.Format(upload.FolderId), cancellationToken);
            FolderDepth.EnsureWithin(target.Ancestors.Count + upload.Destination.FolderNames.Count);
            return await EnsureFoldersAsync(target.Item, upload, cancellationToken);
        }
        finally
        {
            treeLock.Release();
        }
    }

    private async Task<Item> StoreAsync(Item folder, Upload upload, string name, ConflictPolicy conflict, CancellationToken cancellationToken)
    {
        ContentKey? encryption = await _keys.ForOwnerAsync(folder.OwnerId, cancellationToken);
        byte[] hash = await HashAsync(upload, encryption, cancellationToken);
        UploadContent content = new(folder, upload, name, hash, encryption, conflict);
        string? written = await _catalog.FindByHashAsync(folder.OwnerId, hash, cancellationToken) is null
            ? await WriteAsync(content, cancellationToken)
            : null;
        return await TryAddAsync(content, written, cancellationToken)
            ?? await TryAddAsync(content, await WriteAsync(content, cancellationToken), cancellationToken)
            ?? throw new InvalidOperationException("The upload has no stored content.");
    }

    private async Task<byte[]> HashAsync(Upload upload, ContentKey? encryption, CancellationToken cancellationToken)
    {
        await using Stream stream = _content.OpenRead(upload.Id);
        return await _hasher.HashAsync(stream, encryption, cancellationToken);
    }

    private async Task<string> WriteAsync(UploadContent content, CancellationToken cancellationToken)
    {
        DateTimeOffset modified = content.Upload.Modified ?? _time.GetUtcNow();
        StoredBlob blob = StoredBlob.Create(content.Folder.OwnerId, Guid.CreateVersion7(), content.Name, modified, content.Encryption);
        Task MoveAsync() => _content.MoveToBlobAsync(content.Upload.Id, blob, modified, cancellationToken);
        if (blob.Encryption is null)
        {
            await MoveAsync();
        }
        else
        {
            await _reservations.WriteAsync(_blobs.EncryptedLength(content.Upload.Size), MoveAsync, cancellationToken);
        }

        return blob.Key;
    }

    private async Task<Item?> TryAddAsync(UploadContent content, string? written, CancellationToken cancellationToken)
    {
        try
        {
            Item? item = await _transactions.RunAsync(() => AddInTransactionAsync(content, written, cancellationToken), cancellationToken);
            if (written is not null && item?.StorageKey != written)
            {
                _blobs.Delete(written);
            }

            return item;
        }
        catch
        {
            if (written is not null && await _catalog.CanDiscardAsync(written))
            {
                _blobs.Delete(written);
            }

            throw;
        }
    }

    private async Task<Item?> AddInTransactionAsync(UploadContent content, string? written, CancellationToken cancellationToken)
    {
        Upload upload = content.Upload;
        string? key = (await _catalog.FindByHashAsync(content.Folder.OwnerId, content.Hash, cancellationToken))?.Key;
        if (key is null && written is null)
        {
            return null;
        }

        if (content.Conflict == ConflictPolicy.Replace)
        {
            await _placement.ResolveNameAsync(content.Folder, content.Name, content.Conflict, null, cancellationToken);
        }

        if (key is null)
        {
            key = written!;
            _catalog.Add(Blob.Create(key, upload.Size, content.Hash));
        }

        DateTimeOffset now = _time.GetUtcNow();
        StoredFile file = new(Guid.CreateVersion7(), content.Name, upload.Size, key, upload.Modified ?? now);
        Item item = Item.CreateFile(content.Folder, file, upload.OwnerId, now);
        _store.Add(item);
        await _store.SaveAsync(cancellationToken);
        return item;
    }

    private async Task ForgetAsync(Upload upload, CancellationToken cancellationToken)
    {
        await _content.DeleteAsync(upload.Id, cancellationToken);
        _uploads.Remove(upload);
        await _uploads.SaveAsync(cancellationToken);
    }

    private async Task<Item> EnsureFoldersAsync(Item folder, Upload upload, CancellationToken cancellationToken)
    {
        foreach (string name in upload.Destination.FolderNames)
        {
            Item? existing = await _store.FindChildAsync(folder.Id, name, cancellationToken);
            if (existing is { IsFolder: false })
            {
                throw ItemConflictException.ForName(name);
            }

            if (existing is null)
            {
                existing = Item.CreateFolder(folder, name, upload.OwnerId, _time.GetUtcNow());
                _store.Add(existing);
                await _store.SaveAsync(cancellationToken);
            }

            folder = existing;
        }

        return folder;
    }

    private sealed record UploadContent(Item Folder, Upload Upload, string Name, byte[] Hash, ContentKey? Encryption, ConflictPolicy Conflict);
}
