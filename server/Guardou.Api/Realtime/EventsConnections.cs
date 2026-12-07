using System.Collections.Concurrent;
using Guardou.Infrastructure.Identity;
using Microsoft.AspNetCore.SignalR;

namespace Guardou.Api.Realtime;

internal sealed class EventsConnections
{
    private readonly ConcurrentDictionary<string, HubCallerContext> _connections = new();

    public void Add(HubCallerContext connection)
    {
        _connections[connection.ConnectionId] = connection;
    }

    public void Remove(string connectionId)
    {
        _connections.TryRemove(connectionId, out _);
    }

    public async Task CloseRevokedAsync(IServiceProvider services)
    {
        foreach (HubCallerContext connection in _connections.Values)
        {
            if (connection.User is not { } user || !await TokenSessionValidation.IsCurrentAsync(services, user))
            {
                connection.Abort();
            }
        }
    }
}
