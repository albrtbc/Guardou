using System.Net.Http.Json;
using Guardou.Api.Models;
using Guardou.Application.Chat;
using Guardou.Application.Files;

namespace Guardou.IntegrationTests;

internal static class ChatApi
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> SendMessageAsync(this HttpClient client, string spaceId, string text, params string[] attachmentIds)
    {
        return client.PostAsJsonAsync($"/api/spaces/{spaceId}/chat/messages", new ChatMessageRequest(text, attachmentIds), CancellationToken);
    }

    public static async Task<ChatMessageEntry> SendMessageEntryAsync(this HttpClient client, string spaceId, string text, params string[] attachmentIds)
    {
        HttpResponseMessage response = await client.SendMessageAsync(spaceId, text, attachmentIds);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ChatMessageEntry>(HttpClientExtensions.JsonOptions, CancellationToken)
            ?? throw new InvalidOperationException("The message is missing.");
    }

    public static Task<HttpResponseMessage> GetMessagesAsync(this HttpClient client, string spaceId, string query = "")
    {
        return client.GetAsync($"/api/spaces/{spaceId}/chat/messages{query}", CancellationToken);
    }

    public static async Task<IReadOnlyList<ChatMessageEntry>> ListMessagesAsync(this HttpClient client, string spaceId, string query = "")
    {
        HttpResponseMessage response = await client.GetMessagesAsync(spaceId, query);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<IReadOnlyList<ChatMessageEntry>>(HttpClientExtensions.JsonOptions, CancellationToken)
            ?? throw new InvalidOperationException("The messages are missing.");
    }

    public static Task<HttpResponseMessage> DeleteMessageAsync(this HttpClient client, string spaceId, long messageId)
    {
        return client.DeleteAsync($"/api/spaces/{spaceId}/chat/messages/{messageId}", CancellationToken);
    }

    public static Task<HttpResponseMessage> MarkChatReadAsync(this HttpClient client, string spaceId)
    {
        return client.PostAsync($"/api/spaces/{spaceId}/chat/read", null, CancellationToken);
    }

    public static Task<HttpResponseMessage> SendTypingAsync(this HttpClient client, string spaceId)
    {
        return client.PostAsync($"/api/spaces/{spaceId}/chat/typing", null, CancellationToken);
    }

    public static async Task<ItemEntry> ChatFolderAsync(this HttpClient client, string spaceId)
    {
        return await ItemsApi.ReadEntryAsync(await client.PostAsync($"/api/spaces/{spaceId}/chat/folder", null, CancellationToken));
    }
}
