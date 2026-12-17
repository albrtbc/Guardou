using Guardou.Application.Files;
using Guardou.Application.Persistence;
using Guardou.Application.Spaces;
using Guardou.Domain.Chat;
using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Chat;

internal sealed class ChatFolders(
    IItemStore items,
    OwnedItems owned,
    ISpaceStore spaces,
    IWriteTransactions transactions,
    TimeProvider time)
{
    public async Task<Item> EnsureAsync(Space space, CancellationToken cancellationToken)
    {
        return await ActiveAsync(space, cancellationToken)
            ?? await transactions.RunAsync(() => CreateAsync(space, cancellationToken), cancellationToken);
    }

    private async Task<Item?> ActiveAsync(Space space, CancellationToken cancellationToken)
    {
        return space.ChatFolderId is { } id && await owned.TryFindActiveAsync(space.Id, id, cancellationToken) is { } path
            ? path.Item
            : null;
    }

    private async Task<Item> CreateAsync(Space space, CancellationToken cancellationToken)
    {
        Item root = await owned.RootAsync(space.Id, cancellationToken);
        Item? folder = await items.FindChildAsync(root.Id, ChatMessageRule.FolderName, cancellationToken);
        if (folder is null)
        {
            folder = Item.CreateFolder(root, ChatMessageRule.FolderName, createdBy: null, time.GetUtcNow());
            items.Add(folder);
            await items.SaveAsync(cancellationToken);
        }

        space.UseChatFolder(folder.Id);
        await spaces.SaveAsync(cancellationToken);
        return folder;
    }
}
