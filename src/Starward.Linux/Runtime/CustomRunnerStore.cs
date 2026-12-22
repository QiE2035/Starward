using System.Text.Json;

namespace Starward.Linux.Runtime;

/// <summary>One user-declared fallback runner; the executable is run as an argv prefix.</summary>
public sealed record CustomRunner(string Id, string Name, string Executable, string? Arguments = null);

/// <summary>Persists custom fallback runners under <c>&lt;data&gt;/runtimes/custom-runners.json</c>.</summary>
public sealed class CustomRunnerStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    private readonly string _file;

    public CustomRunnerStore(string runtimesRoot)
    {
        _file = Path.Combine(runtimesRoot, "custom-runners.json");
    }

    public IReadOnlyList<CustomRunner> Load()
    {
        try
        {
            if (!File.Exists(_file))
            {
                return [];
            }
            return JsonSerializer.Deserialize<List<CustomRunner>>(File.ReadAllText(_file), Options)
                ?.Where(static x => !string.IsNullOrWhiteSpace(x.Id) && !string.IsNullOrWhiteSpace(x.Executable))
                .ToArray() ?? [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return [];
        }
    }

    public bool Add(string name, string executable, string? arguments, out CustomRunner? runner)
    {
        runner = null;
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(executable)
            || !Path.IsPathFullyQualified(executable) || !File.Exists(executable))
        {
            return false;
        }

        string id = Sanitize(name);
        if (string.IsNullOrWhiteSpace(id))
        {
            id = "runner";
        }
        var existing = Load().ToList();
        string unique = id;
        int suffix = 2;
        while (existing.Any(x => string.Equals(x.Id, unique, StringComparison.OrdinalIgnoreCase)))
        {
            unique = $"{id}-{suffix++}";
        }
        runner = new CustomRunner(unique, name.Trim(), executable, string.IsNullOrWhiteSpace(arguments) ? null : arguments.Trim());
        existing.Add(runner);
        Save(existing);
        return true;
    }

    public bool Remove(string id)
    {
        var existing = Load().ToList();
        if (existing.RemoveAll(x => string.Equals(x.Id, id, StringComparison.Ordinal)) == 0)
        {
            return false;
        }
        Save(existing);
        return true;
    }

    private void Save(IReadOnlyList<CustomRunner> runners)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        string temp = _file + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(runners, Options));
        File.Move(temp, _file, overwrite: true);
    }

    private static string Sanitize(string value)
    {
        var chars = value.Trim().Select(static ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.' ? ch : '-').ToArray();
        return new string(chars);
    }
}
