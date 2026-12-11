using Guardou.Application.Spaces;
using Guardou.Domain.Spaces;
using Microsoft.EntityFrameworkCore;

namespace Guardou.Infrastructure.Persistence;

internal sealed class EfSpaceStore(AppDbContext context) : ISpaceStore
{
    private DbSet<Space> Spaces => context.Set<Space>();

    public Task<Space?> FindAsync(string id, CancellationToken cancellationToken)
    {
        return Spaces.SingleOrDefaultAsync(space => space.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<Space>> FindManyAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken)
    {
        return await Spaces.Where(space => ids.Contains(space.Id)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Space>> OfUserAsync(string userId, CancellationToken cancellationToken)
    {
        return await Spaces
            .Where(space => space.OwnerId == userId || space.Members.Any(member => member.UserId == userId))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Space>> OwnedByAsync(string userId, CancellationToken cancellationToken)
    {
        return await Spaces.Where(space => space.OwnerId == userId).ToListAsync(cancellationToken);
    }

    public void Add(Space space)
    {
        Spaces.Add(space);
    }

    public void Remove(Space space)
    {
        Spaces.Remove(space);
    }

    public Task SaveAsync(CancellationToken cancellationToken)
    {
        return context.SaveChangesAsync(cancellationToken);
    }
}
