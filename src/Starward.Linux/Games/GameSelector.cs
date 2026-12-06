using Starward.Linux.Data;

namespace Starward.Linux.Games;

/// <summary>An installation plus what the selector knows about it.</summary>
public sealed record SelectableInstallation(GameInstallation Installation, bool IsManual)
{
    public string Key => Installation.ExecutablePath;
}

/// <summary>
/// The list of games shown on the launcher: everything found under the scan roots plus folders the
/// user added by hand.
/// </summary>
/// <remarks>
/// <para>
/// The Windows app enumerates its registry of installs; there is no registry here, so discovery is
/// "scan the usual roots" plus an explicit list persisted in the shared key-value table. Manual
/// entries are kept even when the folder is currently missing, so a game on an unmounted drive comes
/// back without being re-added; <see cref="All"/> reports them as installed only when the executable
/// is actually there.
/// </para>
/// <para>
/// Paths are compared after <see cref="Path.GetFullPath(string)"/>, otherwise <c>~/Games/x</c> and
/// <c>/home/me/Games/x</c> would show up twice.
/// </para>
/// </remarks>
public sealed class GameSelector(InstallLocator? locator = null)
{
    private const string ManualPathsKey = "GameSelector.ManualPaths";

    private readonly InstallLocator _locator = locator ?? new InstallLocator();

    /// <summary>Every known installation, scanned first, then manual entries, both sorted by name.</summary>
    public IReadOnlyList<SelectableInstallation> All()
    {
        var result = new List<SelectableInstallation>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var installation in _locator.Scan())
        {
            if (seen.Add(Normalize(installation.Directory)))
            {
                result.Add(new SelectableInstallation(installation, IsManual: false));
            }
        }

        foreach (var directory in ManualPaths())
        {
            if (!seen.Add(Normalize(directory)))
            {
                continue;
            }

            var installation = InstallLocator.Describe(directory);
            if (installation is not null)
            {
                result.Add(new SelectableInstallation(installation, IsManual: true));
            }
        }

        return result
            .OrderBy(item => item.Installation.Game?.DisplayName ?? item.Installation.Directory, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Add a folder by hand. Returns false when it holds no known game.</summary>
    public bool Add(string directory)
    {
        var full = Normalize(directory);
        if (InstallLocator.Describe(full) is null)
        {
            return false;
        }

        var paths = ManualPaths().ToList();
        if (paths.Contains(full, StringComparer.Ordinal))
        {
            return true;
        }

        paths.Add(full);
        SaveManualPaths(paths);
        return true;
    }

    /// <summary>Remove a hand-added folder.</summary>
    public bool Remove(string directory)
    {
        var full = Normalize(directory);
        var paths = ManualPaths().ToList();
        if (paths.RemoveAll(path => string.Equals(Normalize(path), full, StringComparison.Ordinal)) == 0)
        {
            return false;
        }

        SaveManualPaths(paths);
        return true;
    }

    /// <summary>The hand-added folders, normalized.</summary>
    /// <remarks>
    /// The value is stored newline separated rather than as a <c>List&lt;string&gt;</c>: the key-value
    /// table serializes through a <see cref="System.ComponentModel.TypeConverter"/>, and a list has none,
    /// so a list would be dropped on write with only a log line.
    /// </remarks>
    public IReadOnlyList<string> ManualPaths()
    {
        var raw = StarwardDatabase.GetValue(ManualPathsKey, "") ?? "";
        return raw
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Normalize)
            .ToList();
    }

    private static void SaveManualPaths(List<string> paths)
        => StarwardDatabase.SetValue(ManualPathsKey, string.Join('\n', paths));

    /// <remarks>
    /// A trailing separator is stripped because <see cref="Path.GetFullPath(string)"/> keeps it, and
    /// <c>~/Games/x/</c> must not be a second entry next to <c>~/Games/x</c>.
    /// </remarks>
    private static string Normalize(string path)
    {
        string full;
        try
        {
            full = Path.GetFullPath(path);
        }
        catch (ArgumentException)
        {
            return path;
        }

        return full.Length > 1 ? full.TrimEnd(Path.DirectorySeparatorChar) : full;
    }
}
