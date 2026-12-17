using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Guardou.Api.Models;
using Guardou.Application;
using Guardou.Application.Files;
using Guardou.Application.Spaces;
using Guardou.Application.Users;
using Guardou.Domain.Files;
using Guardou.Infrastructure;
using Guardou.Infrastructure.Indexing;
using Guardou.Infrastructure.Persistence;
using Guardou.Infrastructure.Storage;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Guardou.IntegrationTests;

public sealed class EncryptedSpacesTests : SignedInTests
{
    private const string Passphrase = "correct horse battery";

    [Fact]
    public async Task StoresTheFilesAndPreviewsEncrypted()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);

        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "secret.txt", "top secret");
        ItemEntry image = await ItemsApi.ReadEntryAsync(await Client.UploadBytesAsync(space.Root.Id, "photo.png", PreviewsApi.Png(800, 400)));
        HttpResponseMessage preview = await Client.WaitForPreviewAsync(image.Id);

        Assert.True(space.Encrypted);
        Assert.False(space.Locked);
        Assert.True((await Client.GetItemAsync(file.Id)).Space?.Encrypted);
        Assert.Equal("top secret", await Client.GetStringAsync($"/api/items/{file.Id}/download", CancellationToken));
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal("RIFF"u8.ToArray(), (await preview.Content.ReadAsByteArrayAsync(CancellationToken))[..4]);
        Assert.All(StoredFiles(Factory.FilesDirectory, space.Id), path => Assert.DoesNotContain("top secret", File.ReadAllText(path)));
        Assert.All(StoredFiles(Factory.ThumbsDirectory, space.Id), path => Assert.NotEqual("RIFF"u8.ToArray(), File.ReadAllBytes(path)[..4]));
        Assert.NotEmpty(StoredFiles(Factory.ThumbsDirectory, space.Id));
    }

    [Fact]
    public async Task ServesRangesOfAnEncryptedFile()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        string content = new('x', 200_000);
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "large.txt", content + "end");
        using HttpRequestMessage request = new(HttpMethod.Get, $"/api/items/{file.Id}/download");
        request.Headers.Range = new RangeHeaderValue(200_000, 200_002);

        HttpResponseMessage response = await Client.SendAsync(request, CancellationToken);

        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal("end", await response.Content.ReadAsStringAsync(CancellationToken));
    }

    [Fact]
    public async Task ALockedSpaceRefusesItsItems()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "secret.txt", "top secret");

        string archive = $"/api/items/archive?ids={file.Id}";
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync(archive, CancellationToken)).StatusCode);
        HttpResponseMessage locking = await Client.LockSpaceAsync(space.Id);
        Assert.Equal(HttpStatusCode.Locked, (await Client.GetAsync(archive, CancellationToken)).StatusCode);
        HttpResponseMessage download = await Client.GetAsync($"/api/items/{file.Id}/download", CancellationToken);
        HttpResponseMessage folder = await Client.GetAsync($"/api/items/{space.Root.Id}", CancellationToken);
        HttpResponseMessage trash = await Client.GetAsync($"/api/trash?spaceId={space.Id}", CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, locking.StatusCode);
        Assert.True((await Client.ListSpacesAsync()).Single().Locked);
        Assert.Equal(HttpStatusCode.Locked, download.StatusCode);
        Assert.Equal(HttpStatusCode.Locked, folder.StatusCode);
        Assert.Equal(HttpStatusCode.Locked, trash.StatusCode);
        Assert.Equal([SpaceLockedException.Code], await UsersApi.ReadErrorCodesAsync(download));
    }

    [Fact]
    public async Task TheRightPassphraseUnlocksTheSpace()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "secret.txt", "top secret");
        await Client.LockSpaceAsync(space.Id);

        HttpResponseMessage wrong = await Client.UnlockSpaceAsync(space.Id, "wrong passphrase");
        HttpResponseMessage right = await Client.UnlockSpaceAsync(space.Id, Passphrase);

        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal([WrongPassphraseException.Code], await UsersApi.ReadErrorCodesAsync(wrong));
        Assert.Equal(HttpStatusCode.NoContent, right.StatusCode);
        Assert.Equal("top secret", await Client.GetStringAsync($"/api/items/{file.Id}/download", CancellationToken));
    }

    [Fact]
    public async Task TheSpaceLocksAfterTheIdleTime()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "secret.txt", "top secret");

        Factory.Time.Advance(TimeSpan.FromMinutes(14));
        HttpResponseMessage active = await Client.GetAsync($"/api/items/{file.Id}/download", CancellationToken);
        Factory.Time.Advance(TimeSpan.FromMinutes(14));
        HttpResponseMessage stillActive = await Client.GetAsync($"/api/items/{file.Id}/download", CancellationToken);
        Factory.Time.Advance(TimeSpan.FromMinutes(16));
        HttpResponseMessage idle = await Client.GetAsync($"/api/items/{file.Id}/download", CancellationToken);

        Assert.Equal(HttpStatusCode.OK, active.StatusCode);
        Assert.Equal(HttpStatusCode.OK, stillActive.StatusCode);
        Assert.Equal(HttpStatusCode.Locked, idle.StatusCode);
    }

    [Fact]
    public async Task EachMemberUnlocksTheSpace()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        await Client.AddMemberAsync(space.Id, (await Client.FindUserAsync(BobUsername)).Id);
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "secret.txt", "top secret");
        using HttpClient bob = await SignInAsBobAsync();

        HttpResponseMessage locked = await bob.GetAsync($"/api/items/{file.Id}/download", CancellationToken);
        await bob.UnlockSpaceAsync(space.Id, Passphrase);
        HttpResponseMessage unlocked = await bob.GetAsync($"/api/items/{file.Id}/download", CancellationToken);
        await Client.RemoveMemberAsync(space.Id, (await Client.FindUserAsync(BobUsername)).Id);
        await Client.AddMemberAsync(space.Id, (await Client.FindUserAsync(BobUsername)).Id);
        HttpResponseMessage readded = await bob.GetAsync($"/api/items/{file.Id}/download", CancellationToken);

        Assert.Equal(HttpStatusCode.Locked, locked.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);
        Assert.Equal(HttpStatusCode.Locked, readded.StatusCode);
    }

    [Fact]
    public async Task CopiesIntoAndOutOfTheSpace()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        ItemEntry plain = await Client.UploadEntryAsync(ItemsApi.Root, "plain.txt", "public text");

        ItemEntry inside = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", plain.Id, space.Root.Id));
        await Client.WaitForIdleQueuesAsync();
        ItemEntry outside = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", inside.Id, ItemsApi.Root, ConflictPolicy.Rename));
        await Client.WaitForIdleQueuesAsync();

        Assert.Equal("public text", await Client.GetStringAsync($"/api/items/{inside.Id}/download", CancellationToken));
        Assert.Equal("public text", await Client.GetStringAsync($"/api/items/{outside.Id}/download", CancellationToken));
        Assert.All(StoredFiles(Factory.FilesDirectory, space.Id), path => Assert.DoesNotContain("public text", File.ReadAllText(path)));
    }

    [Fact]
    public async Task TheOwnerChangesThePassphrase()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "secret.txt", "top secret");

        HttpResponseMessage wrong = await Client.ChangePassphraseAsync(space.Id, "wrong passphrase", "new passphrase");
        HttpResponseMessage weak = await Client.ChangePassphraseAsync(space.Id, Passphrase, "short");
        HttpResponseMessage changed = await Client.ChangePassphraseAsync(space.Id, Passphrase, "new passphrase");
        await Client.LockSpaceAsync(space.Id);
        HttpResponseMessage old = await Client.UnlockSpaceAsync(space.Id, Passphrase);
        HttpResponseMessage current = await Client.UnlockSpaceAsync(space.Id, "new passphrase");

        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, old.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, current.StatusCode);
        Assert.Equal("top secret", await Client.GetStringAsync($"/api/items/{file.Id}/download", CancellationToken));
    }

    [Fact]
    public async Task RefusesAShortPassphrase()
    {
        HttpResponseMessage response = await Client.PostAsJsonAsync(
            "/api/spaces",
            new NewSpaceRequest("Vault", "folder", "blue", "short"),
            CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await Client.ListSpacesAsync());
    }

    [Fact]
    public async Task LogoutLocksTheSpaces()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);

        await Client.PostAsync("/api/auth/logout", content: null, CancellationToken);
        await RenewSessionAsync();

        Assert.True((await Client.ListSpacesAsync()).Single().Locked);
    }

    [Fact]
    public async Task StoresTheNamesEncrypted()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        ItemEntry folder = await Client.CreateFolderEntryAsync(space.Root.Id, "Taxes");
        await Client.UploadEntryAsync(folder.Id, "salary.txt", "top secret");

        IReadOnlyList<string> names = await StoredNamesAsync(space.Id);
        IReadOnlyList<string> indexedNames = await IndexedNamesAsync(space.Id);

        Assert.Equal(["salary.txt"], (await Client.GetItemAsync(folder.Id)).Names());
        Assert.Equal(2, names.Count);
        Assert.All(names, name => Assert.StartsWith("/", name));
        Assert.DoesNotContain(names, name => name.Contains("Taxes", StringComparison.Ordinal) || name.Contains("salary", StringComparison.Ordinal));
        Assert.All(indexedNames, name => Assert.Equal(string.Empty, name));
        Assert.All(StoredFiles(Factory.FilesDirectory, space.Id), path => Assert.Equal(string.Empty, Path.GetExtension(path)));
    }

    [Fact]
    public async Task KeepsTheNamesUniqueInAFolder()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        ItemEntry folder = await Client.CreateFolderEntryAsync(space.Root.Id, "Taxes");
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "a.txt", "first");

        HttpResponseMessage sameFolder = await Client.CreateFolderAsync(space.Root.Id, "Taxes");
        ItemEntry second = await ItemsApi.ReadEntryAsync(await Client.UploadAsync(space.Root.Id, "a.txt", "second", ConflictPolicy.Rename));
        HttpResponseMessage renamed = await Client.PatchAsJsonAsync($"/api/items/{second.Id}", new NameRequest("b.txt"), CancellationToken);
        HttpResponseMessage moved = await Client.TransferAsync("move", file.Id, folder.Id);
        await Client.PostSelectionAsync("/api/items/trash", folder.Id);
        await Client.CreateFolderEntryAsync(space.Root.Id, "Taxes");
        IReadOnlyList<ItemEntry>? restored = await (await Client.PostSelectionAsync("/api/trash/restore", folder.Id))
            .Content.ReadFromJsonAsync<IReadOnlyList<ItemEntry>>(HttpClientExtensions.JsonOptions, CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, sameFolder.StatusCode);
        Assert.Equal("a (1).txt", second.Name);
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, moved.StatusCode);
        Assert.Equal(["Taxes (1)"], restored?.Select(entry => entry.Name));
        Assert.Equal(["Taxes", "Taxes (1)", "b.txt"], (await Client.GetItemAsync(space.Root.Id)).Names().Order(StringComparer.Ordinal));
        Assert.Equal(["a.txt"], (await Client.GetItemAsync(folder.Id)).Names());
    }

    [Fact]
    public async Task SearchesTheNamesOfAnUnlockedSpace()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        ItemEntry folder = await Client.CreateFolderEntryAsync(space.Root.Id, "Budget");
        ItemEntry hidden = await Client.UploadEntryAsync(folder.Id, "budget 2027.txt", "secret");
        ItemEntry plain = await Client.UploadEntryAsync(ItemsApi.Root, "budget draft.txt", "public");

        IReadOnlyList<string> all = await SearchIdsAsync("budget");
        IReadOnlyList<string> texts = await SearchIdsAsync("budget type:text");
        IReadOnlyList<string> inFolder = await SearchIdsAsync("2027", folder.Id);
        await Client.LockSpaceAsync(space.Id);
        IReadOnlyList<string> locked = await SearchIdsAsync("budget");

        Assert.Equal(new[] { plain.Id, hidden.Id, folder.Id }.Order(), all.Order());
        Assert.Equal(new[] { plain.Id, hidden.Id }.Order(), texts.Order());
        Assert.Equal([hidden.Id], inFolder);
        Assert.Equal([plain.Id], locked);
    }

    private async Task<IReadOnlyList<string>> SearchIdsAsync(string query, string? folderId = null)
    {
        string url = $"/api/search?query={Uri.EscapeDataString(query)}" + (folderId is null ? string.Empty : $"&folderId={folderId}");
        IReadOnlyList<ItemEntry>? results = await Client.GetFromJsonAsync<IReadOnlyList<ItemEntry>>(url, HttpClientExtensions.JsonOptions, CancellationToken);
        return results?.Select(entry => entry.Id).ToList() ?? [];
    }

    [Fact]
    public async Task ChangedCredentialsRevokeOnlyTheAffectedMembersAccess()
    {
        const string changed = "New-password1";
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        await Client.AddMemberAsync(space.Id, (await Client.FindUserAsync(BobUsername)).Id);
        using HttpClient bob = await SignInAsBobAsync();
        (await bob.UnlockSpaceAsync(space.Id, Passphrase)).EnsureSuccessStatusCode();
        SpaceEntry personal = await bob.CreateEncryptedSpaceAsync("Private", Passphrase);
        SpaceKeyRing ring = Factory.Services.GetRequiredService<SpaceKeyRing>();
        Assert.NotNull(ring.Find(personal.Id));
        using HttpClient stale = await SignInAsBobAsync();
        using HttpClient bearer = Factory.CreateClient();
        HttpResponseMessage token = await bearer.PostAsJsonAsync("/api/auth/token", new TokenRequest(BobUsername, BobPassword), CancellationToken);
        AccessTokenResponse? session = await token.Content.ReadFromJsonAsync<AccessTokenResponse>(CancellationToken);
        Assert.NotNull(session);
        bearer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        string path = $"/api/items/{space.Root.Id}";
        Assert.Equal(HttpStatusCode.OK, (await bearer.GetAsync(path, CancellationToken)).StatusCode);
        HttpResponseMessage wrong = await bob.PutAsJsonAsync("/api/users/me/password", new PasswordChangeRequest("wrong", changed), CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await bob.GetAsync(path, CancellationToken)).StatusCode);

        (await bob.PutAsJsonAsync("/api/users/me/password", new PasswordChangeRequest(BobPassword, changed), CancellationToken)).EnsureSuccessStatusCode();
        Assert.Null(ring.Find(personal.Id));
        Assert.Equal(HttpStatusCode.Unauthorized, (await stale.GetAsync(path, CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await bearer.GetAsync(path, CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Locked, (await bob.GetAsync(path, CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync(path, CancellationToken)).StatusCode);
        using HttpClient fresh = Factory.CreateClient();
        (await fresh.LoginAsync(BobUsername, changed)).EnsureSuccessStatusCode();
        HttpResponseMessage locked = await fresh.GetAsync(path, CancellationToken);
        Assert.Equal(HttpStatusCode.Locked, locked.StatusCode);
        JsonElement body = await locked.Content.ReadFromJsonAsync<JsonElement>(CancellationToken);
        Assert.Equal(space.Id, body.GetProperty("spaceId").GetString());
        (await fresh.UnlockSpaceAsync(space.Id, Passphrase)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await fresh.GetAsync(path, CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task ASecondProviderChangingTheStampInvalidatesExistingUnlocks()
    {
        const string changed = "New-password1";
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);
        SpaceKeyRing ring = Factory.Services.GetRequiredService<SpaceKeyRing>();
        SpaceEntry direct = await Client.CreateEncryptedSpaceAsync("Direct", Passphrase);
        HostApplicationBuilder builder = Host.CreateApplicationBuilder();
        builder.Services.AddApplication();
        builder.Services.AddInfrastructure();
        builder.Services.Replace(ServiceDescriptor.Singleton(Factory.Services.GetRequiredService<StoragePaths>()));
        using IHost other = builder.Build();
        await using AsyncServiceScope scope = other.Services.CreateAsyncScope();
        UserAdministration admin = scope.ServiceProvider.GetRequiredService<UserAdministration>();
        Assert.True((await admin.SetAsync(TestServerFactory.AdminUsername, null, null, changed, true)).Succeeded);
        Assert.NotNull(ring.Find(space.Id));

        using HttpClient fresh = Factory.CreateClient();
        (await fresh.LoginAsync(TestServerFactory.AdminUsername, changed)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Locked, (await fresh.GetAsync($"/api/items/{direct.Root.Id}", CancellationToken)).StatusCode);
        Assert.Null(ring.Find(direct.Id));
        Assert.NotNull(ring.Find(space.Id));
        Assert.All(await fresh.ListSpacesAsync(), entry => Assert.True(entry.Locked));
        Assert.Null(ring.Find(space.Id));
        Assert.Equal(HttpStatusCode.Locked, (await fresh.GetAsync($"/api/items/{space.Root.Id}", CancellationToken)).StatusCode);
    }

    private async Task<IReadOnlyList<string>> StoredNamesAsync(string spaceId)
    {
        await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
        AppDbContext context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await context.Database
            .SqlQuery<string>($"SELECT \"Name\" AS \"Value\" FROM \"Items\" WHERE \"OwnerId\" = {spaceId} AND \"ParentId\" IS NOT NULL")
            .ToListAsync(CancellationToken);
    }

    private async Task<IReadOnlyList<string>> IndexedNamesAsync(string spaceId)
    {
        await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
        IndexDbContext index = scope.ServiceProvider.GetRequiredService<IndexDbContext>();
        return await index.Entries.Where(entry => entry.OwnerId == spaceId).Select(entry => entry.Name).ToListAsync(CancellationToken);
    }

    private static string[] StoredFiles(string directory, string spaceId)
    {
        string path = Path.Combine(directory, spaceId);
        return Directory.Exists(path) ? Directory.GetFiles(path, "*", SearchOption.AllDirectories) : [];
    }
}
