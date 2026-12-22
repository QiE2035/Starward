using Starward.Linux.Games;

namespace Starward.Linux.Runtime;

/// <summary>
/// Discovers fallback launchers (system Wine and umu-run) plus user-configured custom runners.
/// Proton stays first in <see cref="RuntimeLocator"/>; this class never claims to be Proton.
/// </summary>
public sealed class FallbackRunnerLocator
{
    private readonly IReadOnlyList<string> _searchPaths;
    private readonly CustomRunnerStore _custom;

    public FallbackRunnerLocator(string? runtimesRoot = null, IEnumerable<string>? searchPaths = null)
    {
        _custom = new CustomRunnerStore(runtimesRoot ?? DefaultRuntimesRoot());
        _searchPaths = (searchPaths ?? DefaultSearchPaths())
            .Where(static x => !string.IsNullOrWhiteSpace(x))
            .Select(static x => Path.GetFullPath(x))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    public IReadOnlyList<ProtonRuntime> Locate()
    {
        var result = new List<ProtonRuntime>();
        string? wine = FindFirst("wine", "wine64");
        if (wine is not null)
        {
            string version = ProbeVersion(wine, "--version") ?? "system";
            result.Add(new ProtonRuntime("wine", "系统 Wine", version, Path.GetDirectoryName(wine)!, wine, "", RunnerKind.Wine));
        }

        string? umu = FindFirst("umu-run");
        if (umu is not null)
        {
            string version = ProbeVersion(umu, "--version") ?? "system";
            result.Add(new ProtonRuntime("umu-run", "umu-run", version, Path.GetDirectoryName(umu)!, umu, "", RunnerKind.Umu));
        }

        foreach (var custom in _custom.Load())
        {
            result.Add(new ProtonRuntime(
                "custom:" + custom.Id,
                custom.Name,
                "自定义",
                Path.GetDirectoryName(custom.Executable) ?? string.Empty,
                custom.Executable,
                "",
                RunnerKind.Custom,
                CommandLine.Split(custom.Arguments)));
        }

        return result;
    }

    private string? FindFirst(params string[] names)
    {
        foreach (var directory in _searchPaths)
        {
            foreach (var name in names)
            {
                string candidate = Path.Combine(directory, name);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }
        return null;
    }

    private static string? ProbeVersion(string executable, string argument)
    {
        try
        {
            var info = new System.Diagnostics.ProcessStartInfo(executable)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            info.ArgumentList.Add(argument);
            using var process = System.Diagnostics.Process.Start(info);
            if (process is null)
            {
                return null;
            }
            string? line = process.StandardOutput.ReadLine();
            if (!process.WaitForExit(1500))
            {
                try { process.Kill(entireProcessTree: true); } catch { }
            }
            if (string.IsNullOrWhiteSpace(line))
            {
                return null;
            }
            // umu-run prints "umu-launcher version 1.4.3 (...)".
            const string umuPrefix = "umu-launcher version ";
            if (line.StartsWith(umuPrefix, StringComparison.Ordinal))
            {
                line = line[umuPrefix.Length..].Split(' ', 2)[0];
            }
            return line.Trim();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
            or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }

    private static IEnumerable<string> DefaultSearchPaths()
    {
        string path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var item in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            yield return item;
        }
        yield return "/usr/bin";
        yield return "/usr/local/bin";
    }

    private static string DefaultRuntimesRoot()
    {
        string? data = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
        string root = string.IsNullOrWhiteSpace(data)
            ? Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? string.Empty, ".local", "share")
            : data;
        return Path.Combine(root, "Starward", "runtimes");
    }
}
