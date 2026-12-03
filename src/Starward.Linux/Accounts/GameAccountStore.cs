using System.Text.Json;
using System.Text.Json.Serialization;

namespace Starward.Linux.Accounts;

/// <summary>
/// JSON-backed store for <see cref="WineAccountSnapshot"/> entries.
/// </summary>
public sealed class GameAccountStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly string _path;

    public GameAccountStore(string path)
    {
        _path = path;
    }

    public IReadOnlyList<WineAccountSnapshot> Load()
    {
        if (!File.Exists(_path))
        {
            return Array.Empty<WineAccountSnapshot>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<WineAccountSnapshot>>(File.ReadAllText(_path), SerializerOptions)
                ?? new List<WineAccountSnapshot>();
        }
        catch (JsonException)
        {
            // A corrupt store must not take the app down; keep the file for diagnosis.
            File.Copy(_path, _path + ".corrupt", overwrite: true);
            return Array.Empty<WineAccountSnapshot>();
        }
    }

    public void Save(IEnumerable<WineAccountSnapshot> accounts)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(_path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(accounts.ToList(), SerializerOptions);
        var temp = _path + ".tmp";
        File.WriteAllText(temp, json);
        File.Move(temp, _path, overwrite: true);
    }

    public void Upsert(WineAccountSnapshot snapshot)
    {
        var accounts = Load().Where(x => !string.Equals(x.Sha256, snapshot.Sha256, StringComparison.OrdinalIgnoreCase)).ToList();
        accounts.Insert(0, snapshot);
        Save(accounts);
    }

    public bool Remove(string sha256)
    {
        var accounts = Load().ToList();
        var removed = accounts.RemoveAll(x => string.Equals(x.Sha256, sha256, StringComparison.OrdinalIgnoreCase)) > 0;
        if (removed)
        {
            Save(accounts);
        }

        return removed;
    }

    public WineAccountSnapshot? Find(string sha256) =>
        Load().FirstOrDefault(x => string.Equals(x.Sha256, sha256, StringComparison.OrdinalIgnoreCase));
}
