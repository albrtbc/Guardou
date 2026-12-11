using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

internal sealed class SpaceAccess(ISpaceStore spaces)
{
    public async Task<Space> FindMemberSpaceAsync(string userId, string id, CancellationToken cancellationToken)
    {
        Space? space = await spaces.FindAsync(id, cancellationToken);
        return space is not null && space.HasAccess(userId) ? space : throw new SpaceNotFoundException(id);
    }

    public async Task<Space> FindOwnedAsync(string userId, string id, CancellationToken cancellationToken)
    {
        Space space = await FindMemberSpaceAsync(userId, id, cancellationToken);
        return space.IsOwner(userId) ? space : throw new SpaceForbiddenException();
    }
}
