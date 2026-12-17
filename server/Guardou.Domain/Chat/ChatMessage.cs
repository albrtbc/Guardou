namespace Guardou.Domain.Chat;

public sealed class ChatMessage
{
    private readonly List<ChatAttachment> _attachments = [];

    private ChatMessage(string spaceId, string? senderId, string text, DateTimeOffset created)
    {
        SpaceId = spaceId;
        SenderId = senderId;
        Text = text;
        Created = created;
    }

    public long Id { get; private set; }

    public string SpaceId { get; private set; }

    public string? SenderId { get; private set; }

    public string Text { get; private set; }

    public DateTimeOffset Created { get; private set; }

    public IReadOnlyList<ChatAttachment> Attachments => _attachments;

    public static ChatMessage Create(string spaceId, string senderId, string text, IReadOnlyList<Guid> itemIds, DateTimeOffset now)
    {
        ChatMessage message = new(spaceId, senderId, text, now);
        message._attachments.AddRange(itemIds.Select((itemId, position) => ChatAttachment.Create(itemId, position)));
        return message;
    }
}
