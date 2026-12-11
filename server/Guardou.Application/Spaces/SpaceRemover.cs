using Guardou.Application.Files;
using Guardou.Application.Previews;
using Guardou.Application.Realtime;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Spaces;

internal sealed class SpaceRemover(
    ISpaceStore spaces,
    IItemStore items,
    ItemRemover remover,
    IPreviewCache previews,
    IRealtimeEvents events)
{
    public async Task RemoveAsync(Space space, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> userIds = space.UserIds();
        if (await items.FindRootAsync(space.Id, cancellationToken) is { } root)
        {
            await remover.RemoveAsync([root], cancellationToken);
        }

        previews.DeleteOwner(space.Id);
        spaces.Remove(space);
        await spaces.SaveAsync(cancellationToken);
        await SpaceEvents.ChangedAsync(events, userIds, cancellationToken);
    }
}
