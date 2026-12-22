using Starward.Linux.Games;
using Starward.Linux.Runtime;
using Xunit;

namespace Starward.Tests.Games;

public sealed class ExtraProgramStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sw-extra-" + Guid.NewGuid().ToString("N"));

    public ExtraProgramStoreTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // best effort
        }
    }

    [Fact]
    public void An_empty_store_returns_no_programs()
    {
        Assert.Empty(new ExtraProgramStore(_folder).Load());
    }

    [Fact]
    public void Round_trips_programs_with_their_timing()
    {
        var store = new ExtraProgramStore(_folder);
        var programs = new[]
        {
            new ExtraProgram { Name = "BetterGI", Path = "/opt/bettergi", Timing = ExtraProgramTiming.Manual, Arguments = ["--auto"] },
            new ExtraProgram { Name = "obs", Path = "/usr/bin/obs", Timing = ExtraProgramTiming.AfterGameStart, Enabled = false },
        };

        store.Save(programs);
        var loaded = store.Load();

        Assert.Equal(2, loaded.Count);
        Assert.Equal(ExtraProgramTiming.Manual, loaded[0].Timing);
        Assert.Equal(["--auto"], loaded[0].Arguments);
        Assert.False(loaded[1].Enabled);
    }

    [Fact]
    public void A_corrupt_file_degrades_to_an_empty_list()
    {
        File.WriteAllText(Path.Combine(_folder, "extra-programs.json"), "{ not json");

        Assert.Empty(new ExtraProgramStore(_folder).Load());
    }
}

public sealed class DebugShellTests
{
    private static ProtonLaunchPlan Plan() => new(
        ["waitforexitandrun", "/games/hk4e_cn/YuanShen.exe"],
        new Dictionary<string, string>
        {
            ["STEAM_COMPAT_DATA_PATH"] = "/prefix",
            ["STEAM_COMPAT_CLIENT_INSTALL_PATH"] = "/client",
        },
        ["UMU_ID", "WINEPREFIX"],
        "/games/hk4e_cn",
        "/prefix");

    [Fact]
    public void Resolves_the_first_terminal_that_exists_on_path()
    {
        var folder = Path.Combine(Path.GetTempPath(), "sw-term-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, "xterm"), "");

            var terminal = DebugShell.Resolve(folder);

            Assert.NotNull(terminal);
            Assert.Equal("xterm", terminal!.Executable);
            Assert.Equal(Path.GetFullPath(Path.Combine(folder, "xterm")), terminal.ResolvedPath);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void No_terminal_on_path_is_not_an_error()
    {
        var folder = Path.Combine(Path.GetTempPath(), "sw-term-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            Assert.Null(DebugShell.Resolve(folder));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void The_shell_inherits_the_plan_environment_and_drops_the_ambient_one()
    {
        var arguments = DebugShell.BuildArguments(new TerminalCommand("konsole", "-e"), Plan());

        Assert.Equal("-e", arguments[0]);
        Assert.Equal("env", arguments[1]);
        Assert.Contains("STEAM_COMPAT_DATA_PATH=/prefix", arguments);
        Assert.Contains("-u", arguments);
        Assert.Contains("UMU_ID", arguments);
        Assert.Equal("/bin/bash", arguments[^1]);
        var list = arguments.ToList();
        Assert.True(
            list.LastIndexOf("-u") < list.FindIndex(x => x.Contains('=')),
            "GNU env rejects -u after NAME=VALUE.");
    }

    [Fact]
    public void The_copyable_command_quotes_paths_with_spaces()
    {
        var plan = Plan() with { WorkingDirectory = "/games/hk4e cn" };

        var text = DebugShell.Describe(new TerminalCommand("konsole", "-e"), plan);

        Assert.StartsWith("cd '/games/hk4e cn' && konsole -e env ", text);
    }
}
