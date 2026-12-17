namespace Guardou.Api.Realtime;

public sealed record ChatChangedEvent(string SpaceId, IReadOnlyList<long> DeletedMessageIds);
