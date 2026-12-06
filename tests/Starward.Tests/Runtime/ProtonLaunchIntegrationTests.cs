using Starward.Linux.Process;
using Starward.Linux.Runtime;
using Xunit;

namespace Starward.Tests.Runtime;

/// <summary>
/// Launches a real game through a real Proton. Skipped unless <c>STARWARD_E2E=1</c>, because it
/// needs a GPU, a display and an installed copy of the game.
/// </summary>
public sealed class ProtonLaunchIntegrationTests
{
    private const string GameId = "hk4e_cn";

    [Fact]
    [Trait("Category", "Integration")]
    public async Task Dwproton_launches_the_game_and_the_prefix_becomes_busy()
    {
        if (Environment.GetEnvironmentVariable("STARWARD_E2E") != "1")
        {
            return;
        }

        var home = Environment.GetEnvironmentVariable("HOME")!;
        var installDirectory = Path.Combine(home, "Games", GameId);
        var executable = Path.Combine(installDirectory, "YuanShen.exe");
        Assert.True(File.Exists(executable), $"Game is not installed: {executable}");

        var runtime = new ProtonLocator().Find("dwproton");
        Assert.NotNull(runtime);

        var prefixRoot = Path.Combine(Path.GetTempPath(), "sw-e2e-" + Guid.NewGuid().ToString("N"));
        var clientRoot = Path.Combine(prefixRoot, "steamclient");
        Directory.CreateDirectory(clientRoot);
        var logDirectory = Path.Combine(prefixRoot, "logs");

        var plan = new ProtonSession().Build(new ProtonLaunchRequest(
            runtime,
            prefixRoot,
            clientRoot,
            installDirectory,
            executable));

        var runner = new ProcessRunner(new RuntimeExecutablePolicy([runtime.RootDirectory]));
        var watcher = new ProcessWatcher(pollInterval: TimeSpan.FromMilliseconds(500));
        var startTimeout = TimeSpan.FromSeconds(int.TryParse(Environment.GetEnvironmentVariable("STARWARD_E2E_START_SECONDS"), out var seconds) ? seconds : 480);
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(12));
        System.Diagnostics.Process? process = null;

        try
        {
            var request = new ProcessRequest(
                new ExecutableSpec(runtime.ProtonScriptPath, runtime.Id),
                [.. plan.Arguments],
                plan.WorkingDirectory,
                plan.Environment,
                EnvironmentToRemove: plan.EnvironmentToUnset);

            process = runner.Start(request, logDirectory);

            // Proton exits as soon as it hands the game to wineserver, so its own lifetime says
            // nothing. The first process under a fresh prefix is wineboot; the game itself is the
            // only signal worth asserting on.
            var started = await watcher.WaitForAsync(
                plan.WinePrefix,
                x => x.CommandLine.Contains("YuanShen.exe", StringComparison.OrdinalIgnoreCase),
                startTimeout,
                timeout.Token);

            Assert.True(
                started,
                $"YuanShen.exe did not appear under {plan.WinePrefix} within {startTimeout.TotalSeconds}s. " +
                $"Prefix holds {watcher.Snapshot(plan.WinePrefix).Count} process(es). " +
                $"Proton exited={process.HasExited} code={SafeExitCode(process)}. {ReadLogTail(logDirectory)}");

            var snapshot = watcher.Snapshot(plan.WinePrefix);
            Assert.Contains(snapshot, x => x.CommandLine.Contains("steam.exe", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(snapshot, x => x.CommandLine.Contains("YuanShen.exe", StringComparison.OrdinalIgnoreCase));
            // `waitforexitandrun` keeps the proton process alive for the whole session; only
            // `proton run` returns early. So the python process still running here is expected.

            // Killing the tree here is what makes the test finite: the game runs until the user
            // closes it, so waiting for the prefix to go quiet would never return. The kill has to
            // be repeated, because wine services (wineserver, services.exe) can be respawned while
            // the prefix is still shutting down.
            var quiet = await KillUntilQuietAsync(watcher, plan.WinePrefix, TimeSpan.FromSeconds(30), timeout.Token);
            Assert.True(quiet, $"Prefix stayed busy after the kill: {watcher.Snapshot(plan.WinePrefix).Count} process(es)");
            Assert.True(watcher.Snapshot(plan.WinePrefix).Count == 0, "prefix should be empty once the session is over");
        }
        finally
        {
            if (process is { HasExited: false })
            {
                process.Kill(entireProcessTree: true);
            }

            process?.Dispose();
        }
    }

    private static async Task<bool> KillUntilQuietAsync(
        ProcessWatcher watcher,
        string winePrefix,
        TimeSpan quietTimeout,
        CancellationToken cancellationToken)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (stopwatch.Elapsed < quietTimeout)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var processes = watcher.Snapshot(winePrefix);
            if (processes.Count == 0)
            {
                return true;
            }

            foreach (var wine in processes)
            {
                try
                {
                    System.Diagnostics.Process.GetProcessById(wine.Pid).Kill(entireProcessTree: true);
                }
                catch (ArgumentException)
                {
                    // already gone
                }
                catch (InvalidOperationException)
                {
                    // exited between the snapshot and the kill
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }

        return watcher.Snapshot(winePrefix).Count == 0;
    }

    private static string ReadLogTail(string logDirectory)
    {
        try
        {
            var file = Directory.EnumerateFiles(logDirectory, "*.log").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
            if (file is null)
            {
                return "No runtime log was written.";
            }

            var lines = File.ReadAllLines(file);
            return $"--- {Path.GetFileName(file)} (last 30 lines) ---{Environment.NewLine}" +
                   string.Join(Environment.NewLine, lines.TakeLast(30));
        }
        catch (IOException ex)
        {
            return $"Could not read the runtime log: {ex.Message}";
        }
    }

    private static string SafeExitCode(System.Diagnostics.Process? process)
    {
        try
        {
            return process is null ? "n/a" : process.HasExited ? process.ExitCode.ToString() : "running";
        }
        catch (InvalidOperationException)
        {
            return "unknown";
        }
    }
}
