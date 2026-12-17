using Guardou.Application.Files;
using Guardou.Application.Users;

namespace Guardou.Application.Chat;

public sealed record ChatMessageEntry(
    long Id,
    UserSummary? Sender,
    DateTimeOffset Created,
    string Text,
    IReadOnlyList<ItemEntry> Attachments);
