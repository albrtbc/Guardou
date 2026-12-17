using System.Net.Http.Json;
using Guardou.Application.Files;
using Guardou.Application.Spaces;
using Guardou.Application.Tasks;
using Guardou.Domain.Files;
using Guardou.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Guardou.IntegrationTests;

public sealed class DeduplicationTests : SignedInTests
{
    private const string Passphrase = "correct horse battery";

    [Fact]
    public async Task EqualFilesInDifferentFoldersShareOneBlob()
    {
        ItemEntry docs = await Client.CreateFolderEntryAsync(ItemsApi.Root, "docs");
        ItemEntry first = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        ItemEntry second = await Client.UploadEntryAsync(docs.Id, "b.txt", "hello");
        await Client.UploadEntryAsync(docs.Id, "c.txt", "other");

        IReadOnlyList<string> blobs = BlobFiles();
        long used = await UsedBytesAsync();

        Assert.Equal(2, blobs.Count);
        Assert.Equal(10, used);
        Assert.Equal("hello", (await Client.GetItemAsync(second.Id, "?content=true")).Content);
        Assert.Equal("hello", (await Client.GetItemAsync(first.Id, "?content=true")).Content);
    }

    [Fact]
    public async Task DeleteKeepsTheBlobUntilTheLastFileIsGone()
    {
        ItemEntry docs = await Client.CreateFolderEntryAsync(ItemsApi.Root, "docs");
        ItemEntry first = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        ItemEntry second = await Client.UploadEntryAsync(docs.Id, "b.txt", "hello");

        await DeleteForeverAsync(first.Id);
        IReadOnlyList<string> afterFirst = BlobFiles();
        long usedAfterFirst = await UsedBytesAsync();
        string content = (await Client.GetItemAsync(second.Id, "?content=true")).Content ?? string.Empty;
        await DeleteForeverAsync(docs.Id);

        Assert.Single(afterFirst);
        Assert.Equal(5, usedAfterFirst);
        Assert.Equal("hello", content);
        Assert.Empty(BlobFiles());
        Assert.Equal(0, await UsedBytesAsync());
    }

    [Fact]
    public async Task TreesDoNotShareBlobs()
    {
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Team");

        await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        await Client.UploadEntryAsync(space.Root.Id, "a.txt", "hello");

        Assert.Equal(2, BlobFiles().Count);
    }

    [Fact]
    public async Task EqualFilesInAnEncryptedSpaceShareOneBlob()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        ItemEntry docs = await Client.CreateFolderEntryAsync(space.Root.Id, "docs");

        await Client.UploadEntryAsync(space.Root.Id, "a.txt", "top secret");
        ItemEntry second = await Client.UploadEntryAsync(docs.Id, "b.txt", "top secret");

        Assert.Single(BlobFiles());
        Assert.Equal("top secret", await Client.GetStringAsync($"/api/items/{second.Id}/download", CancellationToken));
        Assert.NotEqual(await StoredHashAsync(space.Id), System.Security.Cryptography.SHA256.HashData("top secret"u8));
    }

    [Fact]
    public async Task TheTaskMergesExistingDuplicates()
    {
        ItemEntry docs = await Client.CreateFolderEntryAsync(ItemsApi.Root, "docs");
        ItemEntry first = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        await ForgetHashesAsync();
        ItemEntry second = await Client.UploadEntryAsync(docs.Id, "b.txt", "hello");
        await ForgetHashesAsync();
        IReadOnlyList<string> before = BlobFiles();
        long usedBefore = await UsedBytesAsync();

        (await Client.PostAsync("/api/tasks/queues/deduplication/all", null, CancellationToken)).EnsureSuccessStatusCode();
        foreach (TaskEntry task in await Client.ListTasksAsync("?kind=deduplication"))
        {
            (await Client.PostAsync($"/api/tasks/{task.Id}/run", null, CancellationToken)).EnsureSuccessStatusCode();
        }

        Assert.Equal(2, before.Count);
        Assert.Equal(10, usedBefore);
        Assert.Single(BlobFiles());
        Assert.Equal(5, await UsedBytesAsync());
        Assert.Equal("hello", (await Client.GetItemAsync(first.Id, "?content=true")).Content);
        Assert.Equal("hello", (await Client.GetItemAsync(second.Id, "?content=true")).Content);
    }

    private async Task DeleteForeverAsync(string id)
    {
        (await Client.PostSelectionAsync("/api/items/trash", id)).EnsureSuccessStatusCode();
        (await Client.PostSelectionAsync("/api/trash/delete", id)).EnsureSuccessStatusCode();
    }

    private async Task<long> UsedBytesAsync()
    {
        StorageUsage? usage = await Client.GetFromJsonAsync<StorageUsage>("/api/items/usage", HttpClientExtensions.JsonOptions, CancellationToken);
        return usage?.UsedBytes ?? -1;
    }

    private async Task ForgetHashesAsync()
    {
        await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
        AppDbContext context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Set<Blob>().ExecuteUpdateAsync(setters => setters.SetProperty(blob => blob.Hash, (byte[]?)null), CancellationToken);
    }

    private async Task<byte[]?> StoredHashAsync(string ownerId)
    {
        await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
        AppDbContext context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await context.Set<Blob>().Where(blob => blob.OwnerId == ownerId).Select(blob => blob.Hash).SingleAsync(CancellationToken);
    }

    private protected override TestServerFactory CreateFactory()
    {
        return TestServerFactory.WithoutTaskWorkers();
    }
}
