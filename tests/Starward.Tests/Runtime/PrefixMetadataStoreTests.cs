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
}
