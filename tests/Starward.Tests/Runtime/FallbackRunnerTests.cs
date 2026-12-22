using Starward.Linux.Runtime;
using Xunit;

namespace Starward.Tests.Runtime;

public sealed class FallbackRunnerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sw-fallback-" + Guid.NewGuid().ToString("N"));

    public FallbackRunnerTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void Fallback_locator_finds_wine_umu_and_custom_runners()
    {
        string bin = Path.Combine(_root, "bin");
        Directory.CreateDirectory(bin);
        CreateExecutable(Path.Combine(bin, "wine"), "#!/bin/sh\necho wine-9.0\n");
        CreateExecutable(Path.Combine(bin, "umu-run"), "#!/bin/sh\necho 'umu-launcher version 1.4.3 (test)'\n");
        string custom = Path.Combine(_root, "custom-runner");
        CreateExecutable(custom, "#!/bin/sh\n");
        string runtimesRoot = Path.Combine(_root, "runtimes");
        Assert.True(new CustomRunnerStore(runtimesRoot).Add("tester", custom, "--flag", out _));

        var located = new FallbackRunnerLocator(runtimesRoot, [bin]).Locate();

        var wine = Assert.Single(located, x => x.Id == "wine");
        Assert.Equal(RunnerKind.Wine, wine.Kind);
        Assert.Equal("wine-9.0", wine.Version);
        var umu = Assert.Single(located, x => x.Id == "umu-run");
        Assert.Equal("1.4.3", umu.Version);
        var runner = Assert.Single(located, x => x.Id == "custom:tester");
        Assert.Equal(["--flag"], runner.CustomArguments);
    }

    [Fact]
    public void Runtime_locator_keeps_proton_ahead_of_fallbacks()
    {
        string compat = Path.Combine(_root, "compatibilitytools.d");
        string proton = Path.Combine(compat, "dwproton");
        Directory.CreateDirectory(Path.Combine(proton, "files"));
        File.WriteAllText(Path.Combine(proton, "proton"), "#!/bin/sh\n");
        File.WriteAllText(Path.Combine(proton, "version"), "dwproton-11.0-19\n");
        string bin = Path.Combine(_root, "bin");
        Directory.CreateDirectory(bin);
        CreateExecutable(Path.Combine(bin, "wine"), "#!/bin/sh\necho wine-9.0\n");

        var locator = new RuntimeLocator(
            new ProtonLocator(searchRoots: [compat], commonRoots: [], home: _root),
            new FallbackRunnerLocator(Path.Combine(_root, "runtimes"), [bin]));

        var all = locator.Locate();

        Assert.Equal("dwproton", all[0].Id);
        Assert.Equal("wine", all[1].Id);
        Assert.Equal("dwproton", locator.FirstUsableProton()?.Id);
    }

    private static void CreateExecutable(string path, string content)
    {
        File.WriteAllText(path, content);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}
