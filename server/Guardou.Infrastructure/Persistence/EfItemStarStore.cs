using Guardou.Application.Files;
using Guardou.Domain.Files;
using Microsoft.EntityFrameworkCore;

namespace Guardou.Infrastructure.Persistence;

internal sealed class EfItemStarStore(AppDbContext context) : IItemStarStore
{
    private DbSet<ItemStar> Stars => context.Set<ItemStar>();

    public async Task<IReadOnlySet<Guid>> StarredAmongAsync(
        string userId,
        IReadOnlyCollection<Guid> itemIds,
        CancellationToken cancellationToken)
    {
        return await OfUser(userId).Where(star => itemIds.Contains(star.ItemId)).Select(star => star.ItemId).ToHashSetAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> StarredAsync(string userId, CancellationToken cancellationToken)
    {
        return await OfUser(userId).Select(star => star.ItemId).ToListAsync(cancellationToken);
    }

    public async Task StarAsync(string userId, IReadOnlyCollection<Guid> itemIds, DateTimeOffset now, CancellationToken cancellationToken)
    {
        IReadOnlySet<Guid> starred = await StarredAmongAsync(userId, itemIds, cancellationToken);
        Stars.AddRange(itemIds.Distinct().Where(id => !starred.Contains(id)).Select(id => ItemStar.Create(userId, id, now)));
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task UnstarAsync(string userId, IReadOnlyCollection<Guid> itemIds, CancellationToken cancellationToken)
    {
        await OfUser(userId).Where(star => itemIds.Contains(star.ItemId)).ExecuteDeleteAsync(cancellationToken);
    }

    private IQueryable<ItemStar> OfUser(string userId)
    {
        return Stars.Where(star => star.UserId == userId);
    }
}
