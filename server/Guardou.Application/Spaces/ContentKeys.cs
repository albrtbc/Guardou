using Guardou.Application.Files;
using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

internal sealed class ContentKeys(ISpaceStore spaces, SpaceKeyRing ring)
{
    public async Task<ContentKey?> ForOwnerAsync(string ownerId, CancellationToken cancellationToken)
    {
        Space? space = await spaces.FindAsync(ownerId, cancellationToken);
        return space is { IsEncrypted: true } ? ring.Find(space.Id) ?? throw new SpaceLockedException(space.Id) : null;
    }

    public async Task<StoredBlob> BlobAsync(string key, CancellationToken cancellationToken)
    {
        return new StoredBlob(key, await ForOwnerAsync(StorageKey.OwnerOf(key), cancellationToken));
    }
}
