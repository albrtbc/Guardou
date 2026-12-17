using Guardou.Application.Authentication;
using Guardou.Application.Files;
using Guardou.Application.Persistence;
using Guardou.Infrastructure.Previews;

namespace Guardou.Api.Hosting;

internal sealed class StartupInitializer(IServiceScopeFactory scopeFactory) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IDatabaseMigrator>().MigrateAsync(cancellationToken);
        scope.ServiceProvider.GetRequiredService<PreviewScratchCleanup>().Run();
        await scope.ServiceProvider.GetRequiredService<OidcSettingsAdministration>().LoadAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<CopyTasks>().EnqueueMissingAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<DeduplicationTasks>().EnqueueMissingAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
