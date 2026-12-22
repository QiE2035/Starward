using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Starward.Linux.Process;

/// <summary>
/// The absolute location of an external runtime executable.
/// </summary>
public sealed record ExecutableSpec(string Path, string DisplayName)
{
    public static ExecutableSpec FromPath(string path) => new(path, System.IO.Path.GetFileName(path));
}

/// <summary>
/// Decides whether an executable may be launched. Product code uses
/// <see cref="RuntimeExecutablePolicy"/>; tests can substitute a stricter policy.
/// </summary>
public interface IExecutablePolicy
{
    bool IsAllowed(string absolutePath);
}

/// <summary>
/// Only game runtimes (wine, Proton, umu, gamescope, mangohud, gamemode) are allowed.
/// Everything else must be implemented in-process.
/// </summary>
public sealed class RuntimeExecutablePolicy : IExecutablePolicy
{
    private static readonly HashSet<string> AllowedNames = new(StringComparer.Ordinal)
    {
        "wine",
        "wine64",
        "wineboot",
        "wineserver",
        "winecfg",
        "wine-preloader",
        "proton",
        "umu-run",
        "gamescope",
        "mangohud",
        "gamemoderun",
        "gamemode",
        "pressure-vessel",
    };

    private readonly IReadOnlyList<string> _allowedRoots;

    private readonly IReadOnlySet<string> _allowedExecutables;

    public RuntimeExecutablePolicy(IEnumerable<string>? allowedRoots = null, IEnumerable<string>? allowedExecutables = null)
    {
        _allowedRoots = allowedRoots?
            .Where(static x => !string.IsNullOrWhiteSpace(x))
            .Select(static x => System.IO.Path.GetFullPath(x).TrimEnd('/') + "/")
            .ToArray() ?? Array.Empty<string>();
        _allowedExecutables = allowedExecutables?
            .Where(static x => !string.IsNullOrWhiteSpace(x) && System.IO.Path.IsPathFullyQualified(x))
            .Select(System.IO.Path.GetFullPath)
            .ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal);
    }

    public bool IsAllowed(string absolutePath)
    {
        if (string.IsNullOrWhiteSpace(absolutePath) || !System.IO.Path.IsPathFullyQualified(absolutePath))
        {
            return false;
        }

        if (AllowedNames.Contains(System.IO.Path.GetFileName(absolutePath)))
        {
            return true;
        }

        if (_allowedExecutables.Contains(System.IO.Path.GetFullPath(absolutePath)))
        {
            return true;
        }

        return _allowedRoots.Any(root => absolutePath.StartsWith(root, StringComparison.Ordinal));
    }
}

/// <summary>One external process invocation. Arguments are passed verbatim, never through a shell.</summary>
public sealed record ProcessRequest(
    ExecutableSpec Executable,
    IReadOnlyList<string> Arguments,
    string? WorkingDirectory = null,
    IReadOnlyDictionary<string, string>? Environment = null,
    TimeSpan? Timeout = null,
    IReadOnlyCollection<string>? EnvironmentToRemove = null);

public sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);

/// <summary>
/// Launches external runtimes without a shell: no <c>bash -c</c>, no PATH lookup,
/// no argument string concatenation.
/// </summary>
public sealed class ProcessRunner
{
    private readonly IExecutablePolicy _policy;
    private readonly ILogger<ProcessRunner>? _logger;

    public ProcessRunner(IExecutablePolicy policy, ILogger<ProcessRunner>? logger = null)
    {
        _policy = policy;
        _logger = logger;
    }

    public async Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var startInfo = CreateStartInfo(request);

        if (!File.Exists(request.Executable.Path))
        {
            throw new FileNotFoundException($"Runtime executable was not found: {request.Executable.Path}", request.Executable.Path);
        }

        if (!_policy.IsAllowed(request.Executable.Path))
        {
            throw new UnauthorizedAccessException(
                $"Refusing to launch '{request.Executable.Path}'. Only the game runtime allowlist may be executed.");
        }

        using var process = new System.Diagnostics.Process { StartInfo = startInfo, EnableRaisingEvents = true };
        _logger?.LogDebug("Launching {Executable} with {ArgumentCount} argument(s).", request.Executable.Path, request.Arguments.Count);

        if (!process.Start())
        {
            throw new InvalidOperationException($"Failed to start '{request.Executable.Path}'.");
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        var timeout = request.Timeout ?? TimeSpan.FromMinutes(30);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            await process.WaitForExitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            TryKill(process);
            throw new TimeoutException($"'{request.Executable.DisplayName}' did not exit within {timeout}.");
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }

        var stdout = await stdoutTask.ConfigureAwait(false);
        var stderr = await stderrTask.ConfigureAwait(false);
        return new ProcessResult(process.ExitCode, stdout, stderr);
    }

    /// <summary>
    /// Starts a runtime and returns the process without waiting for it. Game launches are
    /// fire-and-forget: <c>waitforexitandrun</c> is not trusted for its exit code, so the
    /// caller observes the prefix instead (see <c>ProcessWatcher</c>). The caller owns the
    /// returned process and must dispose it.
    /// </summary>
    public System.Diagnostics.Process Start(ProcessRequest request, string? logDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        var startInfo = CreateStartInfo(request);

        StreamWriter? log = null;
        if (logDirectory is not null)
        {
            Directory.CreateDirectory(logDirectory);
            var path = System.IO.Path.Combine(logDirectory, $"runtime-{DateTime.UtcNow:yyyyMMdd-HHmmss}.log");
            log = new StreamWriter(path, append: true) { AutoFlush = true };
        }

        startInfo.RedirectStandardOutput = log is not null;
        startInfo.RedirectStandardError = log is not null;

        if (!File.Exists(request.Executable.Path))
        {
            throw new FileNotFoundException($"Runtime executable was not found: {request.Executable.Path}", request.Executable.Path);
        }

        if (!_policy.IsAllowed(request.Executable.Path))
        {
            throw new UnauthorizedAccessException(
                $"Refusing to launch '{request.Executable.Path}'. Only the game runtime allowlist may be executed.");
        }

        var process = new System.Diagnostics.Process { StartInfo = startInfo };
        _logger?.LogDebug("Starting {Executable} (detached).", request.Executable.Path);
        if (!process.Start())
        {
            process.Dispose();
            log?.Dispose();
            throw new InvalidOperationException($"Failed to start '{request.Executable.Path}'.");
        }

        if (log is not null)
        {
            var writer = log;
            process.OutputDataReceived += (_, args) => { if (args.Data is not null) { writer.WriteLine(args.Data); } };
            process.ErrorDataReceived += (_, args) => { if (args.Data is not null) { writer.WriteLine(args.Data); } };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            process.Exited += (_, _) => writer.Dispose();
        }

        return process;
    }

    /// <summary>
    /// Builds a <see cref="ProcessStartInfo"/> with shell execution disabled and
    /// <see cref="ProcessStartInfo.ArgumentList"/> populated entry by entry.
    /// Exposed for tests.
    /// </summary>
    public static ProcessStartInfo CreateStartInfo(ProcessRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var path = request.Executable.Path;
        if (string.IsNullOrWhiteSpace(path) || !System.IO.Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException("The executable path must be absolute.", nameof(request));
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = path,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in request.Arguments)
        {
            if (argument is null || argument.Contains('\0'))
            {
                throw new ArgumentException("Process arguments must be non-null and must not contain NUL characters.", nameof(request));
            }

            startInfo.ArgumentList.Add(argument);
        }

        if (!string.IsNullOrEmpty(request.WorkingDirectory))
        {
            startInfo.WorkingDirectory = request.WorkingDirectory;
        }

        if (request.EnvironmentToRemove is not null)
        {
            foreach (var key in request.EnvironmentToRemove)
            {
                startInfo.Environment.Remove(key);
            }
        }

        if (request.Environment is not null)
        {
            foreach (var (key, value) in request.Environment)
            {
                startInfo.Environment[key] = value;
            }
        }

        return startInfo;
    }

    private static void TryKill(System.Diagnostics.Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
            // already exited
        }
    }
}
