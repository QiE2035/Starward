using Starward.Linux.Registry;
using Xunit;

namespace Starward.Tests.Registry;

public sealed class WineRegistryFileTests
{
    private const string Sample = """
WINE REGISTRY Version 2
;; All keys relative to \\User\\S-1-5-21-0-0-0-1000

#arch=win64

[Software\\miHoYoSDK] 1700000000
#time=1db12345
"MIHOYOSDK_ADL_PROD_CN_h3123967166"=hex:01,02,03,04,\
  05,06
"App_LastUserID_h2841727341"=dword:0000002a
"Name"="\x5f20\x4e09"

[Software\\miHoYo\\Genshin Impact] 1700000001
#time=1db12346
"GENERAL_DATA_h2389025596"="{\"uid\":100000001}"

""";

    [Fact]
    public void Parses_sections_and_values()
    {
        var file = WineRegistryFile.Parse(Sample);

        Assert.Equal(2, file.Sections.Count);
        var sdk = file.FindSection(@"Software\miHoYoSDK");
        Assert.NotNull(sdk);
        Assert.Equal(1700000000u.ToString(), sdk!.HeaderSuffix.Trim());
        Assert.Equal(0x2au, file.GetDWord(@"Software\miHoYoSDK", "App_LastUserID_h2841727341"));
        Assert.Equal(new byte[] { 1, 2, 3, 4, 5, 6 }, file.GetBinary(@"Software\miHoYoSDK", "MIHOYOSDK_ADL_PROD_CN_h3123967166"));
        Assert.Equal("张三", file.GetString(@"Software\miHoYoSDK", "Name"));
        Assert.Equal("{\"uid\":100000001}", file.GetString(@"Software\miHoYo\Genshin Impact", "GENERAL_DATA_h2389025596"));
    }

    [Fact]
    public void Unchanged_file_round_trips_exactly()
    {
        var file = WineRegistryFile.Parse(Sample);
        Assert.Equal(Sample, file.Serialize());
    }

    [Fact]
    public void Modified_section_is_regenerated_and_other_sections_are_untouched()
    {
        var file = WineRegistryFile.Parse(Sample);
        file.SetString(@"Software\miHoYoSDK", "Name", "李四");

        var text = file.Serialize();
        var reparsed = WineRegistryFile.Parse(text);

        Assert.Equal("李四", reparsed.GetString(@"Software\miHoYoSDK", "Name"));
        Assert.Equal("{\"uid\":100000001}", reparsed.GetString(@"Software\miHoYo\Genshin Impact", "GENERAL_DATA_h2389025596"));
        Assert.Contains("[Software\\\\miHoYo\\\\Genshin Impact] 1700000001", text, StringComparison.Ordinal);
        Assert.Contains("#time=1db12345", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Adds_new_section_at_end()
    {
        var file = WineRegistryFile.Parse(Sample);
        file.SetDWord(@"Software\miHoYo\ZenlessZoneZero", "App_LastUserID_h2841727341", 7);

        var text = file.Serialize();
        var reparsed = WineRegistryFile.Parse(text);

        Assert.Equal(3u, (uint)reparsed.Sections.Count);
        Assert.Equal(7u, reparsed.GetDWord(@"Software\miHoYo\ZenlessZoneZero", "App_LastUserID_h2841727341"));
        Assert.EndsWith("\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Replaces_section_raw_text_for_account_snapshots()
    {
        var snapshot = """
[Software\\miHoYoSDK] 1700000999
#time=1db99999
"App_LastUserID_h2841727341"=dword:00000063

""";
        var file = WineRegistryFile.Parse(Sample);
        file.ReplaceSectionRaw(@"Software\miHoYoSDK", snapshot);

        var reparsed = WineRegistryFile.Parse(file.Serialize());
        Assert.Equal(0x63u, reparsed.GetDWord(@"Software\miHoYoSDK", "App_LastUserID_h2841727341"));
        Assert.Equal(1700000999u.ToString(), reparsed.FindSection(@"Software\miHoYoSDK")!.HeaderSuffix.Trim());
    }

    [Fact]
    public void Saves_atomically_and_keeps_backup()
    {
        var directory = Path.Combine(Path.GetTempPath(), "starward-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "user.reg");
            File.WriteAllText(path, Sample);

            var file = WineRegistryFile.Load(path);
            file.SetString(@"Software\miHoYoSDK", "Name", "王五");
            file.Save(path);

            Assert.True(File.Exists(path + ".bak"));
            var reloaded = WineRegistryFile.Load(path);
            Assert.Equal("王五", reloaded.GetString(@"Software\miHoYoSDK", "Name"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Rejects_text_without_the_requested_section()
    {
        var file = WineRegistryFile.Parse(Sample);
        Assert.Throws<ArgumentException>(() => file.ReplaceSectionRaw(@"Software\Nope", "[Software\\Other] 1\n\"x\"=dword:00000001\n"));
    }

    /// <summary>
    /// A prefix directory only Proton may create. This writer used to call <c>Directory.CreateDirectory</c>,
    /// which left a bare <c>pfx/user.reg</c> behind and made Proton treat the prefix as half built (F86).
    /// </summary>
    [Fact]
    public void Saving_refuses_to_create_a_missing_directory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "starward-missing-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(directory, "pfx", "user.reg");
        try
        {
            var file = WineRegistryFile.Parse(Sample);
            file.SetString(@"Software\miHoYoSDK", "Name", "王五");

            var error = Assert.Throws<DirectoryNotFoundException>(() => file.Save(path));

            Assert.Contains("created by Proton", error.Message);
            Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
