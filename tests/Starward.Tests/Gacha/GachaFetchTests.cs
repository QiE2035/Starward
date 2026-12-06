using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Dapper;
using Starward.Core;
using Starward.Linux.Data;
using Starward.Linux.Gacha;
using Xunit;

namespace Starward.Tests.Gacha;

/// <summary>
/// Reads a stand-in CEF cache that has the same shape as the real one, then runs the whole fetch against a
/// fake endpoint so the test owns the response bytes instead of trusting a network.
/// </summary>
[Collection("database")]
public class GachaFetchTests : IDisposable
{
    private const string GenshinUrl = "https://webstatic.mihoyo.com/hk4e/event/e20190909gacha-x/index.html?authkey_ver=1&sign_type=2&auth_appid=webview_gacha&authkey=abc&game_biz=hk4e_cn";

    private readonly string _root = Directory.CreateDirectory(Path.Join(Path.GetTempPath(), "sw-gacha-" + Guid.NewGuid().ToString("N"))).FullName;


    public GachaFetchTests()
    {
        StarwardDatabase.SetDatabase(Directory.CreateDirectory(Path.Join(_root, "data")).FullName);
    }


    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }


    private string WriteCache(string version, string content)
    {
        string folder = Directory.CreateDirectory(Path.Join(_root, "install", "YuanShen_Data", "webCaches", version, "Cache", "Cache_Data")).FullName;
        string file = Path.Join(folder, "data_2");
        File.WriteAllText(file, content);
        return file;
    }


    private sealed class FakeEndpoint(Func<HttpRequestMessage, string> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(respond(request)),
            });
        }
    }


    private static string Page(long uid, long id, string name = "纠缠之缘") =>
        "{\"retcode\":0,\"message\":\"OK\",\"data\":{\"page\":\"1\",\"size\":\"20\",\"region\":\"cn_gf01\",\"list\":["
        + "{\"uid\":\"" + uid + "\",\"gacha_type\":\"301\",\"item_id\":\"\",\"count\":\"1\",\"time\":\"2026-12-01 12:00:00\","
        + "\"name\":\"" + name + "\",\"lang\":\"zh-cn\",\"item_type\":\"武器\",\"rank_type\":\"3\",\"id\":\"" + id + "\"}]}}";


    private static string EmptyPage() => """{"retcode":0,"message":"OK","data":{"page":"1","size":"20","region":"cn_gf01","list":[]}}""";


    [Fact]
    public void The_newest_cache_wins()
    {
        string older = WriteCache("1.0.0.0", "https://webstatic.mihoyo.com/hk4e/event/e20190909gacha-old");
        string newer = WriteCache("2.0.0.0", "https://webstatic.mihoyo.com/hk4e/event/e20190909gacha-new");
        File.SetLastWriteTimeUtc(older, new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(newer, new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc));

        string? found = GachaUrlReader.FindCacheFile(GameBiz.hk4e_cn, Path.Join(_root, "install"));

        Assert.Equal(newer, found);
    }


    [Fact]
    public void A_url_stops_at_the_null_byte()
    {
        byte[] buffer = System.Text.Encoding.UTF8.GetBytes("https://webstatic.mihoyo.com/hk4e/event/e20190909gacha-1?authkey=abc\0random-cache-noise");

        string? url = GachaUrlReader.TryFind(buffer, "https://webstatic.mihoyo.com/hk4e/event/e20190909gacha"u8);

        Assert.Equal("https://webstatic.mihoyo.com/hk4e/event/e20190909gacha-1?authkey=abc", url);
    }


    [Fact]
    public void The_last_url_in_the_cache_is_the_one_used()
    {
        byte[] buffer = System.Text.Encoding.UTF8.GetBytes(
            "https://webstatic.mihoyo.com/hk4e/event/e20190909gacha-1?authkey=old\0"
            + "https://webstatic.mihoyo.com/hk4e/event/e20190909gacha-1?authkey=new\0");

        string? url = GachaUrlReader.TryFind(buffer, "https://webstatic.mihoyo.com/hk4e/event/e20190909gacha"u8);

        Assert.EndsWith("authkey=new", url);
    }


    [Fact]
    public void A_game_without_a_cache_folder_yields_nothing()
    {
        Assert.False(GachaUrlReader.Supports(new GameBiz(GameBiz.bh3_cn)));
        Assert.Null(GachaUrlReader.FindCacheFile(GameBiz.bh3_cn, _root));
        Assert.Null(GachaUrlReader.Read(GameBiz.hk4e_cn, _root));
    }


    [Fact]
    public async Task A_fetched_page_is_stored_per_game()
    {
        var endpoint = new FakeEndpoint(request => request.RequestUri!.Query.Contains("gacha_type=301") ? Page(501051152, 1700000000000000001) : EmptyPage());
        var service = new GachaFetchService(endpoint);

        GachaFetchResult result = await service.SyncAsync(GameBiz.hk4e_cn, GenshinUrl);

        Assert.Equal(5, result.Requests);            // one call per wish type that Genshin has
        Assert.Equal(1, result.Stored);
        Assert.Equal(new long[] { 501051152 }, result.Uids);

        using var conn = StarwardDatabase.CreateConnection();
        Assert.Equal(1, conn.ExecuteScalar<long>("SELECT COUNT(*) FROM GenshinGachaItem WHERE Uid = 501051152;"));
        Assert.Equal("纠缠之缘", conn.ExecuteScalar<string>("SELECT Name FROM GenshinGachaItem WHERE Id = 1700000000000000001;"));
    }


    [Fact]
    public async Task Syncing_twice_does_not_duplicate_rows()
    {
        var endpoint = new FakeEndpoint(request => request.RequestUri!.Query.Contains("gacha_type=301") ? Page(501051152, 1700000000000000002) : EmptyPage());
        var service = new GachaFetchService(endpoint);

        await service.SyncAsync(GameBiz.hk4e_cn, GenshinUrl);
        GachaFetchResult second = await service.SyncAsync(GameBiz.hk4e_cn, GenshinUrl);

        Assert.Equal(1, second.Stored);
        using var conn = StarwardDatabase.CreateConnection();
        Assert.Equal(1, conn.ExecuteScalar<long>("SELECT COUNT(*) FROM GenshinGachaItem;"));
    }


    [Fact]
    public async Task An_expired_key_is_reported_as_such()
    {
        var endpoint = new FakeEndpoint(_ => """{"retcode":-101,"message":"authkey timeout","data":null}""");
        var service = new GachaFetchService(endpoint);

        var error = await Assert.ThrowsAsync<GachaUrlExpiredException>(() => service.SyncAsync(GameBiz.hk4e_cn, GenshinUrl));

        Assert.Contains("抽卡记录页", error.Message);
    }
}
