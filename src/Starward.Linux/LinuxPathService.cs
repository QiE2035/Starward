namespace Starward.Linux;

/// <summary>
/// XDG base-directory resolution for Starward, with a portable-mode override.
/// </summary>
public sealed class LinuxPathService
{
    private const string AppFolderName = "Starward";

    private readonly string _dataHome;
    private readonly string _cacheHome;
    private readonly string _configHome;

    public LinuxPathService(
        string? dataHome = null,
        string? cacheHome = null,
        string? configHome = null,
        string? home = null,
        string? portableRoot = null)
    {
        PortableRoot = string.IsNullOrWhiteSpace(portableRoot) ? null : Path.GetFullPath(portableRoot);
        var resolvedHome = home ?? Environment.GetEnvironmentVariable("HOME") ?? Directory.GetCurrentDirectory();

        _dataHome = PortableRoot ?? Resolve(dataHome, "XDG_DATA_HOME", Path.Combine(resolvedHome, ".local", "share"));
        _cacheHome = PortableRoot is null
            ? Resolve(cacheHome, "XDG_CACHE_HOME", Path.Combine(resolvedHome, ".cache"))
            : Path.Combine(PortableRoot, "cache");
        _configHome = PortableRoot ?? Resolve(configHome, "XDG_CONFIG_HOME", Path.Combine(resolvedHome, ".config"));
    }

    public string? PortableRoot { get; }

    /// <summary>The XDG data home itself (the parent of <see cref="DataDirectory"/>).</summary>
    public string DataHome => _dataHome;

    /// <summary>The XDG config home itself (the parent of <see cref="ConfigDirectory"/>).</summary>
    public string ConfigHome => _configHome;

    public string DataDirectory => Path.Combine(_dataHome, PortableRoot is null ? AppFolderName : string.Empty);

    public string CacheDirectory => Path.Combine(_cacheHome, PortableRoot is null ? AppFolderName : string.Empty);

    public string ConfigDirectory => Path.Combine(_configHome, PortableRoot is null ? AppFolderName : string.Empty);

    public string LogDirectory => Path.Combine(DataDirectory, "logs");

    public string DatabasePath => Path.Combine(DataDirectory, "StarwardDatabase.db");

    public string ConfigFilePath => Path.Combine(ConfigDirectory, "config.ini");

    public string PrefixesDirectory => Path.Combine(DataDirectory, "prefixes");

    /// <summary>
    /// Directory of one game's prefix, keyed by its readable game name (for example <c>hk4e_cn</c>,
    /// see <c>GamePrefixName</c>). The isolation unit is a game, not a game/channel pair:
    /// switching server is a <c>config.ini</c> edit, not a new prefix.
    /// A named profile (<c>@hud</c>) allows a second prefix for a different component set.
    /// </summary>
    public string PrefixDirectory(string prefixKey, string? profile = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefixKey);
        var safeGame = Sanitize(prefixKey);
        if (string.IsNullOrWhiteSpace(profile))
        {
            return Path.Combine(PrefixesDirectory, safeGame);
        }

        return Path.Combine(PrefixesDirectory, $"{safeGame}@{Sanitize(profile)}");
    }

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(CacheDirectory);
        Directory.CreateDirectory(ConfigDirectory);
        Directory.CreateDirectory(LogDirectory);
    }

    private static string Resolve(string? explicitValue, string envName, string fallback)
    {
        var value = explicitValue ?? Environment.GetEnvironmentVariable(envName);
        return string.IsNullOrWhiteSpace(value) ? fallback : Path.GetFullPath(value);
    }

    private static string Sanitize(string value)
    {
        var chars = value.Select(static ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.' ? ch : '_').ToArray();
        return new string(chars);
    }
}
