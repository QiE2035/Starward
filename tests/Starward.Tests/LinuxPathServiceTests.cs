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
        Assert.Equal("/media/usb/starward/prefixes/hk4e_cn-cn", paths.PrefixDirectory("hk4e_cn", "cn"));
    }

    [Fact]
    public void Prefix_directory_sanitizes_ids()
    {
        var paths = new LinuxPathService(home: "/home/tester");
        Assert.Equal("/home/tester/.local/share/Starward/prefixes/hk4e_cn-cn", paths.PrefixDirectory("hk4e_cn", "cn"));
        Assert.Equal("/home/tester/.local/share/Starward/prefixes/.._a_b-c_d", paths.PrefixDirectory("../a b", "c/d"));
    }
}
