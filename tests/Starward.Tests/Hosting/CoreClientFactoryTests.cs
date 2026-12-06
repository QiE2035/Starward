using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Linux.Hosting;
using Xunit;

namespace Starward.Linux.Tests.Hosting;

public class CoreClientFactoryTests
{
    [Fact]
    public async Task Parses_published_versions()
    {
        var json = """
            {"retcode":0,"message":"OK","data":{"game_packages":[{"game":{"id":"1Z8W5NHUQb","biz":"hk4e_cn"},"main":{"major":{"version":"7.2.0","path":"Game","size":"1","md5":"m"},"patches":[]},"pre_download":{"major":{"version":"7.3.0","path":"Game","size":"1","md5":"m"},"patches":[]}}]}}
            """;
        var client = CoreClientFactory.CreateHoYoPlayClient(new HttpClient(new StubHandler(json)));

        var versions = await CoreClientFactory.GetVersionsAsync(client, [GameId.FromGameBiz(GameBiz.hk4e_cn)!]);

        var info = Assert.Single(versions);
        Assert.Equal("hk4e_cn", info.GameBiz);
        Assert.Equal("原神", info.DisplayName);
        Assert.Equal("7.2.0", info.Version);
        Assert.Equal("7.3.0", info.PreDownloadVersion);
        Assert.True(info.HasPreDownload);
    }

    [Fact]
    public async Task Transport_failure_yields_empty_list()
    {
        var client = CoreClientFactory.CreateHoYoPlayClient(new HttpClient(new StubHandler("", HttpStatusCode.BadGateway)));
        var versions = await CoreClientFactory.GetVersionsAsync(client, [GameId.FromGameBiz(GameBiz.hk4e_cn)!]);
        Assert.Empty(versions);
    }

    [Fact]
    public void Http_client_sends_a_user_agent()
        => Assert.NotEmpty(CoreClientFactory.CreateHttpClient().DefaultRequestHeaders.UserAgent);

    /// <summary>
    /// Live probe against the real HoYoPlay API; runs only with <c>STARWARD_LIVE=1</c> because the
    /// rest of the suite stays offline.
    /// </summary>
    [Fact]
    public async Task Live_api_returns_a_genshin_version()
    {
        if (Environment.GetEnvironmentVariable("STARWARD_LIVE") != "1")
        {
            return;
        }

        var client = CoreClientFactory.CreateHoYoPlayClient();
        var versions = await CoreClientFactory.GetVersionsAsync(client,
            [GameId.FromGameBiz(GameBiz.hk4e_cn)!, GameId.FromGameBiz(GameBiz.hkrpg_cn)!, GameId.FromGameBiz(GameBiz.nap_cn)!]);

        Assert.NotEmpty(versions);
        Assert.All(versions, v => Assert.False(string.IsNullOrEmpty(v.Version), $"{v.GameBiz} has no version"));
        Console.WriteLine(string.Join(", ", versions.Select(v => $"{v.DisplayName} {v.Version}")));
    }

    private sealed class StubHandler(string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }
}
