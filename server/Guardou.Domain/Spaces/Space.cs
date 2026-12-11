namespace Guardou.Domain.Spaces;

public sealed class Space
{
    private readonly List<SpaceMember> _members = [];

    private Space(string id, string name, string icon, string color, string ownerId, DateTimeOffset created)
    {
        Id = id;
        Name = name;
        Icon = icon;
        Color = color;
        OwnerId = ownerId;
        Created = created;
    }

    public string Id { get; private set; }

    public string Name { get; private set; }

    public string Icon { get; private set; }

    public string Color { get; private set; }

    public string OwnerId { get; private set; }

    public DateTimeOffset Created { get; private set; }

    public IReadOnlyCollection<SpaceMember> Members => _members;

    public static Space Create(SpaceLook look, string ownerId, DateTimeOffset now)
    {
        return new Space(Guid.CreateVersion7(now).ToString(), look.Name, look.Icon, look.Color, ownerId, now);
    }

    public bool IsOwner(string userId)
    {
        return OwnerId == userId;
    }

    public bool HasAccess(string userId)
    {
        return IsOwner(userId) || IsMember(userId);
    }

    public bool IsMember(string userId)
    {
        return _members.Any(member => member.UserId == userId);
    }

    public IReadOnlyList<string> UserIds()
    {
        return [OwnerId, .. _members.Select(member => member.UserId)];
    }

    public void Change(SpaceLook look)
    {
        Name = look.Name;
        Icon = look.Icon;
        Color = look.Color;
    }

    public void AddMember(string userId, DateTimeOffset now)
    {
        if (!HasAccess(userId))
        {
            _members.Add(SpaceMember.Create(Id, userId, now));
        }
    }

    public void RemoveMember(string userId)
    {
        _members.RemoveAll(member => member.UserId == userId);
    }
}
