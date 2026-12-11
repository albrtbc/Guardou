using System.Net.Http.Json;
using Guardou.Api.Models;
using Guardou.Application.Spaces;

namespace Guardou.IntegrationTests;

internal static class SpacesApi
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    public static Task<HttpResponseMessage> CreateSpaceAsync(this HttpClient client, string name, string icon = "folder", string color = "blue")
    {
        return client.PostAsJsonAsync("/api/spaces", new SpaceRequest(name, icon, color), CancellationToken);
    }

    public static async Task<SpaceEntry> CreateSpaceEntryAsync(this HttpClient client, string name)
    {
        return await ReadSpaceAsync(await client.CreateSpaceAsync(name));
    }

    public static async Task<IReadOnlyList<SpaceEntry>> ListSpacesAsync(this HttpClient client)
    {
        return await client.GetFromJsonAsync<IReadOnlyList<SpaceEntry>>("/api/spaces", HttpClientExtensions.JsonOptions, CancellationToken)
            ?? throw new InvalidOperationException("The spaces are missing.");
    }

    public static Task<HttpResponseMessage> AddMemberAsync(this HttpClient client, string spaceId, string userId)
    {
        return client.PutAsync($"/api/spaces/{spaceId}/members/{userId}", null, CancellationToken);
    }

    public static Task<HttpResponseMessage> RemoveMemberAsync(this HttpClient client, string spaceId, string userId)
    {
        return client.DeleteAsync($"/api/spaces/{spaceId}/members/{userId}", CancellationToken);
    }

    public static async Task<SpaceEntry> ReadSpaceAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SpaceEntry>(HttpClientExtensions.JsonOptions, CancellationToken)
            ?? throw new InvalidOperationException("The space is missing.");
    }
}
