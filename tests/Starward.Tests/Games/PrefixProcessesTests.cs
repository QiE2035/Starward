using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Starward.Linux.Games;
using Starward.Linux.Runtime;
using Xunit;

namespace Starward.Tests.Games;

/// <summary>
/// Defect regression: nothing checked whether a prefix already had a process group before launching, so a
/// second launch raced the first one. Attribution is a pure function over a <c>/proc</c> snapshot, so these
/// cases use a fabricated <c>/proc</c> directory and never touch a real prefix.
/// </summary>
public class PrefixProcessesTests : IDisposable
{
    private const string Prefix = "/tmp/starward-prefix/prefixes/hk4e_cn/pfx";

    private readonly string _proc;

    public PrefixProcessesTests()
    {
        _proc = Path.Combine(Path.GetTempPath(), "starward-proc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_proc);
    }

    public void Dispose()
    {
        if (Directory.Exists(_proc))
        {
            Directory.Delete(_proc, recursive: true);
        }
    }


    /// <summary>Writes a fake <c>/proc/&lt;pid&gt;/{cmdline,environ}</c>, both NUL separated.</summary>
    private int FakeProcess(int pid, string executable, params string[] environment)
    {
        string directory = Path.Combine(_proc, pid.ToString());
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "cmdline"), executable + "\0--game\0", new UTF8Encoding(false));
        var bytes = new List<byte>();
        foreach (string entry in environment)
        {
            bytes.AddRange(Encoding.UTF8.GetBytes(entry));
            bytes.Add(0);
        }
        File.WriteAllBytes(Path.Combine(directory, "environ"), bytes.ToArray());
        return pid;
    }


    [Fact]
    public void Processes_that_export_the_same_wineprefix_are_found()
    {
        FakeProcess(4242, "/games/Genshin Impact/GenshinImpact.exe", $"WINEPREFIX={Prefix}");
        FakeProcess(4243, "/games/Star Rail/StarRail.exe", "WINEPREFIX=/tmp/other/pfx");

        var found = PrefixProcesses.Find(Prefix, new ProcFsProcessSource(_proc));

        PrefixProcess only = Assert.Single(found);
        Assert.Equal(4242, only.Pid);
        Assert.Equal("/games/Genshin Impact/GenshinImpact.exe", only.Executable);
    }


    [Fact]
    public void Proton_processes_are_found_through_their_compat_data_path()
    {
        // Proton 导出的 STEAM_COMPAT_DATA_PATH 是 compatdata 目录，孩子 pfx 才是前缀
        FakeProcess(5001, "/usr/share/steam/compatibilitytools/proton", $"STEAM_COMPAT_DATA_PATH={Path.GetDirectoryName(Prefix)}");

        Assert.Equal(5001, Assert.Single(PrefixProcesses.Find(Prefix, new ProcFsProcessSource(_proc))).Pid);
    }


    [Fact]
    public void A_trailing_slash_or_a_dotted_segment_still_matches()
    {
        FakeProcess(6001, "/games/wine/preloader.exe", $"WINEPREFIX={Prefix}/");
        FakeProcess(6002, "/games/wine/preloader.exe", $"WINEPREFIX={Path.GetDirectoryName(Prefix)}/./pfx");

        Assert.Equal([6001, 6002], PrefixProcesses.Find(Prefix, new ProcFsProcessSource(_proc)).Select(x => x.Pid));
    }


    [Fact]
    public void Our_own_prefix_variable_is_honoured()
    {
        FakeProcess(7001, "/games/wine/preloader.exe", $"{PrefixProcesses.PrefixVariable}={Prefix}");

        Assert.Single(PrefixProcesses.Find(Prefix, new ProcFsProcessSource(_proc)));
    }


    [Fact]
    public void An_empty_proc_snapshot_reports_no_occupancy()
    {
        Assert.Empty(PrefixProcesses.Find(Prefix, new ProcFsProcessSource(_proc)));
    }


    [Fact]
    public void The_pure_function_sorts_by_pid_and_reports_nothing_foreign()
    {
        var processes = new[]
        {
            Raw(90, "/a.exe", new Dictionary<string, string> { ["WINEPREFIX"] = Prefix }),
            Raw(12, "/b.exe", new Dictionary<string, string> { ["WINEPREFIX"] = "/elsewhere/pfx" }),
            Raw(42, "/c.exe", new Dictionary<string, string> { ["STEAM_COMPAT_DATA_PATH"] = Path.GetDirectoryName(Prefix)! }),
        };

        Assert.Equal([42, 90], PrefixProcesses.Find(processes, Prefix).Select(x => x.Pid));
    }


    [Fact]
    public void A_busy_prefix_produces_a_message_a_user_can_act_on()
    {
        var processes = new[] { new PrefixProcess(4242, "/games/Genshin Impact/GenshinImpact.exe") };

        var error = new PrefixBusyException(Prefix, processes);

        Assert.Equal(Prefix, error.WinePrefix);
        Assert.Same(processes, error.Processes);
        Assert.Contains(Prefix, error.Message, StringComparison.Ordinal);
        Assert.Contains("4242", error.Message, StringComparison.Ordinal);
        Assert.Contains("先退出已在运行的游戏", error.Message, StringComparison.Ordinal);
    }


    private static RawProcess Raw(int pid, string executable, IReadOnlyDictionary<string, string> environment)
        => new(pid, [executable], environment);
}
