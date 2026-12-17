using Guardou.Application.Files;
using Guardou.Application.Spaces;
using Guardou.Domain.Chat;
using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Chat;

internal sealed class ChatFolders(
    IItemStore items,
    OwnedItems owned,
    ISpaceStore spaces,
    ItemPlacement placement,
    TimeProvider time)
{
    public async Task<Item?> ActiveAsync(Space space, CancellationToken cancellationToken)
    {
        return space.ChatFolderId is { } id
            && await owned.TryFindActiveAsync(space.Id, id, cancellationToken) is { Item: { IsFolder: true, IsRoot: false } folder }
            ? folder
            : null;
    }

    public async Task<Item> EnsureAsync(Space space, CancellationToken cancellationToken)
    {
        if (await ActiveAsync(space, cancellationToken) is { } existing)
        {
            return existing;
        }

        Item root = await owned.RootAsync(space.Id, cancellationToken);
        string name = await placement.ResolveNameAsync(root, ChatMessageRule.FolderName, ConflictPolicy.Rename, null, cancellationToken)
            ?? throw ItemConflictException.ForName(ChatMessageRule.FolderName);
        Item folder = Item.CreateFolder(root, name, createdBy: null, time.GetUtcNow());
        items.Add(folder);
        await items.SaveAsync(cancellationToken);
        space.UseChatFolder(folder.Id);
        await spaces.SaveAsync(cancellationToken);
        return folder;
    }
}
