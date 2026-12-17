using System.Net;
using System.Net.Http.Json;
using Guardou.Api.Hosting;
using Guardou.Application.Audit;
using Guardou.Application.Files;
using Guardou.Application.Shares;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Guardou.IntegrationTests;

public sealed class PendingCopyGuardsTests : SignedInTests
{
    private const string UnknownToken = "AAAAAAAAAAAAAAAAAAAAAA";
    private const int MaximumEntries = 3;
    private const long MaximumBytes = 1_000_000;

    private readonly CapturingLoggerProvider _logs = new();

    [Fact]
    public async Task AnswersCopyPendingOnlyThroughAValidLink()
    {
        ItemEntry image = await ItemsApi.ReadEntryAsync(await Client.UploadBytesAsync((await Client.CreateSpaceEntryAsync("Team")).Root.Id, "wide.png", PreviewsApi.Png(80, 40)));
        ItemEntry docs = await Client.CreateFolderEntryAsync(ItemsApi.Root, "docs");
        ItemEntry copy = await ItemsApi.ReadEntryAsync(await Client.TransferAsync("copy", image.Id, docs.Id));
        string token = TokenOf(await ShareAsync(docs.Id));
        DateTimeOffset now = Factory.Time.GetUtcNow();
        await SetExpiryAsync(docs.Id, new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second, TimeSpan.Zero).AddDays(1));
        using HttpClient anonymous = Factory.CreateClient();
        string[] guarded = [$"items/{copy.Id}/download", $"items/{copy.Id}/view", $"items/{docs.Id}/download"];

        _logs.Clear();
        List<HttpResponseMessage> pending = [];
        foreach (string route in guarded)
        {
            pending.Add(await anonymous.GetAsync($"/api/shares/{token}/{route}", CancellationToken));
        }

        bool auditedPending = _logs.Logs.Any(log => log.Category == AuditLog.Category && log.EventId.Id == 9040);
        HttpResponseMessage preview = await anonymous.GetAsync($"/api/shares/{token}/items/{copy.Id}/preview?size=thumbnail", CancellationToken);
        List<HttpStatusCode> unknown = [];
        foreach (string route in guarded)
        {
            unknown.Add((await anonymous.GetAsync($"/api/shares/{UnknownToken}/{route}", CancellationToken)).StatusCode);
        }

        Factory.Time.Advance(TimeSpan.FromDays(2));
        List<HttpStatusCode> expired = [];
        foreach (string route in guarded)
        {
            expired.Add((await anonymous.GetAsync($"/api/shares/{token}/{route}", CancellationToken)).StatusCode);
        }

        foreach (HttpResponseMessage response in pending)
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal([CopyPendingException.Code], await UsersApi.ReadErrorCodesAsync(response));
        }

        Assert.False(auditedPending);
        Assert.Equal(HttpStatusCode.Accepted, preview.StatusCode);
        Assert.All(unknown, status => Assert.Equal(HttpStatusCode.NotFound, status));
        Assert.All(expired, status => Assert.Equal(HttpStatusCode.NotFound, status));
    }

    [Fact]
    public async Task RefusesAnArchiveOverTheCapsBeforeAPendingCopy()
    {
        ItemEntry file = await Client.UploadEntryAsync((await Client.CreateSpaceEntryAsync("Team")).Root.Id, "a.txt", "hello");
        ItemEntry over = await Client.CreateFolderEntryAsync(ItemsApi.Root, "over");
        await Client.TransferAsync("copy", file.Id, over.Id);
        await Client.UploadEntryAsync(over.Id, "b.txt", "b");
        await Client.UploadEntryAsync(over.Id, "c.txt", "c");
        ItemEntry within = await Client.CreateFolderEntryAsync(ItemsApi.Root, "within");
        await Client.TransferAsync("copy", file.Id, within.Id);
        string token = TokenOf(await ShareAsync(over.Id));
        using HttpClient anonymous = Factory.CreateClient();

        HttpResponseMessage signedIn = await Client.GetAsync($"/api/items/{over.Id}/download", CancellationToken);
        HttpResponseMessage shared = await anonymous.GetAsync($"/api/shares/{token}/items/{over.Id}/download", CancellationToken);
        HttpResponseMessage pending = await Client.GetAsync($"/api/items/{within.Id}/download", CancellationToken);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, signedIn.StatusCode);
        Assert.Equal([ArchiveTooLargeException.Code], await UsersApi.ReadErrorCodesAsync(signedIn));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, shared.StatusCode);
        Assert.Equal([ArchiveTooLargeException.Code], await UsersApi.ReadErrorCodesAsync(shared));
        Assert.Equal(HttpStatusCode.Conflict, pending.StatusCode);
        Assert.Equal([CopyPendingException.Code], await UsersApi.ReadErrorCodesAsync(pending));
    }

    private protected override TestServerFactory CreateFactory()
    {
        return new TestServerFactory
        {
            Settings = new Dictionary<string, string> { ["Logging:LogLevel:Guardou.Audit"] = "Debug" },
            TestServices = services =>
            {
                services.Remove(services.Single(descriptor =>
                    descriptor.ServiceType == typeof(IHostedService) && descriptor.ImplementationType == typeof(TaskWorkerPool)));
                services.Replace(ServiceDescriptor.Singleton(new ArchiveLimits(MaximumEntries, MaximumBytes)));
                services.AddLogging(logging => logging.AddProvider(_logs));
            },
        };
    }

    private static string TokenOf(ShareLink link)
    {
        return link.Url[(link.Url.LastIndexOf('/') + 1)..];
    }

    private async Task<ShareLink> ShareAsync(string id)
    {
        HttpResponseMessage response = await Client.PutAsync($"/api/items/{id}/share", null, CancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ShareLink>(HttpClientExtensions.JsonOptions, CancellationToken)
            ?? throw new InvalidOperationException("The share link is missing.");
    }

    private async Task SetExpiryAsync(string id, DateTimeOffset expires)
    {
        HttpResponseMessage response = await Client.PutAsJsonAsync(
            $"/api/items/{id}/share/expiry",
            new ShareExpiry(expires),
            HttpClientExtensions.JsonOptions,
            CancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
