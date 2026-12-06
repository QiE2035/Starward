using System;
using System.IO;
using Starward.Linux.Interop;
using Xunit;

namespace Starward.Tests.Interop;

/// <summary>
/// Each case uses its own <c>XDG_CONFIG_HOME</c>, so the assertions can read back exactly what a session
/// manager would see at login.
/// </summary>
public class AutostartRegistrationTests : IDisposable
{
    private readonly string _configHome = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), "sw-autostart-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_configHome, recursive: true);
        }
        catch (IOException)
        {
        }
    }


    [Fact]
    public void Enabling_writes_a_desktop_entry_under_autostart()
    {
        var registration = new AutostartRegistration(_configHome);
        Assert.False(registration.IsEnabled);

        registration.Enable("/opt/starward/Starward.LinuxApp");

        Assert.True(registration.IsEnabled);
        Assert.Equal(Path.Combine(_configHome, "autostart", "com.starward.linux.desktop"), registration.FilePath);
        string body = File.ReadAllText(registration.FilePath);
        Assert.Contains("[Desktop Entry]", body);
        Assert.Contains("Exec=/opt/starward/Starward.LinuxApp --minimized", body);
        Assert.Contains("X-GNOME-Autostart-enabled=true", body);
    }


    [Fact]
    public void Disabling_removes_the_entry_and_is_idempotent()
    {
        var registration = new AutostartRegistration(_configHome);
        registration.Enable("/opt/starward/Starward.LinuxApp");

        registration.Disable();
        registration.Disable();

        Assert.False(registration.IsEnabled);
        Assert.False(File.Exists(registration.FilePath));
    }


    [Fact]
    public void A_path_with_spaces_is_quoted()
    {
        string body = AutostartRegistration.BuildEntry("/opt/my apps/Starward", minimized: false);

        Assert.Contains("Exec=\"/opt/my apps/Starward\"", body);
        Assert.DoesNotContain("--minimized", body);
    }


    [Fact]
    public void Points_at_reports_whether_the_entry_starts_this_executable()
    {
        var registration = new AutostartRegistration(_configHome);
        registration.Enable("/opt/starward/Starward.LinuxApp");

        Assert.True(registration.PointsAt("/opt/starward/Starward.LinuxApp"));
        Assert.False(registration.PointsAt("/usr/bin/other"));
        Assert.False(new AutostartRegistration(Path.Combine(_configHome, "empty")).PointsAt("/opt/starward/Starward.LinuxApp"));
    }


    [Fact]
    public void The_entry_is_readable_by_the_user_and_nothing_else()
    {
        var registration = new AutostartRegistration(_configHome);
        registration.Enable("/opt/starward/Starward.LinuxApp");

        UnixFileMode mode = File.GetUnixFileMode(registration.FilePath);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, mode);
    }
}
