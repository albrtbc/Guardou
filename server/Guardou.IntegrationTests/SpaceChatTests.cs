using System.Net;
using System.Net.Http.Json;
using Guardou.Application.Chat;
using Guardou.Application.Files;
using Guardou.Application.Spaces;
using Guardou.Domain.Chat;
using Guardou.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Guardou.IntegrationTests;

public sealed class SpaceChatTests : SignedInTests
{
    private const string Passphrase = "correct horse battery";

    [Fact]
    public async Task MembersSendAndReadMessages()
    {
        SpaceEntry space = await SharedSpaceAsync();
        ItemEntry file = await Client.UploadEntryAsync(space.Root.Id, "plan.txt", "plan");
        using HttpClient bob = await SignInAsBobAsync();

        ChatMessageEntry first = await Client.SendMessageEntryAsync(space.Id, "  Hello  ");
        ChatMessageEntry second = await bob.SendMessageEntryAsync(space.Id, "See the plan", file.Id);
        IReadOnlyList<ChatMessageEntry> messages = await Client.ListMessagesAsync(space.Id);

        Assert.Equal("Hello", first.Text);
        Assert.Equal([second.Id, first.Id], messages.Select(message => message.Id));
        Assert.Equal(BobUsername, messages[0].Sender?.Username);
        Assert.Equal([file.Id], messages[0].Attachments.Select(attachment => attachment.Id));
        Assert.Equal([first.Id], (await Client.ListMessagesAsync(space.Id, $"?before={second.Id}")).Select(message => message.Id));
    }

    [Fact]
    public async Task CountsTheUnreadMessagesOfEachMember()
    {
        SpaceEntry space = await SharedSpaceAsync();
        using HttpClient bob = await SignInAsBobAsync();

        await Client.SendMessageEntryAsync(space.Id, "One");
        await Client.SendMessageEntryAsync(space.Id, "Two");
        int unread = (await bob.ListSpacesAsync()).Single().UnreadMessages;
        int ownUnread = (await Client.ListSpacesAsync()).Single().UnreadMessages;
        Factory.Time.Advance(TimeSpan.FromSeconds(1));
        HttpResponseMessage read = await bob.MarkChatReadAsync(space.Id);

        Assert.Equal(2, unread);
        Assert.Equal(0, ownUnread);
        Assert.Equal(HttpStatusCode.NoContent, read.StatusCode);
        Assert.Equal(0, (await bob.ListSpacesAsync()).Single().UnreadMessages);
    }

    [Fact]
    public async Task TheChatFolderIsHiddenFromTheSpaceFolder()
    {
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Family");
        await Client.UploadEntryAsync(space.Root.Id, "visible.txt", "visible");

        ItemEntry folder = await Client.ChatFolderAsync(space.Id);
        ItemEntry again = await Client.ChatFolderAsync(space.Id);
        await Client.UploadEntryAsync(folder.Id, "photo.txt", "photo");

        Assert.Equal(ChatMessageRule.FolderName, folder.Name);
        Assert.Equal(folder.Id, again.Id);
        Assert.Equal(["visible.txt"], (await Client.GetItemAsync(space.Root.Id)).Names());
        Assert.Equal(["photo.txt"], (await Client.GetItemAsync(folder.Id)).Names());
    }

    [Fact]
    public async Task AnyMemberDeletesAMessageAndItsUploads()
    {
        SpaceEntry space = await SharedSpaceAsync();
        ItemEntry referenced = await Client.UploadEntryAsync(space.Root.Id, "plan.txt", "plan");
        ItemEntry folder = await Client.ChatFolderAsync(space.Id);
        ItemEntry uploaded = await Client.UploadEntryAsync(folder.Id, "photo.txt", "photo");
        ChatMessageEntry message = await Client.SendMessageEntryAsync(space.Id, "Files", referenced.Id, uploaded.Id);
        using HttpClient bob = await SignInAsBobAsync();

        HttpResponseMessage deleted = await bob.DeleteMessageAsync(space.Id, message.Id);
        HttpResponseMessage again = await bob.DeleteMessageAsync(space.Id, message.Id);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Empty(await Client.ListMessagesAsync(space.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/items/{uploaded.Id}", CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Client.GetAsync($"/api/items/{referenced.Id}", CancellationToken)).StatusCode);
        Assert.Empty(await TrashOfAsync(space.Id));
    }

    [Fact]
    public async Task RefusesInvalidMessages()
    {
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Family");
        ItemEntry folder = await Client.CreateFolderEntryAsync(space.Root.Id, "Docs");
        ItemEntry own = await Client.UploadEntryAsync("root", "own.txt", "own");

        HttpResponseMessage empty = await Client.SendMessageAsync(space.Id, "   ");
        HttpResponseMessage tooLong = await Client.SendMessageAsync(space.Id, new string('a', ChatMessageRule.MaximumLength + 1));
        HttpResponseMessage folderAttachment = await Client.SendMessageAsync(space.Id, "Folder", folder.Id);
        HttpResponseMessage otherTree = await Client.SendMessageAsync(space.Id, "Mine", own.Id);

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, folderAttachment.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherTree.StatusCode);
    }

    [Fact]
    public async Task OtherUsersCannotUseTheChat()
    {
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Family");
        using HttpClient bob = await SignInAsBobAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await bob.GetMessagesAsync(space.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.SendMessageAsync(space.Id, "Hi")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bob.SendTypingAsync(space.Id)).StatusCode);
    }

    [Fact]
    public async Task StoresTheMessagesOfAnEncryptedSpaceEncrypted()
    {
        SpaceEntry space = await Client.CreateEncryptedSpaceAsync("Vault", Passphrase);

        ChatMessageEntry message = await Client.SendMessageEntryAsync(space.Id, "top secret");
        string stored = await StoredTextAsync(message.Id);
        IReadOnlyList<ChatMessageEntry> messages = await Client.ListMessagesAsync(space.Id);
        await Client.LockSpaceAsync(space.Id);
        HttpResponseMessage locked = await Client.GetMessagesAsync(space.Id);

        Assert.DoesNotContain("secret", stored, StringComparison.Ordinal);
        Assert.Equal("top secret", messages.Single().Text);
        Assert.Equal(HttpStatusCode.Locked, locked.StatusCode);
        Assert.Equal([SpaceLockedException.Code], await UsersApi.ReadErrorCodesAsync(locked));
    }

    [Fact]
    public async Task ASpaceDeleteRemovesItsChat()
    {
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Family");
        ItemEntry folder = await Client.ChatFolderAsync(space.Id);
        ItemEntry uploaded = await Client.UploadEntryAsync(folder.Id, "photo.txt", "photo");
        await Client.SendMessageEntryAsync(space.Id, "Photo", uploaded.Id);

        HttpResponseMessage deleted = await Client.DeleteAsync($"/api/spaces/{space.Id}", CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(0, await MessageCountAsync());
    }

    private async Task<SpaceEntry> SharedSpaceAsync()
    {
        SpaceEntry space = await Client.CreateSpaceEntryAsync("Family");
        await Client.AddMemberAsync(space.Id, (await Client.FindUserAsync(BobUsername)).Id);
        return space;
    }

    private async Task<IReadOnlyList<TrashEntry>> TrashOfAsync(string spaceId)
    {
        return await Client.GetFromJsonAsync<IReadOnlyList<TrashEntry>>($"/api/trash?spaceId={spaceId}", HttpClientExtensions.JsonOptions, CancellationToken) ?? [];
    }

    private async Task<string> StoredTextAsync(long id)
    {
        await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
        AppDbContext context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await context.Set<ChatMessage>().Where(message => message.Id == id).Select(message => message.Text).SingleAsync(CancellationToken);
    }

    private async Task<int> MessageCountAsync()
    {
        await using AsyncServiceScope scope = Factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Set<ChatMessage>().CountAsync(CancellationToken);
    }
}
