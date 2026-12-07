namespace Guardou.Api.Realtime;

internal sealed partial class EventsRevalidationWorker(
    IServiceScopeFactory scopeFactory,
    EventsConnections connections,
    ILogger<EventsRevalidationWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                await connections.CloseRevokedAsync(scope.ServiceProvider);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogRevalidationFailed(exception);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The check of the realtime sessions failed.")]
    private partial void LogRevalidationFailed(Exception exception);
}
