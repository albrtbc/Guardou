using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

internal sealed class SpaceAccess(ISpaceStore spaces, SpaceKeyRing keys)
{
    public async Task<Space?> TryFindMemberSpaceAsync(string userId, string id, CancellationToken cancellationToken)
    {
        Space? space = await spaces.FindAsync(id, cancellationToken);
        return space is not null && space.HasAccess(userId) ? space : null;
    }

    public async Task<Space> FindMemberSpaceAsync(string userId, string id, CancellationToken cancellationToken)
    {
        return await TryFindMemberSpaceAsync(userId, id, cancellationToken) ?? throw new SpaceNotFoundException(id);
    }

    public async Task<Space> FindOpenSpaceAsync(string userId, string id, CancellationToken cancellationToken)
    {
        Space space = await FindMemberSpaceAsync(userId, id, cancellationToken);
        return IsOpen(userId, space) ? space : throw new SpaceLockedException(space.Id);
    }

    public async Task<Space> FindOwnedAsync(string userId, string id, CancellationToken cancellationToken)
    {
        Space space = await FindMemberSpaceAsync(userId, id, cancellationToken);
        return space.IsOwner(userId) ? space : throw new SpaceForbiddenException();
    }

    public bool IsOpen(string userId, Space space)
    {
        return !space.IsEncrypted || keys.Use(userId, space.Id);
    }
}
