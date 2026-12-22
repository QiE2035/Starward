using System.Text.Json;
using System.Text.Json.Serialization;

namespace Starward.Linux.Games;

/// <summary>When an extra program is started relative to the game.</summary>
public enum ExtraProgramTiming
{
    /// <summary>Spawned once the game process is observed — never earlier, or the anti-cheat sees a different parent.</summary>
    AfterGameStart,

    /// <summary>Only through an explicit button, but inside the same prefix environment (e.g. BetterGI).</summary>
    Manual,
}

/// <summary>One user-configured helper program.</summary>
public sealed record ExtraProgram
{
    /// <summary>Game business id this program belongs to (for example <c>hk4e_cn</c>).</summary>
    public string GameBiz { get; init; } = "";

    public string Name { get; init; } = "";

    /// <summary>Absolute path to the executable.</summary>
    public string Path { get; init; } = "";

    public IReadOnlyList<string> Arguments { get; init; } = [];

    public ExtraProgramTiming Timing { get; init; } = ExtraProgramTiming.Manual;

    /// <summary>Optional absolute working directory; blank means the game's install directory.</summary>
    public string WorkingDirectory { get; init; } = "";

    /// <summary>When false the helper runs with Starward's ambient environment instead of the game's.</summary>
    public bool InheritGameEnvironment { get; init; } = true;

    public bool Enabled { get; init; } = true;
}

/// <summary>
/// Persists the extra-program list next to the rest of Starward's data.
/// </summary>
/// <remarks>
/// A plain JSON file is deliberate: the list is small, hand-editable, and has no
/// concurrency story beyond "one app instance" (already enforced by the single-instance lock).
/// </remarks>
public sealed class ExtraProgramStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;

    public ExtraProgramStore(string dataDirectory)
    {
        _path = System.IO.Path.Combine(dataDirectory, "extra-programs.json");
    }

    public string FilePath => _path;

    public IReadOnlyList<ExtraProgram> Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                return [];
            }

            return JsonSerializer.Deserialize<List<ExtraProgram>>(File.ReadAllText(_path), Options) ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return [];
        }
    }

    public void Save(IEnumerable<ExtraProgram> programs)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, JsonSerializer.Serialize(programs.ToList(), Options));
    }

    /// <summary>Programs configured for one game, in file order.</summary>
    public IReadOnlyList<ExtraProgram> LoadForGame(string gameBiz)
    {
        return Load().Where(x => string.Equals(x.GameBiz, gameBiz, StringComparison.Ordinal)).ToList();
    }

    /// <summary>
    /// Replaces one game's program list while leaving every other game's entries untouched.
    /// </summary>
    public void SaveForGame(string gameBiz, IEnumerable<ExtraProgram> programs)
    {
        var all = Load()
            .Where(x => !string.Equals(x.GameBiz, gameBiz, StringComparison.Ordinal))
            .Concat(programs.Select(x => x with { GameBiz = gameBiz }))
            .ToList();
        Save(all);
    }
}
