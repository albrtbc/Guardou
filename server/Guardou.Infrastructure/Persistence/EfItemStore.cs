using Guardou.Application.Files;
using Guardou.Application.Spaces;
using Guardou.Domain.Files;
using Guardou.Domain.Tasks;
using Guardou.Infrastructure.Encryption;
using Guardou.Infrastructure.Indexing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;

namespace Guardou.Infrastructure.Persistence;

internal sealed class EfItemStore(
    AppDbContext context,
    ItemIndexWriter index,
    StorageUsageCounter usage,
    ItemChangeOutbox outbox,
    SpaceKeyRing keys) : IItemStore
{
    private const int UniqueConstraintFailed = 2067;

    private DbSet<Item> Items => context.Set<Item>();

    public Task<Item?> FindAsync(string ownerId, Guid id, CancellationToken cancellationToken)
    {
        return Items.SingleOrDefaultAsync(item => item.Id == id && item.OwnerId == ownerId, cancellationToken);
    }

    public Task<Item?> FindAnyAsync(Guid id, CancellationToken cancellationToken)
    {
        return Items.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> FindManyAsync(string ownerId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        return ids.Count == 0
            ? []
            : await Items.Where(item => item.OwnerId == ownerId && ids.Contains(item.Id)).ToListAsync(cancellationToken);
    }

    public Task<Item?> FindRootAsync(string ownerId, CancellationToken cancellationToken)
    {
        return Items.SingleOrDefaultAsync(item => item.OwnerId == ownerId && item.ParentId == null, cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> RootIdsAsync(CancellationToken cancellationToken)
    {
        return await Items.Where(item => item.ParentId == null).Select(item => item.Id).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> RootsOfAsync(IReadOnlyCollection<string> ownerIds, CancellationToken cancellationToken)
    {
        return await Items.Where(item => item.ParentId == null && ownerIds.Contains(item.OwnerId)).ToListAsync(cancellationToken);
    }

    public async Task<Item?> FindChildAsync(Guid parentId, string name, CancellationToken cancellationToken)
    {
        string storedName = await StoredNameAsync(parentId, name, cancellationToken);
        return await Items.SingleOrDefaultAsync(
            item => item.ParentId == parentId && item.Name == storedName && item.Trashed == null,
            cancellationToken);
    }

    private async Task<string> StoredNameAsync(Guid parentId, string name, CancellationToken cancellationToken)
    {
        IQueryable<string> encrypted = EncryptedSpaces.Ids(context);
        var parent = await Items
            .Where(item => item.Id == parentId)
            .Select(item => new { item.OwnerId, Encrypted = encrypted.Contains(item.OwnerId) })
            .SingleOrDefaultAsync(cancellationToken);
        return parent is { Encrypted: true }
            ? NameCipher.Encrypt(keys.Find(parent.OwnerId) ?? throw new SpaceLockedException(parent.OwnerId), parentId, name)
            : name;
    }

    public async Task<IReadOnlyList<Item>> ChildrenAsync(Guid parentId, CancellationToken cancellationToken)
    {
        return await Items.Where(item => item.ParentId == parentId && item.Trashed == null).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> AncestryAsync(string ownerId, Guid id, CancellationToken cancellationToken)
    {
        return await ItemTreeQueries.Ancestry(Items, ownerId, id).ToListAsync(cancellationToken);
    }

    public Task<IReadOnlyList<Item>> SubtreeAsync(Guid rootId, CancellationToken cancellationToken)
    {
        return LoadSubtreeAsync(rootId, includeTrashed: true, cancellationToken);
    }

    public Task<IReadOnlyList<Item>> ActiveSubtreeAsync(Guid rootId, CancellationToken cancellationToken)
    {
        return LoadSubtreeAsync(rootId, includeTrashed: false, cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> ActiveSubtreeAsync(Guid rootId, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        List<Item> items = await ItemTreeQueries.Subtree(Items, rootId, includeTrashed: false, limit).ToListAsync(cancellationToken);
        return ItemTreeQueries.BreadthFirst(rootId, items);
    }

    private async Task<IReadOnlyList<Item>> LoadSubtreeAsync(Guid rootId, bool includeTrashed, CancellationToken cancellationToken)
    {
        List<Item> items = await ItemTreeQueries.Subtree(Items, rootId, includeTrashed).ToListAsync(cancellationToken);
        return ItemTreeQueries.BreadthFirst(rootId, items);
    }

    public async Task<IReadOnlyList<Guid>> ChildFolderIdsAsync(IReadOnlyCollection<Guid> parentIds, CancellationToken cancellationToken)
    {
        List<Guid?> parents = parentIds.Select(id => (Guid?)id).ToList();
        return await Items
            .AsNoTracking()
            .Where(item => item.Kind == ItemKind.Folder && parents.Contains(item.ParentId))
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<string?> OwnerOfAsync(Guid id, CancellationToken cancellationToken)
    {
        return await Items
            .AsNoTracking()
            .Where(item => item.Id == id)
            .Select(item => item.OwnerId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> TrashedAsync(string ownerId, CancellationToken cancellationToken)
    {
        return await Items.Where(item => item.OwnerId == ownerId && item.Trashed != null).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, int>> TrashedCountsAsync(
        IReadOnlyCollection<string> ownerIds,
        CancellationToken cancellationToken)
    {
        return await Items
            .Where(item => item.Trashed != null && ownerIds.Contains(item.OwnerId))
            .GroupBy(item => item.OwnerId)
            .Select(owner => new { owner.Key, Count = owner.Count() })
            .ToDictionaryAsync(owner => owner.Key, owner => owner.Count, cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> TrashedBeforeAsync(DateTimeOffset cutoff, CancellationToken cancellationToken)
    {
        return await Items.Where(item => item.Trashed != null && item.Trashed < cutoff).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> ActiveFilesAsync(Guid? after, int limit, CancellationToken cancellationToken)
    {
        return await Items
            .AsNoTracking()
            .Where(item => item.Kind == ItemKind.File && item.Trashed == null && (after == null || item.Id.CompareTo(after.Value) > 0))
            .OrderBy(item => item.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> RecentAsync(
        string userId,
        ItemKind kind,
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        IQueryable<ItemOpen> opens = context.Set<ItemOpen>().Where(open => open.UserId == userId);
        IQueryable<Item> created = Items.Where(item => item.CreatedBy == userId && item.Kind == kind);
        IQueryable<Item> opened = opens.Join(Items, open => open.ItemId, item => item.Id, (_, item) => item).Where(item => item.Kind == kind);
        return await created
            .Union(opened)
            .AsNoTracking()
            .Where(item => item.ParentId != null && item.Trashed == null)
            .Select(item => new
            {
                Item = item,
                Opened = opens.Where(open => open.ItemId == item.Id).Select(open => (DateTimeOffset?)open.Opened).FirstOrDefault(),
            })
            .OrderByDescending(candidate => candidate.Opened > candidate.Item.Created ? candidate.Opened : candidate.Item.Created)
            .ThenByDescending(candidate => candidate.Item.Id)
            .Skip(skip)
            .Take(take)
            .Select(candidate => candidate.Item)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> CopyingFileIdsAsync(bool missingOnly, CancellationToken cancellationToken)
    {
        IQueryable<Item> copying = Items.Where(item => item.CopySourceKey != null);
        if (missingOnly)
        {
            copying = copying.Where(item => !context.Set<QueuedTask>().Any(task => task.Kind == TaskKind.Copy && task.ItemId == item.Id));
        }

        return await copying.Select(item => item.Id).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Item>> WithStorageKeyAsync(string storageKey, CancellationToken cancellationToken)
    {
        return await Items.Where(item => item.StorageKey == storageKey).ToListAsync(cancellationToken);
    }

    public async Task<long> PendingCopyBytesAsync(CancellationToken cancellationToken)
    {
        IQueryable<string?> targets = Items.Where(item => item.CopySourceKey != null).Select(item => item.StorageKey);
        IQueryable<string> encrypted = EncryptedSpaces.Ids(context);
        var pending = context.Set<Blob>()
            .Where(blob => targets.Contains(blob.Key))
            .Select(blob => new { blob.Size, Encrypted = encrypted.Contains(blob.OwnerId) });
        long bytes = 0;
        await foreach (var target in pending.AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            bytes = checked(bytes + (target.Encrypted ? ContentCipher.EncryptedLength(target.Size) : target.Size));
        }

        return bytes;
    }

    public void Add(Item item)
    {
        Items.Add(item);
    }

    public void Remove(Item item)
    {
        Items.Remove(item);
    }

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ChangedFolder> folders = ChangedFolders();
        IReadOnlyDictionary<string, long> changes = await usage.PendingChangesAsync(cancellationToken);
        await SaveChangesAsync(changes, cancellationToken);
        await outbox.AddAsync(new ItemChanges(folders, changes), cancellationToken);
    }

    private List<ChangedFolder> ChangedFolders()
    {
        return context.ChangeTracker.Entries<Item>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .SelectMany(FoldersOf)
            .Distinct()
            .ToList();
    }

    private static IEnumerable<ChangedFolder> FoldersOf(EntityEntry<Item> entry)
    {
        Item item = entry.Entity;
        if (item.IsFolder)
        {
            yield return new ChangedFolder(item.OwnerId, item.Id);
        }

        if (item.ParentId is { } parentId)
        {
            yield return new ChangedFolder(item.OwnerId, parentId);
        }

        if (entry.State == EntityState.Modified && entry.Property(changed => changed.ParentId).OriginalValue is { } originalParentId)
        {
            yield return new ChangedFolder(item.OwnerId, originalParentId);
        }
    }

    private async Task SaveChangesAsync(IReadOnlyDictionary<string, long> changes, CancellationToken cancellationToken)
    {
        try
        {
            await SaveTrackedChangesAsync(changes, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ItemChangedException();
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteExtendedErrorCode: UniqueConstraintFailed })
        {
            throw new ItemConflictException("An item with the same name already exists in the folder.");
        }
    }

    private async Task SaveTrackedChangesAsync(IReadOnlyDictionary<string, long> changes, CancellationToken cancellationToken)
    {
        if (changes.Count == 0)
        {
            await index.SaveAsync(cancellationToken);
            return;
        }

        await using IDbContextTransaction? transaction = context.Database.CurrentTransaction is null
            ? await context.Database.BeginTransactionAsync(cancellationToken)
            : null;
        await usage.ApplyAsync(changes, cancellationToken);
        await index.SaveAsync(cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
