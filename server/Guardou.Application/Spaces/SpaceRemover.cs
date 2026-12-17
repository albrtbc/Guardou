using Guardou.Application.Audit;
using Guardou.Application.Files;
using Guardou.Application.Previews;
using Guardou.Application.Realtime;
using Guardou.Application.Uploads;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

internal sealed class SpaceRemover(
    ISpaceStore spaces,
    IItemStore items,
    ItemRemover remover,
    IPreviewCache previews,
    SpaceKeyRing keys,
    IRealtimeEvents events,
    UploadCleanup uploads,
    AuditLog audit)
{
    public async Task RemoveAsync(Space space, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> userIds = space.UserIds();
        await uploads.RemoveIntoTreeAsync(space.Id, null, cancellationToken);
        if (await items.FindRootAsync(space.Id, cancellationToken) is { } root)
        {
            await remover.RemoveAsync([root], cancellationToken);
        }

        previews.DeleteOwner(space.Id);
        spaces.Remove(space);
        await spaces.SaveAsync(cancellationToken);
        keys.Forget(space.Id);
        audit.SpaceDeleted(space.Id, space.OwnerId);
        await SpaceEvents.ChangedAsync(events, userIds, cancellationToken);
    }
}
