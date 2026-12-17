namespace Guardou.Domain.Chat;

public sealed class ChatAttachment
{
    private ChatAttachment(Guid itemId, int position)
    {
        ItemId = itemId;
        Position = position;
    }

    public long MessageId { get; private set; }

    public Guid ItemId { get; private set; }

    public int Position { get; private set; }

    internal static ChatAttachment Create(Guid itemId, int position)
    {
        return new ChatAttachment(itemId, position);
    }
}
