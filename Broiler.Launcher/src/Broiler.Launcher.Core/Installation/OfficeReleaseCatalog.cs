using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using Broiler.Launcher.Models;

namespace Broiler.Launcher.Installation;

public sealed record OfficeReleaseCandidate(OfficeRelease Release, string PackageDirectory, bool Compatible, bool Local)
{
    public Uri ReleasePage => new("https://github.com/Broiler-Platform/Broiler/releases/tag/" + Uri.EscapeDataString(Release.Tag));
}
public sealed record ReleaseCheck(IReadOnlyList<OfficeReleaseCandidate> Releases, string Message)
{
    public IReadOnlyList<ProductPreview> ProductPreviews { get; init; } = [];
}
public sealed record UpdateCheckStatus(DateTimeOffset? LastAttempt = null, DateTimeOffset? LastSuccess = null, string? LastError = null);
public interface IReleaseCatalogClient
{
    UpdateCheckStatus Status => new();
    Task<ReleaseCheck> CheckAsync(string channel, bool force = false, CancellationToken token = default);
    Task<ReleaseCheck> CheckAsync(UpdateSettings preferences, bool force = false, CancellationToken token = default) => CheckAsync(preferences.Channel, force, token);
    OfficeReleaseCandidate ReadLocal(string directory);
}

/// <summary>Public Suite releases and desktop product previews. Suite manifests are reverified before they confer eligibility.</summary>
public sealed partial class OfficeReleaseCatalog(HttpClient client, string cacheDirectory, OfficeReleaseVerifier verifier,
    Func<DateTimeOffset>? clock = null) : IReleaseCatalogClient
{
    private const string Endpoint = "https://api.github.com/repos/Broiler-Platform/Broiler/releases";
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTimeOffset Now => clock?.Invoke() ?? DateTimeOffset.UtcNow;
    internal sealed record CachePage(string? Etag, string Body, string? Next);
    internal sealed record CheckState(DateTimeOffset LastSuccess, DateTimeOffset RetryAfter, string? Channel = null, DateTimeOffset? LastAttempt = null, string? LastError = null);
    public UpdateCheckStatus Status
    {
        get { var state = ReadJson<CheckState>("state.json"); return new(state?.LastAttempt, state?.LastSuccess > DateTimeOffset.MinValue ? state.LastSuccess : null, state?.LastError); }
    }

    public OfficeReleaseCandidate ReadLocal(string directory)
    {
        directory = Path.GetFullPath(directory);
        string suiteManifest = Path.Combine(directory, OfficeCatalog.SuiteManifestFileName);
        bool useSuiteManifest = File.Exists(suiteManifest);
        var manifest = OfficeInstallPaths.ReadBounded(useSuiteManifest ? suiteManifest : Path.Combine(directory, OfficeCatalog.LegacyManifestFileName), 1024 * 1024);
        string signaturePath = Path.Combine(directory, useSuiteManifest ? OfficeCatalog.SuiteSignatureFileName : OfficeCatalog.LegacySignatureFileName);
        var signature = File.Exists(signaturePath) ? OfficeInstallPaths.ReadBounded(signaturePath, 16 * 1024) : [];
        var release = verifier.Verify(manifest, signature, allowNewerLauncher: true);
        return new(release, directory, verifier.IsCompatible(release), true);
    }

    public Task<ReleaseCheck> CheckAsync(string channel, bool force = false, CancellationToken token = default) => CheckAsync(channel, 24, force, token);
    public Task<ReleaseCheck> CheckAsync(UpdateSettings preferences, bool force = false, CancellationToken token = default) => CheckAsync(preferences.Channel, Math.Clamp(preferences.CheckIntervalHours, 1, 168), force, token);

    private async Task<ReleaseCheck> CheckAsync(string channel, int intervalHours, bool force, CancellationToken token)
    {
        var suite = CheckSuiteAsync(channel, intervalHours, force, token);
        if (channel != "preview") return await suite.ConfigureAwait(false);

        var products = CheckPreviewsAsync(intervalHours, force, token);
        await Task.WhenAll(suite, products).ConfigureAwait(false);
        var result = await suite.ConfigureAwait(false);
        var previews = await products.ConfigureAwait(false);
        return result with { ProductPreviews = previews.Releases, Message = $"{result.Message} {previews.Message}" };
    }

    private async Task<ReleaseCheck> CheckSuiteAsync(string channel, int intervalHours, bool force, CancellationToken token)
    {
        if (channel is not ("stable" or "preview")) return new([], "Unknown release channel.");
        await _gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            OfficeInstallPaths.RejectLinks(cacheDirectory);
            Directory.CreateDirectory(cacheDirectory);
            var state = ReadJson<CheckState>("state.json") ?? new(DateTimeOffset.MinValue, DateTimeOffset.MinValue);
            bool cached = Now < state.RetryAfter || (!force && state.Channel == channel && Now - state.LastSuccess < TimeSpan.FromHours(intervalHours));
            if (!cached) { state = state with { LastAttempt = Now }; Save("state.json", state); }
            var releases = new List<OfficeReleaseCandidate>();
            int rejected = 0;
            string? url = Endpoint + "?per_page=100";
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromSeconds(45));
            for (int page = 1; url is not null; page++)
            {
                if (page > 20) throw new InvalidDataException("Release catalog exceeds the pagination limit.");
                ValidatePageUrl(url, Endpoint);
                string filename = $"page-{page}.json";
                var old = ReadJson<CachePage>(filename);
                CachePage data;
                if (cached)
                {
                    if (old is null) return new([], "Update checks are deferred; use Check for updates later.");
                    data = old;
                }
                else
                {
                    using var request = CreateReleaseRequest(url);
                    if (old?.Etag is { } etag) request.Headers.TryAddWithoutValidation("If-None-Match", etag);
                    using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false);
                    if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                    {
                        var retry = RetryAt(response, Now);
                        Save("state.json", state with { RetryAfter = retry, LastError = $"GitHub rate limited until {retry.LocalDateTime:g}." });
                        return new(CachedReleases(channel), $"GitHub release checks are rate limited until {retry.LocalDateTime:g}.");
                    }
                    if (response.StatusCode == HttpStatusCode.NotModified && old is not null) data = old;
                    else
                    {
                        response.EnsureSuccessStatusCode();
                        string body = System.Text.Encoding.UTF8.GetString(await ReadBody(response, 4 * 1024 * 1024, deadline.Token));
                        string? next = NextPage(response);
                        if (next is not null) ValidatePageUrl(next, Endpoint);
                        data = new(response.Headers.ETag?.ToString(), body, next);
                        Save(filename, data);
                    }
                }
                using var document = JsonDocument.Parse(data.Body);
                if (document.RootElement.ValueKind != JsonValueKind.Array) throw new InvalidDataException("Invalid release catalog.");
                foreach (var entry in document.RootElement.EnumerateArray())
                {
                    string tag = entry.GetProperty("tag_name").GetString() ?? "";
                    if (entry.GetProperty("draft").GetBoolean() || !OfficeCatalog.TryParseReleaseTag(tag, out string rawVersion)) continue;
                    OfficeVersion version;
                    try { version = OfficeVersion.Parse(rawVersion); } catch { continue; }
                    bool preview = entry.GetProperty("prerelease").GetBoolean() || rawVersion.Split('+')[0].Contains('-');
                    if (channel == "stable" && preview) continue;
                    // Ignore source-only/NuGet releases without the Suite/Office contract.
                    var names = entry.GetProperty("assets").EnumerateArray().Select(x => x.GetProperty("name").GetString()).ToHashSet();
                    bool hasSuiteManifest = names.Contains(OfficeCatalog.SuiteManifestFileName);
                    bool hasLegacyManifest = names.Contains(OfficeCatalog.LegacyManifestFileName);
                    if (!hasSuiteManifest && !hasLegacyManifest) continue;
                    string manifestAsset = hasSuiteManifest ? OfficeCatalog.SuiteManifestFileName : OfficeCatalog.LegacyManifestFileName;
                    string sigAsset = hasSuiteManifest ? OfficeCatalog.SuiteSignatureFileName : OfficeCatalog.LegacySignatureFileName;
                    try
                    {
                        string directory = Path.Combine(cacheDirectory, tag);
                        if (!cached)
                        {
                            string prefix = "https://github.com/Broiler-Platform/Broiler/releases/download/" + Uri.EscapeDataString(tag) + "/";
                            byte[] manifest = await GetBytes(prefix + manifestAsset, 1024 * 1024, deadline.Token);
                            byte[] signature = names.Contains(sigAsset)
                                ? await GetBytes(prefix + sigAsset, 16 * 1024, deadline.Token) : [];
                            var verified = verifier.Verify(manifest, signature, allowNewerLauncher: true);
                            if (verified.Tag != tag) throw new InvalidDataException("Release tag does not match its manifest.");
                            OfficeInstallPaths.RejectLinks(directory);
                            Directory.CreateDirectory(directory);
                            AtomicBytes(Path.Combine(directory, manifestAsset), manifest);
                            AtomicBytes(Path.Combine(directory, sigAsset), signature);
                        }
                        var candidate = ReadLocal(directory) with { Local = false };
                        if (candidate.Release.Tag != tag || (channel == "stable" && candidate.Release.Channel != "stable")) continue;
                        releases.Add(candidate);
                    }
                    catch (Exception ex) when (ex is InvalidDataException or JsonException or FormatException or ArgumentException or System.Security.Cryptography.CryptographicException)
                    {
                        rejected++; // An untrusted/malformed release cannot suppress valid releases on later pages.
                    }
                }
                url = data.Next;
            }
            if (!cached) Save("state.json", new CheckState(Now, DateTimeOffset.MinValue, channel, Now,
                rejected == 0 ? null : $"{rejected} release(s) rejected by verification."));
            return new(releases.OrderByDescending(x => OfficeVersion.Parse(x.Release.EffectiveVersion)).ToArray(),
                (cached ? "Using cached release information." : "Suite release check completed.") +
                (rejected == 0 ? "" : $" {rejected} release(s) rejected by verification or compatibility checks."));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            try { var previous = ReadJson<CheckState>("state.json") ?? new(DateTimeOffset.MinValue, DateTimeOffset.MinValue); Save("state.json", previous with { RetryAfter = Now + TimeSpan.FromMinutes(15), LastError = ex.Message }); } catch { }
            return new(CachedReleases(channel), "Update check unavailable: " + ex.Message + " Launching installed products is still available.");
        }
        finally { _gate.Release(); }
    }

    private static HttpRequestMessage CreateReleaseRequest(string url)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("Broiler-Platform-Suite-Launcher/1.0");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.Add("X-GitHub-Api-Version", "2026-03-10");
        return request;
    }

    private static DateTimeOffset RetryAt(HttpResponseMessage response, DateTimeOffset now)
    {
        var retry = response.Headers.RetryAfter?.Date ?? now + (response.Headers.RetryAfter?.Delta ?? TimeSpan.FromMinutes(15));
        if (response.Headers.TryGetValues("X-RateLimit-Reset", out var reset) && long.TryParse(reset.FirstOrDefault(), out long seconds)
            && seconds >= 0 && seconds <= DateTimeOffset.MaxValue.ToUnixTimeSeconds())
        {
            var resetTime = DateTimeOffset.FromUnixTimeSeconds(seconds);
            if (resetTime > retry) retry = resetTime;
        }
        return retry;
    }

    private static string? NextPage(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Link", out var links)) return null;
        foreach (string link in links.SelectMany(x => x.Split(',')))
        {
            var match = Regex.Match(link, "<([^>]+)>;\\s*rel=\"next\"");
            if (match.Success) return match.Groups[1].Value;
        }
        return null;
    }

    private static void ValidatePageUrl(string url, string endpoint)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.Host != "api.github.com" ||
            !uri.IsDefaultPort || uri.AbsolutePath != new Uri(endpoint).AbsolutePath || uri.UserInfo.Length != 0)
            throw new InvalidDataException("Unexpected release pagination URL.");
    }
    private IReadOnlyList<OfficeReleaseCandidate> CachedReleases(string channel)
    {
        var result = new List<OfficeReleaseCandidate>();
        for (int page = 1; page <= 20; page++)
        {
            var data = ReadJson<CachePage>($"page-{page}.json");
            if (data is null) break;
            try
            {
                using var document = JsonDocument.Parse(data.Body);
                foreach (var entry in document.RootElement.EnumerateArray())
                {
                    try
                    {
                        string tag = entry.GetProperty("tag_name").GetString() ?? "";
                        if (entry.GetProperty("draft").GetBoolean() || !OfficeCatalog.TryParseReleaseTag(tag, out string rawVersion)) continue;
                        _ = OfficeVersion.Parse(rawVersion);
                        var candidate = ReadLocal(Path.Combine(cacheDirectory, tag)) with { Local = false };
                        if (candidate.Release.Tag != tag || (channel == "stable" && (entry.GetProperty("prerelease").GetBoolean() || candidate.Release.Channel != "stable"))) continue;
                        result.Add(candidate);
                    }
                    catch { } // A corrupt cache entry is never trusted.
                }
            }
            catch { }
            if (data.Next is null) break;
        }
        return result.OrderByDescending(x => OfficeVersion.Parse(x.Release.EffectiveVersion)).ToArray();
    }
    private async Task<byte[]> GetBytes(string url, int limit, CancellationToken token)
    {
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await ReadBody(response, limit, token).ConfigureAwait(false);
    }
    private static async Task<byte[]> ReadBody(HttpResponseMessage response, int limit, CancellationToken token)
    {
        if (response.Content.Headers.ContentLength > limit) throw new InvalidDataException("Release response exceeds limits.");
        await using var input = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var output = new MemoryStream();
        byte[] buffer = new byte[8192];
        int count;
        while ((count = await input.ReadAsync(buffer, token).ConfigureAwait(false)) != 0)
        {
            if (output.Length + count > limit) throw new InvalidDataException("Release response exceeds limits.");
            output.Write(buffer, 0, count);
        }
        return output.ToArray();
    }
    private T? ReadJson<T>(string name)
    {
        try { return OfficeJson.Deserialize<T>(OfficeInstallPaths.ReadBounded(Path.Combine(cacheDirectory, name), 6 * 1024 * 1024)); }
        catch { return default; }
    }
    private void Save<T>(string name, T value) => AtomicBytes(Path.Combine(cacheDirectory, name), OfficeJson.SerializeToUtf8Bytes(value));
    private static void AtomicBytes(string path, byte[] bytes)
    {
        OfficeInstallPaths.RejectLinks(path);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { File.WriteAllBytes(temporary, bytes); File.Move(temporary, path, true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
