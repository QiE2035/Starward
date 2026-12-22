using Starward.Linux.Data;
using Starward.Linux.Games;
using Starward.Linux.Runtime;
using Starward.Linux.Settings;
using Xunit;

namespace Starward.Tests.Runtime;

[Collection("database")]
public sealed class RuntimeEnvironmentServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sw-runtimeenv-" + Guid.NewGuid().ToString("N"));
    private readonly string _searchRoot;
    private readonly string _prefixes;

    public RuntimeEnvironmentServiceTests()
    {
        Directory.CreateDirectory(_root);
        Directory.CreateDirectory(Path.Combine(_root, "db"));
        StarwardDatabase.SetDatabase(Path.Combine(_root, "db"));
        _searchRoot = Path.Combine(_root, "compatibilitytools.d");
        CreateRuntime("dwproton", "dwproton-11.0-19");
        _prefixes = Path.Combine(_root, "prefixes");
        Directory.CreateDirectory(_prefixes);
    }

    public void Dispose()
    {
        StarwardDatabase.Reset();
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void Read_lists_usable_runtimes_and_marks_the_first_as_recommended()
    {
        var snapshot = CreateService().Read();

        var row = Assert.Single(snapshot.Runtimes);
        Assert.Equal("dwproton", row.Id);
        Assert.True(row.IsUsable);
        Assert.True(row.IsRecommended);
        Assert.True(row.IsEffectiveDefault);
        Assert.False(row.IsExplicitDefault);
        Assert.Null(snapshot.SelectedDefaultOptionId);
        Assert.StartsWith("自动", snapshot.Options[0].Label);
    }

    [Fact]
    public void Explicit_default_persists_and_is_reported()
    {
        CreateRuntime("GE-Proton9-20", "9-20");
        var service = CreateService();

        Assert.True(service.SetDefaultRuntime("GE-Proton9-20"));
        var again = CreateService().Read();

        Assert.Equal("GE-Proton9-20", again.SelectedDefaultOptionId);
        var row = Assert.Single(again.Runtimes, x => x.Id == "GE-Proton9-20");
        Assert.True(row.IsExplicitDefault);
        Assert.True(row.IsEffectiveDefault);
        Assert.False(service.SetDefaultRuntime("missing"));
        Assert.Equal("GE-Proton9-20", new AppSettings().DefaultRuntimeId);
        Assert.True(service.SetDefaultRuntime(null));
        Assert.Null(new AppSettings().DefaultRuntimeId);
    }

    [Fact]
    public void Invalid_stored_default_falls_back_with_a_diagnostic()
    {
        new AppSettings().DefaultRuntimeId = "missing";

        var snapshot = CreateService().Read();

        Assert.Null(snapshot.SelectedDefaultOptionId);
        Assert.Contains(snapshot.Diagnostics, x => x.Contains("missing", StringComparison.Ordinal));
    }

    [Fact]
    public void Prefix_rows_show_metadata_state_and_running_processes()
    {
        var prefix = Path.Combine(_prefixes, "hk4e_cn");
        Directory.CreateDirectory(Path.Combine(prefix, "pfx"));
        new PrefixMetadataStore().Save(prefix, new PrefixMetadata
        {
            GameId = "hk4e_cn",
            RunnerId = "dwproton",
            RuntimeVersion = "dwproton-11.0-19",
        });

        var idle = CreateService().Read().Prefixes;
        var row = Assert.Single(idle);
        Assert.Equal("hk4e_cn", row.Name);
        Assert.Equal(prefix, row.Directory);
        Assert.True(row.IsInitialized);
        Assert.False(row.IsRunning);
        Assert.True(row.CanModify);
        Assert.Contains("dwproton", row.RunnerText, StringComparison.Ordinal);

        var busy = CreateService(findProcesses: _ => [new PrefixProcess(77, "YuanShen.exe")]).Read().Prefixes;
        Assert.True(busy[0].IsRunning);
        Assert.False(busy[0].CanModify);
    }

    [Fact]
    public void Rebuild_removes_only_pfx_and_metadata()
    {
        var prefix = Path.Combine(_prefixes, "hk4e_cn");
        Directory.CreateDirectory(Path.Combine(prefix, "pfx"));
        Directory.CreateDirectory(Path.Combine(prefix, "logs"));
        File.WriteAllText(Path.Combine(prefix, "pfx", "user.reg"), "x");
        File.WriteAllText(Path.Combine(prefix, "logs", "proton.log"), "x");
        new PrefixMetadataStore().Save(prefix, new PrefixMetadata { GameId = "hk4e_cn" });

        var service = CreateService();
        var result = service.RebuildPrefix("hk4e_cn");

        Assert.True(result.Success);
        Assert.False(Directory.Exists(Path.Combine(prefix, "pfx")));
        Assert.False(File.Exists(PrefixMetadataStore.GetPath(prefix)));
        Assert.True(File.Exists(Path.Combine(prefix, "logs", "proton.log")));
    }

    [Fact]
    public void Clean_removes_the_whole_prefix_but_refuses_running_or_traversal()
    {
        var prefix = Path.Combine(_prefixes, "nap_cn");
        Directory.CreateDirectory(Path.Combine(prefix, "pfx"));

        var busy = CreateService(findProcesses: _ => [new PrefixProcess(1, "ZenlessZoneZero.exe")]);
        Assert.False(busy.CleanPrefix("nap_cn").Success);
        Assert.True(Directory.Exists(prefix));

        var service = CreateService();
        Assert.False(service.CleanPrefix("../outside").Success);
        Assert.True(service.CleanPrefix("nap_cn").Success);
        Assert.False(Directory.Exists(prefix));
    }

    [Fact]
    public void Settings_round_trip_through_the_service()
    {
        var service = CreateService(mangoHudAvailable: true);

        service.SetEnableMangoHud(true);
        service.SetEnableProtonLog(true);
        var snapshot = CreateService(mangoHudAvailable: true).Read();

        Assert.True(snapshot.MangoHudAvailable);
        Assert.True(snapshot.EnableMangoHud);
        Assert.True(snapshot.EnableProtonLog);
    }

    [Fact]
    public void Diagnostic_command_quotes_the_proton_path()
    {
        var command = CreateService().BuildDiagnosticCommand("dwproton");

        Assert.Contains("'", command);
        Assert.Contains("proton", command, StringComparison.Ordinal);
        Assert.Contains("MangoHud", command, StringComparison.Ordinal);
        Assert.Equal(string.Empty, CreateService().BuildDiagnosticCommand("missing"));
    }

    [Fact]
    public void Managed_runtime_is_discovered_and_can_be_removed()
    {
        string runtimesRoot = Path.Combine(_root, "runtimes");
        string managed = Path.Combine(runtimesRoot, "GE-Proton10-1");
        Directory.CreateDirectory(Path.Combine(managed, "files"));
        File.WriteAllText(Path.Combine(managed, "proton"), "#!/usr/bin/env bash\n");
        File.WriteAllText(Path.Combine(managed, "version"), "GE-Proton10-1\n");
        var locator = new ProtonLocator(searchRoots: [_searchRoot], commonRoots: [], home: _root, managedRoot: runtimesRoot);
        var service = new RuntimeEnvironmentService(_prefixes, new AppSettings(), locator, new PrefixMetadataStore(), _ => [], () => false);

        var row = Assert.Single(service.Read().Runtimes, x => x.Id == "GE-Proton10-1");
        Assert.Equal("Proton", row.Kind);
        Assert.True(row.CanRemove);
        Assert.False(Assert.Single(service.Read().Runtimes, x => x.Id == "dwproton").CanRemove);
        Assert.True(service.SetDefaultRuntime("GE-Proton10-1"));

        var result = service.RemoveRuntime("GE-Proton10-1");

        Assert.True(result.Success);
        Assert.False(Directory.Exists(managed));
        Assert.Null(new AppSettings().DefaultRuntimeId);
        Assert.False(service.RemoveRuntime("dwproton").Success);
    }

    [Fact]
    public void Custom_runners_are_stored_listed_and_removed_through_the_service()
    {
        string runtimesRoot = Path.Combine(_root, "runtimes");
        string executable = Path.Combine(_root, "custom-runner");
        File.WriteAllText(executable, "#!/usr/bin/env bash\n");
        var proton = new ProtonLocator(searchRoots: [_searchRoot], commonRoots: [], home: _root);
        var fallback = new FallbackRunnerLocator(runtimesRoot, searchPaths: []);
        var service = new RuntimeEnvironmentService(
            _prefixes,
            new AppSettings(),
            proton,
            new PrefixMetadataStore(),
            _ => [],
            () => false,
            runtimeLocator: new RuntimeLocator(proton, fallback),
            customRunners: new CustomRunnerStore(runtimesRoot));

        var added = service.AddCustomRunner("myrunner", executable, "--flag");
        var row = Assert.Single(service.Read().Runtimes, x => x.Id == "custom:myrunner");
        var removed = service.RemoveRuntime("custom:myrunner");

        Assert.True(added.Success);
        Assert.Equal("Custom", row.Kind);
        Assert.Equal(executable, row.RootDirectory);
        Assert.True(row.CanRemove);
        Assert.True(removed.Success);
        Assert.DoesNotContain(service.Read().Runtimes, x => x.Id == "custom:myrunner");
        Assert.False(service.AddCustomRunner("bad", "relative/path", null).Success);
    }

    [Fact]
    public void Component_sources_are_persisted_and_fallback_components_are_shown()
    {
        string runtimesRoot = Path.Combine(_root, "runtimes");
        string wineBin = Path.Combine(_root, "wine-bin");
        Directory.CreateDirectory(wineBin);
        string wine = Path.Combine(wineBin, "wine");
        File.WriteAllText(wine, "#!/usr/bin/env bash\n");
        File.SetUnixFileMode(wine, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var proton = new ProtonLocator(searchRoots: [], commonRoots: [], home: _root);
        var fallback = new FallbackRunnerLocator(runtimesRoot, searchPaths: [wineBin]);
        var service = new RuntimeEnvironmentService(
            _prefixes,
            new AppSettings(),
            proton,
            new PrefixMetadataStore(),
            _ => [],
            () => false,
            runtimeLocator: new RuntimeLocator(proton, fallback));

        Assert.True(service.SetComponentSource(ComponentKind.Dxvk, "doitsujin/dxvk"));
        Assert.False(service.SetComponentSource(ComponentKind.Vkd3d, "not a repo"));
        Assert.True(service.SetProtonSource("GloriousEggroll/proton-ge-custom"));
        var snapshot = service.Read();

        Assert.Equal("doitsujin/dxvk", snapshot.DxvkSource);
        Assert.Equal("GloriousEggroll/proton-ge-custom", snapshot.ProtonSource);
        Assert.True(snapshot.ShowComponentSources);
        Assert.Equal("未启用", snapshot.DxvkActiveText);
        Assert.Contains(snapshot.Runtimes, x => x.Kind == "Wine");
    }

    private void CreateRuntime(string name, string version)
    {
        var directory = Path.Combine(_searchRoot, name);
        Directory.CreateDirectory(Path.Combine(directory, "files"));
        File.WriteAllText(Path.Combine(directory, "proton"), "#!/usr/bin/env bash\n");
        File.WriteAllText(Path.Combine(directory, "version"), version + "\n");
    }

    private RuntimeEnvironmentService CreateService(
        bool mangoHudAvailable = false,
        Func<string, IReadOnlyList<PrefixProcess>>? findProcesses = null)
    {
        return new RuntimeEnvironmentService(
            _prefixes,
            new AppSettings(),
            new ProtonLocator(searchRoots: [_searchRoot], commonRoots: [], home: _root),
            new PrefixMetadataStore(),
            findProcesses ?? (_ => []),
            () => mangoHudAvailable);
    }
}
