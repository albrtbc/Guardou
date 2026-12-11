using Guardou.Application.Files;
using Guardou.Application.Quotas;
using Guardou.Application.Spaces;
using Guardou.Domain.Files;

namespace Guardou.Application.Realtime;

internal sealed class ItemChangeBroadcast(IRealtimeEvents events, QuotaWarnings quotas, ISpaceStore spaces) : IItemChangeObserver
{
    public async Task ChangedAsync(ItemChanges changes, CancellationToken cancellationToken)
    {
        foreach (IGrouping<string, ChangedFolder> owner in changes.Folders.GroupBy(folder => folder.OwnerId))
        {
            List<string> folderIds = owner.Select(folder => ItemId.Format(folder.FolderId)).Distinct().ToList();
            foreach (string userId in await RecipientsAsync(owner.Key, cancellationToken))
            {
                await events.ItemsChangedAsync(userId, folderIds, cancellationToken);
            }
        }

        foreach ((string ownerId, long bytes) in changes.UsageChanges)
        {
            await quotas.UsageChangedAsync(ownerId, bytes, cancellationToken);
        }
    }

    private async Task<IReadOnlyList<string>> RecipientsAsync(string ownerId, CancellationToken cancellationToken)
    {
        return (await spaces.FindAsync(ownerId, cancellationToken))?.UserIds() ?? [ownerId];
    }
}
