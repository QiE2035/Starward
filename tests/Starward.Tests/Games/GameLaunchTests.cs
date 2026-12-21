using Starward.Core;
using Starward.Linux;
using Xunit;
using Starward.Linux.Games;

namespace Starward.Tests.Games;

/// <summary>
/// 覆盖上游「参数字符串 → argv」这一档转换。上游拼参数用的是 Windows 口径（双引号包住空格），
/// proton 要的是真正的 argv，拆错一个参数游戏就会拿到垃圾启动项。
/// </summary>
public sealed class GameLaunchTests
{
    [Fact]
    public void SplitsPlainArgumentsOnWhitespace()
    {
        Assert.Equal(["-arg1", "-arg2"], GameLaunchService.SplitArguments("  -arg1   -arg2 "));
    }

    [Fact]
    public void KeepsQuotedSegmentTogether()
    {
        Assert.Equal(["-platform_type", "Bilibili", "-path", "/home/u/Games/hk4e cn"], GameLaunchService.SplitArguments("-platform_type Bilibili -path \"/home/u/Games/hk4e cn\""));
    }

    [Fact]
    public void EmptyInputGivesEmptyList()
    {
        Assert.Empty(GameLaunchService.SplitArguments(null));
        Assert.Empty(GameLaunchService.SplitArguments("   "));
    }

    [Fact]
    public void Prefix_directory_uses_readable_game_biz_names()
    {
        string root = Path.Combine(Path.GetTempPath(), "starward-launch-" + Guid.NewGuid().ToString("N"));
        var service = new GameLaunchService(new LinuxPathService(portableRoot: root));

        Assert.Equal(Path.Combine(root, "prefixes", "hk4e_cn"), service.ResolvePrefixDirectory(GameBiz.hk4e_cn));
        Assert.Equal(Path.Combine(root, "prefixes", "hk4e_cn"), service.ResolvePrefixDirectory(GameBiz.hk4e_bilibili));
        Assert.Equal(Path.Combine(root, "prefixes", "nap_cn"), service.ResolvePrefixDirectory(GameBiz.nap_cn));
        Assert.Equal(Path.Combine(root, "prefixes", "hyg_global@hud"), service.ResolvePrefixDirectory(GameBiz.hyg_global, "hud"));
    }
}
