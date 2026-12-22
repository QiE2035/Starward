using Starward.Core;
using Starward.Linux.Games;
using Xunit;

namespace Starward.Tests.Games;

public sealed class RuntimeChannelSwitchTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sw-channel-" + Guid.NewGuid().ToString("N"));
    private readonly string _installDirectory;
    private readonly string _prefixesRoot;

    public RuntimeChannelSwitchTests()
    {
        _installDirectory = Directory.CreateDirectory(_folder).FullName;
        _prefixesRoot = Path.Combine(_folder, "prefixes");
        Directory.CreateDirectory(_prefixesRoot);
    }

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

    private string WriteConfig(string content)
    {
        string path = Path.Combine(_installDirectory, "config.ini");
        File.WriteAllText(path, content);
        return path;
    }

    private static IReadOnlyList<PrefixProcess> NoProcesses(string _) => [];

    [Fact]
    public void Switches_official_to_bilibili_and_warns_when_sdk_version_is_missing()
    {
        string path = WriteConfig("[General]\nchannel=1\ncps=mihoyo\ngame_version=7.3.0\n");

        var result = RuntimeChannelSwitch.Switch(
            GameBiz.hk4e_cn,
            _installDirectory,
            RuntimeChannelSwitch.BilibiliChannel,
            _prefixesRoot,
            DateTimeOffset.Parse("2026-12-22T14:00:00+08:00"),
            NoProcesses);

        Assert.Equal(1, result.Change.OldChannel);
        Assert.Equal(14, result.Change.NewChannel);
        Assert.True(result.NeedsChannelSdk);
        Assert.Equal("[General]\nchannel=14\ncps=mihoyo\ngame_version=7.3.0\n", File.ReadAllText(path));
        Assert.NotNull(result.Change.BackupPath);
        Assert.True(File.Exists(result.Change.BackupPath));
    }

    [Fact]
    public void Does_not_warn_when_the_client_already_has_sdk_version()
    {
        WriteConfig("[General]\nchannel=1\nsdk_version=5.0.4\n");

        var result = RuntimeChannelSwitch.Switch(
            GameBiz.hk4e_cn,
            _installDirectory,
            RuntimeChannelSwitch.BilibiliChannel,
            _prefixesRoot,
            null,
            NoProcesses);

        Assert.False(result.NeedsChannelSdk);
    }

    [Fact]
    public void Switching_back_to_official_only_rewrites_the_channel_line()
    {
        string original = "[General]\r\nchannel=14\r\ncps=bilibili\r\nsdk_version=5.0.4\r\n[Plugins]\r\nplugin_0=x\r\n";
        string path = WriteConfig(original);

        var result = RuntimeChannelSwitch.Switch(
            GameBiz.hk4e_bilibili,
            _installDirectory,
            RuntimeChannelSwitch.OfficialChannel,
            _prefixesRoot,
            null,
            NoProcesses);

        Assert.False(result.NeedsChannelSdk);
        Assert.Equal(original.Replace("channel=14", "channel=1"), File.ReadAllText(path));
    }

    [Fact]
    public void Refuses_while_a_process_still_uses_the_prefix()
    {
        string path = WriteConfig("[General]\nchannel=1\n");
        string prefix = Path.Combine(_prefixesRoot, "hk4e_cn");
        string? observed = null;
        IReadOnlyList<PrefixProcess> Running(string p)
        {
            observed = p;
            return [new PrefixProcess(123, "/game/YuanShen.exe")];
        }

        var exception = Assert.Throws<InvalidOperationException>(() => RuntimeChannelSwitch.Switch(
            GameBiz.hk4e_cn,
            _installDirectory,
            RuntimeChannelSwitch.BilibiliChannel,
            _prefixesRoot,
            null,
            Running));

        Assert.Contains("正在运行", exception.Message);
        Assert.Equal(prefix, observed);
        Assert.Equal("[General]\nchannel=1\n", File.ReadAllText(path));
        Assert.Empty(Directory.GetFiles(_installDirectory, "*.bak"));
    }

    [Fact]
    public void Refuses_unsupported_games_and_invalid_targets()
    {
        WriteConfig("[General]\nchannel=1\n");

        Assert.Throws<NotSupportedException>(() => RuntimeChannelSwitch.Switch(
            GameBiz.hk4e_global, _installDirectory, 14, _prefixesRoot, null, NoProcesses));
        Assert.Throws<ArgumentOutOfRangeException>(() => RuntimeChannelSwitch.Switch(
            GameBiz.hk4e_cn, _installDirectory, 2, _prefixesRoot, null, NoProcesses));
        Assert.Throws<InvalidOperationException>(() => RuntimeChannelSwitch.Switch(
            GameBiz.hk4e_cn, _installDirectory, 1, _prefixesRoot, null, NoProcesses));
    }

    [Fact]
    public void Reads_missing_or_malformed_channel_without_throwing()
    {
        Assert.Null(RuntimeChannelSwitch.ReadChannel(_installDirectory));
        WriteConfig("[General]\ncps=mihoyo\n");
        Assert.Null(RuntimeChannelSwitch.ReadChannel(_installDirectory));
        WriteConfig("[General]\nchannel=14\n");
        Assert.Equal(14, RuntimeChannelSwitch.ReadChannel(_installDirectory));
    }
}
