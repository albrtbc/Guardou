using System.Net;
using System.Net.Http.Json;
using Guardou.Api.Models;
using Guardou.Application.Files;
using Guardou.Application.Quotas;
using Guardou.Application.Shares;
using Guardou.Application.Spaces;
using Guardou.Application.Uploads;
using Guardou.Application.Users;
using Guardou.Domain.Files;
using Guardou.Domain.Shares;
using Guardou.Infrastructure.Persistence;
using Guardou.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Guardou.IntegrationTests;

public sealed class SpacesTests : SignedInTests
{
    [Fact]
    public async Task CreatesASpaceWithARootFolder()
    {
        SpaceEntry space = await Client.CreateSpaceEntryAsync("  Family  ");

        ItemDetails root = await Client.GetItemAsync(space.Root.Id);

        Assert.Equal("Family", space.Name);
        Assert.Equal("folder", space.Icon);
        Assert.Equal("blue", space.Color);
        Assert.Equal(TestServerFactory.AdminUsername, space.Owner.Username);
        Assert.Empty(space.Members);
        Assert.True(space.CanManage);
        Assert.Equal([space.Id], (await Client.ListSpacesAsync()).Select(entry => entry.Id));
        Assert.Equal(new SpaceSummary(space.Id, "Family", "folder", "blue", Encrypted: false), root.Space);
        Assert.Null((await Client.GetItemAsync(ItemsApi.Root)).Space);
        Assert.Equal("Family", space.Root.Name);
        Assert.Equal(new SpaceSummary(space.Id, "Family", "folder", "blue", Encrypted: false), space.Root.Space);
        Assert.Equal("Family", root.Entry.Name);
        Assert.Null((await Client.GetItemAsync(ItemsApi.Root)).Entry.Space);
    }

    [Theory]
    [InlineData("", "folder", "blue")]
    [InlineData("Family", "unknown", "blue")]
    [InlineData("Family", "folder", "unknown")]
    public async Task RefusesAnInvalidSpace(string name, string icon, string color)
    {
        HttpResponseMessage response = await Client.CreateSpaceAsync(name, icon, color);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MembersReadAndWriteTheSpace()
    {
        SpaceEntry space = await CreateSharedSpaceAsync();
        using HttpClient bob = await SignInAsBobAsync();

        ItemEntry folder = await bob.CreateFolderEntryAsync(space.Root.Id, "photos");
        ItemEntry file = await bob.UploadEntryAsync(folder.Id, "a.txt", "hello");
        ItemDetails details = await Client.GetItemAsync(folder.Id);
        HttpResponseMessage rename = await Client.PatchAsJsonAsync($"/api/items/{file.Id}", new NameRequest("b.txt"), CancellationToken);

        Assert.Equal([space.Id], (await bob.ListSpacesAsync()).Select(entry => entry.Id));
        Assert.False((await bob.ListSpacesAsync())[0].CanManage);
        Assert.Equal(["a.txt"], details.Names());
        Assert.Equal(BobDisplayName, file.Creator?.DisplayName);
        Assert.True(file.Permissions.CanModify);
        Assert.False(file.Permissions.CanShare);
        Assert.Equal(HttpStatusCode.OK, rename.StatusCode);
        Assert.Contains(BlobFiles(), path => path.StartsWith(space.Id + "/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task SpaceFilesUseTheQuotaOfTheOwner()
    {
        SpaceEntry space = await CreateSharedSpaceAsync();
        using HttpClient bob = await SignInAsBobAsync();

        await bob.UploadEntryAsync(space.Root.Id, "a.txt", "hello");

        Assert.Equal(5, (await UsageAsync(Client)).UsedBytes);
        Assert.Equal(0, (await UsageAsync(bob)).UsedBytes);
    }

    [Fact]
    public async Task UploadBeyondTheQuotaOfTheOwnerGives413()
    {
        UserAccount bobAccount = await Client.FindUserAsync(BobUsername);
        (await Client.UpdateUserAsync(bobAccount.Id, new UserRequest(BobUsername, BobDisplayName, "bob@example.com", null, false, QuotaBytes: 10)))
            .EnsureSuccessStatusCode();
        using HttpClient bob = await SignInAsBobAsync();
        SpaceEntry space = await bob.CreateSpaceEntryAsync("Bob space");
        await bob.AddMemberAsync(space.Id, (await Client.FindUserAsync(TestServerFactory.AdminUsername)).Id);

        HttpResponseMessage response = await Client.StartUploadAsync(space.Root.Id, "large.bin", 11);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal([QuotaExceededException.Code], await UsersApi.ReadErrorCodesAsync(response));
    }

    [Fact]
    public async Task OtherUsersHaveNoAccess()
    {
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Private");
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "a.txt", "a");
        using HttpClient bob = await SignInAsBobAsync();

        Assert.Empty(await bob.ListSpacesAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/spaces/{space.Id}", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/items/{file.Id}", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.CreateFolderAsync(space.Root.Id, "x")).StatusCode);
    }

    [Fact]
    public async Task OnlyTheOwnerManagesTheSpace()
    {
        SpaceEntry space = await CreateSharedSpaceAsync();
        using HttpClient bob = await SignInAsBobAsync();
        string adminId = (await Client.FindUserAsync(TestServerFactory.AdminUsername)).Id;

        HttpResponseMessage update = await bob.PutAsJsonAsync($"/api/spaces/{space.Id}", new SpaceRequest("Mine", "star", "red"), CancellationToken);
        HttpResponseMessage delete = await bob.DeleteAsync($"/api/spaces/{space.Id}", CancellationToken);
        HttpResponseMessage removeOwner = await Client.RemoveMemberAsync(space.Id, adminId);
        SpaceEntry renamed = await SpacesApi.ReadSpaceAsync(
            await Client.PutAsJsonAsync($"/api/spaces/{space.Id}", new SpaceRequest("Home", "home", "green"), CancellationToken));

        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, removeOwner.StatusCode);
        Assert.Equal(("Home", "home", "green"), (renamed.Name, renamed.Icon, renamed.Color));
    }

    [Fact]
    public async Task AMemberLeavesTheSpace()
    {
        SpaceEntry space = await CreateSharedSpaceAsync();
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "a.txt", "a");
        using HttpClient bob = await SignInAsBobAsync();
        string bobId = (await Client.FindUserAsync(BobUsername)).Id;

        HttpResponseMessage leave = await bob.RemoveMemberAsync(space.Id, bobId);

        Assert.Equal(HttpStatusCode.NoContent, leave.StatusCode);
        Assert.Empty(await bob.ListSpacesAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/items/{file.Id}", CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task DeletingASpaceRemovesItsFiles()
    {
        SpaceEntry space = await CreateSharedSpaceAsync();
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "a.txt", "hello");

        HttpResponseMessage delete = await Client.DeleteAsync($"/api/spaces/{space.Id}", CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Empty(await Client.ListSpacesAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/items/{file.Id}", CancellationToken)).StatusCode);
        Assert.Empty(BlobFiles());
        Assert.Equal(0, (await UsageAsync(Client)).UsedBytes);
    }

    [Fact]
    public async Task DeletingTheOwnerDeletesTheSpace()
    {
        using HttpClient bob = await SignInAsBobAsync();
        SpaceEntry space = await bob.CreateSpaceEntryAsync("Bob space");
        await bob.UploadEntryAsync(space.Root.Id, "a.txt", "hello");
        await bob.AddMemberAsync(space.Id, (await Client.FindUserAsync(TestServerFactory.AdminUsername)).Id);
        await Client.UploadEntryAsync(space.Root.Id, "b.txt", "b");

        HttpResponseMessage delete = await Client.DeleteUserAsync((await Client.FindUserAsync(BobUsername)).Id);

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Empty(await Client.ListSpacesAsync());
        Assert.DoesNotContain(BlobFiles(), path => path.StartsWith(space.Id + "/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task KeepsItemsOfADeletedMember()
    {
        SpaceEntry space = await CreateSharedSpaceAsync();
        using HttpClient bob = await SignInAsBobAsync();
        ItemEntry file = await bob.UploadEntryAsync(space.Root.Id, "a.txt", "a");

        (await Client.DeleteUserAsync((await Client.FindUserAsync(BobUsername)).Id)).EnsureSuccessStatusCode();
        ItemDetails details = await Client.GetItemAsync(file.Id);

        Assert.Null(details.Entry.Creator);
        Assert.Empty((await Client.ListSpacesAsync())[0].Members);
    }

    [Fact]
    public async Task MembersUseTheTrashOfTheSpace()
    {
        SpaceEntry space = await CreateSharedSpaceAsync();
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "a.txt", "a");
        using HttpClient bob = await SignInAsBobAsync();

        (await bob.PostSelectionAsync("/api/items/trash", file.Id)).EnsureSuccessStatusCode();
        IReadOnlyList<TrashEntry>? trash = await bob.GetFromJsonAsync<IReadOnlyList<TrashEntry>>(
            $"/api/trash?spaceId={space.Id}",
            HttpClientExtensions.JsonOptions,
            CancellationToken);
        IReadOnlyList<TrashEntry>? own = await Client.GetFromJsonAsync<IReadOnlyList<TrashEntry>>("/api/trash", HttpClientExtensions.JsonOptions, CancellationToken);
        int trashedItems = (await Client.ListSpacesAsync())[0].TrashedItems;
        HttpResponseMessage restore = await Client.PostSelectionAsync("/api/trash/restore", file.Id);

        Assert.Equal([file.Id], (trash ?? []).Select(entry => entry.Entry.Id));
        Assert.Equal(1, trashedItems);
        Assert.Equal(0, (await Client.ListSpacesAsync())[0].TrashedItems);
        Assert.Empty(own ?? []);
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        Assert.Equal(["a.txt"], (await bob.GetItemAsync(space.Root.Id)).Names());
    }

    [Fact]
    public async Task CopiesButDoesNotMoveBetweenOwners()
    {
        SpaceEntry space = await CreateSharedSpaceAsync();
        ItemEntry file = await Client.UploadEntryAsync(ItemsApi.Root, "a.txt", "hello");

        HttpResponseMessage move = await Client.TransferAsync("move", file.Id, space.Root.Id);
        ItemEntry copy = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", file.Id, space.Root.Id));

        Assert.Equal(HttpStatusCode.BadRequest, move.StatusCode);
        Assert.Equal(space.Root.Id, copy.ParentId);
        Assert.Equal(10, (await UsageAsync(Client)).UsedBytes);
    }

    [Fact]
    public async Task StarsBelongToEachUser()
    {
        SpaceEntry space = await CreateSharedSpaceAsync();
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "plan.txt", "a");
        using HttpClient bob = await SignInAsBobAsync();

        (await bob.PostSelectionAsync("/api/items/star", file.Id)).EnsureSuccessStatusCode();

        Assert.True((await bob.GetItemAsync(file.Id)).Entry.Starred);
        Assert.False((await Client.GetItemAsync(file.Id)).Entry.Starred);
        Assert.Equal([file.Id], (await SearchAsync(bob, "is:starred")).Select(entry => entry.Id));
        Assert.Empty(await SearchAsync(Client, "is:starred"));
    }

    [Fact]
    public async Task SearchIncludesTheSpaces()
    {
        SpaceEntry space = await CreateSharedSpaceAsync();
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "budget.txt", "a");
        using HttpClient bob = await SignInAsBobAsync();

        Assert.Equal([file.Id], (await SearchAsync(bob, "budget")).Select(entry => entry.Id));
        Assert.DoesNotContain(await SearchAsync(bob, "type:folder"), entry => entry.Id == space.Root.Id);
    }

    [Fact]
    public async Task AdminsHaveNoAccessToOtherSpaces()
    {
        using HttpClient bob = await SignInAsBobAsync();
        SpaceEntry space = await bob.CreateSpaceEntryAsync("Bob space");

        HttpResponseMessage update = await Client.PutAsJsonAsync($"/api/spaces/{space.Id}", new SpaceRequest("Mine", "star", "red"), CancellationToken);
        HttpResponseMessage delete = await Client.DeleteAsync($"/api/spaces/{space.Id}", CancellationToken);

        Assert.Empty(await Client.ListSpacesAsync());
        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task RemovingAMemberCancelsTheirUploadsIntoTheSpace()
    {
        SpaceEntry space = await CreateSharedSpaceAsync();
        using HttpClient bob = await SignInAsBobAsync();
        UploadSession intoSpace = await bob.StartUploadSessionAsync(space.Root.Id, "big.bin", 1000);
        UploadSession own = await bob.StartUploadSessionAsync(ItemsApi.Root, "own.bin", 1000);
        UploadSession owners = await Client.StartUploadSessionAsync(space.Root.Id, "owner.bin", 1000);

        (await Client.RemoveMemberAsync(space.Id, (await Client.FindUserAsync(BobUsername)).Id)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetUploadInfoAsync(intoSpace.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.WriteUploadAsync(intoSpace.Id, 0, new byte[10])).StatusCode);
        Assert.True((await bob.GetUploadInfoAsync(own.Id)).IsSuccessStatusCode);
        Assert.True((await Client.GetUploadInfoAsync(owners.Id)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task DeletingASpaceCancelsTheUploadsIntoIt()
    {
        SpaceEntry space = await CreateSharedSpaceAsync();
        using HttpClient bob = await SignInAsBobAsync();
        UploadSession upload = await bob.StartUploadSessionAsync(space.Root.Id, "big.bin", 1000);
        (await bob.WriteUploadAsync(upload.Id, 0, new byte[10])).EnsureSuccessStatusCode();
        string content = Path.Combine(Factory.Services.GetRequiredService<StoragePaths>().UploadsDirectory, upload.Id);
        Assert.True(File.Exists(content));

        (await Client.DeleteAsync($"/api/spaces/{space.Id}", CancellationToken)).EnsureSuccessStatusCode();

        Assert.False(File.Exists(content));
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetUploadInfoAsync(upload.Id)).StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShareLinksAndDirectSharesNeverReachAFileInASpace(bool encrypted)
    {
        SpaceEntry space = encrypted
            ? await Client.CreateEncryptedSpaceAsync("Family", "correct horse battery")
            : await Client.CreateSpaceEntryAsync("Family");
        ItemEntry inSpace = await Client.UploadEntryAsync(space.Root.Id, "a.txt", "a");
        ItemEntry own = await Client.UploadEntryAsync(ItemsApi.Root, "b.txt", "b");
        HttpResponseMessage created = await Client.PutAsync($"/api/items/{own.Id}/share", null, CancellationToken);
        ShareLink link = await created.Content.ReadFromJsonAsync<ShareLink>(HttpClientExtensions.JsonOptions, CancellationToken)
            ?? throw new InvalidOperationException("The share link is missing.");
        string token = link.Url[(link.Url.LastIndexOf('/') + 1)..];
        (await Client.PutAsync($"/api/items/{own.Id}/recipients/{(await Client.FindUserAsync(BobUsername)).Id}", null, CancellationToken)).EnsureSuccessStatusCode();
        using HttpClient anonymous = Factory.CreateClient();
        using HttpClient bob = await SignInAsBobAsync();
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync($"/api/shares/{token}", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await bob.GetAsync($"/api/items/{own.Id}", CancellationToken)).StatusCode);
        Assert.Equal([own.Id], (await SharedWithAsync(bob)).Select(entry => entry.Id));

        Assert.True(ItemId.TryParse(inSpace.Id, out Guid target));
        await using (AsyncServiceScope scope = Factory.Services.CreateAsyncScope())
        {
            AppDbContext context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Share share = await context.Set<Share>().SingleAsync(CancellationToken);
            DirectShare direct = await context.Set<DirectShare>().SingleAsync(CancellationToken);
            context.Entry(share).Property(row => row.ItemId).CurrentValue = target;
            context.Entry(direct).Property(row => row.ItemId).CurrentValue = target;
            await context.SaveChangesAsync(CancellationToken);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/api/shares/{token}", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/api/shares/{token}/items/{inSpace.Id}/download", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/items/{inSpace.Id}", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetAsync($"/api/items/{inSpace.Id}/download", CancellationToken)).StatusCode);
        Assert.Empty(await SharedWithAsync(bob));
    }

    private async Task<SpaceEntry> CreateSharedSpaceAsync()
    {
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Family");
        return await SpacesApi.ReadSpaceAsync(await Client.AddMemberAsync(space.Id, (await Client.FindUserAsync(BobUsername)).Id));
    }

    private static async Task<IReadOnlyList<ItemEntry>> SharedWithAsync(HttpClient client)
    {
        return await client.GetFromJsonAsync<IReadOnlyList<ItemEntry>>("/api/items/shared", HttpClientExtensions.JsonOptions, CancellationToken)
            ?? throw new InvalidOperationException("The shared items are missing.");
    }

    private static async Task<StorageUsage> UsageAsync(HttpClient client)
    {
        return await client.GetFromJsonAsync<StorageUsage>("/api/items/usage", HttpClientExtensions.JsonOptions, CancellationToken)
            ?? throw new InvalidOperationException("The usage is missing.");
    }

    private static async Task<IReadOnlyList<ItemEntry>> SearchAsync(HttpClient client, string query)
    {
        return await client.GetFromJsonAsync<IReadOnlyList<ItemEntry>>(
                $"/api/search?query={Uri.EscapeDataString(query)}",
                HttpClientExtensions.JsonOptions,
                CancellationToken)
            ?? [];
    }
}
