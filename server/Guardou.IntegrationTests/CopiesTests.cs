using System.Net;
using System.Net.Http.Json;
using Guardou.Application.Files;
using Guardou.Application.Quotas;
using Guardou.Application.Spaces;
using Guardou.Application.Tasks;
using Guardou.Application.Uploads;
using Guardou.Domain.Tasks;

namespace Guardou.IntegrationTests;

public sealed class CopiesTests : SignedInTests
{
    [Fact]
    public async Task CopyInTheSameTreeUsesTheSourceBlob()
    {
        ItemEntry file = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        ItemEntry folder = await Client.CreateFolderEntryAsync(ItemsApi.Root, "docs");

        ItemEntry copy = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", file.Id, folder.Id));

        Assert.False(copy.Processing);
        Assert.Equal("hello", (await Client.GetItemAsync(copy.Id, "?content=true")).Content);
        Assert.Equal(new TaskQueueSummary(TaskKind.Copy, 0, 0, 0), await CopyQueueAsync());
        Assert.Single(BlobFiles());
    }

    [Fact]
    public async Task CopyToASpaceAddsTheItemsBeforeTheBlobs()
    {
        ItemEntry file = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Team");

        ItemEntry copy = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", file.Id, space.Root.Id));
        IReadOnlyList<string> blobsBeforeTask = BlobFiles();
        HttpResponseMessage download = await Client.GetAsync($"/api/items/{copy.Id}/download", CancellationToken);
        HttpResponseMessage archive = await Client.GetAsync($"/api/items/{space.Root.Id}/download", CancellationToken);
        await RunCopyTasksAsync();

        Assert.True(copy.Processing);
        Assert.Single(blobsBeforeTask);
        Assert.Equal(HttpStatusCode.Conflict, download.StatusCode);
        Assert.Equal([CopyPendingException.Code], await UsersApi.ReadErrorCodesAsync(download));
        Assert.Equal(HttpStatusCode.Conflict, archive.StatusCode);
        Assert.False((await Client.GetItemAsync(copy.Id)).Entry.Processing);
        Assert.Equal("hello", (await Client.GetItemAsync(copy.Id, "?content=true")).Content);
        Assert.Equal(2, BlobFiles().Count);
    }

    [Fact]
    public async Task CopyToASpaceUsesTheBlobOfAnEqualFile()
    {
        ItemEntry file = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Team");
        await Client.UploadEntryAsync(space.Root.Id, "b.txt", "hello");

        ItemEntry copy = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", file.Id, space.Root.Id));
        await RunCopyTasksAsync();

        Assert.Equal("hello", (await Client.GetItemAsync(copy.Id, "?content=true")).Content);
        Assert.Equal(2, BlobFiles().Count);
        Assert.Equal(10, (await Client.GetFromJsonAsync<StorageUsage>("/api/items/usage", HttpClientExtensions.JsonOptions, CancellationToken))?.UsedBytes);
    }

    [Fact]
    public async Task CopyOfAProcessingCopyReadsTheFirstSource()
    {
        ItemEntry file = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Team");
        ItemEntry first = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", file.Id, space.Root.Id));
        ItemEntry folder = await Client.CreateFolderEntryAsync(space.Root.Id, "docs");

        ItemEntry second = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", first.Id, folder.Id));
        await RunCopyTasksAsync();

        Assert.True(second.Processing);
        Assert.Equal("hello", (await Client.GetItemAsync(first.Id, "?content=true")).Content);
        Assert.Equal("hello", (await Client.GetItemAsync(second.Id, "?content=true")).Content);
        Assert.Equal(2, BlobFiles().Count);
    }

    [Fact]
    public async Task CopyWithoutSourceGoesToTheTrash()
    {
        ItemEntry file = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Team");
        ItemEntry copy = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", file.Id, space.Root.Id));
        (await Client.PostSelectionAsync("/api/items/trash", file.Id)).EnsureSuccessStatusCode();
        (await Client.PostSelectionAsync("/api/trash/delete", file.Id)).EnsureSuccessStatusCode();

        await RunCopyTasksAsync();
        IReadOnlyList<TrashEntry>? trash = await Client.GetFromJsonAsync<IReadOnlyList<TrashEntry>>(
            $"/api/trash?spaceId={space.Id}",
            HttpClientExtensions.JsonOptions,
            CancellationToken);

        Assert.Equal([copy.Id], trash?.Select(entry => entry.Entry.Id));
        Assert.Equal(new TaskQueueSummary(TaskKind.Copy, 0, 0, 0), await CopyQueueAsync());
        Assert.Empty(BlobFiles());
    }

    [Fact]
    public async Task PendingCopiesCountAgainstTheFreeSpace()
    {
        ItemEntry file = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        ItemEntry folder = (await Client.CreateSpaceEntryAsync("Team")).Root;
        Factory.Capacity.LeaveRoomFor(9);

        HttpResponseMessage first = await Client.TransferAsync("copy", file.Id, folder.Id);
        HttpResponseMessage second = await Client.TransferAsync("copy", file.Id, folder.Id, ConflictPolicy.Rename);
        HttpResponseMessage upload = await Client.StartUploadAsync(ItemsApi.Root, "b.txt", 5);
        await RunCopyTasksAsync();
        HttpResponseMessage afterCopy = await Client.TransferAsync("copy", file.Id, folder.Id, ConflictPolicy.Rename);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.InsufficientStorage, second.StatusCode);
        Assert.Equal([InsufficientStorageException.Code], await UsersApi.ReadErrorCodesAsync(second));
        Assert.Equal(HttpStatusCode.InsufficientStorage, upload.StatusCode);
        Assert.Equal(HttpStatusCode.Created, afterCopy.StatusCode);
    }

    [Fact]
    public async Task ReservesEachPendingTargetOnceEvenWhenSizesMatch()
    {
        ItemEntry file = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Team");
        ItemEntry first = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", file.Id, space.Root.Id));
        Factory.Capacity.LeaveRoomFor(0);
        await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", first.Id, space.Root.Id, ConflictPolicy.Rename));
        await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", file.Id, ItemsApi.Root, ConflictPolicy.Rename));

        Factory.Capacity.LeaveRoomFor(10);
        UploadSession upload = await Client.StartUploadSessionAsync(ItemsApi.Root, "b.txt", 5);
        await Client.CancelUploadAsync(upload.Id);
        await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", file.Id, space.Root.Id, ConflictPolicy.Rename));
        HttpResponseMessage refused = await Client.StartUploadAsync(ItemsApi.Root, "b.txt", 5);

        Assert.Equal(HttpStatusCode.InsufficientStorage, refused.StatusCode);
    }

    [Fact]
    public async Task CountsEncryptedCopyFramingAtAdmissionAndWhilePending()
    {
        ItemEntry file = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", "correct horse battery");

        Factory.Capacity.LeaveRoomFor(56);
        Assert.Equal(HttpStatusCode.InsufficientStorage, (await Client.TransferAsync("copy", file.Id, space.Root.Id)).StatusCode);
        Factory.Capacity.LeaveRoomFor(57);
        ItemEntry copy = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", file.Id, space.Root.Id));
        Assert.Equal(HttpStatusCode.InsufficientStorage, (await Client.StartUploadAsync(ItemsApi.Root, "b.txt", 1)).StatusCode);
        await RunCopyTasksAsync();
        Assert.Equal("hello", await Client.GetStringAsync($"/api/items/{copy.Id}/download", CancellationToken));
    }

    private async Task RunCopyTasksAsync()
    {
        foreach (TaskEntry task in await Client.ListTasksAsync("?kind=copy"))
        {
            (await Client.PostAsync($"/api/tasks/{task.Id}/run", null, CancellationToken)).EnsureSuccessStatusCode();
        }
    }

    private async Task<TaskQueueSummary> CopyQueueAsync()
    {
        return (await Client.ListQueuesAsync()).Single(queue => queue.Kind == TaskKind.Copy);
    }

    private protected override TestServerFactory CreateFactory()
    {
        return TestServerFactory.WithoutTaskWorkers();
    }
}
