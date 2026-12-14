using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Broiler.Launcher.Installation;
using Xunit;

namespace Broiler.Launcher.Tests;

public sealed class ProductPreviewTests : IDisposable
{
    private readonly string _cache = Path.Combine(Path.GetTempPath(), "broiler-preview-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task PreviewSelectsTheLatestPublishedDesktopReleaseForEachRidAcrossPages()
    {
        var requests = new ConcurrentQueue<Uri>();
        using var client = new HttpClient(new ReleaseHandler(uri =>
        {
            requests.Enqueue(uri);
            if (!uri.AbsolutePath.Contains("Broiler.Writer")) return Releases([]);
            if (uri.Query.Contains("page=2"))
                return Releases([
                    Entry("writer-v1.2.0-preview.10", [
                        "Broiler.Writer-1.2.0-preview.10-win-x64-framework-dependent.zip",
                        "Broiler.Writer-1.2.0-preview.10-win-x64-self-contained.zip"]),
                    Entry("writer-v1.2.0-preview.8", ["Broiler.Writer-1.2.0-preview.8-linux-x64.tar.gz"])
                ]);
            var response = Releases([
                Entry("writer-v1.2.0-preview.9", [
                    "Broiler.Writer-1.2.0-preview.9-win-x64.zip",
                    "Broiler.Writer-1.2.0-preview.9-linux-x64.zip"]),
                Entry("writer-v2.0.0-preview.1", ["Broiler.Writer-2.0.0-preview.1-linux-x64.zip"], draft: true),
                Entry("writer-v3.0.0-preview.1", ["Broiler.Writer-3.0.0-preview.1-browser-wasm.zip"]),
                Entry("writer-web-v4.0.0-preview.1", ["Broiler.Writer-4.0.0-preview.1-win-x64.zip"]),
                Entry("writer-v5.0.0", ["Broiler.Writer-5.0.0-win-x64.zip"], prerelease: false),
                Entry("writer-v6.0.0-preview.1", ["Broiler.Writer-6.0.0-preview.1-win-x64.zip"], state: "new")
            ]);
            response.Headers.Add("Link", "<https://api.github.com/repositories/123/releases?per_page=100&page=2>; rel=\"next\"");
            return response;
        }));
        var catalog = CreateCatalog(client);

        var stable = await catalog.CheckAsync("stable");
        Assert.Empty(stable.ProductPreviews);
        Assert.EndsWith("/Broiler/releases", Assert.Single(requests).AbsolutePath);

        var preview = await catalog.CheckAsync("preview");
        Assert.Empty(preview.Releases);
        Assert.Equal(2, preview.ProductPreviews.Count);
        var windows = Assert.Single(preview.ProductPreviews, p => p.Rid == "win-x64");
        var linux = Assert.Single(preview.ProductPreviews, p => p.Rid == "linux-x64");
        Assert.Equal("1.2.0-preview.10", windows.Version);
        Assert.Equal("Broiler.Writer-1.2.0-preview.10-win-x64-self-contained.zip", windows.Asset);
        Assert.Equal("https://github.com/Broiler-Platform/Broiler.Writer/releases/tag/writer-v1.2.0-preview.10", windows.ReleasePage.AbsoluteUri);
        Assert.Equal("1.2.0-preview.9", linux.Version);
        Assert.Contains(requests, uri => uri.AbsolutePath.EndsWith("/Broiler.Cells/releases"));

        int requestsAfterRefresh = requests.Count;
        var restarted = await CreateCatalog(client).CheckAsync("preview");
        Assert.Equal(preview.ProductPreviews.ToArray(), restarted.ProductPreviews.ToArray());
        Assert.Equal(requestsAfterRefresh, requests.Count);
    }

    [Fact]
    public async Task ProductFailureKeepsTheLastResultAndAllowsOtherProductsToRefresh()
    {
        bool failWriter = false;
        int plateVersion = 1;
        using var client = new HttpClient(new ReleaseHandler(uri =>
        {
            if (uri.AbsolutePath.Contains("Broiler.Writer"))
            {
                if (!failWriter)
                    return Releases([Entry("writer-v1.0.0-preview.1", ["Broiler.Writer-1.0.0-preview.1-linux-x64.zip"])]);
                return new(HttpStatusCode.ServiceUnavailable);
            }
            if (uri.AbsolutePath.Contains("Broiler.Plate"))
                return Releases([Entry($"plate-v1.0.0-preview.{plateVersion}", [$"Broiler.Plate-1.0.0-preview.{plateVersion}-win-x64.zip"])]);
            return Releases([]);
        }));
        var catalog = CreateCatalog(client);
        await catalog.CheckAsync("preview", force: true);

        failWriter = true;
        plateVersion = 2;
        var refreshed = await catalog.CheckAsync("preview", force: true);
        Assert.Equal("1.0.0-preview.1", Assert.Single(refreshed.ProductPreviews, p => p.ProductId == "writer").Version);
        Assert.Equal("1.0.0-preview.2", Assert.Single(refreshed.ProductPreviews, p => p.ProductId == "plate").Version);
        Assert.Contains("Could not refresh 1 product", refreshed.Message);
    }

    private OfficeReleaseCatalog CreateCatalog(HttpClient client) => new(client, _cache, OfficeReleaseVerifier.CreateDefault());
    private static HttpResponseMessage Releases(object[] releases) => new(HttpStatusCode.OK)
        { Content = new StringContent(JsonSerializer.Serialize(releases)) };
    private static object Entry(string tag, string[] assets, bool draft = false, bool prerelease = true, string state = "uploaded") => new
        { tag_name = tag, draft, prerelease, assets = assets.Select(name => new { name, state, size = 123 }) };

    public void Dispose()
    {
        if (Directory.Exists(_cache)) Directory.Delete(_cache, recursive: true);
    }

    private sealed class ReleaseHandler(Func<Uri, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request.RequestUri!));
    }
}
