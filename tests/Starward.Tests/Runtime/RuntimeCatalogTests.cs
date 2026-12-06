using Starward.Linux.Runtime;
using Xunit;

namespace Starward.Tests.Runtime;

public sealed class RuntimeCatalogTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sw-catalog-" + Guid.NewGuid().ToString("N"));

    public RuntimeCatalogTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Runtimes_are_listed_with_their_source_and_a_single_recommendation()
    {
        var steamRoot = CreateRuntime("compatibilitytools.d/GE-Proton9-20", "GE-Proton9-20", "9-20");
        CreateRuntime("steamapps/common/Proton - Experimental", "Proton - Experimental", "experimental");

        var catalog = new RuntimeCatalog(
            new ProtonLocator(searchRoots: [steamRoot], commonRoots: [Path.Combine(_root, "steamapps/common")], home: _root),
            new PrefixMetadataStore(),
            Path.Combine(_root, "prefixes"));

        var runtimes = catalog.Runtimes();

        Assert.Equal(2, runtimes.Count);
        Assert.Single(runtimes, x => x.IsRecommended);
        Assert.Contains(runtimes, x => x.Source == "Steam 兼容层目录");
        Assert.Contains(runtimes, x => x.Source == "Steam 库");
    }

    [Fact]
    public void Missing_prefix_root_is_empty_not_an_error()
    {
        var catalog = new RuntimeCatalog(new ProtonLocator(home: _root), new PrefixMetadataStore(), Path.Combine(_root, "nope"));

        Assert.Empty(catalog.Prefixes());
    }

    [Fact]
    public void Prefixes_carry_their_metadata_and_size()
    {
        var prefixes = Path.Combine(_root, "prefixes");
        var prefix = Path.Combine(prefixes, "hk4e_cn");
        Directory.CreateDirectory(prefix);
        File.WriteAllText(Path.Combine(prefix, "user.reg"), "WINE REGISTRY Version 2\n");
        new PrefixMetadataStore().Save(prefix, new PrefixMetadata
        {
            GameId = "hk4e_cn",
            RunnerId = "GE-Proton9-20",
            RuntimeVersion = "9-20",
            CreatedAt = new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.FromHours(8)),
        });

        var catalog = new RuntimeCatalog(new ProtonLocator(home: _root), new PrefixMetadataStore(), prefixes);
        var summary = Assert.Single(catalog.Prefixes());

        Assert.Equal("hk4e_cn", summary.GameId);
        Assert.Equal("GE-Proton9-20", summary.RunnerId);
        Assert.Equal("9-20", summary.RuntimeVersion);
        Assert.True(summary.SizeBytes > 20);
    }

    [Fact]
    public void Prefixes_without_metadata_still_show_up_under_their_directory_name()
    {
        var prefixes = Path.Combine(_root, "prefixes");
        Directory.CreateDirectory(Path.Combine(prefixes, "nap_cn"));

        var catalog = new RuntimeCatalog(new ProtonLocator(home: _root), new PrefixMetadataStore(), prefixes);
        var summary = Assert.Single(catalog.Prefixes());

        Assert.Equal("nap_cn", summary.GameId);
        Assert.Null(summary.RunnerId);
    }

    [Fact]
    public void Prefixes_are_ordered_by_recency()
    {
        var prefixes = Path.Combine(_root, "prefixes");
        var store = new PrefixMetadataStore();
        foreach (var (id, used) in new[] { ("older", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)), ("newer", new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)) })
        {
            var directory = Path.Combine(prefixes, id);
            Directory.CreateDirectory(directory);
            store.Save(directory, new PrefixMetadata { GameId = id, LastLaunchedAt = used });
        }

        var catalog = new RuntimeCatalog(new ProtonLocator(home: _root), store, prefixes);

        Assert.Equal(["newer", "older"], catalog.Prefixes().Select(x => x.GameId));
    }

    private string CreateRuntime(string relative, string name, string version)
    {
        var root = Path.Combine(_root, relative);
        Directory.CreateDirectory(Path.Combine(root, "files"));
        File.WriteAllText(Path.Combine(root, "proton"), "#!/usr/bin/env bash\n");
        File.WriteAllText(Path.Combine(root, "version"), version + "\n");
        _ = name;
        return Path.Combine(_root, "compatibilitytools.d");
    }
}
