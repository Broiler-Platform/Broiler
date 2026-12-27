using Broiler.HtmlBridge;
using Broiler.HtmlBridge.Dom;
using Broiler.HtmlBridge.Logging;
using Broiler.Net.Http;
using Broiler.JavaScript.Engine;

namespace Broiler.Cli.Tests;

/// <summary>
/// <c>fetch</c> parses its input against the document's base URL (Fetch §5.4), so a page may name a
/// target the way pages actually do — <c>/gen_204</c>, <c>./ping</c>, <c>//host/path</c>.
/// <para>
/// The binding used to hand the string to <c>HttpClient</c> untouched. A relative request URI with no
/// <c>BaseAddress</c> is not a request at all: <c>HttpClient.PrepareRequestMessage</c> throws
/// <c>InvalidOperationException("An invalid request URI was provided…")</c> before anything reaches
/// the wire. google.com hits this on every page view — it beacons timing to
/// <c>/gen_204?atyp=i&amp;…</c> through <c>navigator.sendBeacon</c>, which delegates to this
/// <c>fetch</c> — and so does any <c>XMLHttpRequest</c> opened on a path, because the XHR polyfill
/// calls <c>fetch(this._url)</c>.
/// </para>
/// <para>
/// What is asserted is the URL that was asked for, not a response body: a handler stands in for the
/// network and records it. A request that fails rejects the promise and so has no
/// <c>response.url</c> to read, which is why the answer here is a success. The remaining tests use
/// the reserved <c>.invalid</c> TLD (RFC 2606), which cannot resolve anywhere.
/// </para>
/// </summary>
public sealed class FetchRelativeUrlTests
{
    private const string PageUrl = "https://page.invalid/search?q=x";

    private static (JSContext Context, DomBridge Bridge) Attach(string url = PageUrl)
    {
        var context = new JSContext();
        var bridge = new DomBridge(HeadlessLayoutViewRegistration.SessionOptions);
        bridge.Attach(context, "<!doctype html><html><body></body></html>", url);
        return (context, bridge);
    }

    /// <summary>Collects the errors the bridge logs while <paramref name="action"/> runs.</summary>
    private static List<string> ErrorsDuring(Action action)
    {
        var errors = new List<string>();
        void Handler(RenderLogEntry entry)
        {
            if (entry.Level == LogLevel.Error)
                lock (errors) errors.Add($"{entry.Context}: {entry.Message}");
        }

        RenderLogger.EntryLogged += Handler;
        try
        {
            action();
        }
        finally
        {
            RenderLogger.EntryLogged -= Handler;
        }

        lock (errors) return [.. errors];
    }

    private static void AssertNoInvalidUriError(List<string> errors) =>
        Assert.DoesNotContain(errors, e => e.Contains("invalid request URI", StringComparison.OrdinalIgnoreCase));

    [Theory]
    [InlineData("/gen_204?atyp=i", "https://page.invalid/gen_204?atyp=i")]
    [InlineData("gen_204", "https://page.invalid/gen_204")]
    [InlineData("./ping", "https://page.invalid/ping")]
    [InlineData("//cdn.invalid/og/ping", "https://cdn.invalid/og/ping")]
    [InlineData("https://absolute.invalid/kept", "https://absolute.invalid/kept")]
    public void FetchResolvesItsInputAgainstThePageUrl(string requested, string expected)
    {
        var requestedUrls = new List<string>();
        using var network = new BrowserNetworkSession(new() { Handler = new AnswerEverything(requestedUrls) });
        using var context = new JSContext();
        using var bridge = new DomBridge(new DomBridgeSessionOptions { Network = network, Cookies = network });
        bridge.Attach(context, "<!doctype html><html><body></body></html>", PageUrl);

        var errors = ErrorsDuring(() =>
        {
            // no-cors, because two of the targets are on another origin and nothing here is about CORS.
            context.Eval($"fetch('{requested}', {{ mode: 'no-cors' }});");
            FetchContentTypeTests.WaitForRequests(bridge);
        });

        AssertNoInvalidUriError(errors);
        Assert.Equal(expected, Assert.Single(requestedUrls));
    }

    /// <summary>
    /// The reported failure end to end: google.com's own beacon call. <c>sendBeacon</c> reports
    /// <see langword="true"/> when it queued the request, and the URI error must not appear.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void SendBeacon_ToARootRelativeTarget_DoesNotRaiseTheInvalidUriError()
    {
        var (context, bridge) = Attach();
        using var _ = context;
        using var __ = bridge;

        var errors = ErrorsDuring(() => context.Eval(
            "globalThis.__queued = navigator.sendBeacon('/gen_204?atyp=i&ei=abc', 'payload');"));

        AssertNoInvalidUriError(errors);
        Assert.Equal("true", context.Eval("String(globalThis.__queued)").ToString());
    }

    /// <summary>
    /// An <c>XMLHttpRequest</c> opened on a path reaches the same resolution — the polyfill's
    /// <c>send</c> calls <c>fetch(this._url)</c>, so this was the second way into the same throw.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void Xhr_OpenedOnAPath_DoesNotRaiseTheInvalidUriError()
    {
        var (context, bridge) = Attach();
        using var _ = context;
        using var __ = bridge;

        var errors = ErrorsDuring(() => context.Eval(
            "var x = new XMLHttpRequest(); x.open('GET', '/client_204?atyp=i'); x.send();"));

        AssertNoInvalidUriError(errors);
    }

    /// <summary>
    /// A target that resolves against nothing is a failed request, not a failed script: the promise
    /// rejects with a <c>TypeError</c>, as it does for any other network failure. Throwing would
    /// abort the whole calling script over one beacon.
    /// </summary>
    [Fact(Timeout = 600000)]
    public void AnUnresolvableTarget_RejectsThePromise_RatherThanThrowing()
    {
        const string script = """
            var out = document.getElementById('result');
            fetch('/gen_204').catch(function(e) { out.textContent += e.name; });
            out.textContent = 'went on|';
            """;

        var result = new ScriptEngine().Execute(
            [script], "<!doctype html><html><body><div id=\"result\"></div></body></html>", string.Empty);

        Assert.Contains(">went on|TypeError<", result);
    }

    /// <summary>Stands in for the network: records each URL and answers 200.</summary>
    private sealed class AnswerEverything(List<string> urls) : HttpMessageHandler
    {
        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (urls) urls.Add(request.RequestUri!.AbsoluteUri);
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new StringContent("ok"),
            };
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Send(request, cancellationToken));
    }
}
