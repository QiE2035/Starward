using Starward.Linux.Data;
using Starward.Linux.Runtime;
using Starward.Linux.Settings;
using System.Diagnostics;
using Xunit;

namespace Starward.Tests.Runtime;

[Collection("database")]
public sealed class ComponentManagerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sw-components-" + Guid.NewGuid().ToString("N"));

    public ComponentManagerTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "db"));
        StarwardDatabase.SetDatabase(Path.Combine(_root, "db"));
    }

    public void Dispose()
    {
        StarwardDatabase.Reset();
        try { Directory.Delete(_root, recursive: true); } catch { }
    }

    [Fact]
    public void InstallArchive_copies_dlls_and_applies_them_to_a_prefix()
    {
        var manager = new ComponentManager(_root);
        string archive = CreateArchive("dxvk-3.0", ("x64", "d3d11.dll"), ("x32", "d3d9.dll"));

        var result = manager.InstallArchive(ComponentKind.Dxvk, "v3.0", archive);

        Assert.True(result.Success, result.Message);
        Assert.Equal("3.0", result.Version);
        Assert.Contains("3.0", manager.Installed(ComponentKind.Dxvk));
        Assert.True(manager.SetActive(ComponentKind.Dxvk, "3.0").Success);
        Assert.Equal("3.0", manager.ActiveVersion(ComponentKind.Dxvk));

        string prefix = Path.Combine(_root, "prefix");
        string? overrides = manager.ApplyToPrefix(prefix);
        Assert.True(File.Exists(Path.Combine(prefix, "drive_c", "windows", "system32", "d3d11.dll")));
        Assert.True(File.Exists(Path.Combine(prefix, "drive_c", "windows", "syswow64", "d3d9.dll")));
        Assert.Contains("d3d11=n,b", overrides);
        Assert.Contains("d3d9=n,b", overrides);

        Assert.True(manager.Remove(ComponentKind.Dxvk, "3.0").Success);
        Assert.Null(manager.ActiveVersion(ComponentKind.Dxvk));
        Assert.Empty(manager.Installed(ComponentKind.Dxvk));
    }

    [Fact]
    public void Sources_are_persisted_and_validated()
    {
        var manager = new ComponentManager(_root, new AppSettings());

        Assert.True(manager.SetSource(ComponentKind.Dxvk, "doitsujin/dxvk"));
        Assert.False(manager.SetSource(ComponentKind.Vkd3d, "not a repo"));
        Assert.Equal("doitsujin/dxvk", new ComponentManager(_root, new AppSettings()).Source(ComponentKind.Dxvk));
        Assert.Equal(AppSettings.DefaultVkd3dSource, manager.Source(ComponentKind.Vkd3d));
        Assert.False(ReleaseDownloader.IsValidRepository("../bad/repo"));
        Assert.True(ReleaseDownloader.IsValidRepository("doitsujin/dxvk"));
    }

    [Fact]
    public void Invalid_version_and_empty_archive_are_rejected()
    {
        var manager = new ComponentManager(_root);
        string archive = CreateArchive("empty-1.0");

        Assert.False(manager.InstallArchive(ComponentKind.Dxvk, "../escape", archive).Success);
        var result = manager.InstallArchive(ComponentKind.Dxvk, "1.0", archive);
        Assert.False(result.Success);
        Assert.Empty(manager.Installed(ComponentKind.Dxvk));
        Assert.False(manager.SetActive(ComponentKind.Dxvk, "missing").Success);
    }

    private string CreateArchive(string folder, params (string Directory, string File)[] files)
    {
        string staging = Path.Combine(_root, "staging-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(staging, folder));
        foreach (var (directory, file) in files)
        {
            string path = Path.Combine(staging, folder, directory);
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path, file), "stub");
        }
        string archive = Path.Combine(_root, "archive-" + Guid.NewGuid().ToString("N") + ".tar.gz");
        var info = new System.Diagnostics.ProcessStartInfo("tar")
        {
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        info.ArgumentList.Add("-czf");
        info.ArgumentList.Add(archive);
        info.ArgumentList.Add("-C");
        info.ArgumentList.Add(staging);
        info.ArgumentList.Add(".");
        using var process = System.Diagnostics.Process.Start(info) ?? throw new InvalidOperationException("tar not found");
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
        return archive;
    }
}
