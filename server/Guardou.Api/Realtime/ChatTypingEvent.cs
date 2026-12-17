using Guardou.Application.Users;

namespace Guardou.Api.Realtime;

public sealed record ChatTypingEvent(string SpaceId, UserSummary User);
