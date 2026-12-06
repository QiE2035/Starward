using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Linux.Ui;
using Xunit;

namespace Starward.Linux.Tests.Ui;

public class PageNavigationTests
{
    [Fact]
    public void GameId_parameter_carries_both_forms()
    {
        var gameId = GameId.FromGameBiz(new GameBiz(GameBiz.hk4e_cn))!;

        var context = PageNavigation.Resolve(gameId);

        Assert.Equal(GameBiz.hk4e_cn, context.Biz.Value);
        Assert.Equal("1Z8W5NHUQb", context.GameIdKey);
        Assert.Equal(GameBiz.hk4e_cn, context.GameId!.GameBiz.Value);
    }

    [Fact]
    public void GameBiz_parameter_is_expanded_to_a_game_id()
    {
        var context = PageNavigation.Resolve(new GameBiz(GameBiz.hkrpg_cn));

        Assert.Equal(GameBiz.hkrpg_cn, context.Biz.Value);
        Assert.NotNull(context.GameId);
        Assert.Null(context.GameIdKey);
    }

    [Fact]
    public void Store_id_string_is_accepted()
    {
        var context = PageNavigation.Resolve("nap_cn");

        Assert.Equal(GameBiz.nap_cn, context.Biz.Value);
        Assert.NotNull(context.GameId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(42)]
    [InlineData("not_a_game")]
    public void Unknown_parameter_yields_an_empty_context(object? parameter)
    {
        var context = PageNavigation.Resolve(parameter);

        Assert.Null(context.GameId);
        Assert.Equal(default, context.Biz);
    }
}
