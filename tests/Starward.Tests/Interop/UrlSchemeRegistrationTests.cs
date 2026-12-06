using System;
using System.IO;
using Starward.Linux.Interop;
using Xunit;

namespace Starward.Linux.Tests.Interop;

public class UrlSchemeRegistrationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "starward-url-" + Guid.NewGuid().ToString("N")[..8]);
    private readonly string _dataHome;
    private readonly string _configHome;

    public UrlSchemeRegistrationTests()
    {
        _dataHome = Path.Combine(_root, "data");
        _configHome = Path.Combine(_root, "config");
        Directory.CreateDirectory(_dataHome);
        Directory.CreateDirectory(_configHome);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    [Fact]
    public void Desktop_entry_declares_both_schemes()
    {
        var entry = UrlSchemeRegistration.BuildDesktopEntry("/usr/bin/starward");
        Assert.Contains("Exec=/usr/bin/starward %u", entry);
        Assert.Contains("x-scheme-handler/starward;", entry);
        Assert.Contains("x-scheme-handler/starward-hyp-login;", entry);
        Assert.Contains("Type=Application", entry);
    }

    [Fact]
    public void Install_writes_entry_and_default_handler()
    {
        var registration = new UrlSchemeRegistration(_dataHome, _configHome);
        registration.Install("/opt/Starward/Starward.LinuxApp");

        Assert.True(File.Exists(registration.DesktopFilePath));
        var mimeApps = File.ReadAllText(registration.MimeAppsPath);
        Assert.Contains("[Default Applications]", mimeApps);
        Assert.Contains("x-scheme-handler/starward=com.starward.linux.desktop", mimeApps);
    }

    [Fact]
    public void Install_preserves_unrelated_entries()
    {
        var mimeAppsPath = Path.Combine(_configHome, "mimeapps.list");
        File.WriteAllText(mimeAppsPath, """
            [Default Applications]
            text/html=firefox.desktop
            x-scheme-handler/http=firefox.desktop

            [Added Associations]
            image/png=org.gnome.Loupe.desktop;
            """);

        new UrlSchemeRegistration(_dataHome, _configHome).Install("/usr/bin/starward");

        var mimeApps = File.ReadAllText(mimeAppsPath);
        Assert.Contains("text/html=firefox.desktop", mimeApps);
        Assert.Contains("x-scheme-handler/http=firefox.desktop", mimeApps);
        Assert.Contains("[Added Associations]", mimeApps);
        Assert.Contains("image/png=org.gnome.Loupe.desktop;", mimeApps);
        Assert.Contains("x-scheme-handler/starward=com.starward.linux.desktop", mimeApps);
    }

    [Fact]
    public void Uninstall_removes_files_and_entries()
    {
        var registration = new UrlSchemeRegistration(_dataHome, _configHome);
        registration.Install("/usr/bin/starward");
        registration.Uninstall();

        Assert.False(File.Exists(registration.DesktopFilePath));
        Assert.DoesNotContain("x-scheme-handler/starward=", File.ReadAllText(registration.MimeAppsPath));
    }

    [Fact]
    public void Merge_replaces_existing_own_line()
    {
        var merged = UrlSchemeRegistration.MergeMimeApps("""
            [Default Applications]
            x-scheme-handler/starward=old-handler.desktop
            """, "com.starward.linux.desktop");

        Assert.Contains("x-scheme-handler/starward=com.starward.linux.desktop", merged);
        Assert.DoesNotContain("old-handler.desktop", merged);
    }
}
