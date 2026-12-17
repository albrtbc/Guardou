using System.Net;
using System.Net.Http.Json;
using Guardou.Domain.Tasks;
using Guardou.Api.Hosting;
using Guardou.Application.Files;
using Guardou.Application.Persistence;
using Guardou.Application.Spaces;
using Guardou.Application.Tasks;
using Guardou.Domain.Files;
using Guardou.Infrastructure.Encryption;
using Guardou.Infrastructure.Files;
using Guardou.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Guardou.IntegrationTests;

public sealed class BlobRecoveryTests : SignedInTests
{
    private readonly PausedHash _hash = new();
    private bool _rollback;
    private bool _failSettlement;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeduplicationRedirectsAPendingSourceBeforeDiscardingItsBytes(bool failFirst)
    {
        ItemEntry old = await Client.UploadEntryAsync(ItemsApi.Root, "first.txt", "hello");
        await using (AsyncServiceScope scope = Factory.Services.CreateAsyncScope())
        {
            AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Set<Blob>().ExecuteUpdateAsync(setters => setters.SetProperty(blob => blob.Hash, (byte[]?)null), CancellationToken);
        }

        await Client.UploadEntryAsync(ItemsApi.Root, "second.txt", "hello");
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Team");
        ItemEntry copy = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", old.Id, space.Root.Id));
        (await Client.PostAsync("/api/tasks/queues/deduplication/all", null, CancellationToken)).EnsureSuccessStatusCode();
        TaskEntry dedup = Assert.Single(await Client.ListTasksAsync("?kind=deduplication"));
        TaskEntry pending = Assert.Single(await Client.ListTasksAsync("?kind=copy"));
        if (failFirst)
        {
            _failSettlement = true;
            await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
            TaskAdministration tasks = scope.ServiceProvider.GetRequiredService<TaskAdministration>();
            Assert.Equal(TaskState.Failed, (await tasks.RunNowAsync(dedup.Id, CancellationToken))?.State);
            Assert.False(_failSettlement);
            Assert.Equal(15, await UsedBytesAsync());
            Assert.Equal("hello", await DownloadAsync(old));
            await tasks.ResetAsync(dedup.Id, CancellationToken);
        }

        _hash.Pause = true;
        Task settlement = RunAsync(dedup);
        await _hash.Started.Task.WaitAsync(TimeSpan.FromSeconds(15), CancellationToken);
        Task copying = RunAsync(pending);
        _hash.Continue.SetResult();
        await Task.WhenAll(settlement, copying);

        Assert.Equal("hello", await DownloadAsync(old));
        Assert.Equal("hello", await DownloadAsync(copy));
        Assert.Equal(2, BlobFiles().Count);
        Assert.Empty(await Client.ListTasksAsync("?kind=copy"));
    }

    [Fact]
    public async Task ConcurrentAliasesPerformOneWrite()
    {
        ItemEntry file = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Team");
        ItemEntry first = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", file.Id, space.Root.Id));
        ItemEntry second = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", first.Id, space.Root.Id, ConflictPolicy.Rename));
        IReadOnlyList<TaskEntry> pending = await Client.ListTasksAsync("?kind=copy");

        _hash.Pause = true;
        Task writer = RunAsync(pending[0]);
        await _hash.Started.Task.WaitAsync(TimeSpan.FromSeconds(15), CancellationToken);
        Task alias = RunAsync(pending[1]);
        _hash.Continue.SetResult();
        await Task.WhenAll(writer, alias);

        Assert.Equal(1, _hash.Calls);
        Assert.Equal(10, await UsedBytesAsync());
        Assert.Equal("hello", await DownloadAsync(first));
        Assert.Equal("hello", await DownloadAsync(second));
        Assert.Equal(2, BlobFiles().Count);
        Assert.Empty(await Client.ListTasksAsync("?kind=copy"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ACompleteTargetSurvivesAWorkerRestartWithoutRewritingIt(bool truncateSource)
    {
        ItemEntry file = await Client.UploadEntryAsync(ItemsApi.Root, "existing.part", "hello");
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Team");
        ItemEntry copy = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", file.Id, space.Root.Id));
        await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
        IBlobCatalog catalog = scope.ServiceProvider.GetRequiredService<IBlobCatalog>();
        Assert.True(ItemId.TryParse(copy.Id, out Guid id));
        BlobReference target = await catalog.ReferenceAsync(id, CancellationToken) ?? throw new InvalidOperationException();
        LocalBlobStore blobs = scope.ServiceProvider.GetRequiredService<LocalBlobStore>();
        await blobs.CopyAsync(new StoredBlob(target.Source!, null), new StoredBlob(target.Key, null), CancellationToken);
        string path = blobs.PathOf(target.Key);
        DateTime sentinel = DateTime.UnixEpoch.AddDays(1);
        File.SetLastWriteTimeUtc(path, sentinel);

        TaskEntry job = Assert.Single(await Client.ListTasksAsync("?kind=copy"));
        if (truncateSource)
        {
            await Client.UploadEntryAsync(space.Root.Id, "short.txt", "hi");
            await File.WriteAllTextAsync(blobs.PathOf(target.Source!), "hi", CancellationToken);
            TaskAdministration tasks = scope.ServiceProvider.GetRequiredService<TaskAdministration>();
            Assert.Equal(TaskState.Failed, (await tasks.RunNowAsync(job.Id, CancellationToken))?.State);
            Assert.Equal("hello", await File.ReadAllTextAsync(path, CancellationToken));
            return;
        }

        await RunAsync(job);

        Assert.Equal(sentinel, File.GetLastWriteTimeUtc(path));
        Assert.Equal("hello", await DownloadAsync(copy));
        Assert.Equal(2, BlobFiles().Count);
    }

    [Fact]
    public async Task CleanupDistinguishesRollbackFromNotificationFailure()
    {
        _rollback = true;
        HttpResponseMessage failed = await Client.UploadAsync(ItemsApi.Root, "before.txt", "before");
        Assert.Equal(HttpStatusCode.Conflict, failed.StatusCode);
        Assert.Empty(BlobFiles());

        _rollback = false;
        ItemEntry saved = await Client.UploadEntryAsync(ItemsApi.Root, "after.txt", "after");

        Assert.Equal("after", await DownloadAsync(saved));
        Assert.Single(BlobFiles());
    }

    private async Task<long> UsedBytesAsync()
    {
        StorageUsage? usage = await Client.GetFromJsonAsync<StorageUsage>("/api/items/usage", HttpClientExtensions.JsonOptions, CancellationToken);
        return usage?.UsedBytes ?? -1;
    }

    private Task<string> DownloadAsync(ItemEntry entry)
    {
        return Client.GetStringAsync($"/api/items/{entry.Id}/download", CancellationToken);
    }

    private async Task RunAsync(TaskEntry entry)
    {
        await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
        TaskAdministration tasks = scope.ServiceProvider.GetRequiredService<TaskAdministration>();
        Assert.Null(await tasks.RunNowAsync(entry.Id, CancellationToken));
    }

    private protected override TestServerFactory CreateFactory()
    {
        return new TestServerFactory
        {
            TestServices = services =>
            {
                services.Remove(services.Single(descriptor => descriptor.ImplementationType == typeof(TaskWorkerPool)));
                services.AddSingleton<IContentHasher>(_hash);
                services.AddScoped<IItemChangeObserver, ThrowingObserver>();
                services.AddScoped<EfWriteTransactions>();
                services.AddScoped<IWriteTransactions>(provider =>
                {
                    EfWriteTransactions inner = provider.GetRequiredService<EfWriteTransactions>();
                    AppDbContext db = provider.GetRequiredService<AppDbContext>();
                    db.SavingChanges += (_, _) =>
                    {
                        if (_failSettlement && db.ChangeTracker.Entries<Blob>().Any(entry => entry.State == EntityState.Deleted))
                        {
                            _failSettlement = false;
                            throw new IOException("Settlement failed.");
                        }
                    };
                    return _rollback ? new Rollback(inner) : inner;
                });
            },
        };
    }

    private sealed class PausedHash : IContentHasher
    {
        private readonly ContentHasher _inner = new();
        private int _calls;

        public bool Pause { get; set; }
        public int Calls => _calls;
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<byte[]> HashAsync(Stream content, ContentKey? encryption, CancellationToken cancellationToken)
        {
            if (Pause && Interlocked.Increment(ref _calls) == 1)
            {
                Started.SetResult();
                await Continue.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken);
            }

            return await _inner.HashAsync(content, encryption, cancellationToken);
        }
    }

    private sealed class ThrowingObserver : IItemChangeObserver
    {
        public Task ChangedAsync(ItemChanges changes, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException();
        }
    }

    private sealed class Rollback(EfWriteTransactions inner) : IWriteTransactions
    {
        public Task<T> RunAsync<T>(Func<Task<T>> work, CancellationToken cancellationToken)
        {
            return inner.RunAsync<T>(async () =>
            {
                await work();
                throw new ItemChangedException();
            }, cancellationToken);
        }
    }
}
