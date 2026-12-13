using System;
using System.IO;
using System.Linq;
using System.Text;
using Starward.Linux.Registry;
using Xunit;

namespace Starward.Tests.Registry;

/// <summary>
/// The registry seam upstream reads through: game keys land in the prefix's <c>user.reg</c>, application keys
/// in the app hive. Each case builds a throwaway data root, so no prefix and no game is involved.
/// </summary>
[Collection("registry")]
public class LinuxRegistryTests : IDisposable
{
    private const string GenshinKey = @"HKEY_CURRENT_USER\Software\miHoYo\原神";

    private const string SettingsKey = @"HKEY_CURRENT_USER\Software\Starward";

    private readonly string _root;

    public LinuxRegistryTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "starward-registry-" + Guid.NewGuid().ToString("N"));
        string prefix = Path.Combine(_root, "prefixes", "hk4e_cn", "pfx");
        Directory.CreateDirectory(Path.Combine(prefix, "drive_c"));
        File.WriteAllText(Path.Combine(prefix, "system.reg"), "WINE REGISTRY Version 2\n");
        File.WriteAllText(PrefixFile, """
            WINE REGISTRY Version 2
            ;; All keys relative to \\User\\S-1-5-21-0-0-0-1000

            [Software\\miHoYo\\\x539f\x795e] 1795560444
            #time=1d9c4a2b3c4d5e6
            "GENERAL_DATA_h2389025596"="{\"width\":1920}"
            "Screenmanager Resolution Width_h182942802"=dword:00000780
            """, new UTF8Encoding(false));
        LinuxRegistry.RootOverride = _root;
    }

    public void Dispose()
    {
        LinuxRegistry.RootOverride = null;
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private string PrefixFile => Path.Combine(_root, "prefixes", "hk4e_cn", "pfx", "user.reg");

    private string AppFile => Path.Combine(_root, "user.reg");


    [Fact]
    public void Reads_dword_and_string_from_the_prefix()
    {
        Assert.Equal(1920, LinuxRegistry.GetValue(GenshinKey, "Screenmanager Resolution Width_h182942802", null));
        Assert.Equal("{\"width\":1920}", LinuxRegistry.GetValue(GenshinKey, "GENERAL_DATA_h2389025596", null));
    }

    [Fact]
    public void Missing_value_and_missing_hive_read_as_the_default()
    {
        Assert.Equal(0, LinuxRegistry.GetValue(GenshinKey, "Nope", 0));
        Assert.Null(LinuxRegistry.GetValue(@"HKEY_CURRENT_USER\Software\miHoYo\绝区零", "Nope", null));
        Assert.Null(LinuxRegistry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DEVICEMAP\VIDEO", "Nope", null));
    }

    [Fact]
    public void Writes_dword_binary_and_string_into_the_prefix()
    {
        LinuxRegistry.SetValue(GenshinKey, "WINDOWS_HDR_ON_h3132281285", 1);
        LinuxRegistry.SetValue(GenshinKey, "GraphicsSettings_Model_h2986158309", Encoding.UTF8.GetBytes("{\"fps\":60}\0"));
        LinuxRegistry.SetValue(GenshinKey, "Language", "zh-cn");

        var reloaded = WineRegistryFile.Load(PrefixFile);
        Assert.Equal(1u, reloaded.GetDWord(@"Software\miHoYo\原神", "WINDOWS_HDR_ON_h3132281285"));
        Assert.Equal("{\"fps\":60}\0", Encoding.UTF8.GetString(reloaded.GetBinary(@"Software\miHoYo\原神", "GraphicsSettings_Model_h2986158309")!));
        Assert.Equal("zh-cn", reloaded.GetString(@"Software\miHoYo\原神", "Language"));


        // Round trip through the same entry points upstream calls.
        Assert.Equal(1, LinuxRegistry.GetValue(GenshinKey, "WINDOWS_HDR_ON_h3132281285", 0));
        Assert.Equal("zh-cn", LinuxRegistry.GetValue(GenshinKey, "Language", null));
    }

    [Fact]
    public void Application_keys_go_to_the_app_hive()
    {
        using (var key = LinuxRegistry.CurrentUser.CreateSubKey(@"Software\Starward"))
        {
            key.SetValue("Language", "zh-CN", Microsoft.Win32.RegistryValueKind.String);
            key.SetValue("UserDataFolder", "/tmp/data");
        }

        Assert.True(File.Exists(AppFile));
        Assert.Equal("zh-CN", LinuxRegistry.GetValue(SettingsKey, "Language", null));
        Assert.Equal("/tmp/data", LinuxRegistry.GetValue(SettingsKey, "UserDataFolder", null));

        using var reopened = LinuxRegistry.CurrentUser.OpenSubKey(@"Software\Starward");
        Assert.NotNull(reopened);
        Assert.Contains("Language", reopened!.GetValueNames());
        Assert.True(reopened.DeleteValue("Language"));
        Assert.False(reopened.DeleteValue("Language"));
        Assert.Null(LinuxRegistry.GetValue(SettingsKey, "Language", null));
    }

    [Fact]
    public void Subkey_names_are_listed_from_the_file()
    {
        LinuxRegistry.SetValue(@"HKEY_CURRENT_USER\Software\miHoYo\原神\left", "a", 1);
        LinuxRegistry.SetValue(@"HKEY_CURRENT_USER\Software\miHoYo\原神\right", "a", 1);

        using var key = LinuxRegistry.CurrentUser.OpenSubKey(@"Software\miHoYo\原神");
        Assert.NotNull(key);
        var names = key!.GetSubKeyNames();

        Assert.Contains("left", names);
        Assert.Contains("right", names);
        Assert.DoesNotContain("miHoYo", names);
    }

    [Fact]
    public void Deleting_a_key_tree_drops_it_and_its_children()
    {
        using var key = LinuxRegistry.CurrentUser.CreateSubKey(@"Software\Classes\Starward");
        key.SetValue("URL Protocol", "");
        LinuxRegistry.SetValue(@"HKEY_CURRENT_USER\Software\Classes\Starward\shell\open\command", "", "\"starward\" %1");

        Assert.True(key.DeleteSubKeyTree("shell"), string.Join("\n", WineRegistryFile.Load(AppFile).Sections.Select(x => "[" + x.Key + "]")));

        var reloaded = WineRegistryFile.Load(AppFile);
        Assert.NotNull(reloaded.FindSection(@"Software\Classes\Starward"));
        Assert.Null(reloaded.FindSection(@"Software\Classes\Starward\shell\open\command"));
        Assert.DoesNotContain(reloaded.Sections, section => section.Key.Contains("shell", StringComparison.Ordinal));

        Assert.True(key.DeleteSubKeyTree("Nope", throwOnMissingSubKey: false) is false);
    }
}
