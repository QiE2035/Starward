using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.GameInstall;
using Starward.GameInstall.Service;

namespace Starward.Linux.GameInstall;

/// <summary>One install task as the UI needs it, flattened from the upstream progress object.</summary>
/// <param name="GameBiz">Which game the task belongs to.</param>
/// <param name="InstallPath">Where it installs.</param>
/// <param name="Operation">Install, update, repair or predownload.</param>
/// <param name="State">Running, paused, finished or stopped.</param>
/// <param name="Step">The step machine's current step.</param>
/// <param name="Percent">0–1 for the current step.</param>
/// <param name="Message">A human-readable line, when the pipeline supplies one.</param>
/// <param name="Error">The failure text when the task ended badly.</param>
/// <param name="NetworkFinished">Bytes fetched so far.</param>
/// <param name="NetworkTotal">Bytes to fetch.</param>
public sealed record InstallSnapshot(
    string GameBiz,
    string? InstallPath,
    GameInstallOperation Operation,
    RunnerState State,
    RunnerStep Step,
    double Percent,
    string? Message,
    string? Error,
    long NetworkFinished,
    long NetworkTotal)
{
    /// <summary>True while the pipeline is doing work.</summary>
    public bool IsRunning => State is RunnerState.Running or RunnerState.Queue;

    /// <summary>One line for a status label.</summary>
    public string Describe() =>
        Error is { Length: > 0 } ? $"失败：{Error}"
        : $"{Step} · {Percent * 100:0.#}%{(NetworkTotal > 0 ? $" · {GameInstallPlan.Bytes(NetworkFinished)}/{GameInstallPlan.Bytes(NetworkTotal)}" : "")}";
}


/// <summary>Outcome of <see cref="InstallService.UninstallAsync"/>.</summary>
/// <param name="Success">True when the folder is gone.</param>
/// <param name="Error">Why it survived, when it did.</param>
public sealed record UninstallResult(bool Success, string? Error);


/// <summary>
/// Drives the upstream install pipeline for the Linux app.
/// </summary>
/// <remarks>
/// The pipeline keeps its own task table keyed by game and reports through polling, so this type is a thin
/// adapter: it builds the request, hands it to <see cref="GameInstallRunner"/> and flattens
/// <see cref="GameInstallRunner.GetAllProgress"/> for the UI. Nothing here duplicates the installer.
/// </remarks>
public sealed class InstallService : IDisposable
{
    private readonly ServiceProvider _provider;

    private readonly GameInstallRunner _runner;

    private readonly ConcurrentDictionary<string, InstallSnapshot> _tasks = new();

    private readonly IServiceScope _scope;

    private Task? _initialize;

    /// <param name="provider">Container from <see cref="GameInstallHost.Create"/>; disposed with this instance.</param>
    public InstallService(ServiceProvider? provider = null)
    {
        _provider = provider ?? GameInstallHost.Create();
        // One scope for this service's lifetime: the launcher map lives on the scoped HoYoPlayService, so building
        // the map in one scope and reading it from another would read an empty map.
        _scope = _provider.CreateScope();
        _runner = _provider.GetRequiredService<GameInstallRunner>();
    }


    /// <summary>
    /// The launcher configurations the pipeline works from.
    /// </summary>
    /// <remarks>
    /// A launcher id is not something the game id implies; the Windows app keeps this list in its settings and
    /// hands it to <see cref="HoYoPlayService.UpdateLauncherClientMapAsync"/>, which then maps every game the
    /// launcher lists to the client that serves it. The port keeps the same shape but ships the two official
    /// launchers, since the settings UI for adding more has no Linux equivalent yet.
    /// </remarks>
    public static IReadOnlyList<LauncherConfig> DefaultLauncherConfigs { get; } =
    [
        new LauncherConfig(GameInstallHost.ChinaLauncherId, 1, 0, ServerRegion.miHoYo),
        new LauncherConfig(GameInstallHost.GlobalLauncherId, 1, 0, ServerRegion.HoYoverse),
    ];


    /// <summary>
    /// Populates the launcher map, which every other call depends on. Safe to await repeatedly.
    /// </summary>
    public Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        return _initialize ??= InitializeCoreAsync(cancellationToken);
    }


    private async Task InitializeCoreAsync(CancellationToken cancellationToken)
    {
        HoYoPlayService service = _scope.ServiceProvider.GetRequiredService<HoYoPlayService>();
        await service.UpdateLauncherClientMapAsync(DefaultLauncherConfigs, cancellationToken);
        Logger.Info($"install launcher map ready: {string.Join(", ", DefaultLauncherConfigs.Select(x => x.Id))}");
    }


    /// <summary>
    /// Starts, resumes or retries an install task for one game.
    /// </summary>
    /// <param name="game">The game to install, with its launcher configuration (channel decides the package).</param>
    /// <param name="installPath">Target directory; the pipeline creates it.</param>
    /// <param name="operation">Install, update, repair or predownload.</param>
    /// <param name="audioLanguage">Voice-over language to fetch.</param>
    public async Task<InstallSnapshot> StartAsync(GameId game, string installPath, GameInstallOperation operation = GameInstallOperation.Install, AudioLanguage audioLanguage = AudioLanguage.Chinese, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentException.ThrowIfNullOrWhiteSpace(installPath);
        await InitializeAsync(cancellationToken);
        var request = new GameInstallRequest
        {
            GameId = game,
            LauncherConfig = ResolveConfig(game),
            InstallPath = installPath,
            Operation = operation,
            AudioLanguage = audioLanguage,
            CategoryScenario = CategoryScenario.CATEGORY_SCENARIO_FULL,
        };
        // The runner only starts a task it has a context for; creating one is idempotent and cheap when it exists.
        await _runner.CreateContextAsync(request, cancellationToken);
        return Remember(_runner.StartOrContinueTask(request));
    }


    /// <summary>Creates the task without starting it, which is what the pipeline's own dialog does first.</summary>
    public async Task<InstallSnapshot> PrepareAsync(GameId game, string installPath, GameInstallOperation operation = GameInstallOperation.Install, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentException.ThrowIfNullOrWhiteSpace(installPath);
        await InitializeAsync(cancellationToken);
        var request = new GameInstallRequest
        {
            GameId = game,
            LauncherConfig = ResolveConfig(game),
            InstallPath = installPath,
            Operation = operation,
            CategoryScenario = CategoryScenario.CATEGORY_SCENARIO_FULL,
        };
        return Remember(await _runner.CreateContextAsync(request, cancellationToken));
    }


    /// <summary>
    /// Removes an installed game folder, keeping screenshots when a backup path is given.
    /// </summary>
    /// <remarks>
    /// The removal itself is upstream's, including its guard against deleting a filesystem root; this only supplies
    /// the launcher configuration it needs and flattens the response.
    /// </remarks>
    /// <param name="game">The installed game.</param>
    /// <param name="installPath">The folder to delete.</param>
    /// <param name="screenshotPath">Where the game's screenshots live, if they should be rescued.</param>
    /// <param name="screenshotBackupPath">Where to move them first; skipped when null.</param>
    public async Task<UninstallResult> UninstallAsync(GameId game, string installPath, string? screenshotPath = null, string? screenshotBackupPath = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentException.ThrowIfNullOrWhiteSpace(installPath);
        await InitializeAsync(cancellationToken);
        var request = new UninstallGameRequest
        {
            GameId = game,
            LauncherConfig = ResolveConfig(game),
            InstallPath = installPath,
            ScreenshotPath = screenshotPath,
            ScreenshotBackupPath = screenshotBackupPath,
        };
        _tasks.TryRemove(game.GameBiz.Value, out _);
        UninstallGameResponse response = await _runner.UninstallGameAsync(request, cancellationToken);
        Logger.Info($"uninstall {game.GameBiz.Value} at {installPath}: {response.Success}");
        return new UninstallResult(response.Success, response.ErrorMessage);
    }


    /// <summary>Pauses a running task, keeping its partial files.</summary>
    public InstallSnapshot Pause(GameId game, string installPath) =>
        Remember(_runner.PauseTask(Request(game, installPath)));


    /// <summary>Stops a task and discards what it downloaded for the current step.</summary>
    public InstallSnapshot Stop(GameId game, string installPath) =>
        Remember(_runner.StopTask(Request(game, installPath)));


    /// <summary>
    /// Every task the pipeline is working on, freshly read.
    /// </summary>
    /// <remarks>
    /// The pipeline reports by polling rather than by events, and asking for its progress is also what lets it
    /// retire finished tasks, so this refreshes the tracked snapshots on every call.
    /// </remarks>
    public IReadOnlyList<InstallSnapshot> All()
    {
        foreach (GameInstallProgressDTO dto in _runner.GetAllProgress())
        {
            InstallSnapshot snapshot = ToSnapshot(dto);
            _tasks[snapshot.GameBiz] = snapshot;
        }

        return _tasks.Values.ToArray();
    }


    /// <summary>The current state of one game's task, or null when none was started.</summary>
    public InstallSnapshot? Find(GameId game)
    {
        All();
        return _tasks.GetValueOrDefault(game.GameBiz.Value);
    }


    private GameInstallRequest Request(GameId game, string installPath) => new()
    {
        GameId = game,
        LauncherConfig = ResolveConfig(game),
        InstallPath = installPath,
    };


    /// <summary>
    /// The launcher configuration for a game, which decides which package the pipeline asks for.
    /// </summary>
    /// <remarks>
    /// This is not derivable from the game id: it comes from the launcher API's game list, exactly as the Windows
    /// app does it. <see cref="HoYoPlayService"/> is scoped, so it is resolved through its own scope.
    /// </remarks>
    private LauncherConfig ResolveConfig(GameId game)
    {
        HoYoPlayService service = _scope.ServiceProvider.GetRequiredService<HoYoPlayService>();
        return service.GetLauncherConfig(game)
               ?? throw new ArgumentException($"the launcher api knows no configuration for {game.GameBiz}", nameof(game));
    }


    private static InstallSnapshot ToSnapshot(GameInstallProgressDTO progress) => new(
        progress.GameId.GameBiz,
        progress.InstallPath,
        (GameInstallOperation)progress.Operation,
        (RunnerState)progress.State,
        (RunnerStep)progress.Step,
        progress.PercentProgress,
        progress.ProgressDisplay == 0 ? null : ((ProgressDisplay)progress.ProgressDisplay).ToString(),
        progress.ErrorMessage,
        progress.NetworkFinishedBytes,
        progress.NetworkTotalBytes);


    private InstallSnapshot Remember(GameInstallProgress progress)
    {
        InstallSnapshot snapshot = ToSnapshot(progress);
        _tasks[snapshot.GameBiz] = snapshot;
        return snapshot;
    }


    private static InstallSnapshot ToSnapshot(GameInstallProgress progress) => new(
        progress.GameId.GameBiz.Value,
        progress.InstallPath,
        progress.Operation,
        progress.State,
        progress.Step,
        progress.PercentProgress,
        progress.ProgressDisplay == ProgressDisplay.None ? null : progress.ProgressDisplay.ToString(),
        progress.ErrorMessage,
        progress.NetworkFinishedBytes,
        progress.NetworkTotalBytes);


    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }
}
