namespace Starward.Linux.Games;

/// <summary>One installed game found on disk.</summary>
public sealed record GameInstallation(
    GameDescriptor Game,
    string Directory,
    string ExecutablePath,
    int? Channel,
    string? GameVersion,
    string? Cps)
{
    public string ConfigPath => Path.Combine(Directory, "config.ini");

    public string ChannelLabel => Channel switch
    {
        null => "未知",
        1 => "官服",
        14 => "B 服",
        var other => $"渠道 {other}",
    };
}

/// <summary>
/// Finds game installs under a fixed set of roots, the way the portable launchers lay them out
/// (<c>~/Games/hk4e_cn/YuanShen.exe</c>).
/// </summary>
public sealed class InstallLocator
{
    private readonly IReadOnlyList<string> _roots;

    public InstallLocator(IEnumerable<string>? roots = null)
    {
        _roots = roots?.ToArray() ?? DefaultRoots();
    }

    /// <summary><c>~/Games</c>, plus the launcher's own prefix area for portable setups.</summary>
    public static IReadOnlyList<string> DefaultRoots()
    {
        var home = Environment.GetEnvironmentVariable("HOME") ?? "";
        return string.IsNullOrEmpty(home)
            ? ["/Games"]
            : [Path.Combine(home, "Games"), Path.Combine(home, "games")];
    }

    public IReadOnlyList<GameInstallation> Scan()
    {
        var found = new List<GameInstallation>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var root in _roots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            IEnumerable<string> directories;
            try
            {
                directories = Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal);
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var directory in directories)
            {
                var installation = Describe(directory);
                if (installation is not null && seen.Add(installation.ExecutablePath))
                {
                    found.Add(installation);
                }
            }
        }

        return found;
    }

    /// <summary>Describe a folder when it holds a known game executable; otherwise null.</summary>
    public static GameInstallation? Describe(string directory)
    {
        foreach (var game in GameCatalog.All)
        {
            var executable = Path.Combine(directory, game.ExecutableName);
            if (!File.Exists(executable))
            {
                continue;
            }

            var config = Path.Combine(directory, "config.ini");
            int? channel = null;
            string? version = null;
            string? cps = null;
            if (File.Exists(config))
            {
                try
                {
                    channel = GameConfigIni.ReadChannel(config);
                    version = GameConfigIni.ReadValue(config, "General", "game_version");
                    cps = GameConfigIni.ReadValue(config, "General", "cps");
                }
                catch (IOException)
                {
                    // A locked or unreadable config still leaves a launchable game.
                }
            }

            return new GameInstallation(game, directory, executable, channel, version, cps);
        }

        return null;
    }
}
