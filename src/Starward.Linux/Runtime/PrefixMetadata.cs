using System.Text.Json;
using System.Text.Json.Serialization;

namespace Starward.Linux.Runtime;

/// <summary>
/// What we remember about a prefix between runs. Proton upgrades prefixes on its own, so
/// this is not a recipe — it records which runtime produced the prefix and when it was last used.
/// </summary>
public sealed record PrefixMetadata
{
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    [JsonPropertyName("gameId")]
    public string? GameId { get; init; }

    [JsonPropertyName("profile")]
    public string? Profile { get; init; }

    [JsonPropertyName("runnerId")]
    public string? RunnerId { get; init; }

    [JsonPropertyName("runtimeVersion")]
    public string? RuntimeVersion { get; init; }

    [JsonPropertyName("createdAt")]
    public DateTimeOffset? CreatedAt { get; init; }

    [JsonPropertyName("lastLaunchedAt")]
    public DateTimeOffset? LastLaunchedAt { get; init; }

    [JsonPropertyName("components")]
    public IReadOnlyList<string> Components { get; init; } = [];
}

/// <summary>Reads and writes <c>starward-prefix.json</c> next to the prefix.</summary>
public sealed class PrefixMetadataStore
{
    public const string FileName = "starward-prefix.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string GetPath(string prefixRoot) => Path.Combine(prefixRoot, FileName);

    public PrefixMetadata? Load(string prefixRoot)
    {
        var path = GetPath(prefixRoot);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<PrefixMetadata>(File.ReadAllText(path), SerializerOptions);
        }
        catch (JsonException)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>Writes atomically: a crash mid-write leaves the previous file intact.</summary>
    public void Save(string prefixRoot, PrefixMetadata metadata)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefixRoot);
        ArgumentNullException.ThrowIfNull(metadata);

        Directory.CreateDirectory(prefixRoot);
        var path = GetPath(prefixRoot);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(metadata, SerializerOptions));
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>
    /// Builds the metadata for a launch while keeping facts from the previous record
    /// (creation time, profile, components). A prefix that has never been recorded gets
    /// <c>launchedAt</c> as its creation time as well.
    /// </summary>
    public static PrefixMetadata ForLaunch(
        string gameId,
        ProtonRuntime runtime,
        PrefixMetadata? previous,
        DateTimeOffset launchedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameId);
        ArgumentNullException.ThrowIfNull(runtime);

        return new PrefixMetadata
        {
            SchemaVersion = PrefixMetadata.CurrentSchemaVersion,
            GameId = string.IsNullOrWhiteSpace(previous?.GameId) ? gameId : previous.GameId,
            Profile = previous?.Profile,
            RunnerId = runtime.Id,
            RuntimeVersion = runtime.Version,
            CreatedAt = previous?.CreatedAt ?? launchedAt,
            LastLaunchedAt = launchedAt,
            Components = previous?.Components ?? [],
        };
    }

    /// <summary>
    /// True when the recorded runtime differs from the one about to be used. Proton handles the
    /// prefix upgrade itself; this flag only drives the "runtime changed" notice in the UI.
    /// </summary>
    public static bool IsRuntimeDrift(PrefixMetadata? metadata, ProtonRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        return metadata is not null
            && (!string.Equals(metadata.RunnerId, runtime.Id, StringComparison.Ordinal)
                || !string.Equals(metadata.RuntimeVersion, runtime.Version, StringComparison.Ordinal));
    }
}
