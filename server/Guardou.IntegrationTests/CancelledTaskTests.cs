using System.Net;
using Guardou.Api.Hosting;
using Guardou.Application.Files;
using Guardou.Application.Tasks;
using Guardou.Domain.Files;
using Guardou.Domain.Tasks;
using Guardou.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Guardou.IntegrationTests;

public sealed class CancelledTaskTests : SignedInTests
{
    [Fact]
    public async Task ACancelledRunNowReturnsTheTaskToPendingInTheDatabase()
    {
        ItemEntry broken = await ItemsApi.ReadEntryAsync(await Client.UploadAsync(ItemsApi.Root, "broken.png", "not an image"));
        TaskEntry queued = await Client.WaitForTaskAsync(broken.Id, TaskState.Pending);
        Guid id = ItemId.TryParse(queued.Id, out Guid parsed) ? parsed : throw new InvalidOperationException("The task id is invalid.");
        await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
        ITaskStore store = scope.ServiceProvider.GetRequiredService<ITaskStore>();
        QueuedTask tracked = await store.FindAsync(id, CancellationToken) ?? throw new InvalidOperationException("The task is missing.");
        Assert.True(await store.TryStartAsync(id, DateTimeOffset.UtcNow, CancellationToken));
        using CancellationTokenSource aborted = new();
        await aborted.CancelAsync();

        await scope.ServiceProvider.GetRequiredService<TaskRunner>().RunAsync(id, aborted.Token);

        AppDbContext context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        QueuedTask stored = await context.Set<QueuedTask>().AsNoTracking().SingleAsync(task => task.Id == id, CancellationToken);
        Assert.Equal(TaskState.Pending, tracked.State);
        Assert.Equal(TaskState.Pending, stored.State);
        Assert.Null(stored.Error);
    }

    [Fact]
    public async Task StartupQueuesMissingCopiesAndResumesOnlyInterruptedOnes()
    {
        ItemEntry source = await Client.UploadEntryAsync(ItemsApi.Root, "first.txt", "hello");
        ItemEntry root = (await Client.CreateSpaceEntryAsync("Team")).Root;
        ItemEntry running = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", source.Id, root.Id));
        ItemEntry missing = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", running.Id, root.Id, ConflictPolicy.Rename));
        ItemEntry failed = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", source.Id, root.Id, ConflictPolicy.Rename));
        Assert.True(ItemId.TryParse(running.Id, out Guid runningId));
        Assert.True(ItemId.TryParse(failed.Id, out Guid failedId));
        await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        ITaskStore store = scope.ServiceProvider.GetRequiredService<ITaskStore>();
        IQueryable<QueuedTask> copies = db.Set<QueuedTask>().Where(task => task.Kind == TaskKind.Copy);
        await copies.ExecuteDeleteAsync(CancellationToken);
        Guid deletedItemId = Guid.NewGuid();
        DateTimeOffset now = Factory.Time.GetUtcNow();
        await store.EnqueueAsync(TaskKind.Copy, [runningId, deletedItemId, failedId], TaskPriority.Low, now, CancellationToken);
        QueuedTask interrupted = await copies.SingleAsync(task => task.ItemId == runningId, CancellationToken);
        QueuedTask broken = await copies.SingleAsync(task => task.ItemId == failedId, CancellationToken);
        broken.Fail("Copy failed", now);
        await store.SaveAsync(CancellationToken);
        Assert.True(await store.TryStartAsync(interrupted.Id, now, CancellationToken));

        for (int restart = 0; restart < 2; restart++)
        {
            await RestartAsync();
            IReadOnlyList<TaskEntry> tasks = await Client.ListTasksAsync("?kind=copy");
            Assert.Equal(3, tasks.Count);
            Assert.Contains(tasks, task => task.ItemId == missing.Id && task.State == TaskState.Pending);
            Assert.Contains(tasks, task => task.Id == ItemId.Format(interrupted.Id) && task.State == TaskState.Pending);
            Assert.Contains(tasks, task => task.Id == ItemId.Format(broken.Id) && task.State == TaskState.Failed
                && task.Error == broken.Error && task.Priority == TaskPriority.Low);
            Assert.Empty(await Client.ListTasksAsync("?kind=deduplication"));
        }

        foreach (TaskEntry task in await Client.ListTasksAsync("?kind=copy&state=pending"))
        {
            await RunAsync(task);
        }

        Assert.Equal("hello", (await Client.GetItemAsync(missing.Id, "?content=true")).Content);
        Assert.Equal("hello", (await Client.GetItemAsync(running.Id, "?content=true")).Content);
        Assert.True((await Client.GetItemAsync(failed.Id)).Entry.Processing);
        (await Client.PostAsync("/api/tasks/queues/copy/all", null, CancellationToken)).EnsureSuccessStatusCode();
        TaskEntry retry = Assert.Single(await Client.ListTasksAsync("?kind=copy"));
        Assert.Equal(TaskState.Pending, retry.State);
        await RunAsync(retry);
        Assert.Equal("hello", (await Client.GetItemAsync(failed.Id, "?content=true")).Content);
    }

    [Fact]
    public async Task StartupNeverRetriesAnInterruptedHashThroughAnAlias()
    {
        ItemEntry source = await Client.UploadEntryAsync(ItemsApi.Root, "source.txt", "hello");
        ItemEntry alias = await Client.UploadEntryAsync(ItemsApi.Root, "alias.txt", "hello");
        ItemEntry other = await Client.UploadEntryAsync(ItemsApi.Root, "other.txt", "world");
        ItemEntry otherAlias = await Client.UploadEntryAsync(ItemsApi.Root, "other-alias.txt", "world");
        await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
        AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Set<Blob>().ExecuteUpdateAsync(setters => setters.SetProperty(blob => blob.Hash, (byte[]?)null), CancellationToken);
        await Client.UploadEntryAsync(ItemsApi.Root, "hashed.txt", "already done");
        ITaskStore store = scope.ServiceProvider.GetRequiredService<ITaskStore>();
        Assert.True(ItemId.TryParse(source.Id, out Guid sourceId));
        await store.EnqueueAsync(TaskKind.Deduplication, [sourceId], TaskPriority.Low, Factory.Time.GetUtcNow(), CancellationToken);
        ClaimedTask? interrupted = await scope.ServiceProvider.GetRequiredService<TaskRunner>().ClaimNextAsync([TaskKind.Deduplication], CancellationToken);
        Assert.NotNull(interrupted);

        for (int restart = 0; restart < 2; restart++)
        {
            await RestartAsync();
            IReadOnlyList<TaskEntry> tasks = await Client.ListTasksAsync("?kind=deduplication");
            Assert.Equal(2, tasks.Count);
            Assert.Contains(tasks, task => task.Id == ItemId.Format(interrupted.Id)
                && task.State == TaskState.Failed && task.Error == QueuedTask.InterruptedError);
            Assert.Contains(tasks, task => (task.ItemId == other.Id || task.ItemId == otherAlias.Id) && task.State == TaskState.Pending);
            Assert.Equal("hello", (await Client.GetItemAsync(source.Id, "?content=true")).Content);
            Assert.Equal("hello", (await Client.GetItemAsync(alias.Id, "?content=true")).Content);
        }

        foreach (TaskEntry task in await Client.ListTasksAsync("?kind=deduplication"))
        {
            await RunAsync(task);
        }

        Assert.Empty(await Client.ListTasksAsync("?kind=deduplication"));
        Assert.False(await db.Set<Blob>().AnyAsync(blob => blob.Hash == null, CancellationToken));
    }

    private async Task RunAsync(TaskEntry task)
    {
        HttpResponseMessage response = await Client.PostAsync($"/api/tasks/{task.Id}/run", null, CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task RestartAsync()
    {
        StartupInitializer initializer = Factory.Services.GetServices<IHostedService>().OfType<StartupInitializer>().Single();
        await initializer.StartAsync(CancellationToken);
        await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TaskRunner>().RecoverAsync(CancellationToken);
    }

    private protected override TestServerFactory CreateFactory()
    {
        return TestServerFactory.WithoutTaskWorkers();
    }
}
