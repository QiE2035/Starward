using Starward.Linux.Games;
using Xunit;

namespace Starward.Tests.Games;

public sealed class GameWrapperTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "sw-wrapper-" + Guid.NewGuid().ToString("N"));

    public GameWrapperTests() => Directory.CreateDirectory(_folder);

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
    public void Splits_quoted_arguments_without_a_shell()
    {
        Assert.Equal(["--profile", "my profile", "value"], CommandLine.Split("--profile \"my profile\" value"));
        Assert.Equal(["ab"], CommandLine.Split("a\"b"));
        Assert.Empty(CommandLine.Split("   "));
    }

    [Fact]
    public void None_returns_no_wrapper_command()
    {
        Assert.Null(WrapperCommandBuilder.Build(
            new GameWrapperConfig { GameBiz = "hk4e_cn" },
            "/opt/proton",
            ["waitforexitandrun", "/games/YuanShen.exe"]));
    }

    [Fact]
    public void Custom_wrapper_is_placed_before_the_untouched_proton_command()
    {
        string wrapper = Path.Combine(_folder, "wrap.sh");
        File.WriteAllText(wrapper, "#!/bin/sh\n");

        var command = WrapperCommandBuilder.Build(
            new GameWrapperConfig
            {
                GameBiz = "hk4e_cn",
                Mode = WrapperMode.Custom,
                CustomCommand = $"\"{wrapper}\" --profile \"my games\"",
            },
            "/opt/proton",
            ["waitforexitandrun", "/games/hk4e_cn/YuanShen.exe"]);

        Assert.NotNull(command);
        Assert.Equal(wrapper, command!.ExecutablePath);
        Assert.Equal(["--profile", "my games", "/opt/proton", "waitforexitandrun", "/games/hk4e_cn/YuanShen.exe"], command.Arguments);
    }

    [Fact]
    public void Custom_wrapper_rejects_an_empty_or_missing_program()
    {
        Assert.Throws<InvalidOperationException>(() => WrapperCommandBuilder.Build(
            new GameWrapperConfig { Mode = WrapperMode.Custom, CustomCommand = " " },
            "/opt/proton",
            ["run"]));
        Assert.Throws<FileNotFoundException>(() => WrapperCommandBuilder.Build(
            new GameWrapperConfig { Mode = WrapperMode.Custom, CustomCommand = Path.Combine(_folder, "missing") },
            "/opt/proton",
            ["run"]));
    }

    [Fact]
    public void Gamescope_inserts_its_arguments_before_the_argument_separator()
    {
        string gamescope = Path.Combine(_folder, "gamescope");
        File.WriteAllText(gamescope, "#!/bin/sh\n");
        string? oldPath = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", _folder + Path.PathSeparator + oldPath);
        try
        {
            var command = WrapperCommandBuilder.Build(
                new GameWrapperConfig
                {
                    Mode = WrapperMode.Gamescope,
                    Arguments = "-W 1920 -H 1080",
                },
                "/opt/proton",
                ["waitforexitandrun", "/games/YuanShen.exe"]);

            Assert.NotNull(command);
            Assert.Equal(gamescope, command!.ExecutablePath);
            Assert.Equal(
                ["-W", "1920", "-H", "1080", "--", "/opt/proton", "waitforexitandrun", "/games/YuanShen.exe"],
                command.Arguments);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", oldPath);
        }
    }

    [Fact]
    public void Gamemoderun_places_its_arguments_before_proton_without_a_separator()
    {
        string gamemoderun = Path.Combine(_folder, "gamemoderun");
        File.WriteAllText(gamemoderun, "#!/bin/sh\n");
        string? oldPath = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", _folder + Path.PathSeparator + oldPath);
        try
        {
            var command = WrapperCommandBuilder.Build(
                new GameWrapperConfig
                {
                    Mode = WrapperMode.Gamemoderun,
                    Arguments = "--dummy",
                },
                "/opt/proton",
                ["waitforexitandrun", "/games/YuanShen.exe"]);

            Assert.NotNull(command);
            Assert.Equal(gamemoderun, command!.ExecutablePath);
            Assert.Equal(
                ["--dummy", "/opt/proton", "waitforexitandrun", "/games/YuanShen.exe"],
                command.Arguments);
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", oldPath);
        }
    }

    [Fact]
    public void Missing_builtin_wrapper_reports_a_file_not_found_error()
    {
        string? oldPath = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", _folder);
        try
        {
            Assert.Throws<FileNotFoundException>(() => WrapperCommandBuilder.Build(
                new GameWrapperConfig { Mode = WrapperMode.Gamescope },
                "/opt/proton",
                ["run"]));
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", oldPath);
        }
    }

    [Fact]
    public void Wrapper_store_is_scoped_per_game_and_removes_default_entries()
    {
        var store = new GameWrapperStore(_folder);
        store.Save(new GameWrapperConfig
        {
            GameBiz = "hk4e_cn",
            Mode = WrapperMode.Gamescope,
            Arguments = "-W 1920",
        });
        store.Save(new GameWrapperConfig
        {
            GameBiz = "nap_cn",
            Mode = WrapperMode.Custom,
            CustomCommand = "/usr/local/bin/wrap",
        });

        Assert.Equal(WrapperMode.Gamescope, store.Load("hk4e_cn").Mode);
        Assert.Equal("-W 1920", store.Load("hk4e_cn").Arguments);
        Assert.Equal("/usr/local/bin/wrap", store.Load("nap_cn").CustomCommand);
        Assert.True(store.Load("hyg_cn").IsDefault);

        store.Save(new GameWrapperConfig { GameBiz = "hk4e_cn" });

        Assert.True(store.Load("hk4e_cn").IsDefault);
        Assert.Equal(WrapperMode.Custom, store.Load("nap_cn").Mode);
    }

    [Fact]
    public void Corrupt_wrapper_file_degrades_to_the_default_config()
    {
        File.WriteAllText(Path.Combine(_folder, "game-wrappers.json"), "{ not json");

        Assert.True(new GameWrapperStore(_folder).Load("hk4e_cn").IsDefault);
    }
}
