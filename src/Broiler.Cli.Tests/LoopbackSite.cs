using System.Net;
using System.Text;
using Broiler.HtmlBridge;

namespace Broiler.Cli.Tests;

/// <summary>
/// A small http site on the loopback interface, for tests whose page needs a real origin.
/// <para>
/// A <c>file:</c> document has an opaque origin, so a page read from disk may not look into a frame
/// read from the same folder, in Broiler as in Chrome. A test about what is <em>in</em> the frame
/// therefore serves both from here. The same goes for <c>XMLHttpRequest</c> and <c>sendBeacon</c>:
/// neither goes through <c>window.fetch</c>, so replacing that function feeds them nothing.
/// </para>
/// </summary>
internal sealed class LoopbackSite : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly string? _directory;
    private readonly Lock _sync = new();
    private readonly Dictionary<string, Resource> _resources = new(StringComparer.Ordinal);
    private readonly List<ReceivedRequest> _requests = [];

    /// <param name="directory">A folder to serve, or null for a site made of <see cref="Add"/> alone.</param>
    public LoopbackSite(string? directory = null)
    {
        _directory = directory;

        // HttpListener cannot report a port the system chose, so one is picked by binding a socket.
        using (var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            Root = $"http://127.0.0.1:{((IPEndPoint)probe.LocalEndpoint).Port}/";
        }

        _listener.Prefixes.Add(Root);
        _listener.Start();
        _ = Task.Run(Serve);
    }

    public string Root { get; }

    /// <summary>The URL the page under test is given.</summary>
    public string PageUrl => Root + "index.html";

    /// <summary>What reached the site, in order.</summary>
    public IReadOnlyList<ReceivedRequest> Requests
    {
        get { lock (_sync) return [.. _requests]; }
    }

    /// <summary>Serves <paramref name="body"/> at <paramref name="path"/> (<c>/data</c>).</summary>
    /// <param name="cutShort">Announces a longer body than it sends, then drops the connection.</param>
    public LoopbackSite Add(string path, string body, string contentType, bool cutShort = false)
    {
        lock (_sync) _resources[path] = new Resource(Encoding.UTF8.GetBytes(body), contentType, cutShort);
        return this;
    }

    /// <summary>
    /// Runs a page's inline scripts at <see cref="PageUrl"/> until its requests are answered, and
    /// returns the resulting document.
    /// </summary>
    public string Run(string html)
    {
        var scripts = System.Text.RegularExpressions.Regex
            .Matches(html, "<script>(.*?)</script>", System.Text.RegularExpressions.RegexOptions.Singleline)
            .Select(static match => match.Groups[1].Value)
            .ToList();
        return new ScriptEngine().Execute(scripts, html, PageUrl) ?? string.Empty;
    }

    private async Task Serve()
    {
        while (_listener.IsListening)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException)
            {
                return; // Disposed.
            }

            try
            {
                Answer(context);
            }
            catch (Exception exception) when (exception is HttpListenerException or IOException or ObjectDisposedException)
            {
                // The page went away, or the site did.
            }
        }
    }

    private void Answer(HttpListenerContext context)
    {
        var path = context.Request.Url?.AbsolutePath ?? "/";
        using (var body = new MemoryStream())
        {
            context.Request.InputStream.CopyTo(body);
            var headers = context.Request.Headers.AllKeys.OfType<string>().ToDictionary(
                static name => name,
                name => context.Request.Headers[name] ?? string.Empty,
                StringComparer.OrdinalIgnoreCase);
            lock (_sync)
            {
                _requests.Add(new ReceivedRequest(context.Request.HttpMethod, path, context.Request.ContentType,
                    Encoding.UTF8.GetString(body.ToArray()), headers));
            }
        }

        if (Find(path) is not { } resource)
        {
            context.Response.StatusCode = 404;
            context.Response.Close();
            return;
        }

        context.Response.ContentType = resource.ContentType;
        context.Response.ContentLength64 = resource.Body.Length + (resource.CutShort ? 100 : 0);
        context.Response.OutputStream.Write(resource.Body);
        if (resource.CutShort)
        {
            context.Response.OutputStream.Flush();
            context.Response.Abort();
        }
        else
        {
            context.Response.Close();
        }
    }

    private Resource? Find(string path)
    {
        lock (_sync)
        {
            if (_resources.TryGetValue(path, out var added))
                return added;
        }

        if (_directory is null)
            return null;

        var file = Path.Combine(_directory, Uri.UnescapeDataString(path).TrimStart('/'));
        return File.Exists(file)
            ? new Resource(File.ReadAllBytes(file), Path.GetExtension(file) switch
            {
                ".html" => "text/html",
                ".css" => "text/css",
                ".js" => "text/javascript",
                ".png" => "image/png",
                _ => "text/plain",
            }, CutShort: false)
            : null;
    }

    public void Dispose() => _listener.Close();

    private sealed record Resource(byte[] Body, string ContentType, bool CutShort);
}
