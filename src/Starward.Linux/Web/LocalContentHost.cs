using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Linux.Web;

/// <summary>
/// Serves a folder over loopback HTTP so a WebView can load content that used to live behind a
/// virtual host.
/// </summary>
/// <remarks>
/// Windows Starward intercepts <c>https://starward.local/*</c> through
/// <c>CoreWebView2.WebResourceRequested</c>; Uno's Linux WebKit backend has no equivalent. Instead
/// of teaching WebKit a fake host, the files are served by a real HTTP server and the page loads
/// <c>http://127.0.0.1:{port}/…</c> — an ordinary request, so no private API is involved.
/// </remarks>
/// <para>
/// A page that was written to talk to its own host over relative URLs needs more than its files.
/// With <c>upstream</c> set, any path without a local file is forwarded verbatim to that host, so
/// the page keeps one origin and its API calls stay same-origin — which is exactly what the
/// Windows build got for free by answering the real host name.
/// </para>
public sealed class LocalContentHost : IDisposable, IAsyncDisposable
{
    private static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".html"] = "text/html; charset=utf-8",
        [".htm"] = "text/html; charset=utf-8",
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
        [".mp4"] = "video/mp4",
        [".webm"] = "video/webm",
        [".txt"] = "text/plain; charset=utf-8",
    };

    private static readonly string[] HopByHopHeaders =
    [
        "Connection", "Keep-Alive", "Proxy-Authenticate", "Proxy-Authorization",
        "TE", "Trailer", "Transfer-Encoding", "Upgrade", "Host", "Content-Length",
    ];

    private readonly string? _contentRoot;
    private readonly Uri? _upstream;
    private readonly string? _upstreamOrigin;
    private readonly HttpClient _http = new(new SocketsHttpHandler { AllowAutoRedirect = false });
    private readonly HttpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private Task? _pump;

    private LocalContentHost(string? contentRoot, Uri? upstream, HttpListener listener, Uri baseAddress)
    {
        _contentRoot = contentRoot;
        _upstream = upstream;
        _upstreamOrigin = upstream is null ? null : upstream.GetLeftPart(UriPartial.Authority);
        _listener = listener;
        BaseAddress = baseAddress;
    }

    /// <summary>
    /// Bind a listener that serves nothing itself and forwards every request to <paramref name="upstream"/>.
    /// For pages that fetch their own data from a fixed origin (the SDK announcement page), this is the way to
    /// put them on 127.0.0.1 without a resource-interception hook.
    /// </summary>
    public static LocalContentHost StartProxy(string upstream, int port = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(upstream);
        return StartCore(null, port, upstream);
    }


    /// <summary>Address the WebView should navigate to, always trailing-slash terminated.</summary>
    public Uri BaseAddress { get; }

    public string? Root => _contentRoot;

    /// <summary>
    /// Bind a listener on <paramref name="port"/> (0 picks a free port) serving
    /// <paramref name="contentRoot"/>.
    /// </summary>
    public static LocalContentHost Start(string contentRoot, int port = 0, string? upstream = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRoot);
        var root = Path.GetFullPath(contentRoot);
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException(root);
        }
        return StartCore(root, port, upstream);
    }


    private static LocalContentHost StartCore(string? root, int port, string? upstream)
    {
        var listener = new HttpListener();
        // HttpListener cannot bind an ephemeral port itself; probe until one is free.
        int chosen = port;
        if (port == 0)
        {
            var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            chosen = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
        }

        var prefix = $"http://127.0.0.1:{chosen}/";
        listener.Prefixes.Add(prefix);
        listener.Start();

        var upstreamUri = string.IsNullOrWhiteSpace(upstream) ? null : new Uri(upstream);
        var host = new LocalContentHost(root, upstreamUri, listener, new Uri(prefix));
        host._pump = host.PumpAsync(host._cts.Token);
        return host;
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
            var response = context.Response;
            if (_contentRoot is null)
            {
                // Proxy-only host: nothing local to look at, so every request goes upstream.
                await ProxyAsync(context).ConfigureAwait(false);
                return;
            }

            var path = Uri.UnescapeDataString(context.Request.Url?.AbsolutePath ?? "/");
            if (path.EndsWith('/'))
            {
                path += "index.html";
            }

            var resolved = Resolve(path);
            if (resolved is null && _upstream is not null)
            {
                await ProxyAsync(context).ConfigureAwait(false);
                return;
            }

            if (resolved is null)
            {
                response.StatusCode = (int)HttpStatusCode.NotFound;
                response.ContentType = "text/plain; charset=utf-8";
                var body = "not found"u8.ToArray();
                response.ContentLength64 = body.Length;
                await response.OutputStream.WriteAsync(body).ConfigureAwait(false);
                return;
            }

            var bytes = await File.ReadAllBytesAsync(resolved).ConfigureAwait(false);
            var contentType = ContentTypes.TryGetValue(Path.GetExtension(resolved), out var type)
                ? type
                : "application/octet-stream";

            // A bundle built for its own host hard-codes absolute API URLs; left alone they leave the
            // loopback origin and die on CORS. Pointing them back here keeps every request same-origin,
            // which is what the real host does anyway.
            if (_upstreamOrigin is not null && IsTextual(contentType))
            {
                var text = Encoding.UTF8.GetString(bytes);
                var rewritten = text.Replace(_upstreamOrigin, BaseAddress.GetLeftPart(UriPartial.Authority), StringComparison.Ordinal);
                if (!ReferenceEquals(rewritten, text))
                {
                    bytes = Encoding.UTF8.GetBytes(rewritten);
                }
            }

            response.StatusCode = (int)HttpStatusCode.OK;
            response.ContentType = contentType;
            response.Headers["Cache-Control"] = "no-store";
            response.ContentLength64 = bytes.Length;
            await response.OutputStream.WriteAsync(bytes).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // A dropped WebView connection is normal; the host keeps serving.
        }
        finally
        {
            try
            {
                context.Response.Close();
            }
            catch (ObjectDisposedException)
            {
                // already torn down
            }
        }
    }

    /// <summary>
    /// Forward a request to the upstream host and copy the answer back, so a page that expects to
    /// live on that host keeps working from loopback.
    /// </summary>
    private async Task ProxyAsync(HttpListenerContext context)
    {
        var request = context.Request;
        var response = context.Response;

        var target = new Uri(_upstream!, request.Url!.PathAndQuery);
        using var outgoing = new HttpRequestMessage(new HttpMethod(request.HttpMethod), target);

        if (request.HasEntityBody)
        {
            var body = new MemoryStream();
            await request.InputStream.CopyToAsync(body).ConfigureAwait(false);
            body.Position = 0;
            outgoing.Content = new StreamContent(body);
            if (!string.IsNullOrEmpty(request.ContentType))
            {
                outgoing.Content.Headers.TryAddWithoutValidation("Content-Type", request.ContentType);
            }
        }

        foreach (string name in request.Headers)
        {
            if (HopByHopHeaders.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var values = request.Headers.GetValues(name);
            if (values is null)
            {
                continue;
            }

            if (!outgoing.Headers.TryAddWithoutValidation(name, values))
            {
                outgoing.Content?.Headers.TryAddWithoutValidation(name, values);
            }
        }

        using var upstreamResponse = await _http.SendAsync(outgoing, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
        response.StatusCode = (int)upstreamResponse.StatusCode;
        foreach (var header in upstreamResponse.Headers)
        {
            if (HopByHopHeaders.Contains(header.Key, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            response.Headers[header.Key] = string.Join(", ", header.Value);
        }

        foreach (var header in upstreamResponse.Content.Headers)
        {
            if (header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            response.Headers[header.Key] = string.Join(", ", header.Value);
        }

        var payload = await upstreamResponse.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        response.ContentLength64 = payload.Length;
        await response.OutputStream.WriteAsync(payload).ConfigureAwait(false);
    }

    private static bool IsTextual(string contentType)
        => contentType.StartsWith("text/", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("javascript", StringComparison.OrdinalIgnoreCase)
            || contentType.Contains("json", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Map a request path to a file inside the content root, refusing anything that escapes it.
    /// </summary>
    internal string? Resolve(string absolutePath)
    {
        var relative = absolutePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var candidate = Path.GetFullPath(Path.Combine(_contentRoot, relative));

        var rootWithSeparator = _contentRoot.EndsWith(Path.DirectorySeparatorChar)
            ? _contentRoot
            : _contentRoot + Path.DirectorySeparatorChar;

        if (!candidate.StartsWith(rootWithSeparator, StringComparison.Ordinal))
        {
            return null;
        }

        return File.Exists(candidate) ? candidate : null;
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        try
        {
            _listener.Stop();
            _listener.Close();
        }
        catch (ObjectDisposedException)
        {
            // already closed
        }

        if (_pump is not null)
        {
            try
            {
                await _pump.ConfigureAwait(false);
            }
            catch (Exception)
            {
                // pump exit races are expected during teardown
            }
        }

        _cts.Dispose();
        _http.Dispose();
    }
}
