namespace Guardou.Domain.Files;

public sealed class ItemStar
{
    private ItemStar(string userId, Guid itemId, DateTimeOffset starred)
    {
        UserId = userId;
        ItemId = itemId;
        Starred = starred;
    }

    public string UserId { get; private set; }

    public Guid ItemId { get; private set; }

    public DateTimeOffset Starred { get; private set; }

    public static ItemStar Create(string userId, Guid itemId, DateTimeOffset now)
    {
        return new ItemStar(userId, itemId, now);
    }
}
