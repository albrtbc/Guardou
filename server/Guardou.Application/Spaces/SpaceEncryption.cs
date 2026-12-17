using Guardou.Application.Audit;
using Guardou.Application.Realtime;
using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

public sealed class SpaceEncryption
{
    private readonly ISpaceStore _spaces;
    private readonly SpaceAccess _access;
    private readonly SpaceKeys _keys;
    private readonly SpaceKeyRing _ring;
    private readonly AuditLog _audit;
    private readonly IRealtimeEvents _events;

    internal SpaceEncryption(ISpaceStore spaces, SpaceAccess access, SpaceKeys keys, SpaceKeyRing ring, IRealtimeEvents events, AuditLog audit)
    {
        _spaces = spaces;
        _access = access;
        _keys = keys;
        _ring = ring;
        _audit = audit;
        _events = events;
    }

    public async Task UnlockAsync(string userId, string id, string passphrase, CancellationToken cancellationToken)
    {
        Space space = await _access.FindMemberSpaceAsync(userId, id, cancellationToken);
        _access.Unlock(userId, space.Id, Open(space, passphrase));
        _audit.SpaceUnlocked(space.Id);
        await _events.SpacesChangedAsync(userId, cancellationToken);
    }

    public async Task LockAsync(string userId, string id, CancellationToken cancellationToken)
    {
        Space space = await _access.FindMemberSpaceAsync(userId, id, cancellationToken);
        _ring.Lock(userId, space.Id);
        await _events.SpacesChangedAsync(userId, cancellationToken);
    }

    public void LockAll(string userId)
    {
        _ring.LockUser(userId);
    }

    public async Task ChangePassphraseAsync(
        string userId,
        string id,
        string passphrase,
        string newPassphrase,
        CancellationToken cancellationToken)
    {
        Space space = await _access.FindOwnedAsync(userId, id, cancellationToken);
        ContentKey key = Open(space, passphrase);
        space.ChangeKeyEnvelope(_keys.Seal(key, newPassphrase));
        await _spaces.SaveAsync(cancellationToken);
        _audit.SpacePassphraseChanged(space.Id);
    }

    private ContentKey Open(Space space, string passphrase)
    {
        try
        {
            return _keys.Open(space, passphrase);
        }
        catch (WrongPassphraseException)
        {
            _audit.SpaceUnlockFailed(space.Id);
            throw;
        }
    }
}
