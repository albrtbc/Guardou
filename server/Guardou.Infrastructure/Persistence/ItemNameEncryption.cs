using System.Runtime.CompilerServices;
using Guardou.Application.Spaces;
using Guardou.Domain.Files;
using Guardou.Infrastructure.Encryption;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Guardou.Infrastructure.Persistence;

internal sealed class ItemNameEncryption : SaveChangesInterceptor, IMaterializationInterceptor
{
    private readonly ConditionalWeakTable<DbContext, List<PlainName>> _pending = [];

    public static ItemNameEncryption Instance { get; } = new();

    private ItemNameEncryption()
    {
    }

    public object InitializedInstance(MaterializationInterceptionData materializationData, object entity)
    {
        if (entity is Item { ParentId: { } parentId } item
            && NameCipher.IsEncrypted(item.Name)
            && Keys(materializationData.Context).Find(item.OwnerId) is { } key)
        {
            item.ReplaceName(NameCipher.Decrypt(key, parentId, item.Name));
        }

        return entity;
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is { } context && Placed(context) is { Count: > 0 } entries)
        {
            Dictionary<string, ContentKey?> keys = OwnerKeys(context, entries);
            List<string> unkeyed = Unkeyed(keys);
            Encrypt(context, entries, keys, unkeyed.Count == 0 ? [] : EncryptedAmong(context, unkeyed).ToList());
        }

        return result;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context && Placed(context) is { Count: > 0 } entries)
        {
            Dictionary<string, ContentKey?> keys = OwnerKeys(context, entries);
            List<string> unkeyed = Unkeyed(keys);
            Encrypt(context, entries, keys, unkeyed.Count == 0 ? [] : await EncryptedAmong(context, unkeyed).ToListAsync(cancellationToken));
        }

        return result;
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        RestorePlainNames(eventData.Context, saved: true);
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        RestorePlainNames(eventData.Context, saved: true);
        return ValueTask.FromResult(result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
    {
        RestorePlainNames(eventData.Context, saved: false);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        RestorePlainNames(eventData.Context, saved: false);
        return Task.CompletedTask;
    }

    private static List<EntityEntry<Item>> Placed(DbContext context)
    {
        return context.ChangeTracker.Entries<Item>()
            .Where(entry => entry.Entity.ParentId is not null && (entry.State == EntityState.Added || IsReplaced(entry)))
            .ToList();
    }

    private static bool IsReplaced(EntityEntry<Item> entry)
    {
        return entry.State == EntityState.Modified
            && (entry.Property(item => item.Name).IsModified || entry.Property(item => item.ParentId).IsModified);
    }

    private static SpaceKeyRing Keys(DbContext context)
    {
        return ((AppDbContext)context).SpaceKeys;
    }

    private static Dictionary<string, ContentKey?> OwnerKeys(DbContext context, List<EntityEntry<Item>> entries)
    {
        return entries.Select(entry => entry.Entity.OwnerId).Distinct().ToDictionary(ownerId => ownerId, Keys(context).Find);
    }

    private static List<string> Unkeyed(Dictionary<string, ContentKey?> keys)
    {
        return keys.Where(owner => owner.Value is null).Select(owner => owner.Key).ToList();
    }

    private static IQueryable<string> EncryptedAmong(DbContext context, List<string> ownerIds)
    {
        return EncryptedSpaces.Ids(context).Where(id => ownerIds.Contains(id));
    }

    private void Encrypt(DbContext context, List<EntityEntry<Item>> entries, Dictionary<string, ContentKey?> keys, List<string> lockedOwners)
    {
        string? lockedOwner = lockedOwners.FirstOrDefault()
            ?? entries.Select(entry => entry.Entity).FirstOrDefault(item => NameCipher.IsEncrypted(item.Name))?.OwnerId;
        if (lockedOwner is not null)
        {
            throw new SpaceLockedException(lockedOwner);
        }

        List<PlainName> pending = _pending.GetOrCreateValue(context);
        foreach (EntityEntry<Item> entry in entries)
        {
            Item item = entry.Entity;
            if (keys[item.OwnerId] is not { } key || item.ParentId is not { } parentId)
            {
                continue;
            }

            pending.Add(new PlainName(entry, item.Name));
            entry.Property(changed => changed.Name).CurrentValue = NameCipher.Encrypt(key, parentId, item.Name);
        }
    }

    private void RestorePlainNames(DbContext? context, bool saved)
    {
        if (context is null || !_pending.TryGetValue(context, out List<PlainName>? pending))
        {
            return;
        }

        foreach ((EntityEntry<Item> entry, string name) in pending.Where(plain => plain.Entry.State != EntityState.Detached))
        {
            PropertyEntry<Item, string> property = entry.Property(item => item.Name);
            property.CurrentValue = name;
            if (saved)
            {
                property.OriginalValue = name;
                property.IsModified = false;
            }
        }

        _pending.Remove(context);
    }

    private sealed record PlainName(EntityEntry<Item> Entry, string Name);
}
