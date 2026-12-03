using Starward.Linux.Process;
using Xunit;

namespace Starward.Tests.Process;

public sealed class ProcessRunnerTests
{
    [Fact]
    public void Builds_argv_without_a_shell()
    {
        var request = new ProcessRequest(
            new ExecutableSpec("/usr/bin/wine", "wine"),
            new[] { "explorer", "/desktop=anime,1920x1080", @"Z:\game\game.exe", "-window-mode exclusive" });

        var startInfo = ProcessRunner.CreateStartInfo(request);

        Assert.False(startInfo.UseShellExecute);
        Assert.Equal("/usr/bin/wine", startInfo.FileName);
        Assert.Equal(4, startInfo.ArgumentList.Count);
        Assert.Equal(@"Z:\game\game.exe", startInfo.ArgumentList[2]);
        Assert.Equal("-window-mode exclusive", startInfo.ArgumentList[3]);
    }

    [Fact]
    public void Rejects_relative_executable_paths()
    {
        var request = new ProcessRequest(new ExecutableSpec("wine", "wine"), Array.Empty<string>());
        Assert.Throws<ArgumentException>(() => ProcessRunner.CreateStartInfo(request));
    }

    [Fact]
    public void Rejects_nul_in_arguments()
    {
        var request = new ProcessRequest(new ExecutableSpec("/usr/bin/wine", "wine"), new[] { "a\0b" });
        Assert.Throws<ArgumentException>(() => ProcessRunner.CreateStartInfo(request));
    }

    [Theory]
    [InlineData("/usr/bin/wine", true)]
    [InlineData("/usr/bin/wine64", true)]
    [InlineData("/usr/bin/umu-run", true)]
    [InlineData("/usr/bin/gamescope", true)]
    [InlineData("/usr/bin/mangohud", true)]
    [InlineData("/usr/bin/gamemoderun", true)]
    [InlineData("/usr/bin/bash", false)]
    [InlineData("/usr/bin/7z", false)]
    [InlineData("/usr/bin/grim", false)]
    [InlineData("/usr/bin/xdg-open", false)]
    public void Allowlist_contains_only_game_runtimes(string path, bool expected)
    {
        var policy = new RuntimeExecutablePolicy();
        Assert.Equal(expected, policy.IsAllowed(path));
    }

    [Fact]
    public void Allowlist_accepts_configured_runtime_roots()
    {
        var policy = new RuntimeExecutablePolicy(new[] { "/opt/starward/runtime" });
        Assert.True(policy.IsAllowed("/opt/starward/runtime/custom-wine"));
        Assert.False(policy.IsAllowed("/opt/starward-other/custom-wine"));
    }
}
