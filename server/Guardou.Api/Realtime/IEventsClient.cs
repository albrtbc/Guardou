using Guardou.Application.Notifications;

namespace Guardou.Api.Realtime;

public interface IEventsClient
{
    Task ItemsChanged(ItemsChangedEvent change);

    Task SharesChanged();

    Task SpacesChanged();

    Task NotificationReceived(NotificationEntry notification);

    Task ChatChanged(ChatChangedEvent change);

    Task ChatTyping(ChatTypingEvent typing);
}
