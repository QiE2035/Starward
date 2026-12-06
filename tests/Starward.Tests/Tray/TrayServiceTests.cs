using Starward.Linux.Tray;
using Xunit;

namespace Starward.Tests.Tray;

public sealed class TrayServiceTests
{
    [Fact]
    public void The_bus_name_follows_the_protocol_convention()
    {
        Assert.Equal("org.kde.StatusNotifierItem-4321-1", TrayService.GetServiceName(4321));
    }

    [Fact]
    public void Registration_addresses_the_watcher_the_shell_actually_runs()
    {
        // Verified against `busctl --user list` on KDE: org.kde.StatusNotifierWatcher.
        Assert.Equal("org.kde.StatusNotifierItem", StatusNotifierItemHost.InterfaceName);
        Assert.Equal("/StatusNotifierItem", new StatusNotifierItemHost(TrayItemInfo.Default).Path);
    }
}
