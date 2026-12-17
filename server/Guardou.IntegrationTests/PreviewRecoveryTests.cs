using System.Net.Http.Json;
using Guardou.Api.Models;
using Guardou.Application.Files;
using Guardou.Application.Spaces;
using Guardou.Application.Tasks;
using Guardou.Domain.Tasks;
using Guardou.Infrastructure.Storage;

namespace Guardou.IntegrationTests;

public sealed class PreviewRecoveryTests : SignedInTests
{
    [Fact]
    public async Task EncryptedPreviewErrorsNeverContainTheRenamedFile()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", "correct horse battery");
        ItemEntry image = await Client.UploadEntryAsync(space.Root.Id, "confidential.png", "broken image");
        TaskEntry queued = await Client.WaitForTaskAsync(image.Id, TaskState.Pending);
        HttpResponseMessage renamed = await Client.PatchAsJsonAsync($"/api/items/{image.Id}", new NameRequest("private.unknown"), CancellationToken);
        renamed.EnsureSuccessStatusCode();

        (await Client.PostAsync($"/api/tasks/{queued.Id}/run", null, CancellationToken)).EnsureSuccessStatusCode();

        TaskEntry failure = await Client.WaitForTaskAsync(image.Id, TaskState.Failed);
        Assert.Null(failure.ItemName);
        Assert.Equal("The encrypted file could not be previewed.", failure.Error);
    }

    [Fact]
    public async Task WebStartupRemovesAbandonedScratchOnly()
    {
        await using TestServerFactory factory = TestServerFactory.WithoutTaskWorkers();
        StoragePaths paths = new(Path.GetDirectoryName(factory.FilesDirectory)!);
        string orphan = Directory.CreateDirectory(Path.Combine(paths.TemporaryDirectory, Guid.NewGuid().ToString("N"))).FullName;
        await File.WriteAllTextAsync(Path.Combine(orphan, "source.png"), "plain", CancellationToken);
        string upload = Path.Combine(Directory.CreateDirectory(paths.UploadsDirectory).FullName, "active");
        await File.WriteAllTextAsync(upload, "upload", CancellationToken);
        string other = Directory.CreateDirectory(Path.Combine(paths.TemporaryDirectory, "other")).FullName;
        string padded = Directory.CreateDirectory(Path.Combine(paths.TemporaryDirectory, $" {Guid.NewGuid():N}")).FullName;
        string link = Path.Combine(paths.TemporaryDirectory, Guid.NewGuid().ToString("N"));
        if (!OperatingSystem.IsWindows())
        {
            Directory.CreateSymbolicLink(link, paths.UploadsDirectory);
        }

        using HttpClient client = factory.CreateClient();

        Assert.False(Directory.Exists(orphan));
        Assert.True(Directory.Exists(other));
        Assert.True(Directory.Exists(padded));
        Assert.Equal("upload", await File.ReadAllTextAsync(upload, CancellationToken));
        if (!OperatingSystem.IsWindows())
        {
            Assert.True(Directory.Exists(link));
        }
    }

    private protected override TestServerFactory CreateFactory() => TestServerFactory.WithoutTaskWorkers();
}
