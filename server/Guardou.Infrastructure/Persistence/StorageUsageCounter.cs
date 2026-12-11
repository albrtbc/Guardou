using Guardou.Domain.Files;
using Guardou.Domain.Spaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Guardou.Infrastructure.Persistence;

internal sealed class StorageUsageCounter(AppDbContext context)
{
    public async Task<IReadOnlyDictionary<string, long>> PendingChangesAsync(CancellationToken cancellationToken)
    {
        List<(string OwnerId, long Bytes)> changes = context.ChangeTracker.Entries<Item>()
            .Select(entry => (entry.Entity.OwnerId, Bytes: BytesOf(entry)))
            .Where(change => change.Bytes != 0)
            .ToList();
        IReadOnlyDictionary<string, string> accounts = await AccountsAsync(changes.Select(change => change.OwnerId).Distinct().ToList(), cancellationToken);
        return changes
            .GroupBy(change => accounts.GetValueOrDefault(change.OwnerId, change.OwnerId))
            .ToDictionary(account => account.Key, account => account.Sum(change => change.Bytes));
    }

    private async Task<IReadOnlyDictionary<string, string>> AccountsAsync(List<string> ownerIds, CancellationToken cancellationToken)
    {
        return ownerIds.Count == 0
            ? new Dictionary<string, string>()
            : await context.Set<Space>()
                .IgnoreAutoIncludes()
                .Where(space => ownerIds.Contains(space.Id))
                .ToDictionaryAsync(space => space.Id, space => space.OwnerId, cancellationToken);
    }

    public async Task ApplyAsync(IReadOnlyDictionary<string, long> changes, CancellationToken cancellationToken)
    {
        foreach ((string ownerId, long bytes) in changes)
        {
            await context.Users
                .Where(user => user.Id == ownerId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.UsedBytes, user => user.UsedBytes + bytes), cancellationToken);
        }
    }

    private static long BytesOf(EntityEntry<Item> entry)
    {
        return entry.State switch
        {
            EntityState.Added => entry.Entity.Size,
            EntityState.Deleted => -entry.Entity.Size,
            _ => 0,
        };
    }
}
