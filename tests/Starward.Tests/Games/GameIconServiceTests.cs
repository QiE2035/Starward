using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SkiaSharp;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Linux.Games;
using Starward.Linux.Hosting;
using Xunit;

namespace Starward.Tests.Games;

public class GameIconServiceTests
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sw-icon-" + Guid.NewGuid().ToString("N"));


    /// <summary>A real two-by-two PNG, encoded here so the fixture cannot rot into an undecodable blob.</summary>
    private static readonly byte[] OnePixelPng = EncodePng();


    private static byte[] EncodePng()
    {
        using var bitmap = new SKBitmap(2, 2, SKColorType.Rgba8888, SKAlphaType.Premul);
        bitmap.Erase(SKColors.CornflowerBlue);
        using var image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }


    [Fact]
    public void The_cache_path_is_named_after_the_game()
    {
        var service = new GameIconService(_folder);

        Assert.Equal(Path.Combine(_folder, "hk4e_cn.png"), service.PathFor(new GameBiz(GameBiz.hk4e_cn)));
        Assert.Null(service.Cached(new GameBiz(GameBiz.hk4e_cn)));
    }


    [Fact]
    public async Task A_game_with_an_icon_url_is_downloaded_into_the_cache()
    {
        var service = new GameIconService(_folder, new HttpClient(new StubHandler(OnePixelPng)));

        GameIcon? icon = await service.GetAsync(Info("hk4e_cn", "https://example.invalid/icon.png", "abc"));

        Assert.NotNull(icon);
        Assert.True(icon.Downloaded);
        Assert.True(File.Exists(icon.Path));
        using var decoded = SKBitmap.Decode(icon.Path);
        Assert.NotNull(decoded);
        Assert.Equal(2, decoded.Width);
        Assert.Equal("abc", (await File.ReadAllTextAsync(icon.Path + ".md5")).Trim());
    }


    [Fact]
    public async Task A_second_call_reuses_the_cached_file()
    {
        var handler = new StubHandler(OnePixelPng);
        var service = new GameIconService(_folder, new HttpClient(handler));

        await service.GetAsync(Info("hk4e_cn", "https://example.invalid/icon.png", "abc"));
        GameIcon? again = await service.GetAsync(Info("hk4e_cn", "https://example.invalid/icon.png", "abc"));

        Assert.NotNull(again);
        Assert.False(again.Downloaded);
        Assert.Equal(1, handler.Calls);
    }


    [Fact]
    public async Task A_changed_md5_fetches_the_icon_again()
    {
        var handler = new StubHandler(OnePixelPng);
        var service = new GameIconService(_folder, new HttpClient(handler));

        await service.GetAsync(Info("hk4e_cn", "https://example.invalid/icon.png", "abc"));
        GameIcon? refreshed = await service.GetAsync(Info("hk4e_cn", "https://example.invalid/icon.png", "def"));

        Assert.NotNull(refreshed);
        Assert.True(refreshed.Downloaded);
        Assert.Equal(2, handler.Calls);
        Assert.Equal("def", (await File.ReadAllTextAsync(refreshed.Path + ".md5")).Trim());
    }


    [Fact]
    public async Task A_failing_download_leaves_the_caller_without_an_icon()
    {
        var service = new GameIconService(_folder, new HttpClient(new StubHandler(null)));

        GameIcon? icon = await service.GetAsync(Info("hk4e_cn", "https://example.invalid/icon.png", "abc"));

        Assert.Null(icon);
        Assert.False(File.Exists(service.PathFor(new GameBiz(GameBiz.hk4e_cn))));
    }


    [Fact]
    public async Task An_entry_without_an_icon_is_simply_skipped()
    {
        var service = new GameIconService(_folder, new HttpClient(new StubHandler(OnePixelPng)));

        Assert.Null(await service.GetAsync(Info("hk4e_cn", null, null)));
    }


    [Fact]
    public async Task The_live_api_supplies_icons_for_the_installed_games()
    {
        if (Environment.GetEnvironmentVariable("STARWARD_LIVE") != "1")
        {
            return;
        }

        var service = new GameIconService(_folder);
        IReadOnlyList<GameIcon> icons = await service.RefreshAllAsync(CoreClientFactory.CreateHoYoPlayClient());

        Assert.NotEmpty(icons);
        GameIcon cn = Assert.Single(icons.Where(x => x.Path.EndsWith("hk4e_cn.png", StringComparison.Ordinal)));
        Assert.True(cn.Bytes > 1000, $"icon is only {cn.Bytes} bytes");
        using var decoded = SKBitmap.Decode(cn.Path);
        Assert.NotNull(decoded);
        Assert.True(decoded.Width >= 48, $"unexpected icon width {decoded.Width}");
        Assert.True(File.Exists(cn.Path + ".md5"));
    }


    /// <summary>The launcher API describes every game the same way; only what the icon service reads is filled in.</summary>
    private static GameInfo Info(string biz, string? url, string? md5) => new()
    {
        GameBiz = new GameBiz(biz),
        Display = new GameInfoDisplay
        {
            Icon = url is null ? null : new GameImage { Url = url, MD5 = md5 ?? string.Empty, Size = OnePixelPng.Length },
        },
    };


    /// <summary>Answers every request with fixed bytes, or with a server error when given null.</summary>
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly byte[]? _payload;

        public int Calls { get; private set; }

        public StubHandler(byte[]? payload) => _payload = payload;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(_payload is null
                ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_payload) });
        }
    }
}
