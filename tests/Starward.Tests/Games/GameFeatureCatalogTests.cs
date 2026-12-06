using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Linux.Games;
using Xunit;

namespace Starward.Linux.Tests.Games;

/// <summary>
/// Pins the per-game capability matrix to the values in
/// <c>src/Starward/Features/GameFeatureConfig.cs</c>. The upstream table is keyed by WinUI page types,
/// so this file is the only place that can catch drift between the two.
/// </summary>
public class GameFeatureCatalogTests
{
    private static GameFeatureConfig For(string gameBiz) => GameFeatureCatalog.For(GameId.FromGameBiz(new GameBiz(gameBiz)));

    [Fact]
    public void No_game_means_no_pages()
    {
        var config = GameFeatureCatalog.For(null);
        Assert.Empty(config.SupportedPages);
        Assert.False(config.InGameNoticesWindow);
    }

    [Theory]
    [InlineData("hk4e_cn", 6, true, true, true)]
    [InlineData("hk4e_bilibili", 6, true, false, true)]
    [InlineData("hk4e_global", 6, true, true, true)]
    [InlineData("hkrpg_cn", 5, true, false, true)]
    [InlineData("hkrpg_bilibili", 5, true, false, true)]
    [InlineData("nap_cn", 5, true, true, true)]
    [InlineData("nap_global", 5, true, false, true)]
    public void Genshin_StarRail_and_ZZZ_match_upstream(
        string gameBiz, int pages, bool notices, bool cloudGame, bool dailyNote)
    {
        var config = For(gameBiz);

        Assert.Equal(pages, config.SupportedPages.Count);
        Assert.Equal(notices, config.InGameNoticesWindow);
        Assert.Equal(cloudGame, config.SupportCloudGame);
        Assert.Equal(dailyNote, config.SupportDailyNote);
    }

    [Fact]
    public void Only_Genshin_offers_the_beyond_gacha_page()
    {
        Assert.Contains(GamePage.GenshinBeyondGacha, For(GameBiz.hk4e_cn).SupportedPages);
        Assert.DoesNotContain(GamePage.GenshinBeyondGacha, For(GameBiz.hkrpg_cn).SupportedPages);
        Assert.DoesNotContain(GamePage.GenshinBeyondGacha, For(GameBiz.nap_cn).SupportedPages);
    }

    [Fact]
    public void Star_Rail_has_no_cloud_game()
    {
        Assert.False(For(GameBiz.hkrpg_cn).SupportCloudGame);
        Assert.False(For(GameBiz.hkrpg_global).SupportCloudGame);
    }

    [Fact]
    public void Honkai_Impact_3_has_no_gacha_or_self_query_page()
    {
        var config = For(GameBiz.bh3_cn);

        Assert.Equal([GamePage.Launcher, GamePage.Screenshot, GamePage.GameRecord], config.SupportedPages);
        Assert.True(config.SupportDailyNote);
    }

    [Fact]
    public void Petz_has_no_notices_and_no_daily_note()
    {
        var config = GameFeatureCatalog.For(new GameId("ERYDdvf0w8", new GameBiz(GameBiz.hyg_cn)));

        Assert.Equal([GamePage.Launcher, GamePage.Screenshot], config.SupportedPages);
        Assert.False(config.InGameNoticesWindow);
        Assert.False(config.SupportDailyNote);
    }

    [Fact]
    public void Unknown_game_falls_back_to_the_launcher_only()
    {
        var config = GameFeatureCatalog.For(new GameId("unknown", new GameBiz("not_a_game")));

        Assert.Equal([GamePage.Launcher], config.SupportedPages);
    }
}
