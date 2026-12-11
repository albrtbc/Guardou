using Guardou.Application.Spaces;
using Guardou.Domain.Files;

namespace Guardou.Application.Files;

public sealed record ItemEntry(
    string Id,
    string? ParentId,
    string Name,
    ItemKind Kind,
    ItemType Type,
    long Size,
    string? MimeType,
    DateTimeOffset Modified,
    DateTimeOffset Created,
    DateTimeOffset? Opened,
    bool Starred,
    bool SharedByMe,
    ItemCreator? Creator,
    bool HasPreview,
    bool Processing,
    ItemPermissions Permissions,
    SpaceSummary? Space);
