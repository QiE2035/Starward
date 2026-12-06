using Starward.Linux.Games;
using Xunit;

namespace Starward.Tests.Games;

public sealed class GameConfigIniTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sw-ini-" + Guid.NewGuid().ToString("N"));

    public GameConfigIniTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // best effort
        }
    }

    private string Write(string content)
    {
        var path = Path.Combine(_folder, "config.ini");
        File.WriteAllText(path, content);
        return path;
    }

    [Fact]
    public void Reads_the_channel_of_the_general_section()
    {
        var path = Write("[General]\nchannel=14\ncps=bilibili\nsub_channel=0\n");

        Assert.Equal(14, GameConfigIni.ReadChannel(path));
        Assert.Equal("bilibili", GameConfigIni.ReadValue(path, "General", "cps"));
    }

    [Fact]
    public void Switches_region_by_rewriting_exactly_one_line()
    {
        var original = "[General]\nchannel=14\ncps=bilibili\nsub_channel=0\ngame_version=7.2.0\ndownloading_mode=\n\n[Plugins]\nplugin_0=BLPlatform64\n";
        var path = Write(original);

        var change = GameConfigIni.SetChannel(path, 1);

        Assert.Equal(14, change.OldChannel);
        Assert.Equal(1, change.NewChannel);
        var expected = original.Replace("channel=14", "channel=1");
        Assert.Equal(expected, File.ReadAllText(path));
    }

    [Fact]
    public void Keeps_line_endings_and_untouched_bytes()
    {
        var original = "[General]\r\nchannel=1\r\ncps=mihoyo\r\n[Plugins]\r\nplugin_0=x\r\n";
        var path = Write(original);

        GameConfigIni.SetChannel(path, 14);

        Assert.Equal(original.Replace("channel=1", "channel=14"), File.ReadAllText(path));
    }

    [Fact]
    public void Backs_the_original_up_next_to_the_file()
    {
        var original = "[General]\nchannel=1\n";
        var path = Write(original);

        var change = GameConfigIni.SetChannel(path, 14, DateTimeOffset.Parse("2026-12-07T02:30:00+08:00"));

        Assert.NotNull(change.BackupPath);
        Assert.True(File.Exists(change.BackupPath));
        Assert.Equal(original, File.ReadAllText(change.BackupPath!));
        Assert.Contains("20261207023000", change.BackupPath);
    }

    [Fact]
    public void Adds_the_key_when_the_general_section_lacks_one()
    {
        var path = Write("[General]\ncps=mihoyo\n\n[Plugins]\n");

        var change = GameConfigIni.SetChannel(path, 14);

        Assert.Null(change.OldChannel);
        Assert.Equal(14, GameConfigIni.ReadChannel(path));
        Assert.Equal("[General]\nchannel=14\ncps=mihoyo\n\n[Plugins]\n", File.ReadAllText(path));
    }

    [Fact]
    public void Refuses_to_write_without_a_general_section()
    {
        var path = Write("[Plugins]\nplugin_0=x\n");

        Assert.Throws<InvalidDataException>(() => GameConfigIni.SetChannel(path, 14));
    }

    [Fact]
    public void Ignores_a_channel_key_outside_the_general_section()
    {
        var path = Write("[General]\ncps=mihoyo\n[Other]\nchannel=99\n");

        Assert.Null(GameConfigIni.ReadChannel(path));
    }

    [Fact]
    public void A_missing_file_is_reported_through_the_caller()
    {
        Assert.Throws<FileNotFoundException>(() => GameConfigIni.ReadChannel(Path.Combine(_folder, "nope.ini")));
    }
}
