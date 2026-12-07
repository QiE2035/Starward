using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Linux.Web;

/// <summary>
/// Serves a folder over loopback HTTP, for pages that need an origin of their own.
/// </summary>
/// <remarks>
/// Pages that belong to a real host (the login page, the announcement SDK page) now load from that
/// host and answer their own files through <c>CoreWebView2.WebResourceRequested</c>. What is left
/// here is the plain case: content with no host to speak for it, such as the WebView probe, gets a
/// loopback origin and ordinary files. Keep this small — the seams it used to paper over (rewritten
/// origins, a reverse proxy for API calls) are gone.
/// </remarks>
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

    private readonly string _contentRoot;
    private readonly HttpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private Task? _pump;

    private LocalContentHost(string contentRoot, HttpListener listener, Uri baseAddress)
    {
        _contentRoot = contentRoot;
        _listener = listener;
        BaseAddress = baseAddress;
    }


    /// <summary>Address the WebView should navigate to, always trailing-slash terminated.</summary>
    public Uri BaseAddress { get; }

    public string Root => _contentRoot;

    /// <summary>
    /// Bind a listener on <paramref name="port"/> (0 picks a free port) serving
    /// <paramref name="contentRoot"/>.
    /// </summary>
    public static LocalContentHost Start(string contentRoot, int port = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRoot);
        var root = Path.GetFullPath(contentRoot);
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException(root);
        }
        return StartCore(root, port);
    }


    private static LocalContentHost StartCore(string root, int port)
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

        var host = new LocalContentHost(root, listener, new Uri(prefix));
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

            var path = Uri.UnescapeDataString(context.Request.Url?.AbsolutePath ?? "/");
            if (path.EndsWith('/'))
            {
                path += "index.html";
            }

            var resolved = Resolve(path);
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
    }
}
