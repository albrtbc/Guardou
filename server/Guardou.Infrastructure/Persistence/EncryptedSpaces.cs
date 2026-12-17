using Guardou.Domain.Spaces;
using Microsoft.EntityFrameworkCore;

namespace Guardou.Infrastructure.Persistence;

internal static class EncryptedSpaces
{
    public static IQueryable<string> Ids(DbContext context)
    {
        return context.Set<Space>().AsNoTracking().Where(space => space.KeyEnvelope != null).Select(space => space.Id);
    }
}
