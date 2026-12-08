using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Linux.Web;

/// <summary>
/// Serves the HYP login single-page app and answers its API calls from the same origin.
/// </summary>
/// <remarks>
/// <para>
/// The login page is a web app that talks to the passport service on its own origin. WebView2 keeps that
/// origin by replacing responses for the real URL; WebKitGTK cannot, and anything that rewrites the page
/// onto a loopback address breaks the page (cookies, referer, secure context all point at the wrong host),
/// which is what made the login window unusable. This class takes the other road: the page is served from
/// loopback <em>and</em> the API is proxied from loopback, so page and API stay same-origin with each other
/// and the real cookies live here, server side, in one <see cref="CookieContainer"/>.
/// </para>
/// <para>
/// Not responsible for: rendering, the WebView, or the bridge protocol between the page and the app.
/// Update this file when the login bundle's API hosts or path prefixes change.
/// </para>
/// </remarks>
public sealed class HypLoginProxy : IAsyncDisposable
{
    /// <summary>Path prefixes the page calls, mapped to the host that answers them.</summary>
    /// <summary>1x1 fully transparent PNG, served in place of the missing launcher icons.</summary>
    private static readonly byte[] TransparentPixel =
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01, 0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4, 0x89,
        0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41, 0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00, 0x05, 0x00,
        0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82,
    ];

    private readonly bool _failApi = Environment.GetEnvironmentVariable("STARWARD_HYPLOGIN_FAILAPI") is "1";

    private static readonly (string Prefix, string Host)[] UpstreamRoutes =
    [
        ("/account/", "https://passport-api.mihoyo.com"),
        ("/hyp/", "https://hyp-api.mihoyo.com"),
        ("/common/", "https://passport-api.mihoyo.com"),
        ("/sdk/", "https://passport-api.mihoyo.com"),
        ("/images/", "https://hyp-api.mihoyo.com"),
        ("/fonts/", "https://hyp-api.mihoyo.com"),
    ];

    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".html"] = "text/html; charset=utf-8",
        [".js"] = "text/javascript; charset=utf-8",
        [".mjs"] = "text/javascript; charset=utf-8",
        [".css"] = "text/css; charset=utf-8",
        [".json"] = "application/json; charset=utf-8",
        [".svg"] = "image/svg+xml",
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".webp"] = "image/webp",
        [".gif"] = "image/gif",
        [".ico"] = "image/x-icon",
        [".woff"] = "font/woff",
        [".woff2"] = "font/woff2",
        [".ttf"] = "font/ttf",
    };

    private readonly string _bundleRoot;
    private readonly HttpListener _listener;
    private readonly CookieContainer _cookies = new();
    private readonly HttpClient _client;
    private readonly CancellationTokenSource _cts = new();
    private Task? _pump;

    private HypLoginProxy(string bundleRoot, HttpListener listener, Uri baseAddress)
    {
        _bundleRoot = bundleRoot;
        _listener = listener;
        BaseAddress = baseAddress;
        var handler = new HttpClientHandler
        {
            CookieContainer = _cookies,
            UseCookies = true,
            AutomaticDecompression = DecompressionMethods.None,
            AllowAutoRedirect = false,
        };
        _client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
        _client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
    }

    private const string BrowserUserAgent =
        "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Safari/605.1.15";

    /// <summary>Optional sink for one line per request; the probe subscribes to it for evidence.</summary>
    /// <summary>
    /// Request log, filled from the listener threads and drained by the caller on its own thread.
    /// It stays a queue so no app code runs on a listener thread; the abort described in status.md §3.6
    /// turned out to be a race and is not caused by logging, but the queue keeps that possibility out.
    /// </summary>
    public static System.Collections.Concurrent.ConcurrentQueue<string> TraceLines { get; } = new();

    /// <summary>
    /// Raised with the body of every account POST the page makes, so the caller can read the login result
    /// without subscribing to WebView2's per-response callback (which corrupts the stack on this host,
    /// see status.md §3.6). Fires on a listener thread.
    /// </summary>
    public event Action<string>? AccountResponse;

    /// <summary>Takes everything logged so far and clears the queue.</summary>
    public static IReadOnlyList<string> DrainTrace()
    {
        var lines = new List<string>();
        while (TraceLines.TryDequeue(out string? line))
        {
            lines.Add(line);
        }
        return lines;
    }

    /// <summary>Loopback address the WebView should navigate to, always trailing-slash terminated.</summary>
    public Uri BaseAddress { get; }

    /// <summary>Serve <paramref name="bundleRoot"/> and proxy the login API through it.</summary>
    public static HypLoginProxy Start(string bundleRoot, int port = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bundleRoot);
        string root = Path.GetFullPath(bundleRoot);
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException(root);
        }

        var listener = new HttpListener();
        int chosen = port;
        if (port == 0)
        {
            // HttpListener cannot bind an ephemeral port itself; probe until one is free.
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            chosen = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
        }

        string prefix = $"http://127.0.0.1:{chosen}/";
        listener.Prefixes.Add(prefix);
        listener.Start();

        var proxy = new HypLoginProxy(root, listener, new Uri(prefix));
        proxy._pump = proxy.PumpAsync(proxy._cts.Token);
        return proxy;
    }

    private async Task PumpAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (Exception) when (cancellationToken.IsCancellationRequested || !_listener.IsListening)
            {
                return;
            }
            catch (HttpListenerException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }

            _ = Task.Run(() => RespondAsync(context), CancellationToken.None);
        }
    }

    private async Task RespondAsync(HttpListenerContext context)
    {
        try
        {
            string path = context.Request.Url?.AbsolutePath ?? "/";
            TraceLines.Enqueue($"{context.Request.HttpMethod} {path}");
            if (await TryRespondFromBundleAsync(context, path).ConfigureAwait(false))
            {
                return;
            }
            await ProxyAsync(context).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[hypproxy] {context.Request.HttpMethod} {context.Request.Url} failed: {ex}");
            TryFail(context, 502, "proxy failure: " + ex.Message);
        }
    }

    private async Task<bool> TryRespondFromBundleAsync(HttpListenerContext context, string path)
    {
        if (context.Request.HttpMethod is not ("GET" or "HEAD"))
        {
            return false;
        }

        if (path.EndsWith('/'))
        {
            path += "index.html";
        }
        string candidate = Path.GetFullPath(Path.Combine(_bundleRoot, path.TrimStart('/')));
        if (!candidate.StartsWith(_bundleRoot, StringComparison.Ordinal) || !File.Exists(candidate))
        {
            return false;
        }

        byte[] body = await File.ReadAllBytesAsync(candidate).ConfigureAwait(false);
        string type = ContentTypes.GetValueOrDefault(Path.GetExtension(candidate), "application/octet-stream");
        Respond(context, 200, type, body);
        return true;
    }

    /// <summary>
    /// Maps a request path to the real URL that answers it. The page rewrites absolute API URLs to
    /// <c>/_u/&lt;host&gt;/&lt;path&gt;</c>, so the host is carried in the path and no list of API hosts is needed.
    /// </summary>
    private static Uri? UpstreamFor(string path)
    {
        if (path.StartsWith("/_u/", StringComparison.Ordinal))
        {
            string rest = path[4..];
            int slash = rest.IndexOf('/');
            if (slash <= 0)
            {
                return null;
            }
            string host = rest[..slash];
            if (!IsAllowedHost(host))
            {
                return null;
            }
            return new Uri($"https://{host}{rest[slash..]}");
        }

        foreach ((string pfx, string host) in UpstreamRoutes)
        {
            if (path.StartsWith(pfx, StringComparison.OrdinalIgnoreCase))
            {
                return new Uri(host + path);
            }
        }
        return null;
    }


    /// <summary>Only the account and launcher services the login page talks to; anything else stays unreachable.</summary>
    private static bool IsAllowedHost(string host) =>
        host.EndsWith(".mihoyo.com", StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith(".hoyoverse.com", StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith(".tapapis.cn", StringComparison.OrdinalIgnoreCase);

    private async Task ProxyAsync(HttpListenerContext context)
    {
        string path = context.Request.Url?.AbsolutePath ?? "/";
        Uri? upstream = UpstreamFor(path);
        if (upstream is null)
        {
            TryFail(context, 404, "not found");
            return;
        }

        byte[] body;
        using (var buffer = new MemoryStream())
        {
            await context.Request.InputStream.CopyToAsync(buffer).ConfigureAwait(false);
            body = buffer.ToArray();
        }

        string query = context.Request.Url?.Query ?? string.Empty;
        var request = new HttpRequestMessage(new HttpMethod(context.Request.HttpMethod),
            query.Length > 0 ? new Uri(upstream + query) : upstream)
        {
            Content = body.Length > 0 ? new ByteArrayContent(body) : null,
        };

        foreach (string header in context.Request.Headers.AllKeys)
        {
            if (header is null)
            {
                continue;
            }
            // The page's own origin is loopback; sending it upstream would only trip risk control.
            if (header.Equals("Host", StringComparison.OrdinalIgnoreCase) ||
                header.Equals("Origin", StringComparison.OrdinalIgnoreCase) ||
                header.Equals("Referer", StringComparison.OrdinalIgnoreCase) ||
                header.Equals("Cookie", StringComparison.OrdinalIgnoreCase) ||
                header.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) ||
                header.Equals("Connection", StringComparison.OrdinalIgnoreCase) ||
                header.Equals("Accept-Encoding", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string value = context.Request.Headers[header] ?? string.Empty;
            if (!request.Headers.TryAddWithoutValidation(header, value) && request.Content is not null)
            {
                request.Content.Headers.TryAddWithoutValidation(header, value);
            }
        }

        // Diagnostic switch: answering every API call with 500 keeps the page's own scripts running while
        // withholding the data they render, which separates "page plumbing" from "rendered result".
        if (_failApi)
        {
            Respond(context, 500, "application/json", """{"retcode":-1,"message":"probe"}"""u8.ToArray());
            return;
        }

        using HttpResponseMessage response = await _client
            .SendAsync(request, HttpCompletionOption.ResponseContentRead, CancellationToken.None)
            .ConfigureAwait(false);
        TraceLines.Enqueue($"  upstream {request.RequestUri} -> {(int)response.StatusCode}");
        byte[] payload = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);

        string contentType = response.Content.Headers.ContentType?.ToString() ?? "application/octet-stream";

        if (request.Method == HttpMethod.Post &&
            path.Contains("/account/", StringComparison.Ordinal) &&
            payload.Length > 0 &&
            AccountResponse is not null)
        {
            AccountResponse(System.Text.Encoding.UTF8.GetString(payload));
        }

        // The page asks for launcher icons under /images/ and retries each failure without backoff. Upstream
        // answers 404 there, so the workspace-level fallback keeps the page (and the probe log) quiet.
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound && path.StartsWith("/images/", StringComparison.Ordinal))
        {
            TraceLines.Enqueue("  images fallback -> transparent pixel");
            Respond(context, 200, "image/png", TransparentPixel);
            return;
        }

        Respond(context, (int)response.StatusCode, contentType, payload);
    }

    private static void Respond(HttpListenerContext context, int status, string contentType, byte[] body)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = contentType;
        context.Response.ContentLength64 = body.Length;
        if (body.Length > 0)
        {
            context.Response.OutputStream.Write(body, 0, body.Length);
        }
        context.Response.Close();
    }

    private static void TryFail(HttpListenerContext context, int status, string message)
    {
        try
        {
            Respond(context, status, "text/plain; charset=utf-8", System.Text.Encoding.UTF8.GetBytes(message));
        }
        catch (Exception)
        {
            // The WebView may already have gone away; nothing left to report to.
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _cts.CancelAsync().ConfigureAwait(false);
        try
        {
            _listener.Stop();
            _listener.Close();
        }
        catch (Exception)
        {
            // Already closed.
        }
        _client.Dispose();
        if (_pump is not null)
        {
            await _pump.ConfigureAwait(false);
        }
        _cts.Dispose();
    }
}
