namespace Guardou.Domain.Spaces;

public sealed class SpaceMember
{
    private SpaceMember(string spaceId, string userId, DateTimeOffset added)
    {
        SpaceId = spaceId;
        UserId = userId;
        Added = added;
    }

    public string SpaceId { get; private set; }

    public string UserId { get; private set; }

    public DateTimeOffset Added { get; private set; }

    internal static SpaceMember Create(string spaceId, string userId, DateTimeOffset now)
    {
        return new SpaceMember(spaceId, userId, now);
    }
}
