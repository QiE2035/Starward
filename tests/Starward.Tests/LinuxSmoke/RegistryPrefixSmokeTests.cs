using System;
using System.IO;
using Starward.Linux.Registry;
using Xunit;
using Xunit.Abstractions;

namespace Starward.Tests.LinuxSmoke;

/// <summary>
/// Prints what the registry layer actually writes for an international client, so the file that receives a
/// setting can be read by eye instead of trusted. Category=LinuxSmoke: it still runs on the default path but
/// its value is the log line, not the assertion.
/// </summary>
[Trait("Category", "LinuxSmoke")]
[Collection("registry")]
public class RegistryPrefixSmokeTests : IDisposable
{
    private readonly ITestOutputHelper _output;

    private readonly string _root;

    public RegistryPrefixSmokeTests(ITestOutputHelper output)
    {
        _output = output;
        _root = Path.Combine(Path.GetTempPath(), "starward-smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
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


    [Fact]
    public void An_international_client_setting_lands_in_that_clients_user_reg()
    {
        string key = @"HKEY_CURRENT_USER\Software\miHoYo\Genshin Impact";
        string prefix = Path.Combine(_root, "prefixes", "hk4e_global", "pfx");
        Directory.CreateDirectory(Path.Combine(prefix, "drive_c"));
        File.WriteAllText(Path.Combine(prefix, "system.reg"), "WINE REGISTRY Version 2\n");
        File.WriteAllText(Path.Combine(prefix, "user.reg"), "WINE REGISTRY Version 2\n");

        LinuxRegistry.SetValue(key, "GraphicsQuality", 4);
        LinuxRegistry.SetValue(key, "InstallPath", @"C:\Games\Genshin Impact\Genshin Impact Game");

        string userReg = Path.Combine(prefix, "user.reg");
        string appHive = Path.Combine(_root, "user.reg");

        _output.WriteLine($"root            : {_root}");
        _output.WriteLine($"key             : {key}");
        _output.WriteLine($"written to      : {userReg}  (exists: {File.Exists(userReg)})");
        _output.WriteLine($"app hive        : {appHive}  (exists: {File.Exists(appHive)})");
        _output.WriteLine($"read back       : GraphicsQuality={LinuxRegistry.GetValue(key, "GraphicsQuality")}");
        _output.WriteLine("--- user.reg ---");
        _output.WriteLine(File.ReadAllText(userReg));

        Assert.True(File.Exists(userReg));
        Assert.False(File.Exists(appHive));
        Assert.Equal(4, LinuxRegistry.GetValue(key, "GraphicsQuality"));
    }
}
