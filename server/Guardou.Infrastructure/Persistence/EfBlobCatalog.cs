using Guardou.Application.Files;
using Guardou.Domain.Files;
using Guardou.Domain.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Guardou.Infrastructure.Persistence;

internal sealed partial class EfBlobCatalog(AppDbContext context, IServiceScopeFactory scopes, ILogger<EfBlobCatalog> logger) : IBlobCatalog
{
    private DbSet<Blob> Blobs => context.Set<Blob>();

    private DbSet<Item> Items => context.Set<Item>();

    public async Task<bool> CanDiscardAsync(string key)
    {
        try
        {
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
            await using AsyncServiceScope scope = scopes.CreateAsyncScope();
            AppDbContext fresh = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return !await fresh.Set<Blob>().AnyAsync(blob => blob.Key == key, timeout.Token)
                && !await fresh.Set<Item>().AnyAsync(item => item.StorageKey == key || item.CopySourceKey == key, timeout.Token);
        }
        catch (Exception)
        {
            LogVerificationFailed();
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not verify an upload after a failed transaction. Its file was retained.")]
    private partial void LogVerificationFailed();

    public Task<BlobReference?> ReferenceAsync(Guid itemId, CancellationToken cancellationToken)
    {
        return Items.Where(item => item.Id == itemId && item.StorageKey != null)
            .Select(item => new BlobReference(item.StorageKey!, item.CopySourceKey, item.Size))
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task RedirectSourcesAsync(string oldKey, string newKey, CancellationToken cancellationToken)
    {
        Guid version = Guid.NewGuid();
        await Items.Where(item => item.CopySourceKey == oldKey)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.CopySourceKey, newKey)
                .SetProperty(item => EF.Property<Guid>(item, ItemConfiguration.Version), version), cancellationToken);
    }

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

    public async Task<IReadOnlyList<Guid>> UnidentifiedFileIdsAsync(bool missingOnly, CancellationToken cancellationToken)
    {
        IQueryable<Item> unidentified = Items
            .Where(item => item.CopySourceKey == null)
            .Join(Blobs.Where(blob => blob.Hash == null), item => item.StorageKey, blob => blob.Key, (item, _) => item);
        if (!missingOnly)
        {
            return await unidentified.Select(item => item.Id).ToListAsync(cancellationToken);
        }

        IQueryable<string?> covered = context.Set<QueuedTask>()
            .Where(task => task.Kind == TaskKind.Deduplication)
            .Join(Items, task => task.ItemId, item => item.Id, (_, item) => item.StorageKey);
        return await unidentified
            .Where(item => !covered.Contains(item.StorageKey))
            .GroupBy(item => item.StorageKey)
            .Select(group => group.Min(item => item.Id))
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
