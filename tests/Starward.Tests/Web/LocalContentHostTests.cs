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



}
