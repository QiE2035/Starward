using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Starward.Linux.Games;
using Xunit;
using Proc = System.Diagnostics.Process;

namespace Starward.Tests.Games;

/// <summary>
/// Defect regression: switching games re-queried the game process through Process.GetProcessesByName, which
/// fails on Linux for long exe names (comm is truncated to 15 chars) and because IsProcessPending treated
/// every process as suspended. These cases use a fabricated /proc tree.
/// </summary>
public class RunningGameProcessTests : IDisposable
{
    private readonly string _proc;

    public RunningGameProcessTests()
    {
        _proc = Path.Combine(Path.GetTempPath(), "starward-running-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_proc);
    }

    public void Dispose()
    {
        if (Directory.Exists(_proc))
        {
            Directory.Delete(_proc, recursive: true);
        }
    }

    private void FakeProcess(int pid, string comm, string cmdline, string statState = "S")
    {
        string directory = Path.Combine(_proc, pid.ToString());
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "comm"), comm + "\n", new UTF8Encoding(false));
        File.WriteAllBytes(Path.Combine(directory, "cmdline"), Encoding.UTF8.GetBytes(cmdline + "\0"));
        File.WriteAllText(Path.Combine(directory, "stat"), $"{pid} ({comm}) {statState} 1 2 3\n");
    }

    [Fact]
    public void Exact_comm_match_finds_short_wine_exe_name()
    {
        FakeProcess(100, "YuanShen.exe", @"Z:\games\Genshin\YuanShen.exe --arg");
        Assert.True(RunningGameProcess.Matches(100, "YuanShen.exe", _proc));
    }

    [Fact]
    public void Truncated_comm_matches_long_exe_name()
    {
        // ZenlessZoneZero.exe is 17 chars; the kernel truncates comm to 15.
        FakeProcess(101, "ZenlessZoneZer", @"Z:\games\ZZZ\ZenlessZoneZero.exe");
        Assert.True(RunningGameProcess.Matches(101, "ZenlessZoneZero.exe", _proc));
    }

    [Fact]
    public void Cmdline_path_matches_when_comm_is_unrelated()
    {
        FakeProcess(102, "wine64-preload", @"/games/Genshin/YuanShen.exe");
        Assert.True(RunningGameProcess.Matches(102, "YuanShen.exe", _proc));
    }

    [Fact]
    public void Other_game_process_does_not_match()
    {
        FakeProcess(103, "StarRail.exe", @"Z:\games\StarRail\StarRail.exe");
        Assert.False(RunningGameProcess.Matches(103, "YuanShen.exe", _proc));
    }

    [Fact]
    public void Stopped_state_is_detected_and_running_is_not()
    {
        FakeProcess(104, "YuanShen.exe", "x", statState: "T");
        FakeProcess(105, "YuanShen.exe", "x", statState: "S");
        Assert.True(RunningGameProcess.IsStopped(104, _proc));
        Assert.False(RunningGameProcess.IsStopped(105, _proc));
    }

    [Fact]
    public async Task Finds_process_that_created_its_own_unix_session()
    {
        string name = $"sw-probe-{Guid.NewGuid():N}.exe";
        Proc? child = null;
        Proc? found = null;
        try
        {
            // setsid -f makes the child a session leader; exec -a sets its /proc cmdline name.
            child = Proc.Start(new ProcessStartInfo
            {
                FileName = "/usr/bin/setsid",
                ArgumentList = { "-f", "/bin/bash", "-c", $"exec -a {name} sleep 30" },
                UseShellExecute = false,
            });
            Assert.NotNull(child);

            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (found is null && DateTime.UtcNow < deadline)
            {
                found = RunningGameProcess.Find(name);
                if (found is null)
                {
                    await Task.Delay(50);
                }
            }

            Assert.NotNull(found);
            Assert.NotEqual(Proc.GetCurrentProcess().SessionId, found.SessionId);
        }
        finally
        {
            try { found?.Kill(); } catch { }
            try { child?.Kill(); } catch { }
            found?.Dispose();
            child?.Dispose();
        }
    }

    [Fact]
    public async Task Paused_process_still_counts_as_running()
    {
        string name = $"sw-paused-{Guid.NewGuid():N}.exe";
        Proc? child = null;
        Proc? found = null;
        try
        {
            child = Proc.Start(new ProcessStartInfo
            {
                FileName = "/bin/bash",
                ArgumentList = { "-c", $"exec -a {name} sleep 30" },
                UseShellExecute = false,
            });
            Assert.NotNull(child);

            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (found is null && DateTime.UtcNow < deadline)
            {
                found = RunningGameProcess.Find(name);
                if (found is null)
                {
                    await Task.Delay(50);
                }
            }
            Assert.NotNull(found);

            using var stop = Proc.Start("/bin/kill", $"-STOP {found.Id}");
            stop!.WaitForExit(2000);
            Assert.True(RunningGameProcess.IsStopped(found.Id));

            Proc? stillFound = null;
            deadline = DateTime.UtcNow.AddSeconds(2);
            while (stillFound is null && DateTime.UtcNow < deadline)
            {
                stillFound = RunningGameProcess.Find(name);
                if (stillFound is null)
                {
                    await Task.Delay(50);
                }
            }

            Assert.NotNull(stillFound);
            stillFound!.Kill();
            stillFound.Dispose();
        }
        finally
        {
            try { found?.Kill(); } catch { }
            try { child?.Kill(); } catch { }
            found?.Dispose();
            child?.Dispose();
        }
    }
}
