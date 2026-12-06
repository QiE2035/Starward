using System.Text;

namespace Starward.Linux.Runtime;

/// <summary>One live process that belongs to a wine prefix.</summary>
public sealed record WineProcess(int Pid, string Executable, string CommandLine);

/// <summary>Raw process data, decoupled from <c>/proc</c> so tests can supply fixtures.</summary>
public sealed record RawProcess(
    int Pid,
    IReadOnlyList<string> Arguments,
    IReadOnlyDictionary<string, string> Environment);

public interface IProcessSource
{
    IReadOnlyList<RawProcess> Snapshot();
}

/// <summary>
/// Reads <c>/proc</c> directly: no <c>ps</c>, no <c>pgrep</c>. Processes are attributed to a
/// prefix through the <c>WINEPREFIX</c> variable Proton exports to every child.
/// </summary>
public sealed class ProcFsProcessSource : IProcessSource
{
    private readonly string _procRoot;

    public ProcFsProcessSource(string procRoot = "/proc") => _procRoot = procRoot;

    public IReadOnlyList<RawProcess> Snapshot()
    {
        var result = new List<RawProcess>();

        IEnumerable<string> entries;
        try
        {
            entries = Directory.EnumerateDirectories(_procRoot);
        }
        catch (IOException)
        {
            return result;
        }

        foreach (var entry in entries)
        {
            var name = Path.GetFileName(entry);
            if (name.Length == 0 || !name.All(char.IsAsciiDigit))
            {
                continue;
            }

            if (!int.TryParse(name, out var pid))
            {
                continue;
            }

            var arguments = ReadNulSeparated(Path.Combine(entry, "cmdline"));
            if (arguments.Count == 0)
            {
                continue;
            }

            var environment = ReadEnvironment(Path.Combine(entry, "environ"));
            result.Add(new RawProcess(pid, arguments, environment));
        }

        return result;
    }

    private static IReadOnlyList<string> ReadNulSeparated(string path)
    {
        try
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length == 0)
            {
                return [];
            }

            var text = Encoding.UTF8.GetString(bytes).TrimEnd('\0');
            return text.Length == 0 ? [] : text.Split('\0');
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static IReadOnlyDictionary<string, string> ReadEnvironment(string path)
    {
        var entries = ReadNulSeparated(path);
        var environment = new Dictionary<string, string>(entries.Count, StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            var separator = entry.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            environment[entry[..separator]] = entry[(separator + 1)..];
        }

        return environment;
    }
}

/// <summary>Outcome of watching one launch.</summary>
public sealed record ProcessRun(bool Started, TimeSpan Duration, int PeakProcessCount);

/// <summary>
/// Observes a prefix instead of trusting an exit code. <c>proton run</c> returns immediately
/// (and <c>waitforexitandrun</c> returns 0 regardless of what the game did), so "did it run,
/// and for how long" can only be answered by watching processes appear and disappear.
/// </summary>
public sealed class ProcessWatcher
{
    private readonly IProcessSource _source;
    private readonly TimeSpan _pollInterval;
    private readonly int _emptySamplesToStop;

    public ProcessWatcher(IProcessSource? source = null, TimeSpan? pollInterval = null, int emptySamplesToStop = 2)
    {
        _source = source ?? new ProcFsProcessSource();
        _pollInterval = pollInterval ?? TimeSpan.FromSeconds(1);
        _emptySamplesToStop = Math.Max(1, emptySamplesToStop);
    }

    public IReadOnlyList<WineProcess> Snapshot(string winePrefix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(winePrefix);
        var normalized = Normalize(winePrefix);

        return _source.Snapshot()
            .Where(x => x.Environment.TryGetValue("WINEPREFIX", out var value) && Normalize(value) == normalized)
            .OrderBy(static x => x.Pid)
            .Select(static x => new WineProcess(
                x.Pid,
                x.Arguments.Count > 0 ? x.Arguments[0] : string.Empty,
                string.Join(' ', x.Arguments)))
            .ToArray();
    }

    public async Task<bool> IsRunningAsync(string winePrefix, CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();
        return Snapshot(winePrefix).Count > 0;
    }

    /// <summary>
    /// Starts the game, waits for its first process to appear, then waits for the prefix to go
    /// quiet again. <see cref="ProcessRun.Started"/> answers the only question the exit code cannot.
    /// </summary>
    public async Task<ProcessRun> WatchAsync(
        string winePrefix,
        Func<CancellationToken, Task> startAsync,
        TimeSpan startTimeout,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(startAsync);
        ArgumentException.ThrowIfNullOrWhiteSpace(winePrefix);

        await startAsync(cancellationToken).ConfigureAwait(false);

        var started = await WaitForStartAsync(winePrefix, startTimeout, cancellationToken).ConfigureAwait(false);
        if (!started)
        {
            return new ProcessRun(false, TimeSpan.Zero, 0);
        }

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var peak = 0;
        var emptySamples = 0;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Snapshot(winePrefix).Count;
            peak = Math.Max(peak, count);

            if (count == 0)
            {
                emptySamples++;
                if (emptySamples >= _emptySamplesToStop)
                {
                    break;
                }
            }
            else
            {
                emptySamples = 0;
            }

            await Task.Delay(_pollInterval, cancellationToken).ConfigureAwait(false);
        }

        return new ProcessRun(true, stopwatch.Elapsed, peak);
    }

    public async Task<bool> WaitForStartAsync(string winePrefix, TimeSpan startTimeout, CancellationToken cancellationToken = default)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (stopwatch.Elapsed < startTimeout)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Snapshot(winePrefix).Count > 0)
            {
                return true;
            }

            await Task.Delay(_pollInterval, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    /// <summary>
    /// Waits until a process in the prefix satisfies <paramref name="predicate"/>. The first
    /// process to appear under a fresh prefix is <c>wineboot</c>, so "the game is up" needs a
    /// predicate on the executable, not just a non-empty snapshot.
    /// </summary>
    public async Task<bool> WaitForAsync(
        string winePrefix,
        Func<WineProcess, bool> predicate,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (stopwatch.Elapsed < timeout)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Snapshot(winePrefix).Any(predicate))
            {
                return true;
            }

            await Task.Delay(_pollInterval, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    /// <summary>
    /// Waits until the prefix holds no process for <c>emptySamplesToStop</c> consecutive polls,
    /// or until <paramref name="quietTimeout"/> elapses. Returns false when the prefix stayed busy.
    /// </summary>
    public async Task<bool> WaitForQuietAsync(string winePrefix, TimeSpan quietTimeout, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(winePrefix);

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var emptySamples = 0;

        while (stopwatch.Elapsed < quietTimeout)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Snapshot(winePrefix).Count == 0)
            {
                if (++emptySamples >= _emptySamplesToStop)
                {
                    return true;
                }
            }
            else
            {
                emptySamples = 0;
            }

            await Task.Delay(_pollInterval, cancellationToken).ConfigureAwait(false);
        }

        return false;
    }

    private static string Normalize(string path) => path.TrimEnd('/');
}
