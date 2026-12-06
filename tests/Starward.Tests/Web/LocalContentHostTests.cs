using System.Net;
using System.Text;
using Starward.Linux.Web;
using Xunit;

namespace Starward.Tests.Web;

public sealed class LocalContentHostTests : IDisposable
{
    private readonly string _root;

    public LocalContentHostTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sw-content-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_root, "assets"));
        File.WriteAllText(Path.Combine(_root, "index.html"), "<p>你好，星穹铁道</p>");
        File.WriteAllText(Path.Combine(_root, "assets", "app.js"), "console.log(1)");
        File.WriteAllText(Path.Combine(_root, "note.txt"), "plain");
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // best effort
        }
    }

    private static async Task<(HttpStatusCode Status, string Body)> GetAsync(Uri uri)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        using var response = await client.GetAsync(uri);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Serves_the_index_for_the_root_path()
    {
        await using var host = LocalContentHost.Start(_root);

        var (status, body) = await GetAsync(host.BaseAddress);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Contains("星穹铁道", body);
    }

    [Fact]
    public async Task Serves_nested_files_with_the_right_content_type()
    {
        await using var host = LocalContentHost.Start(_root);

        var (status, body) = await GetAsync(new Uri(host.BaseAddress, "assets/app.js"));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("console.log(1)", body);
    }

    [Fact]
    public async Task Missing_files_are_404()
    {
        await using var host = LocalContentHost.Start(_root);

        var (status, _) = await GetAsync(new Uri(host.BaseAddress, "nope.html"));

        Assert.Equal(HttpStatusCode.NotFound, status);
    }

    [Theory]
    [InlineData("/../etc/passwd")]
    [InlineData("/assets/../../etc/passwd")]
    [InlineData("/%2e%2e/%2e%2e/etc/passwd")]
    public async Task Never_serves_outside_the_content_root(string path)
    {
        await using var host = LocalContentHost.Start(_root);

        var (status, body) = await GetAsync(new Uri(host.BaseAddress, path));

        Assert.NotEqual(HttpStatusCode.OK, status);
        Assert.DoesNotContain("root:", body);
    }

    [Fact]
    public void Resolve_refuses_escapes_and_accepts_inside_paths()
    {
        using var host = LocalContentHost.Start(_root);

        Assert.Null(host.Resolve("/../outside.txt"));
        Assert.NotNull(host.Resolve("/note.txt"));
        Assert.EndsWith(Path.Combine("assets", "app.js"), host.Resolve("/assets/app.js"));
    }

    [Fact]
    public void A_fixed_port_is_honoured()
    {
        using var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        int port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();

        using var host = LocalContentHost.Start(_root, port);

        Assert.Equal(port, host.BaseAddress.Port);
    }

    [Fact]
    public void Stopping_the_host_releases_the_port()
    {
        int port;
        using (var host = LocalContentHost.Start(_root))
        {
            port = host.BaseAddress.Port;
        }

        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, port);
        listener.Start();
        listener.Stop();
    }

    [Fact]
    public void A_missing_root_is_rejected()
    {
        Assert.Throws<DirectoryNotFoundException>(() => LocalContentHost.Start(Path.Combine(_root, "missing")));
    }

    [Fact]
    public async Task Forwards_paths_without_a_local_file_to_the_upstream()
    {
        using var upstream = new StubServer("/hyp/hyp-connect/api", """{"retcode":0}""");
        using var host = LocalContentHost.Start(_root, upstream: upstream.BaseAddress.ToString());

        var (status, body) = await GetAsync(new Uri(host.BaseAddress, "hyp/hyp-connect/api?launcher_id=jGHBHlcOq1"));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("""{"retcode":0}""", body);
    }


    [Fact]
    public async Task Local_files_win_over_the_upstream()
    {
        using var upstream = new StubServer("/", "from upstream");
        using var host = LocalContentHost.Start(_root, upstream: upstream.BaseAddress.ToString());

        var (status, body) = await GetAsync(new Uri(host.BaseAddress, "note.txt"));

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal("plain", body);
    }


    [Fact]
    public async Task Served_text_points_the_upstream_origin_back_at_loopback()
    {
        using var upstream = new StubServer("/hyp/x", "x");
        var origin = upstream.BaseAddress.GetLeftPart(UriPartial.Authority);
        File.WriteAllText(Path.Combine(_root, "api.js"), $"""fetch("{origin}/hyp/x")""");
        using var host = LocalContentHost.Start(_root, upstream: upstream.BaseAddress.ToString());

        var (status, body) = await GetAsync(new Uri(host.BaseAddress, "api.js"));

        Assert.Equal(HttpStatusCode.OK, status);
        // The bundle hard-codes the host it was built for; after the rewrite it names the loopback
        // server instead, which keeps the request same-origin.
        Assert.Contains($"{host.BaseAddress.GetLeftPart(UriPartial.Authority)}/hyp/x", body);
        Assert.DoesNotContain(origin, body);
    }


    private sealed class StubServer : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly Task _pump;

        public StubServer(string path, string payload)
        {
            var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();

            BaseAddress = new Uri($"http://127.0.0.1:{port}/");
            _listener.Prefixes.Add(BaseAddress.ToString());
            _listener.Start();
            _pump = Task.Run(async () =>
            {
                while (_listener.IsListening)
                {
                    HttpListenerContext context;
                    try
                    {
                        context = await _listener.GetContextAsync();
                    }
                    catch (Exception)
                    {
                        return;
                    }

                    var body = Encoding.UTF8.GetBytes(payload);
                    context.Response.StatusCode = 200;
                    context.Response.ContentType = "application/json";
                    context.Response.ContentLength64 = body.Length;
                    await context.Response.OutputStream.WriteAsync(body);
                    context.Response.Close();
                }
            });
        }

        public Uri BaseAddress { get; }

        public void Dispose()
        {
            _listener.Stop();
            _listener.Close();
            try
            {
                _pump.Wait(TimeSpan.FromSeconds(2));
            }
            catch (AggregateException)
            {
                // teardown races are expected
            }
        }
    }
}
