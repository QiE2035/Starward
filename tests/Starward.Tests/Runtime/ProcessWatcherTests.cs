using System.Diagnostics;
using Xunit;
using Starward.Linux.Runtime;

namespace Starward.Tests.Runtime;

public sealed class ProcessWatcherTests
{
    private static readonly string Prefix = "/home/tester/.local/share/Starward/prefixes/hk4e_cn/pfx";

    [Fact]
    public void Attributes_processes_by_WINEPREFIX_and_ignores_other_prefixes()
    {
        var source = new FakeProcessSource(
            Process(100, Prefix, "Z:\\Games\\hk4e_cn\\YuanShen.exe"),
            Process(101, Prefix, "c:\\windows\\system32\\steam.exe"),
            Process(200, "/other/pfx", "Z:\\Games\\nap_cn\\ZenlessZoneZero.exe"));

        var watcher = new ProcessWatcher(source);
        var snapshot = watcher.Snapshot(Prefix);

        Assert.Equal([100, 101], snapshot.Select(x => x.Pid));
        Assert.Equal("Z:\\Games\\hk4e_cn\\YuanShen.exe", snapshot[0].Executable);
    }

    [Fact]
    public void Trailing_slash_does_not_change_matching()
    {
        var source = new FakeProcessSource(Process(100, Prefix, "game.exe"));
        Assert.Single(new ProcessWatcher(source).Snapshot(Prefix + "/"));
    }

    [Fact]
    public async Task WatchAsync_reports_not_started_when_the_prefix_stays_empty()
    {
        var source = new FakeProcessSource();
        var watcher = new ProcessWatcher(source, TimeSpan.FromMilliseconds(10));

        var run = await watcher.WatchAsync(Prefix, _ => Task.CompletedTask, TimeSpan.FromMilliseconds(50));

        Assert.False(run.Started);
        Assert.Equal(TimeSpan.Zero, run.Duration);
    }

    [Fact]
    public async Task WatchAsync_measures_until_the_prefix_goes_quiet()
    {
        var source = new FakeProcessSource();
        var watcher = new ProcessWatcher(source, TimeSpan.FromMilliseconds(20), emptySamplesToStop: 2);

        var run = await watcher.WatchAsync(
            Prefix,
            _ =>
            {
                source.Set(Process(100, Prefix, "game.exe"));
                source.ClearAfter(3);
                return Task.CompletedTask;
            },
            TimeSpan.FromSeconds(1));

        Assert.True(run.Started);
        Assert.Equal(1, run.PeakProcessCount);
    }

    /// <summary>
    /// The real /proc reader must attribute a real child process to its WINEPREFIX.
    /// This is the failure mode the Proton end-to-end test kept hitting.
    /// </summary>
    [Fact]
    public async Task Procfs_source_attributes_a_real_child_process()
    {
        var prefix = Path.Combine(Path.GetTempPath(), "sw-watch-" + Guid.NewGuid().ToString("N"));
        var startInfo = new System.Diagnostics.ProcessStartInfo("/bin/sleep", "30") { UseShellExecute = false };
        startInfo.Environment["WINEPREFIX"] = prefix;

        using var child = System.Diagnostics.Process.Start(startInfo)!;
        try
        {
            await Task.Delay(300);

            var snapshot = new ProcessWatcher().Snapshot(prefix);

            Assert.Contains(child.Id, snapshot.Select(x => x.Pid));
        }
        finally
        {
            child.Kill(entireProcessTree: true);
        }
    }

    private static RawProcess Process(int pid, string prefix, string commandLine) => new(
        pid,
        commandLine.Split(' '),
        new Dictionary<string, string>(StringComparer.Ordinal) { ["WINEPREFIX"] = prefix });

    private sealed class FakeProcessSource : IProcessSource
    {
        private RawProcess[] _processes;
        private int _remainingPolls = -1;

        public FakeProcessSource(params RawProcess[] processes) => _processes = processes;

        public void Set(params RawProcess[] processes) => _processes = processes;

        /// <summary>Empties the fixture after <paramref name="polls"/> snapshots, like a game exiting.</summary>
        public void ClearAfter(int polls) => _remainingPolls = polls;

        public IReadOnlyList<RawProcess> Snapshot()
        {
            if (_remainingPolls > 0 && --_remainingPolls == 0)
            {
                _processes = [];
            }

            return _processes;
        }
    }

    [Fact]
    public async Task IsRunningAsync_sees_a_live_process_that_belongs_to_the_prefix()
    {
        // A2: the launcher refuses to start a second game on a prefix that is already busy. That guard
        // is only as good as this call, which has to attribute a real child to the prefix from /proc.
        string prefix = Path.Combine(Path.GetTempPath(), "wp-busy-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(prefix);

        using var child = System.Diagnostics.Process.Start(new ProcessStartInfo("/bin/sleep", "30")
        {
            Environment = { ["WINEPREFIX"] = prefix },
            UseShellExecute = false,
        })!;

        try
        {
            await Task.Delay(300);
            var watcher = new ProcessWatcher(pollInterval: TimeSpan.FromMilliseconds(200));

            Assert.True(await watcher.IsRunningAsync(prefix), "a sleeping child with WINEPREFIX must count as busy");
            Assert.False(await watcher.IsRunningAsync(prefix + "-other"), "another prefix must stay idle");
        }
        finally
        {
            try { child.Kill(); } catch { }
            try { Directory.Delete(prefix, true); } catch { }
        }
    }
}
