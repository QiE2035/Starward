using Starward.Core;
using Starward.Linux.Interop;
using Xunit;

namespace Starward.Linux.Tests.Interop;

public class UrlProtocolParserTests
{
    [Fact]
    public void Parses_startgame_with_install_path()
    {
        var request = UrlProtocolParser.Parse("starward://startgame/hk4e_cn?install_path=%2Ftmp%2FGenshin%20Game");

        Assert.Equal(UrlCommand.StartGame, request.Command);
        Assert.NotNull(request.GameBiz);
        Assert.Equal(GameBiz.hk4e_cn, request.GameBiz!.Value);
        Assert.Equal("/tmp/Genshin Game", request.InstallPath);
    }

    [Fact]
    public void Parses_playtime_with_pid()
    {
        var request = UrlProtocolParser.Parse("starward://playtime/hkrpg_cn?pid=4242");
        Assert.Equal(UrlCommand.PlayTime, request.Command);
        Assert.Equal(GameBiz.hkrpg_cn, request.GameBiz!.Value);
        Assert.Equal(4242, request.Pid);
    }

    [Theory]
    [InlineData("starward://startgame/hk4e_cn", null)]
    [InlineData("starward://playtime/hkrpg_cn?pid=abc", null)]
    public void Missing_or_invalid_pid_is_null(string url, int? _)
        => Assert.Null(UrlProtocolParser.Parse(url).Pid);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://example.com/startgame/hk4e_cn")]
    [InlineData("not a url")]
    public void Rejects_non_scheme_input(string? url)
    {
        var request = UrlProtocolParser.Parse(url);
        Assert.Equal(UrlCommand.Unknown, request.Command);
        Assert.Null(request.GameBiz);
    }

    [Fact]
    public void Unknown_command_keeps_game_biz()
    {
        var request = UrlProtocolParser.Parse("starward://somethingelse/nap_cn");
        Assert.Equal(UrlCommand.Unknown, request.Command);
        Assert.Equal(GameBiz.nap_cn, request.GameBiz!.Value);
    }

    [Fact]
    public void Query_is_decoded_and_first_value_wins()
    {
        var parsed = UrlProtocolParser.ParseQuery("?a=1&a=2&b=x%20y");
        Assert.Equal("1", parsed["a"]);
        Assert.Equal("x y", parsed["b"]);
    }
}
