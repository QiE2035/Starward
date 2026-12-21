using Starward.Linux.Interop;
using Xunit;

namespace Starward.Tests.Interop;

public sealed class UrlSchemeArgumentsTests
{
    [Theory]
    [InlineData("starward-hyp-login://thirdLogin?token=abc", "starward-hyp-login://thirdLogin?token=abc")]
    [InlineData("/opt/starward/Starward starward://startgame/hk4e_cn", "starward://startgame/hk4e_cn")]
    [InlineData("\"/opt/starward/Starward\" \"starward-hyp-login://callback?login_ticket=x\"", "starward-hyp-login://callback?login_ticket=x")]
    [InlineData("--hide starward://playtime/hk4e_cn?pid=1", "starward://playtime/hk4e_cn?pid=1")]
    public void Finds_protocol_url_in_command_line(string commandLine, string expected)
    {
        Assert.True(UrlSchemeArguments.TryGetUrl(commandLine, out string url));
        Assert.Equal(expected, url);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/opt/starward/Starward --hide")]
    [InlineData("https://example.com/starward://")]
    public void Ignores_arguments_without_registered_scheme(string? commandLine)
    {
        Assert.False(UrlSchemeArguments.TryGetUrl(commandLine, out string url));
        Assert.Equal("", url);
    }
}
