using Starward.Linux;
using Xunit;

namespace Starward.Tests;

public sealed class LinuxPathServiceTests
{
    [Fact]
    public void Resolves_xdg_directories()
    {
        var paths = new LinuxPathService(
            dataHome: "/tmp/xdg-data",
            cacheHome: "/tmp/xdg-cache",
            configHome: "/tmp/xdg-config",
            home: "/home/tester");

        Assert.Equal("/tmp/xdg-data/Starward", paths.DataDirectory);
        Assert.Equal("/tmp/xdg-cache/Starward", paths.CacheDirectory);
        Assert.Equal("/tmp/xdg-config/Starward", paths.ConfigDirectory);
        Assert.Equal("/tmp/xdg-data/Starward/StarwardDatabase.db", paths.DatabasePath);
    }

    [Fact]
    public void Falls_back_to_home_directories()
    {
        var paths = new LinuxPathService(home: "/home/tester");
        Assert.Equal("/home/tester/.local/share/Starward", paths.DataDirectory);
        Assert.Equal("/home/tester/.cache/Starward", paths.CacheDirectory);
        Assert.Equal("/home/tester/.config/Starward", paths.ConfigDirectory);
    }

    [Fact]
    public void Portable_mode_uses_one_root()
    {
        var paths = new LinuxPathService(home: "/home/tester", portableRoot: "/media/usb/starward");

        Assert.Equal("/media/usb/starward", paths.DataDirectory);
        Assert.Equal("/media/usb/starward/cache", paths.CacheDirectory);
        Assert.Equal("/media/usb/starward", paths.ConfigDirectory);
        Assert.Equal("/media/usb/starward/prefixes/hk4e_cn", paths.PrefixDirectory("hk4e_cn"));
    }

    [Fact]
    public void Prefix_directory_is_one_per_game_with_optional_profile()
    {
        var paths = new LinuxPathService(home: "/home/tester");

        // The isolation unit is a game: switching server does not create a new prefix.
        Assert.Equal("/home/tester/.local/share/Starward/prefixes/hk4e_cn", paths.PrefixDirectory("hk4e_cn"));
        Assert.Equal("/home/tester/.local/share/Starward/prefixes/hk4e_cn@hud", paths.PrefixDirectory("hk4e_cn", "hud"));
        Assert.Equal("/home/tester/.local/share/Starward/prefixes/.._a_b@c_d", paths.PrefixDirectory("../a b", "c/d"));
    }
}
