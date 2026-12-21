using Starward.Core;
using Starward.Linux.Games;
using Starward.Linux.Registry;
using Xunit;

namespace Starward.Tests.Games;

/// <summary>
/// 负责：锁定新前缀的目录名，以及启动与注册表使用同一个目录名。
/// 不负责：旧商店 ID 目录的迁移（按约定不迁移）。
/// </summary>
public sealed class GamePrefixNameTests
{
    [Theory]
    [InlineData("hk4e_cn", "hk4e_cn")]
    [InlineData("hk4e_bilibili", "hk4e_cn")]
    [InlineData("hk4e_global", "hk4e_global")]
    [InlineData("hkrpg_cn", "hkrpg_cn")]
    [InlineData("hkrpg_bilibili", "hkrpg_cn")]
    [InlineData("hkrpg_global", "hkrpg_global")]
    [InlineData("nap_cn", "nap_cn")]
    [InlineData("nap_bilibili", "nap_cn")]
    [InlineData("nap_global", "nap_global")]
    [InlineData("bh3_cn", "bh3_cn")]
    [InlineData("bh3_global", "bh3_global")]
    [InlineData("bh3_jp", "bh3_tw")]
    [InlineData("bh3_asia", "bh3_tw")]
    [InlineData("bh3_kr", "bh3_kr")]
    [InlineData("bh3_os", "bh3_overseas")]
    [InlineData("hyg_cn", "hyg_cn")]
    [InlineData("hyg_global", "hyg_global")]
    public void Maps_game_biz_to_readable_prefix_folder(string gameBiz, string expected)
    {
        Assert.Equal(expected, GamePrefixName.For(new GameBiz(gameBiz)));
    }

    [Fact]
    public void Registry_backed_games_use_the_registry_prefix_folder()
    {
        string[] gameBizValues =
        [
            GameBiz.hk4e_cn, GameBiz.hk4e_bilibili, GameBiz.hk4e_global,
            GameBiz.hkrpg_cn, GameBiz.hkrpg_bilibili, GameBiz.hkrpg_global,
            GameBiz.nap_cn, GameBiz.nap_bilibili, GameBiz.nap_global,
            GameBiz.bh3_cn, GameBiz.bh3_global, GameBiz.bh3_jp, GameBiz.bh3_asia, GameBiz.bh3_kr, GameBiz.bh3_os,
        ];

        foreach (string value in gameBizValues)
        {
            var gameBiz = new GameBiz(value);
            string registryKey = gameBiz.GetGameRegistryKey();
            Assert.NotEqual("HKEY_CURRENT_USER", registryKey);
            Assert.True(GameRegistryKeys.TryGetPrefixFolder(LinuxRegistry.RelativeKey(registryKey), out string folder));
            Assert.Equal(folder, GamePrefixName.For(gameBiz));
        }
    }

    [Fact]
    public void Unknown_game_biz_falls_back_to_its_own_value()
    {
        Assert.Equal("future_game", GamePrefixName.For(new GameBiz("future_game")));
    }

    [Fact]
    public void Empty_game_biz_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => GamePrefixName.For(new GameBiz("")));
    }
}
