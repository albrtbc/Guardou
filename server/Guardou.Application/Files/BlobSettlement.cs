using Guardou.Application.Persistence;
using Guardou.Domain.Files;

namespace Guardou.Application.Files;

internal sealed class BlobSettlement(
    IBlobCatalog catalog,
    IItemStore items,
    IBlobStore blobs,
    IContentHasher hasher,
    IWriteTransactions transactions)
{
    public async Task<byte[]> HashAsync(StoredBlob source, ContentKey? encryption, long size, CancellationToken cancellationToken)
    {
        await using Stream content = blobs.OpenRead(source);
        if (content.Length != size)
        {
            throw new InvalidDataException("The stored file has an unexpected length.");
        }

        return await hasher.HashAsync(content, encryption, cancellationToken);
    }

    public async Task<IReadOnlyList<Item>?> TryLinkAsync(string key, byte[] hash, CancellationToken cancellationToken)
    {
        Blob? blob = await catalog.FindAsync(key, cancellationToken);
        return blob is not null && await catalog.FindByHashAsync(blob.OwnerId, hash, cancellationToken) is not null
            ? await SettleAsync(key, hash, written: false, cancellationToken)
            : null;
    }

    public async Task<IReadOnlyList<Item>> SettleAsync(string key, byte[] hash, CancellationToken cancellationToken)
    {
        return await SettleAsync(key, hash, written: true, cancellationToken) ?? [];
    }

    private async Task<IReadOnlyList<Item>?> SettleAsync(string key, byte[] hash, bool written, CancellationToken cancellationToken)
    {
        Settlement? settlement = await transactions.RunAsync(() => SettleInTransactionAsync(key, hash, written, cancellationToken), cancellationToken);
        if (settlement is { Discarded: true })
        {
            blobs.Delete(key);
        }

        return settlement?.Items;
    }

    private async Task<Settlement?> SettleInTransactionAsync(string key, byte[] hash, bool written, CancellationToken cancellationToken)
    {
        if (await catalog.FindAsync(key, cancellationToken) is not { } blob)
        {
            return new Settlement([], Discarded: true);
        }

        Blob? match = await catalog.FindByHashAsync(blob.OwnerId, hash, cancellationToken);
        if (match is null && !written)
        {
            return null;
        }

        string target = match?.Key ?? key;
        IReadOnlyList<Item> settled = await items.WithStorageKeyAsync(key, cancellationToken);
        foreach (Item item in settled)
        {
            item.AttachBlob(target);
        }

        if (target == key)
        {
            blob.Identify(hash);
        }
        else
        {
            await catalog.RedirectSourcesAsync(key, target, cancellationToken);
            catalog.Remove(blob);
        }

        await items.SaveAsync(cancellationToken);
        return new Settlement(settled, Discarded: target != key);
    }

    private sealed record Settlement(IReadOnlyList<Item> Items, bool Discarded);
}
