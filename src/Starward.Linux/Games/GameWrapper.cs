using System.Text.Json;
using System.Text.Json.Serialization;

namespace Starward.Linux.Games;

/// <summary>How the game's launch command is wrapped before Proton starts it.</summary>
public enum WrapperMode
{
    None = 0,
    Gamescope = 1,
    Gamemoderun = 2,
    Custom = 3,
}

/// <summary>Per-game wrapper settings. Kept separate from extra programs on purpose.</summary>
public sealed record GameWrapperConfig
{
    public string GameBiz { get; init; } = "";

    public WrapperMode Mode { get; init; } = WrapperMode.None;

    /// <summary>Extra arguments for gamescope/gamemoderun, placed before the Proton command.</summary>
    public string Arguments { get; init; } = "";

    /// <summary>Full custom argv prefix (executable plus optional arguments) for <see cref="WrapperMode.Custom"/>.</summary>
    public string CustomCommand { get; init; } = "";

    public bool IsDefault => Mode == WrapperMode.None
        && string.IsNullOrWhiteSpace(Arguments)
        && string.IsNullOrWhiteSpace(CustomCommand);
}

/// <summary>Persists one wrapper configuration per game in <c>game-wrappers.json</c>.</summary>
public sealed class GameWrapperStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;

    public GameWrapperStore(string dataDirectory)
    {
        _path = Path.Combine(dataDirectory, "game-wrappers.json");
    }

    public string FilePath => _path;

    public GameWrapperConfig Load(string gameBiz)
    {
        try
        {
            if (!File.Exists(_path))
            {
                return new GameWrapperConfig { GameBiz = gameBiz };
            }

            var all = JsonSerializer.Deserialize<List<GameWrapperConfig>>(File.ReadAllText(_path), Options) ?? [];
            return all.FirstOrDefault(x => string.Equals(x.GameBiz, gameBiz, StringComparison.Ordinal))
                ?? new GameWrapperConfig { GameBiz = gameBiz };
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return new GameWrapperConfig { GameBiz = gameBiz };
        }
    }

    public void Save(GameWrapperConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        List<GameWrapperConfig> all;
        try
        {
            all = File.Exists(_path)
                ? JsonSerializer.Deserialize<List<GameWrapperConfig>>(File.ReadAllText(_path), Options) ?? []
                : [];
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            all = [];
        }

        all.RemoveAll(x => string.Equals(x.GameBiz, config.GameBiz, StringComparison.Ordinal));
        if (!config.IsDefault && !string.IsNullOrWhiteSpace(config.GameBiz))
        {
            all.Add(config);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, JsonSerializer.Serialize(all, Options));
    }
}

/// <summary>An executable plus the complete argv that wraps the Proton launch command.</summary>
public sealed record WrapperCommand(string ExecutablePath, IReadOnlyList<string> Arguments);

/// <summary>Resolves and assembles wrapper commands. Never runs anything through a shell.</summary>
public static class WrapperCommandBuilder
{
    public static string? FindOnPath(string executable, string? pathVariable = null)
    {
        if (string.IsNullOrWhiteSpace(executable))
        {
            return null;
        }

        if (Path.IsPathFullyQualified(executable))
        {
            return File.Exists(executable) ? Path.GetFullPath(executable) : null;
        }

        if (executable.Contains(Path.DirectorySeparatorChar) || executable.Contains(Path.AltDirectorySeparatorChar))
        {
            return null;
        }

        var path = pathVariable ?? Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(directory, executable);
            if (File.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }

    public static string GetBuiltinExecutableName(WrapperMode mode) => mode switch
    {
        WrapperMode.Gamescope => "gamescope",
        WrapperMode.Gamemoderun => "gamemoderun",
        _ => "",
    };

    /// <summary>
    /// Returns null for <see cref="WrapperMode.None"/>; otherwise the wrapper executable and argv
    /// ending with the untouched Proton command.
    /// </summary>
    public static WrapperCommand? Build(GameWrapperConfig config, string protonPath, IReadOnlyList<string> protonArguments)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentException.ThrowIfNullOrWhiteSpace(protonPath);
        ArgumentNullException.ThrowIfNull(protonArguments);

        if (config.Mode == WrapperMode.None)
        {
            return null;
        }

        var prefix = new List<string>();
        string executable;
        switch (config.Mode)
        {
            case WrapperMode.Gamescope:
                executable = FindOnPath("gamescope")
                    ?? throw new FileNotFoundException("未找到 gamescope 可执行文件；请先安装 gamescope，或改用其他包装层。");
                prefix.Add("--");
                break;
            case WrapperMode.Gamemoderun:
                executable = FindOnPath("gamemoderun")
                    ?? throw new FileNotFoundException("未找到 gamemoderun 可执行文件；请先安装 gamemode，或改用其他包装层。");
                break;
            case WrapperMode.Custom:
                var tokens = CommandLine.Split(config.CustomCommand);
                if (tokens.Count == 0)
                {
                    throw new InvalidOperationException("自定义包装命令不能为空。");
                }

                executable = FindOnPath(tokens[0])
                    ?? throw new FileNotFoundException($"未找到自定义包装层可执行文件：{tokens[0]}");
                prefix.AddRange(tokens.Skip(1));
                break;
            default:
                throw new InvalidOperationException($"未知的包装层模式：{config.Mode}");
        }

        if (config.Mode is WrapperMode.Gamescope or WrapperMode.Gamemoderun)
        {
            var extra = CommandLine.Split(config.Arguments);
            if (config.Mode == WrapperMode.Gamescope)
            {
                prefix.InsertRange(prefix.Count - 1, extra);
            }
            else
            {
                prefix.AddRange(extra);
            }
        }

        var arguments = new List<string>(prefix.Count + 1 + protonArguments.Count);
        arguments.AddRange(prefix);
        arguments.Add(protonPath);
        arguments.AddRange(protonArguments);
        return new WrapperCommand(executable, arguments);
    }
}
