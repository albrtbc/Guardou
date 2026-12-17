using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

internal sealed class SpaceAccess(ISpaceStore spaces, SpaceKeyRing keys, ISpaceSession session)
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

    public bool IsUnlocked(string userId, string spaceId)
    {
        return keys.IsUnlocked(userId, spaceId, session.StampFor(userId));
    }

    public void Unlock(string userId, string spaceId, ContentKey key)
    {
        string stamp = session.StampFor(userId) ?? throw new SpaceLockedException(spaceId);
        keys.Unlock(userId, spaceId, key, stamp);
    }

    public bool IsOpen(string userId, Space space)
    {
        return !space.IsEncrypted || keys.Use(userId, space.Id, session.StampFor(userId));
    }
}
