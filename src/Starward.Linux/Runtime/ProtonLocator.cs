namespace Starward.Linux.Runtime;

/// <summary>
/// Finds Proton installations without shelling out. Proton builds are recognised by
/// their directory layout (<c>proton</c> + <c>files/</c>), and Steam's runtime
/// containers (<c>SteamLinuxRuntime*</c>) are skipped because they are not Proton.
/// </summary>
public sealed class ProtonLocator
{
    private static readonly string[] DefaultSearchRoots =
    [
        "/usr/share/steam/compatibilitytools.d",
        "/usr/local/share/steam/compatibilitytools.d",
        "/usr/share/Steam/compatibilitytools.d",
        Path.Combine(".local", "share", "Steam", "compatibilitytools.d"),
        Path.Combine(".steam", "steam", "compatibilitytools.d"),
        Path.Combine(".steam", "root", "compatibilitytools.d"),
    ];

    private static readonly string[] DefaultCommonRoots =
    [
        "/usr/share/steam/steamapps/common",
        Path.Combine(".local", "share", "Steam", "steamapps", "common"),
        Path.Combine(".steam", "steam", "steamapps", "common"),
        "Games",
    ];

    private readonly IReadOnlyList<string> _searchRoots;
    private readonly IReadOnlyList<string> _commonRoots;
    private readonly string? _managedRoot;

    public ProtonLocator(
        IEnumerable<string>? searchRoots = null,
        IEnumerable<string>? commonRoots = null,
        string? home = null,
        string? managedRoot = null)
    {
        var resolvedHome = home ?? Environment.GetEnvironmentVariable("HOME") ?? string.Empty;
        _managedRoot = string.IsNullOrWhiteSpace(managedRoot)
            ? null
            : Expand(managedRoot, resolvedHome);

        _searchRoots = (searchRoots ?? DefaultSearchRoots)
            .Select(root => Expand(root, resolvedHome))
            .Where(static x => !string.IsNullOrWhiteSpace(x))
            .Append(_managedRoot ?? string.Empty)
            .Where(static x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        _commonRoots = (commonRoots ?? DefaultCommonRoots)
            .Select(root => Expand(root, resolvedHome))
            .Where(static x => !string.IsNullOrWhiteSpace(x))
            .ToArray();
    }

    /// <summary>
    /// Returns every usable Proton build, best candidate first: builds from
    /// <c>compatibilitytools.d</c> before Steam libraries, then by version descending.
    /// </summary>
    public IReadOnlyList<ProtonRuntime> Locate()
    {
        var found = new List<(ProtonRuntime Runtime, int Rank)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var root in _searchRoots)
        {
            foreach (var directory in EnumerateDirectories(root))
            {
                Add(directory, 0);
            }
        }

        foreach (var root in _commonRoots)
        {
            foreach (var directory in EnumerateDirectories(root))
            {
                if (Path.GetFileName(directory).StartsWith("Proton", StringComparison.OrdinalIgnoreCase))
                {
                    Add(directory, 1);
                }
            }
        }

        return found
            .OrderBy(static x => x.Rank)
            .ThenByDescending(static x => x.Runtime.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(static x => x.Runtime)
            .ToArray();

        void Add(string directory, int rank)
        {
            if (IsRuntimeContainer(directory) || !seen.Add(RealPath(directory)))
            {
                return;
            }

            var script = Path.Combine(directory, "proton");
            var files = Path.Combine(directory, "files");
            if (!File.Exists(script) || !Directory.Exists(files))
            {
                return;
            }

            var name = Path.GetFileName(directory);
            var runtime = new ProtonRuntime(name, name, ReadVersion(directory, name), directory, script, files);
            if (_managedRoot is not null && IsUnder(directory, _managedRoot))
            {
                runtime = runtime with { IsManaged = true };
            }
            found.Add((runtime, rank));
        }
    }

    public ProtonRuntime? Find(string id) =>
        Locate().FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.Ordinal));

    /// <summary>Steam runtime containers ship a <c>_v2-entry-point</c> and are not Proton.</summary>
    internal static bool IsRuntimeContainer(string directory)
    {
        var name = Path.GetFileName(directory);
        return name.StartsWith("SteamLinuxRuntime", StringComparison.OrdinalIgnoreCase)
            || File.Exists(Path.Combine(directory, "_v2-entry-point"));
    }

    /// <summary>The <c>version</c> file holds a single line such as <c>dwproton-11.0-18</c>.</summary>
    internal static string ReadVersion(string directory, string fallback)
    {
        try
        {
            var versionFile = Path.Combine(directory, "version");
            if (!File.Exists(versionFile))
            {
                return fallback;
            }

            var text = File.ReadAllText(versionFile).Trim();
            if (string.IsNullOrWhiteSpace(text))
            {
                return fallback;
            }

            // Proton builds write "<buildid> <version>"; dwproton and GE-Proton write the version
            // alone. Only the human part carries meaning in the UI.
            var tokens = text.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 2)
            {
                text = tokens[1];
            }

            // "dwproton-11.0-18" next to a runtime called "dwproton" reads as noise.
            var prefix = fallback + "-";
            return text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? text[prefix.Length..] : text;
        }
        catch (IOException)
        {
            return fallback;
        }
        catch (UnauthorizedAccessException)
        {
            return fallback;
        }
    }

    private static bool IsUnder(string directory, string root)
    {
        string fullRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        string fullDirectory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        return fullDirectory.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static IEnumerable<string> EnumerateDirectories(string root)
    {
        try
        {
            return Directory.Exists(root) ? Directory.EnumerateDirectories(root) : [];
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

    private static string RealPath(string path)
    {
        try
        {
            var info = new DirectoryInfo(path);
            var target = info.LinkTarget;
            if (!string.IsNullOrEmpty(target))
            {
                var resolved = Path.GetFullPath(Path.Combine(info.Parent?.FullName ?? path, target));
                return resolved.TrimEnd('/');
            }
        }
        catch (IOException)
        {
            // fall through to the literal path
        }

        return path.TrimEnd('/');
    }

    private static string Expand(string root, string home)
    {
        if (string.IsNullOrWhiteSpace(root))
        {
            return string.Empty;
        }

        if (root.StartsWith('/'))
        {
            return root.TrimEnd('/');
        }

        return string.IsNullOrEmpty(home) ? string.Empty : Path.Combine(home, root).TrimEnd('/');
    }
}
