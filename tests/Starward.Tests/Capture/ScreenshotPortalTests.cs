using Starward.Linux.Capture;
using Starward.Linux.Imaging;
using Tmds.DBus.Protocol;
using Xunit;

namespace Starward.Tests.Capture;

public sealed class ScreenshotPortalTests
{
    [Fact]
    public void Request_path_follows_the_portal_contract()
    {
        var path = ScreenshotPortal.BuildRequestPath(":1.42", "starward_abc");

        Assert.Equal("/org/freedesktop/portal/desktop/request/1_42/starward_abc", path);
    }

    [Theory]
    [InlineData("file:///home/me/Pictures/shot.png", "/home/me/Pictures/shot.png")]
    [InlineData("file:///tmp/a%20b.png", "/tmp/a b.png")]
    [InlineData("/already/a/path.png", "/already/a/path.png")]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void Portal_uris_become_local_paths(string? uri, string? expected)
    {
        Assert.Equal(expected, ScreenshotPortal.ToLocalPath(uri));
    }

    [Fact]
    public void Options_carry_the_token_and_the_flags()
    {
        var options = ScreenshotPortal.BuildOptions(interactive: true, handleToken: "tok");

        Assert.Equal("tok", options["handle_token"].GetString());
        Assert.True(options["interactive"].GetBool());
        Assert.False(options["modal"].GetBool());
    }

    /// <summary>
    /// Real portal call plus filing and thumbnailing. Opt in with <c>STARWARD_PORTAL=1</c>; the
    /// desktop may show a consent prompt.
    /// </summary>
    [Fact]
    public async Task Captures_and_files_a_screenshot_through_the_portal_when_asked_to()
    {
        if (Environment.GetEnvironmentVariable("STARWARD_PORTAL") != "1")
        {
            return;
        }

        var folder = Path.Combine(Path.GetTempPath(), "sw-portal-" + Guid.NewGuid().ToString("N"));
        var connection = new DBusConnection(DBusAddress.Session);
        try
        {
            await connection.ConnectAsync();
            var service = new ScreenshotService(
                (interactive, ct) => ScreenshotPortal.CaptureAsync(connection, interactive, TimeSpan.FromSeconds(60), ct),
                new ThumbnailCache(Path.Combine(folder, "thumb")),
                Path.Combine(folder, "shots"));

            var result = await service.TakeAsync();

            Assert.NotNull(result);
            Console.WriteLine($"[portal] filed={result!.Path} bytes={result.Length} thumb={result.Thumbnail}");
            Assert.True(File.Exists(result.Path));
            Assert.True(result.Length > 0);
            Assert.NotNull(result.Thumbnail);
            Assert.True(File.Exists(result.Thumbnail!));

            var destination = Environment.GetEnvironmentVariable("STARWARD_PORTAL_DEST");
            if (!string.IsNullOrEmpty(destination))
            {
                File.Copy(result.Path, destination, overwrite: true);
            }
        }
        finally
        {
            connection.Dispose();
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
    }
}

public sealed class ScreenshotServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sw-shot-" + Guid.NewGuid().ToString("N"));

    public ScreenshotServiceTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Files_the_capture_and_prepares_its_thumbnail()
    {
        var portalFile = WritePng(Path.Combine(_root, "portal.png"), 640, 360);
        var service = new ScreenshotService(
            (_, _) => Task.FromResult(new PortalScreenshot(0, portalFile)),
            new ThumbnailCache(Path.Combine(_root, "thumb")),
            Path.Combine(_root, "shots"));

        var result = await service.TakeAsync();

        Assert.NotNull(result);
        Assert.True(File.Exists(result!.Path));
        Assert.False(File.Exists(portalFile), "the portal copy should be moved, not duplicated");
        Assert.NotNull(result.Thumbnail);
        Assert.True(File.Exists(result.Thumbnail));
        Assert.True(result.Length > 0);
    }

    [Fact]
    public async Task A_declined_capture_files_nothing()
    {
        var service = new ScreenshotService(
            (_, _) => Task.FromResult(new PortalScreenshot(1, null)),
            new ThumbnailCache(Path.Combine(_root, "thumb")),
            Path.Combine(_root, "shots"));

        Assert.Null(await service.TakeAsync());
        Assert.False(Directory.Exists(Path.Combine(_root, "shots")));
    }

    [Fact]
    public async Task A_vanished_file_is_not_filed()
    {
        var service = new ScreenshotService(
            (_, _) => Task.FromResult(new PortalScreenshot(0, Path.Combine(_root, "gone.png"))),
            new ThumbnailCache(Path.Combine(_root, "thumb")),
            Path.Combine(_root, "shots"));

        Assert.Null(await service.TakeAsync());
    }

    [Fact]
    public void Names_sort_chronologically()
    {
        var name = ScreenshotService.BuildName(new DateTime(2026, 12, 7, 1, 55, 43));

        Assert.Equal("2026-12-07_01-55-43.png", name);
    }

    private static string WritePng(string path, int width, int height)
    {
        using var bitmap = new SkiaSharp.SKBitmap(width, height);
        using (var canvas = new SkiaSharp.SKCanvas(bitmap))
        {
            canvas.Clear(SkiaSharp.SKColors.SeaGreen);
        }

        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }
}
