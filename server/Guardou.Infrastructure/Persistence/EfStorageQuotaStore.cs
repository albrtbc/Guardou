using Guardou.Application.Quotas;
using Guardou.Domain.Files;
using Guardou.Domain.Spaces;
using Guardou.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Guardou.Infrastructure.Persistence;

internal sealed class EfStorageQuotaStore(AppDbContext context) : IStorageQuotaStore
{
    public async Task<string> AccountIdAsync(string treeId, CancellationToken cancellationToken)
    {
        return await context.Set<Space>().Where(space => space.Id == treeId)
            .Select(space => space.OwnerId).SingleOrDefaultAsync(cancellationToken) ?? treeId;
    }

    public async Task<StorageQuota> FindAsync(string ownerId, CancellationToken cancellationToken)
    {
        List<string> trees = await context.Set<Space>()
            .IgnoreAutoIncludes()
            .Where(space => space.OwnerId == ownerId)
            .Select(space => space.Id)
            .ToListAsync(cancellationToken);
        trees.Add(ownerId);
        long reserved = await context.Set<Upload>()
            .Join(context.Set<Item>(), upload => upload.FolderId, folder => folder.Id, (upload, folder) => new { upload.Size, folder.OwnerId })
            .Where(upload => trees.Contains(upload.OwnerId))
            .SumAsync(upload => upload.Size, cancellationToken);
        StorageQuota quota = await context.Users
            .Where(user => user.Id == ownerId)
            .Select(user => new StorageQuota(user.QuotaBytes, user.UsedBytes, 0))
            .SingleAsync(cancellationToken);
        return quota with { ReservedBytes = reserved };
    }
}
