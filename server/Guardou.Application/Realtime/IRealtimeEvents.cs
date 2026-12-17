using Guardou.Application.Notifications;
using Guardou.Application.Users;

namespace Guardou.Application.Realtime;

public interface IRealtimeEvents
{
    Task ItemsChangedAsync(string userId, IReadOnlyCollection<string> folderIds, CancellationToken cancellationToken);

    Task SharesChangedAsync(string userId, CancellationToken cancellationToken);

    Task SpacesChangedAsync(string userId, CancellationToken cancellationToken);

    Task NotificationReceivedAsync(string userId, NotificationEntry notification, CancellationToken cancellationToken);

    Task ChatChangedAsync(string userId, string spaceId, IReadOnlyList<long> deletedMessageIds, CancellationToken cancellationToken);

    Task ChatTypingAsync(string userId, string spaceId, UserSummary typist, CancellationToken cancellationToken);
}
