using Xunit;
using Starward.Linux.Runtime;

namespace Starward.Tests.Runtime;

public sealed class PrefixMetadataStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sw-prefixmeta-" + Guid.NewGuid().ToString("N"));

    public PrefixMetadataStoreTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void Round_trips_metadata()
    {
        var store = new PrefixMetadataStore();
        var metadata = new PrefixMetadata
        {
            GameId = "hk4e_cn",
            RunnerId = "dwproton",
            RuntimeVersion = "dwproton-11.0-18",
            CreatedAt = new DateTimeOffset(2026, 12, 6, 15, 40, 0, TimeSpan.FromHours(8)),
        };

        store.Save(_root, metadata);
        var loaded = store.Load(_root);

        Assert.NotNull(loaded);
        Assert.Equal("hk4e_cn", loaded.GameId);
        Assert.Equal("dwproton-11.0-18", loaded.RuntimeVersion);
        Assert.Equal(PrefixMetadata.CurrentSchemaVersion, loaded.SchemaVersion);
    }

    [Fact]
    public void Missing_file_returns_null()
    {
        Assert.Null(new PrefixMetadataStore().Load(_root));
    }

    [Fact]
    public void Corrupt_file_returns_null_instead_of_throwing()
    {
        File.WriteAllText(PrefixMetadataStore.GetPath(_root), "{ not json");
        Assert.Null(new PrefixMetadataStore().Load(_root));
    }

    [Fact]
    public void Runtime_drift_is_detected()
    {
        var runtime = new ProtonRuntime("dwproton", "dwproton", "dwproton-11.0-18", "/r", "/r/proton", "/r/files");
        var same = new PrefixMetadata { RunnerId = "dwproton", RuntimeVersion = "dwproton-11.0-18" };
        var other = new PrefixMetadata { RunnerId = "dwproton", RuntimeVersion = "dwproton-11.0-17" };

        Assert.False(PrefixMetadataStore.IsRuntimeDrift(same, runtime));
        Assert.True(PrefixMetadataStore.IsRuntimeDrift(other, runtime));
        Assert.False(PrefixMetadataStore.IsRuntimeDrift(null, runtime));
    }


    [Fact]
    public void ForLaunch_keeps_creation_fields_and_updates_runtime_and_use_time()
    {
        var runtime = new ProtonRuntime("dwproton", "dwproton", "dwproton-11.0-19", "/r", "/r/proton", "/r/files");
        var created = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var launched = new DateTimeOffset(2026, 12, 22, 10, 0, 0, TimeSpan.Zero);
        var previous = new PrefixMetadata
        {
            GameId = "hk4e_cn",
            Profile = "hud",
            RunnerId = "dwproton",
            RuntimeVersion = "dwproton-11.0-18",
            CreatedAt = created,
            LastLaunchedAt = created,
            Components = ["dxvk"],
        };

        var next = PrefixMetadataStore.ForLaunch("nap_cn", runtime, previous, launched);

        Assert.Equal("hk4e_cn", next.GameId);
        Assert.Equal("hud", next.Profile);
        Assert.Equal("dwproton-11.0-19", next.RuntimeVersion);
        Assert.Equal(created, next.CreatedAt);
        Assert.Equal(launched, next.LastLaunchedAt);
        Assert.Equal(["dxvk"], next.Components);
        Assert.Equal(PrefixMetadata.CurrentSchemaVersion, next.SchemaVersion);

        var first = PrefixMetadataStore.ForLaunch("nap_cn", runtime, null, launched);
        Assert.Equal("nap_cn", first.GameId);
        Assert.Equal(launched, first.CreatedAt);
    }
}
