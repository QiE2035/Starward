using Starward.Linux;

namespace Starward.Linux.Runtime;

/// <summary>One runtime as the “运行环境” page lists it.</summary>
public sealed record RuntimeEntry(ProtonRuntime Runtime, string Source, bool IsRecommended);

/// <summary>Read-only summary of a prefix on disk.</summary>
public sealed record PrefixSummary(
    string GameId,
    string Directory,
    string? RunnerId,
    string? RuntimeVersion,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? LastLaunchedAt,
    long SizeBytes);

/// <summary>
/// Gathers what the “运行环境” page shows: installed runtimes, the prefixes they produced, and the
/// facts needed to diagnose them. Read-only — maintenance actions belong to the page.
/// </summary>
public sealed class RuntimeCatalog
{
    private readonly RuntimeLocator _locator;
    private readonly ProtonLocator? _proton;
    private readonly PrefixMetadataStore _store;
    private readonly string _prefixesRoot;

    public RuntimeCatalog(ProtonLocator locator, PrefixMetadataStore store, string prefixesRoot)
        : this(new RuntimeLocator(locator), store, prefixesRoot)
    {
        _proton = locator;
    }

    public RuntimeCatalog(RuntimeLocator locator, PrefixMetadataStore store, string prefixesRoot)
    {
        _locator = locator;
        _store = store;
        _prefixesRoot = prefixesRoot;
    }

    /// <summary>Runtimes, recommended first.</summary>
    public IReadOnlyList<RuntimeEntry> Runtimes()
    {
        var found = _locator.Locate();
        bool recommendedAssigned = false;
        return found
            .Select(runtime =>
            {
                bool recommended = !recommendedAssigned && runtime.IsUsable;
                if (recommended)
                {
                    recommendedAssigned = true;
                }
                return new RuntimeEntry(runtime, DescribeSource(runtime), recommended);
            })
            .ToArray();
    }

    /// <summary>Every prefix directory that carries metadata, newest use first.</summary>
    public IReadOnlyList<PrefixSummary> Prefixes()
    {
        if (!Directory.Exists(_prefixesRoot))
        {
            return [];
        }

        var result = new List<PrefixSummary>();
        foreach (var directory in Directory.EnumerateDirectories(_prefixesRoot))
        {
            var metadata = _store.Load(directory);
            var gameId = metadata?.GameId ?? Path.GetFileName(directory);
            result.Add(new PrefixSummary(
                gameId,
                directory,
                metadata?.RunnerId,
                metadata?.RuntimeVersion,
                metadata?.CreatedAt,
                metadata?.LastLaunchedAt,
                DirectorySize(directory)));
        }

        return result
            .OrderByDescending(x => x.LastLaunchedAt ?? x.CreatedAt ?? DateTimeOffset.MinValue)
            .ToArray();
    }

    /// <summary>Which well-known root a runtime came from, for the “来源” column.</summary>
    public static string DescribeSource(ProtonRuntime runtime)
    {
        if (runtime.IsManaged)
        {
            return "Starward 运行时目录";
        }
        return runtime.Kind switch
        {
            RunnerKind.Wine => "系统 Wine",
            RunnerKind.Umu => "系统 umu-run",
            RunnerKind.Custom => "自定义 runner",
            _ => DescribeSource(runtime.RootDirectory),
        };
    }

    /// <summary>Which well-known root a runtime came from, for the “来源” column.</summary>
    public static string DescribeSource(string rootDirectory)
    {
        if (rootDirectory.Contains("compatibilitytools.d", StringComparison.Ordinal))
        {
            return "Steam 兼容层目录";
        }
        if (rootDirectory.Contains("steamapps/common", StringComparison.Ordinal))
        {
            return "Steam 库";
        }
        return "自定义路径";
    }

    /// <summary>
    /// Sum of the files under <paramref name="directory"/>; a Proton prefix is a few hundred MB, so
    /// this walks it once per page visit rather than caching a value that drifts.
    /// </summary>
    public static long DirectorySize(string directory)
    {
        long total = 0;
        try
        {
            foreach (var file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
            {
                try
                {
                    total += new FileInfo(file).Length;
                }
                catch (IOException)
                {
                    // A file vanished or a symlink dangles; skip it.
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        return total;
    }
}
