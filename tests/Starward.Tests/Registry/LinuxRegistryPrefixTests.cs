using System;
using System.IO;
using Starward.Linux.Registry;
using Xunit;

namespace Starward.Tests.Registry;

/// <summary>
/// Defect regression: the client registry keys upstream reads are international as well as Chinese, and
/// each one must land in its own Wine prefix. A key with no mapping has to fail loudly — writing it into
/// the application hive looks like it worked and the game then reads its default.
/// </summary>
[Collection("registry")]
public class LinuxRegistryPrefixTests : IDisposable
{
    private const string GenshinKey = @"HKEY_CURRENT_USER\Software\miHoYo\原神";

    private readonly string _root;

    public LinuxRegistryPrefixTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "starward-prefix-" + Guid.NewGuid().ToString("N"));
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

    private string AppFile => Path.Combine(_root, "user.reg");


    /// <summary>A prefix the way Proton leaves it: <c>system.reg</c> and <c>drive_c</c> next to <c>user.reg</c>.</summary>
    private string CreatePrefix(string folder)
    {
        string prefix = Path.Combine(_root, "prefixes", folder, "pfx");
        Directory.CreateDirectory(Path.Combine(prefix, "drive_c"));
        File.WriteAllText(Path.Combine(prefix, "system.reg"), "WINE REGISTRY Version 2\n");
        File.WriteAllText(Path.Combine(prefix, "user.reg"), "WINE REGISTRY Version 2\n");
        return prefix;
    }


    [Theory]
    [InlineData(@"HKEY_CURRENT_USER\Software\miHoYo\Genshin Impact", "hk4e_global")]
    [InlineData(@"HKEY_CURRENT_USER\Software\Cognosphere\Star Rail", "hkrpg_global")]
    [InlineData(@"HKEY_CURRENT_USER\Software\miHoYo\ZenlessZoneZero", "nap_global")]
    [InlineData(@"HKEY_CURRENT_USER\Software\miHoYo\Honkai Impact 3", "bh3_overseas")]
    [InlineData(@"HKEY_CURRENT_USER\Software\miHoYo\Honkai Impact 3rd", "bh3_global")]
    [InlineData(@"HKEY_CURRENT_USER\Software\miHoYo\붕괴3rd", "bh3_kr")]
    [InlineData(@"HKEY_CURRENT_USER\Software\miHoYo\崩壊3rd", "bh3_tw")]
    [InlineData(@"HKEY_CURRENT_USER\Software\miHoYo\云·原神", "hk4e_cloud")]
    [InlineData(@"HKEY_CURRENT_USER\Software\Cognosphere\HYP\1_0", "hyp_global")]
    [InlineData(@"HKEY_CURRENT_USER\SOFTWARE\miHoYo\HYP\1_1", "hyp_cn")]
    public void Every_client_key_writes_into_its_own_prefix(string key, string folder)
    {
        string prefix = CreatePrefix(folder);

        LinuxRegistry.SetValue(key, "Screenmanager Resolution Width_h182942802", 2560);

        string prefixFile = Path.Combine(prefix, "user.reg");
        Assert.Equal(2560u, WineRegistryFile.Load(prefixFile)
            .GetDWord(key[key.IndexOf(@"Software", StringComparison.OrdinalIgnoreCase)..], "Screenmanager Resolution Width_h182942802")!.Value);
        Assert.Equal(2560, LinuxRegistry.GetValue(key, "Screenmanager Resolution Width_h182942802", 0));
        Assert.False(File.Exists(AppFile), "游戏键不该创建应用 hive");
    }


    [Fact]
    public void A_subkey_of_a_client_key_stays_in_that_clients_prefix()
    {
        string prefix = CreatePrefix("hk4e_global");

        LinuxRegistry.SetValue($@"{GenshinKey.Replace("原神", "Genshin Impact")}\Graphics", "Fps", 120);

        Assert.Equal(120u, WineRegistryFile.Load(Path.Combine(prefix, "user.reg"))
            .GetDWord(@"Software\miHoYo\Genshin Impact\Graphics", "Fps")!.Value);
        Assert.False(File.Exists(AppFile));
    }


    [Fact]
    public void An_unmapped_game_key_throws_instead_of_writing_the_app_hive()
    {
        var write = Assert.Throws<RegistryKeyNotMappedException>(
            () => LinuxRegistry.SetValue(@"HKEY_CURRENT_USER\Software\miHoYo\Not A Game", "HDR", 1));
        Assert.Equal(@"HKEY_CURRENT_USER\Software\miHoYo\Not A Game", write.KeyName);

        Assert.Throws<RegistryKeyNotMappedException>(
            () => LinuxRegistry.GetValue(@"HKEY_CURRENT_USER\Software\Cognosphere\Unknown\1_0", "HDR", null));
        Assert.Throws<RegistryKeyNotMappedException>(
            () => LinuxRegistry.CreateSubKey(@"HKEY_CURRENT_USER\Software\Cognosphere\Unknown"));

        Assert.False(File.Exists(AppFile), "未映射的游戏键不能落进应用 hive");
    }


    [Fact]
    public void Application_keys_still_use_the_app_hive()
    {
        LinuxRegistry.SetValue(@"HKEY_CURRENT_USER\Software\Starward", "Language", "zh-CN");
        // miHoYoSDK 是应用自己的指纹键，不是 miHoYo\ 下面的游戏键
        LinuxRegistry.SetValue(@"HKEY_CURRENT_USER\Software\miHoYoSDK", "Name", "王五");

        Assert.Equal("zh-CN", LinuxRegistry.GetValue(@"HKEY_CURRENT_USER\Software\Starward", "Language", null));
        Assert.Equal("王五", WineRegistryFile.Load(AppFile).GetString(@"Software\miHoYoSDK", "Name"));
    }


    [Fact]
    public void Writing_into_a_prefix_proton_has_not_built_throws_and_creates_nothing()
    {
        string prefix = Path.Combine(_root, "prefixes", "hk4e_global", "pfx");

        var error = Assert.Throws<WinePrefixNotInitializedException>(
            () => LinuxRegistry.SetValue(@"HKEY_CURRENT_USER\Software\miHoYo\Genshin Impact", "HDR", 1));

        Assert.Equal(prefix, error.PrefixDirectory);
        Assert.False(Directory.Exists(prefix), "注册表层不能创建 pfx 目录");
        Assert.False(File.Exists(Path.Combine(_root, "prefixes", "hk4e_global", "user.reg")));
    }


    [Fact]
    public void A_half_built_prefix_with_only_user_reg_is_refused()
    {
        // 本机 prefixes/hk4e_cn/pfx 就是这个状态：只有 user.reg，没有 system.reg 和 drive_c
        string prefix = Path.Combine(_root, "prefixes", "hk4e_cn", "pfx");
        Directory.CreateDirectory(prefix);
        string file = Path.Combine(prefix, "user.reg");
        File.WriteAllText(file, """
            WINE REGISTRY Version 2

            [Software\\miHoYo\\\x539f\x795e]
            "HDR"=dword:00000001
            """);

        Assert.Throws<WinePrefixNotInitializedException>(() => LinuxRegistry.SetValue(GenshinKey, "HDR", 0));
        Assert.Throws<WinePrefixNotInitializedException>(() => LinuxRegistry.CreateSubKey(GenshinKey));

        // 半个前缀没被改动
        Assert.Equal(1u, WineRegistryFile.Load(file).GetDWord(@"Software\miHoYo\原神", "HDR")!.Value);
        Assert.Null(LinuxRegistry.GetValue(GenshinKey, "Language", null));
    }


    [Fact]
    public void Reads_of_a_client_without_a_prefix_use_the_default()
    {
        // 没装过的游戏要能把设置页渲染出来，读取不能抛
        Assert.Null(LinuxRegistry.GetValue(@"HKEY_CURRENT_USER\Software\miHoYo\ZenlessZoneZero", "HDR", null));
        Assert.Equal(0, LinuxRegistry.GetValue(@"HKEY_CURRENT_USER\Software\Cognosphere\Star Rail", "Fps", 0));
    }
}
