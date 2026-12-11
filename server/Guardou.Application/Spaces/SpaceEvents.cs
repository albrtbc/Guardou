using Guardou.Application.Realtime;

namespace Guardou.Application.Spaces;

internal static class SpaceEvents
{
    public static async Task ChangedAsync(IRealtimeEvents events, IEnumerable<string> userIds, CancellationToken cancellationToken)
    {
        foreach (string userId in userIds.Distinct())
        {
            await events.SpacesChangedAsync(userId, cancellationToken);
        }
    }
}
