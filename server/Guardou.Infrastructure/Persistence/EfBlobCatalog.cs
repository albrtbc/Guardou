using Guardou.Application.Files;
using Guardou.Domain.Files;
using Microsoft.EntityFrameworkCore;

namespace Guardou.Infrastructure.Persistence;

internal sealed class EfBlobCatalog(AppDbContext context) : IBlobCatalog
{
    private DbSet<Blob> Blobs => context.Set<Blob>();

    private DbSet<Item> Items => context.Set<Item>();

    public async Task<bool> ContainsAllAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        return keys.Count == 0 || await Blobs.CountAsync(blob => keys.Contains(blob.Key), cancellationToken) == keys.Count;
    }

    public Task<Blob?> FindAsync(string key, CancellationToken cancellationToken)
    {
        return Blobs.SingleOrDefaultAsync(blob => blob.Key == key, cancellationToken);
    }

    public Task<Blob?> FindByHashAsync(string ownerId, byte[] hash, CancellationToken cancellationToken)
    {
        return Blobs.SingleOrDefaultAsync(blob => blob.OwnerId == ownerId && blob.Hash == hash, cancellationToken);
    }

    public async Task<IReadOnlyList<Blob>> UnreferencedAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        return keys.Count == 0
            ? []
            : await Blobs
                .Where(blob => keys.Contains(blob.Key) && !Items.Any(item => item.StorageKey == blob.Key))
                .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> UnidentifiedFileIdsAsync(CancellationToken cancellationToken)
    {
        return await Items
            .Where(item => item.CopySourceKey == null)
            .Join(Blobs.Where(blob => blob.Hash == null), item => item.StorageKey, blob => blob.Key, (item, _) => item.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> KeysAsync(string ownerId, CancellationToken cancellationToken)
    {
        return await Blobs.Where(blob => blob.OwnerId == ownerId).Select(blob => blob.Key).ToListAsync(cancellationToken);
    }

    public void Add(Blob blob)
    {
        Blobs.Add(blob);
    }

    public void Remove(Blob blob)
    {
        Blobs.Remove(blob);
    }
}
