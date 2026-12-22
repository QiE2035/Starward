using Starward.Linux.Games;
using Starward.Linux.Process;
using Starward.Linux.Runtime;
using Xunit;

namespace Starward.Tests.Games;

public sealed class ExtraProgramConfigurationTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sw-extra-config-" + Guid.NewGuid().ToString("N"));

    public ExtraProgramConfigurationTests() => Directory.CreateDirectory(_folder);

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

    private static ProtonLaunchPlan Plan(string? workingDirectory = null) => new(
        ["waitforexitandrun", "/games/YuanShen.exe"],
        new Dictionary<string, string>
        {
            ["STEAM_COMPAT_DATA_PATH"] = "/prefix",
            ["STARWARD_TEST_MARKER"] = "from-plan",
        },
        ["UMU_ID", "STARWARD_TEST_REMOVED"],
        workingDirectory ?? "/games",
        "/prefix");

    private string Script(string name, string body)
    {
        string path = Path.Combine(_folder, name);
        File.WriteAllText(path, "#!/bin/sh\n" + body);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    [Fact]
    public void Programs_are_scoped_per_game_without_touching_other_games()
    {
        var store = new ExtraProgramStore(_folder);
        store.SaveForGame("hk4e_cn",
        [
            new ExtraProgram { Name = "BetterGI", Path = "/opt/bettergi", Timing = ExtraProgramTiming.Manual },
        ]);
        store.SaveForGame("nap_cn",
        [
            new ExtraProgram { Name = "obs", Path = "/usr/bin/obs", Timing = ExtraProgramTiming.AfterGameStart },
        ]);

        store.SaveForGame("hk4e_cn",
        [
            new ExtraProgram { Name = "BetterGI", Path = "/opt/bettergi", Timing = ExtraProgramTiming.Manual, Enabled = false },
        ]);

        Assert.Equal("hk4e_cn", store.LoadForGame("hk4e_cn").Single().GameBiz);
        Assert.False(store.LoadForGame("hk4e_cn").Single().Enabled);
        Assert.Equal("obs", store.LoadForGame("nap_cn").Single().Name);
        Assert.Empty(store.LoadForGame("hyg_cn"));
    }

    [Fact]
    public void Exact_executables_are_allowed_while_siblings_are_not()
    {
        string allowed = Path.Combine(_folder, "allowed");
        string sibling = Path.Combine(_folder, "other");
        File.WriteAllText(allowed, "");
        File.WriteAllText(sibling, "");

        var policy = new RuntimeExecutablePolicy(allowedExecutables: [allowed]);

        Assert.True(policy.IsAllowed(allowed));
        Assert.False(policy.IsAllowed(sibling));
    }

    [Fact]
    public void Inherited_environment_keeps_the_prefix_and_working_directory()
    {
        string output = Path.Combine(_folder, "out-env.txt");
        string program = Script("env-program.sh", $"printf '%s|%s|%s' \"$STARWARD_TEST_MARKER\" \"$STEAM_COMPAT_DATA_PATH\" \"$PWD\" > \"$1\"\n");
        var process = ExtraProgramLauncher.Start(
            new ExtraProgram
            {
                Name = "env test",
                Path = program,
                Arguments = [output],
                InheritGameEnvironment = true,
            },
            Plan(),
            _folder);

        Assert.True(process.WaitForExit(5000));
        process.Dispose();
        Assert.Equal($"from-plan|/prefix|{_folder}", File.ReadAllText(output));
    }

    [Fact]
    public void Non_inherited_environment_omits_the_game_environment_but_keeps_the_default_directory()
    {
        string output = Path.Combine(_folder, "out-env.txt");
        string program = Script("env-program.sh", $"printf '%s|%s|%s' \"${{STARWARD_TEST_MARKER:-missing}}\" \"${{STEAM_COMPAT_DATA_PATH:-missing}}\" \"$PWD\" > \"$1\"\n");
        var process = ExtraProgramLauncher.Start(
            new ExtraProgram
            {
                Name = "env test",
                Path = program,
                Arguments = [output],
                InheritGameEnvironment = false,
            },
            Plan(),
            _folder);

        Assert.True(process.WaitForExit(5000));
        process.Dispose();
        Assert.Equal($"missing|missing|{_folder}", File.ReadAllText(output));
    }

    [Fact]
    public void Rejects_relative_paths_and_missing_working_directories()
    {
        Assert.Throws<ArgumentException>(() => ExtraProgramLauncher.Start(
            new ExtraProgram { Path = "relative/program" },
            Plan(),
            _folder));

        string program = Script("program.sh", "exit 0\n");
        Assert.Throws<DirectoryNotFoundException>(() => ExtraProgramLauncher.Start(
            new ExtraProgram { Path = program, WorkingDirectory = Path.Combine(_folder, "missing") },
            Plan(),
            _folder));
    }
}
