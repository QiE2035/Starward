using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Starward.Core;
using Starward.Core.GameRecord;
using Starward.Linux.Data;
using Starward.Linux.GameRecord;
using Xunit;

namespace Starward.Tests.GameRecord;

[Collection("database")]
public sealed class GameRecordServiceTests : IDisposable
{
    private readonly string _folder;

    public GameRecordServiceTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), "sw-record-" + Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(_folder);
        StarwardDatabase.SetDatabase(_folder);
    }

    public void Dispose()
    {
        StarwardDatabase.Reset();
        try
        {
            Directory.Delete(_folder, true);
        }
        catch (IOException)
        {
            // The pooled connection may still hold the file; the folder is disposable.
        }
    }


    [Theory]
    [InlineData(GameBiz.hk4e_cn, ServerRegion.miHoYo)]
    [InlineData(GameBiz.hk4e_bilibili, ServerRegion.miHoYo)]
    [InlineData(GameBiz.hk4e_global, ServerRegion.HoYoverse)]
    [InlineData(GameBiz.hkrpg_cn, ServerRegion.miHoYo)]
    [InlineData(GameBiz.nap_global, ServerRegion.HoYoverse)]
    public void Region_follows_the_biz_suffix(string biz, ServerRegion expected)
    {
        Assert.Equal(expected, GameRecordService.Region(new GameBiz(biz)));
    }


    [Fact]
    public void Games_without_a_record_api_are_rejected()
    {
        Assert.False(GameRecordService.Supports(new GameBiz(GameBiz.hyg_cn)));
        Assert.True(GameRecordService.Supports(new GameBiz(GameBiz.hk4e_cn)));

        // A game the API does not know about never reaches a client.
        Assert.Throws<NotSupportedException>(() => GameRecordService.Region(new GameBiz("hk4e_weird")));
    }


    [Fact]
    public void Stored_device_info_is_reused_and_repaired()
    {
        var created = GameRecordService.LoadDeviceInfo(null);
        string json = System.Text.Json.JsonSerializer.Serialize(created,
            Starward.Core.DeviceFp.DeviceFpJsonContext.Default.AndroidDeviceInfo);

        var reloaded = GameRecordService.LoadDeviceInfo(json);
        Assert.Equal(created.DeviceId, reloaded.DeviceId);
        Assert.False(string.IsNullOrEmpty(reloaded.DeviceId));

        // Garbage in the table must not stop a record call.
        var repaired = GameRecordService.LoadDeviceInfo("{not json");
        Assert.False(string.IsNullOrEmpty(repaired.DeviceId));
    }


    [Fact]
    public void An_outdated_device_gets_a_fresh_update_offset()
    {
        var info = GameRecordService.LoadDeviceInfo(null);
        info.ExtFields!.AppUpdateTimeDiff = 0;

        string json = System.Text.Json.JsonSerializer.Serialize(info,
            Starward.Core.DeviceFp.DeviceFpJsonContext.Default.AndroidDeviceInfo);
        var reloaded = GameRecordService.LoadDeviceInfo(json);

        Assert.True(reloaded.ExtFields!.AppUpdateTimeDiff >= GameRecordClientBase.AppReleaseTimestamp,
            $"偏移没有修好：{reloaded.ExtFields.AppUpdateTimeDiff}");
    }


    [Fact]
    public async Task A_game_without_a_client_fails_loudly()
    {
        var service = new GameRecordService(new HttpClient(new ThrowingHandler()));

        // The check happens before any request, so the throwing handler is never reached.
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            service.GetRolesAsync(new GameBiz(GameBiz.hyg_cn), "cookie=1"));
    }


    [Fact]
    public async Task Missing_cookie_fails_before_any_request()
    {
        var service = new GameRecordService(new HttpClient(new ThrowingHandler()));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetRolesAsync(new GameBiz(GameBiz.hk4e_cn), "  "));
    }


    /// <summary>
    /// Live call: an unauthenticated cookie must come back as a record exception, not an unhandled error.
    /// </summary>
    /// <remarks>
    /// Gated because it needs the network; it proves the transport, the cookie header and the device fingerprint
    /// path all work, which unit tests cannot show.
    /// </remarks>
    [Fact]
    public async Task Live_invalid_cookie_is_reported_as_a_record_error()
    {
        if (Environment.GetEnvironmentVariable("STARWARD_RECORD") != "1")
        {
            return;
        }

        var service = new GameRecordService();
        var error = await Assert.ThrowsAsync<GameRecordException>(() =>
            service.GetRolesAsync(new GameBiz(GameBiz.hk4e_cn), "ltuid_v2=1; ltoken_v2=invalid"));

        Assert.NotEqual(0, error.ReturnCode);
    }


    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, System.Threading.CancellationToken cancellationToken)
            => throw new InvalidOperationException("no request should be sent");
    }
}
