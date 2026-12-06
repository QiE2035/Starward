using Xunit;
using Starward.Linux.Runtime;

namespace Starward.Tests.Runtime;

public sealed class ProtonLocatorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sw-proton-" + Guid.NewGuid().ToString("N"));

    public ProtonLocatorTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // temp cleanup is best effort
        }
    }

    [Fact]
    public void Finds_a_runtime_with_proton_script_and_files_directory()
    {
        CreateRuntime("dwproton", "dwproton-11.0-18");
        var locator = new ProtonLocator([_root], [], home: _root);

        var runtime = Assert.Single(locator.Locate());
        Assert.Equal("dwproton", runtime.Id);
        Assert.Equal("11.0-18", runtime.Version);
        Assert.True(runtime.IsUsable);
        Assert.Equal(Path.Combine(_root, "dwproton", "proton"), runtime.ProtonScriptPath);
    }

    [Fact]
    public void Skips_steam_runtime_containers_and_incomplete_layouts()
    {
        CreateRuntime("dwproton", "dwproton-11.0-18");
        CreateRuntime("SteamLinuxRuntime_sniper", "sniper");
        Directory.CreateDirectory(Path.Combine(_root, "GE-Proton9-20")); // no proton script
        File.WriteAllText(Path.Combine(_root, "GE-Proton9-20", "proton"), "#!/bin/sh\n");

        var locator = new ProtonLocator([_root], [], home: _root);
        var runtime = Assert.Single(locator.Locate());
        Assert.Equal("dwproton", runtime.Id);
    }

    [Fact]
    public void Drops_the_build_id_steam_prepends_to_the_version()
    {
        CreateRuntime("dwproton", "1796092967 dwproton-11.0-18");
        var locator = new ProtonLocator([_root], [], home: _root);

        Assert.Equal("11.0-18", Assert.Single(locator.Locate()).Version);
    }

    [Fact]
    public void Falls_back_to_directory_name_when_version_file_is_missing()
    {
        CreateRuntime("Proton-Custom", version: null);
        var locator = new ProtonLocator([_root], [], home: _root);

        Assert.Equal("Proton-Custom", Assert.Single(locator.Locate()).Version);
    }

    [Fact]
    public void Compatibility_tools_rank_before_steam_libraries()
    {
        var tools = Path.Combine(_root, "tools");
        var library = Path.Combine(_root, "library");
        CreateRuntime("dwproton", "dwproton-11.0-18", root: tools);
        CreateRuntime("Proton - Experimental", "experimental", root: library);

        var locator = new ProtonLocator([tools], [library], home: _root);
        var runtimes = locator.Locate();

        Assert.Equal(2, runtimes.Count);
        Assert.Equal("dwproton", runtimes[0].Id);
    }

    [Fact]
    public void Find_returns_null_for_unknown_id()
    {
        CreateRuntime("dwproton", "dwproton-11.0-18");
        var locator = new ProtonLocator([_root], [], home: _root);
        Assert.Null(locator.Find("nope"));
    }

    private void CreateRuntime(string name, string? version, string? root = null)
    {
        var directory = Path.Combine(root ?? _root, name);
        Directory.CreateDirectory(Path.Combine(directory, "files", "bin"));
        File.WriteAllText(Path.Combine(directory, "proton"), "#!/usr/bin/env python3\n");
        if (version is not null)
        {
            File.WriteAllText(Path.Combine(directory, "version"), version + "\n");
        }
    }
}
