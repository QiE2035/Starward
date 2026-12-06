using Starward.Core;
using Starward.Linux.Games;
using Xunit;

namespace Starward.Tests.Games;

public sealed class CloudGameServiceTests
{
    [Theory]
    [InlineData(GameBiz.hk4e_cn, "https://ys.mihoyo.com/cloud/#/download")]
    [InlineData(GameBiz.hk4e_global, "https://cloudgenshin.hoyoverse.com/")]
    [InlineData(GameBiz.nap_cn, "https://zzz.mihoyo.com/cloud-feat/")]
    public void Games_with_a_cloud_client_have_a_download_page(string gameBiz, string expected)
    {
        Assert.Equal(expected, CloudGameService.GetDownloadUrl(gameBiz));
    }

    [Theory]
    [InlineData(GameBiz.hk4e_bilibili)]
    [InlineData(GameBiz.hkrpg_cn)]
    [InlineData(GameBiz.bh3_cn)]
    public void Other_games_have_none(string gameBiz)
    {
        Assert.Null(CloudGameService.GetDownloadUrl(gameBiz));
    }

    [Fact]
    public void A_game_without_a_cloud_client_is_never_reported_as_running()
    {
        Assert.Null(CloudGameService.FindProcessId(GameBiz.hkrpg_cn));
        Assert.False(CloudGameService.IsRunning(GameBiz.hkrpg_cn));
    }
}
