using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace Broiler.Launcher.Installation;

/// <summary>A public GitHub release for manual download.</summary>
public sealed record ProductPreview(string ProductId, string Version, string Rid, string Asset)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public Uri ReleasePage
    {
        get
        {
            var (repository, tag) = OfficeCatalog.ProductSource(ProductId, Version);
            return new("https://github.com/" + repository + "/releases/tag/" + Uri.EscapeDataString(tag));
        }
    }

    [System.Text.Json.Serialization.JsonIgnore]
    public string Platform => Rid == "win-x64" ? "Windows x64" : "Linux x64";
}

public sealed partial class OfficeReleaseCatalog
{
    private static readonly string[] DesktopRids = ["win-x64", "linux-x64"];
    private readonly SemaphoreSlim _previewGate = new(1, 1);
    internal sealed record PreviewCache(ProductPreview[] Releases, DateTimeOffset CheckedAt = default,
        DateTimeOffset RetryAfter = default, bool RefreshFailed = false);

    private async Task<(ProductPreview[] Releases, string Message)> CheckPreviewsAsync(int intervalHours, bool force, CancellationToken token)
    {
        await _previewGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            OfficeInstallPaths.RejectLinks(cacheDirectory);
            Directory.CreateDirectory(cacheDirectory);
            var results = await Task.WhenAll(OfficeCatalog.SuiteProductIds.Select(id =>
                CheckProductAsync(id, TimeSpan.FromHours(intervalHours), force, token))).ConfigureAwait(false);
            var previews = results.SelectMany(result => result.Releases).ToArray();
            int failed = results.Count(result => result.RefreshFailed);
            string message = $"GitHub previews for {previews.Count(p => p.Rid == "win-x64")} Windows and {previews.Count(p => p.Rid == "linux-x64")} Linux product(s).";
            if (failed > 0) message += $" Could not refresh {failed} product repository check(s). Prior results are shown where available.";
            return (previews, message);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return ([], "Product preview cache unavailable: " + ex.Message);
        }
        finally { _previewGate.Release(); }
    }

    private async Task<PreviewCache> CheckProductAsync(string id, TimeSpan interval, bool force, CancellationToken token)
    {
        var (repository, prefix) = OfficeCatalog.ProductSource(id, "");
        string stem = repository[(repository.IndexOf('/') + 1)..];
        string filename = $"preview-{id}.json";
        var cached = ReadJson<PreviewCache>(filename) ?? new([]);
        cached = cached with
        {
            Releases = (cached.Releases ?? []).Where(p => p is not null && p.ProductId == id &&
                DesktopRids.Contains(p.Rid) && TryVersion(p.Version) is not null &&
                AssetPreference(p.Asset, stem, p.Version, p.Rid) > 0).ToArray()
        };
        if (Now < cached.RetryAfter || (!force && !cached.RefreshFailed && Now - cached.CheckedAt < interval)) return cached;

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(45));
        try
        {
            string endpoint = "https://api.github.com/repos/" + repository + "/releases";
            var latest = new Dictionary<string, (OfficeVersion Version, int Preference, ProductPreview Preview)>();
            for (int page = 1; ; page++)
            {
                if (page > 20) throw new InvalidDataException("Product release catalog exceeds the pagination limit.");
                // GitHub can emit numeric repository URLs in Link headers. Keep each request on the configured repository.
                using var request = CreateReleaseRequest($"{endpoint}?per_page=100&page={page}");
                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
                if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                    return SaveResult(cached with { RetryAfter = RetryAt(response, Now), RefreshFailed = true });
                response.EnsureSuccessStatusCode();
                using var document = JsonDocument.Parse(await ReadBody(response, 4 * 1024 * 1024, deadline.Token).ConfigureAwait(false));
                foreach (var release in document.RootElement.EnumerateArray())
                {
                    if (release.GetProperty("draft").GetBoolean()) continue;
                    string? tag = release.GetProperty("tag_name").GetString();
                    if (tag is null || !tag.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    string versionText = tag[prefix.Length..];
                    if (!release.GetProperty("prerelease").GetBoolean() && !versionText.Split('+')[0].Contains('-')) continue;
                    var version = TryVersion(versionText);
                    if (version is null) continue;

                    foreach (var asset in release.GetProperty("assets").EnumerateArray())
                    {
                        if (asset.GetProperty("state").GetString() != "uploaded" || asset.GetProperty("size").GetInt64() <= 0) continue;
                        string? name = asset.GetProperty("name").GetString();
                        foreach (string rid in DesktopRids)
                        {
                            int preference = AssetPreference(name, stem, versionText, rid);
                            if (preference == 0) continue;
                            if (latest.TryGetValue(rid, out var current))
                            {
                                int order = version.CompareTo(current.Version);
                                if (order < 0 || (order == 0 && preference <= current.Preference)) continue;
                            }
                            latest[rid] = (version, preference, new(id, versionText, rid, name!));
                        }
                    }
                }
                if (NextPage(response) is null) break;
            }
            return SaveResult(new(DesktopRids.Where(latest.ContainsKey).Select(rid => latest[rid].Preview).ToArray(), Now));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or InvalidDataException or
            JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            return SaveResult(cached with { RetryAfter = Now.AddMinutes(15), RefreshFailed = true });
        }

        PreviewCache SaveResult(PreviewCache result)
        {
            try { Save(filename, result); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
            return result;
        }
    }

    private static OfficeVersion? TryVersion(string? text)
    {
        if (text is null) return null;
        try { return OfficeVersion.Parse(text); }
        catch (InvalidDataException) { return null; }
    }

    private static int AssetPreference(string? name, string stem, string version, string rid)
    {
        string prefix = $"{stem}-{version}-{rid}";
        if (name is null || !name.StartsWith(prefix, StringComparison.Ordinal)) return 0;
        return name[prefix.Length..] switch
        {
            "-self-contained.zip" => 5,
            "-nativeaot.zip" or "-native-aot.zip" => 4,
            ".tar.gz" when rid == "linux-x64" => 3,
            ".zip" => 2,
            "-framework-dependent.zip" => 1,
            _ => 0
        };
    }
}
