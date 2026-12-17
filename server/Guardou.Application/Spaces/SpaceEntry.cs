using Guardou.Application.Files;
using Guardou.Application.Users;

namespace Guardou.Application.Spaces;

public sealed record SpaceEntry(
    string Id,
    string Name,
    string Icon,
    string Color,
    bool Encrypted,
    bool Locked,
    ItemEntry Root,
    UserSummary Owner,
    IReadOnlyList<UserSummary> Members,
    bool CanManage,
    int TrashedItems,
    int UnreadMessages);
