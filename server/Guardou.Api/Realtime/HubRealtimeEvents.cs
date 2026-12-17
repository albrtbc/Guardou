using Guardou.Application.Notifications;
using Guardou.Application.Realtime;
using Guardou.Application.Users;
using Microsoft.AspNetCore.SignalR;

namespace Guardou.Api.Realtime;

internal sealed class HubRealtimeEvents(IHubContext<EventsHub, IEventsClient> hub) : IRealtimeEvents
{
    public Task ItemsChangedAsync(string userId, IReadOnlyCollection<string> folderIds, CancellationToken cancellationToken)
    {
        return User(userId).ItemsChanged(new ItemsChangedEvent(folderIds));
    }

    public Task SharesChangedAsync(string userId, CancellationToken cancellationToken)
    {
        return User(userId).SharesChanged();
    }

    public Task SpacesChangedAsync(string userId, CancellationToken cancellationToken)
    {
        return User(userId).SpacesChanged();
    }

    public Task NotificationReceivedAsync(string userId, NotificationEntry notification, CancellationToken cancellationToken)
    {
        return User(userId).NotificationReceived(notification);
    }

    public Task ChatChangedAsync(string userId, string spaceId, IReadOnlyList<long> deletedMessageIds, CancellationToken cancellationToken)
    {
        return User(userId).ChatChanged(new ChatChangedEvent(spaceId, deletedMessageIds));
    }

    public Task ChatTypingAsync(string userId, string spaceId, UserSummary typist, CancellationToken cancellationToken)
    {
        return User(userId).ChatTyping(new ChatTypingEvent(spaceId, typist));
    }

    private IEventsClient User(string userId)
    {
        return hub.Clients.Group(EventsHub.UserGroup(userId));
    }
}
