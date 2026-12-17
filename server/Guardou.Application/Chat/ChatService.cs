using Guardou.Application.Files;
using Guardou.Application.Realtime;
using Guardou.Application.Spaces;
using Guardou.Application.Users;
using Guardou.Domain.Chat;
using Guardou.Domain.Files;
using Guardou.Domain.Spaces;

namespace Guardou.Application.Chat;

public sealed class ChatService
{
    private const int MaximumPageSize = 100;

    private readonly IChatStore _chat;
    private readonly IItemStore _items;
    private readonly OwnedItems _owned;
    private readonly ItemRemover _remover;
    private readonly ItemEntryFactory _entries;
    private readonly IUserDirectory _users;
    private readonly SpaceAccess _access;
    private readonly ContentKeys _keys;
    private readonly IMessageCipher _cipher;
    private readonly ChatFolders _folders;
    private readonly IRealtimeEvents _events;
    private readonly TimeProvider _time;

    internal ChatService(
        IChatStore chat,
        IItemStore items,
        OwnedItems owned,
        ItemRemover remover,
        ItemEntryFactory entries,
        IUserDirectory users,
        SpaceAccess access,
        ContentKeys keys,
        IMessageCipher cipher,
        ChatFolders folders,
        IRealtimeEvents events,
        TimeProvider time)
    {
        _chat = chat;
        _items = items;
        _owned = owned;
        _remover = remover;
        _entries = entries;
        _users = users;
        _access = access;
        _keys = keys;
        _cipher = cipher;
        _folders = folders;
        _events = events;
        _time = time;
    }

    public async Task<IReadOnlyList<ChatMessageEntry>> ListAsync(
        string userId,
        string spaceId,
        long? before,
        int limit,
        CancellationToken cancellationToken)
    {
        if (limit is < 1 or > MaximumPageSize)
        {
            throw new InvalidChatRequestException($"The limit must be 1 to {MaximumPageSize}.");
        }

        Space space = await _access.FindOpenSpaceAsync(userId, spaceId, cancellationToken);
        IReadOnlyList<ChatMessage> messages = await _chat.PageAsync(space.Id, before, limit, cancellationToken);
        return await EntriesAsync(space, messages, userId, cancellationToken);
    }

    public async Task<ChatMessageEntry> SendAsync(
        string userId,
        string spaceId,
        string text,
        IReadOnlyList<string> attachmentIds,
        CancellationToken cancellationToken)
    {
        Space space = await _access.FindOpenSpaceAsync(userId, spaceId, cancellationToken);
        List<string> references = attachmentIds.Distinct().ToList();
        string validText = ChatMessageRule.TryNormalize(text, references.Count)
            ?? throw new InvalidChatRequestException(
                $"A message needs text or attachments: up to {ChatMessageRule.MaximumLength} characters and {ChatMessageRule.MaximumAttachments} attachments.");
        IReadOnlyList<Guid> itemIds = await AttachableAsync(space, references, cancellationToken);
        DateTimeOffset now = _time.GetUtcNow();
        ChatMessage message = ChatMessage.Create(space.Id, userId, await SealAsync(space, validText, cancellationToken), itemIds, now);
        _chat.Add(message);
        await MarkReadAsync(space.Id, userId, now, cancellationToken);
        await ChangedAsync(space, [], cancellationToken);
        return (await EntriesAsync(space, [message], userId, cancellationToken)).Single();
    }

    public async Task DeleteAsync(string userId, string spaceId, long messageId, CancellationToken cancellationToken)
    {
        Space space = await _access.FindOpenSpaceAsync(userId, spaceId, cancellationToken);
        ChatMessage message = await _chat.FindAsync(space.Id, messageId, cancellationToken)
            ?? throw new ChatMessageNotFoundException(messageId);
        IReadOnlyList<Item> uploads = await UploadsOfAsync(space, message, cancellationToken);
        _chat.Remove(message);
        await _chat.SaveAsync(cancellationToken);
        await _remover.RemoveAsync(uploads, cancellationToken);
        await ChangedAsync(space, [message.Id], cancellationToken);
    }

    public async Task MarkReadAsync(string userId, string spaceId, CancellationToken cancellationToken)
    {
        Space space = await _access.FindOpenSpaceAsync(userId, spaceId, cancellationToken);
        await MarkReadAsync(space.Id, userId, _time.GetUtcNow(), cancellationToken);
    }

    public async Task TypingAsync(string userId, string spaceId, CancellationToken cancellationToken)
    {
        Space space = await _access.FindOpenSpaceAsync(userId, spaceId, cancellationToken);
        UserSummary typist = (await _users.FindAsync([userId], cancellationToken)).Single();
        foreach (string memberId in space.UserIds().Where(id => id != userId))
        {
            await _events.ChatTypingAsync(memberId, space.Id, typist, cancellationToken);
        }
    }

    public async Task<ItemEntry> FolderAsync(string userId, string spaceId, CancellationToken cancellationToken)
    {
        Space space = await _access.FindOpenSpaceAsync(userId, spaceId, cancellationToken);
        return await _entries.CreateAsync(await _folders.EnsureAsync(space, cancellationToken), userId, cancellationToken);
    }

    private async Task MarkReadAsync(string spaceId, string userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (await _chat.FindReadAsync(spaceId, userId, cancellationToken) is { } read)
        {
            read.MarkRead(now);
        }
        else
        {
            _chat.Add(ChatRead.Create(spaceId, userId, now));
        }

        await _chat.SaveAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<Guid>> AttachableAsync(Space space, List<string> references, CancellationToken cancellationToken)
    {
        List<Guid> ids = [];
        foreach (string reference in references)
        {
            Guid id = OwnedItems.ParseId(reference);
            ItemPath path = await _owned.TryFindActiveAsync(space.Id, id, cancellationToken) ?? throw OwnedItems.NotFound(reference);
            ids.Add(path.Item.IsFolder ? throw new InvalidChatRequestException("Only files can be attached.") : id);
        }

        return ids;
    }

    private async Task<IReadOnlyList<Item>> UploadsOfAsync(Space space, ChatMessage message, CancellationToken cancellationToken)
    {
        if (space.ChatFolderId is not { } folderId)
        {
            return [];
        }

        IReadOnlyList<Item> attached = await _items.FindManyAsync(space.Id, message.Attachments.Select(attachment => attachment.ItemId).ToList(), cancellationToken);
        return attached.Where(item => item.ParentId == folderId).ToList();
    }

    private async Task<string> SealAsync(Space space, string text, CancellationToken cancellationToken)
    {
        return await _keys.ForOwnerAsync(space.Id, cancellationToken) is { } key ? _cipher.Seal(key, space.Id, text) : text;
    }

    private async Task ChangedAsync(Space space, IReadOnlyList<long> deletedIds, CancellationToken cancellationToken)
    {
        foreach (string memberId in space.UserIds())
        {
            await _events.ChatChangedAsync(memberId, space.Id, deletedIds, cancellationToken);
        }
    }

    private async Task<IReadOnlyList<ChatMessageEntry>> EntriesAsync(
        Space space,
        IReadOnlyList<ChatMessage> messages,
        string userId,
        CancellationToken cancellationToken)
    {
        ContentKey? key = await _keys.ForOwnerAsync(space.Id, cancellationToken);
        List<Guid> itemIds = messages.SelectMany(message => message.Attachments).Select(attachment => attachment.ItemId).Distinct().ToList();
        IReadOnlyList<Item> items = (await _items.FindManyAsync(space.Id, itemIds, cancellationToken)).Where(item => item.Trashed is null).ToList();
        Dictionary<string, ItemEntry> attachments = (await _entries.CreateAsync(items, userId, cancellationToken)).ToDictionary(entry => entry.Id);
        List<string> senderIds = messages.Select(message => message.SenderId).OfType<string>().Distinct().ToList();
        Dictionary<string, UserSummary> senders = (await _users.FindAsync(senderIds, cancellationToken)).ToDictionary(user => user.Id);
        return messages
            .Select(message => new ChatMessageEntry(
                message.Id,
                message.SenderId is { } senderId ? senders.GetValueOrDefault(senderId) : null,
                message.Created,
                key is null ? message.Text : _cipher.Open(key, space.Id, message.Text),
                message.Attachments
                    .OrderBy(attachment => attachment.Position)
                    .Select(attachment => attachments.GetValueOrDefault(ItemId.Format(attachment.ItemId)))
                    .OfType<ItemEntry>()
                    .ToList()))
            .ToList();
    }
}
