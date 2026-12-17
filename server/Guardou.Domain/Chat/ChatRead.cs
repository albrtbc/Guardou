namespace Guardou.Domain.Chat;

public sealed class ChatRead
{
    private ChatRead(string spaceId, string userId, DateTimeOffset lastRead)
    {
        SpaceId = spaceId;
        UserId = userId;
        LastRead = lastRead;
    }

    public string SpaceId { get; private set; }

    public string UserId { get; private set; }

    public DateTimeOffset LastRead { get; private set; }

    public static ChatRead Create(string spaceId, string userId, DateTimeOffset now)
    {
        return new ChatRead(spaceId, userId, now);
    }

    public void MarkRead(DateTimeOffset now)
    {
        if (now > LastRead)
        {
            LastRead = now;
        }
    }
}
