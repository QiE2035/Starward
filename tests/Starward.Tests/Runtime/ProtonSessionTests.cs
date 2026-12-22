using Xunit;
using Starward.Linux.Runtime;

namespace Starward.Tests.Runtime;

public sealed class ProtonSessionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sw-session-" + Guid.NewGuid().ToString("N"));
    private readonly string _runtimeDirectory;
    private readonly string _gameDirectory;
    private readonly string _executable;

    public ProtonSessionTests()
    {
        _runtimeDirectory = Path.Combine(_root, "dwproton");
        Directory.CreateDirectory(Path.Combine(_runtimeDirectory, "files", "bin"));
        File.WriteAllText(Path.Combine(_runtimeDirectory, "proton"), "#!/usr/bin/env python3\n");
        File.WriteAllText(Path.Combine(_runtimeDirectory, "version"), "dwproton-11.0-18\n");

        _gameDirectory = Path.Combine(_root, "game");
        Directory.CreateDirectory(_gameDirectory);
        _executable = Path.Combine(_gameDirectory, "YuanShen.exe");
        File.WriteAllText(_executable, string.Empty);

        Directory.CreateDirectory(Path.Combine(_root, "prefix"));
        Directory.CreateDirectory(Path.Combine(_root, "steamclient"));
    }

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
    public void Builds_waitforexitandrun_arguments()
    {
        var plan = new ProtonSession().Build(CreateRequest());

        Assert.Equal(["waitforexitandrun", _executable], plan.Arguments);
        Assert.Equal(_gameDirectory, plan.WorkingDirectory);
        Assert.Equal(Path.Combine(_root, "prefix", "pfx"), plan.WinePrefix);
    }

    [Fact]
    public void Sets_only_the_four_required_compatibility_variables()
    {
        var plan = new ProtonSession().Build(CreateRequest());

        Assert.Equal(_root + "/prefix", plan.Environment["STEAM_COMPAT_DATA_PATH"]);
        Assert.Equal(_root + "/steamclient", plan.Environment["STEAM_COMPAT_CLIENT_INSTALL_PATH"]);
        Assert.Equal(_gameDirectory, plan.Environment["STEAM_COMPAT_INSTALL_PATH"]);
        Assert.False(plan.Environment.ContainsKey("UMU_ID"));
        Assert.False(plan.Environment.ContainsKey("MANGOHUD"));
        Assert.Contains("UMU_ID", plan.EnvironmentToUnset);
        Assert.Contains("MANGOHUD", plan.EnvironmentToUnset);
    }

    [Fact]
    public void MangoHud_is_forwarded_only_when_requested()
    {
        var plan = new ProtonSession().Build(CreateRequest() with
        {
            EnableMangoHud = true,
            MangoHudConfig = "fps_only,gpu_temp",
        });

        Assert.Equal("1", plan.Environment["MANGOHUD"]);
        Assert.Equal("fps_only,gpu_temp", plan.Environment["MANGOHUD_CONFIG"]);
        Assert.DoesNotContain("MANGOHUD", plan.EnvironmentToUnset);
    }


    [Fact]
    public void Proton_log_is_forwarded_only_when_requested()
    {
        var off = new ProtonSession().Build(CreateRequest());
        Assert.DoesNotContain("PROTON_LOG", off.Environment.Keys);
        Assert.Contains("PROTON_LOG", off.EnvironmentToUnset);

        var on = new ProtonSession().Build(CreateRequest() with { EnableProtonLog = true });

        Assert.Equal("1", on.Environment["PROTON_LOG"]);
        Assert.Equal(Path.Combine(_root, "prefix", "logs"), on.Environment["PROTON_LOG_DIR"]);
        Assert.DoesNotContain("PROTON_LOG", on.EnvironmentToUnset);
        Assert.DoesNotContain("PROTON_LOG_DIR", on.EnvironmentToUnset);
    }

    [Fact]
    public void Protonfixes_requires_explicit_opt_in_and_keeps_steam_exe()
    {
        var plan = new ProtonSession().Build(CreateRequest() with { ProtonFixesAppId = "umu-genshin" });

        Assert.Equal("umu-genshin", plan.Environment["UMU_ID"]);
        Assert.DoesNotContain("UMU_USE_STEAM", plan.Environment.Keys);
        Assert.Contains("UMU_USE_STEAM", plan.EnvironmentToUnset);
    }

    [Fact]
    public void Extra_arguments_are_appended_verbatim()
    {
        var plan = new ProtonSession().Build(CreateRequest() with
        {
            Arguments = ["-screen-fullscreen", "0"],
        });

        Assert.Equal(["waitforexitandrun", _executable, "-screen-fullscreen", "0"], plan.Arguments);
    }

    [Fact]
    public void Rejects_a_missing_executable()
    {
        var request = CreateRequest() with { ExecutablePath = Path.Combine(_gameDirectory, "missing.exe") };
        Assert.Throws<FileNotFoundException>(() => new ProtonSession().Build(request));
    }

    [Fact]
    public void Rejects_a_relative_prefix()
    {
        var request = CreateRequest() with { PrefixRoot = "prefix" };
        Assert.Throws<ArgumentException>(() => new ProtonSession().Build(request));
    }

    [Fact]
    public void Fallback_wine_uses_wineprefix_and_drops_steam_variables()
    {
        string wine = Path.Combine(_root, "wine");
        File.WriteAllText(wine, string.Empty);
        var request = CreateRequest() with
        {
            Runtime = new ProtonRuntime("wine", "系统 Wine", "9.0", _root, wine, "", RunnerKind.Wine),
            SteamAppId = "123",
        };

        var plan = new ProtonSession().Build(request);

        Assert.Equal([_executable], plan.Arguments);
        Assert.Equal(Path.Combine(_root, "prefix", "pfx"), plan.Environment["WINEPREFIX"]);
        Assert.Equal(Path.Combine(_root, "prefix"), plan.Environment["STARWARD_WINE_PREFIX"]);
        Assert.False(plan.Environment.ContainsKey("STEAM_COMPAT_APP_ID"));
        Assert.False(plan.Environment.ContainsKey("STEAM_COMPAT_DATA_PATH"));
        Assert.Contains("STEAM_COMPAT_DATA_PATH", plan.EnvironmentToUnset);
        Assert.DoesNotContain("WINEPREFIX", plan.EnvironmentToUnset);
    }

    [Fact]
    public void Umu_runner_sets_game_id_and_optional_proton_path()
    {
        string umu = Path.Combine(_root, "umu-run");
        File.WriteAllText(umu, string.Empty);
        var request = CreateRequest() with
        {
            Runtime = new ProtonRuntime("umu-run", "umu-run", "1.4.3", _root, umu, "", RunnerKind.Umu),
            UmuProtonPath = "/opt/proton",
            WineDllOverrides = "d3d11=n,b",
        };

        var plan = new ProtonSession().Build(request);

        Assert.Equal("starward", plan.Environment["GAMEID"]);
        Assert.Equal("/opt/proton", plan.Environment["PROTONPATH"]);
        Assert.Equal("d3d11=n,b", plan.Environment["WINEDLLOVERRIDES"]);
        Assert.DoesNotContain("GAMEID", plan.EnvironmentToUnset);
        Assert.DoesNotContain("PROTONPATH", plan.EnvironmentToUnset);
        Assert.DoesNotContain("WINEDLLOVERRIDES", plan.EnvironmentToUnset);
    }

    [Fact]
    public void Custom_runner_puts_custom_arguments_before_the_game()
    {
        string runner = Path.Combine(_root, "custom-runner");
        File.WriteAllText(runner, string.Empty);
        var request = CreateRequest() with
        {
            Runtime = new ProtonRuntime("custom:tester", "Tester", "自定义", _root, runner, "",
                RunnerKind.Custom, ["--wrapper", "fast"]),
            Arguments = ["-windowed"],
        };

        var plan = new ProtonSession().Build(request);

        Assert.Equal(["--wrapper", "fast", _executable, "-windowed"], plan.Arguments);
    }

    private ProtonLaunchRequest CreateRequest() => new(
        new ProtonRuntime("dwproton", "dwproton", "dwproton-11.0-18", _runtimeDirectory,
            Path.Combine(_runtimeDirectory, "proton"), Path.Combine(_runtimeDirectory, "files")),
        Path.Combine(_root, "prefix"),
        Path.Combine(_root, "steamclient"),
        _gameDirectory,
        _executable);
}
