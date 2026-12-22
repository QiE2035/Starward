using Starward.Core;
using Starward.Linux.Process;
using Starward.Linux.Runtime;
using Starward.Linux.Settings;

namespace Starward.Linux.Games;

/// <summary>
/// 负责：把「启动这个游戏」的请求落到 Linux 运行时（dwproton 第一优先，兜底 runner 后续接入），
/// 并返回一个可供调用方观测的 <see cref="System.Diagnostics.Process"/>。
/// 不负责：决定装哪个渠道包、写 config.ini、附加程序、游玩时长记录 —— 这些仍由上游页面与
/// <see cref="LinuxPathService"/> 各自负责。
/// 何时更新：运行时分派规则（proton 之外的 runner）、prefix 布局、HUD 透传口径变化时。
/// </summary>
public sealed class GameLaunchService
{
    private readonly LinuxPathService _paths;
    private readonly ProtonLocator _locator;
    private readonly RuntimeLocator _runtimeLocator;
    private readonly ComponentManager _components;
    private readonly PrefixMetadataStore _store;
    private readonly AppSettings _settings;
    private readonly ExtraProgramStore _extraPrograms;
    private readonly GameWrapperStore _wrappers;

    public GameLaunchService(
        LinuxPathService? paths = null,
        ProtonLocator? locator = null,
        AppSettings? settings = null,
        RuntimeLocator? runtimeLocator = null)
    {
        _paths = paths ?? new LinuxPathService();
        string runtimesRoot = Path.Combine(_paths.DataDirectory, "runtimes");
        _locator = locator ?? new ProtonLocator(managedRoot: runtimesRoot);
        _runtimeLocator = runtimeLocator
            ?? new RuntimeLocator(_locator, locator is null ? new FallbackRunnerLocator(runtimesRoot) : null);
        _store = new PrefixMetadataStore();
        _settings = settings ?? new AppSettings();
        _extraPrograms = new ExtraProgramStore(_paths.DataDirectory);
        _wrappers = new GameWrapperStore(_paths.DataDirectory);
        _components = new ComponentManager(_paths.DataDirectory, _settings);
    }

    /// <summary>
    /// 用户显式指定的运行时优先；未指定或已失效时回退到第一个可用运行时。
    /// 没有可用运行时返回 null（调用方负责提示用户去「运行环境」页）。
    /// </summary>
    public ProtonRuntime? ResolveRuntime()
    {
        var runtimes = _runtimeLocator.Locate();
        string? wanted = _settings.DefaultRuntimeId;
        if (!string.IsNullOrWhiteSpace(wanted)
            && runtimes.FirstOrDefault(x => x.Id == wanted && x.IsUsable) is { } preferred)
        {
            return preferred;
        }
        return runtimes.FirstOrDefault(x => x.IsUsable);
    }

    /// <summary>
    /// 拉起游戏。上游只给了可执行文件与一串参数，这里负责 prefix、环境、proton 参数与日志目录。
    /// </summary>
    /// <param name="gameBiz">上游游戏业务标识；prefix 目录名由 <see cref="GamePrefixName.For"/> 决定。</param>
    /// <param name="executablePath">游戏 exe 的绝对路径。</param>
    /// <param name="arguments">上游拼好的参数字符串（可能含引号）。</param>
    public async Task<System.Diagnostics.Process?> StartAsync(
        GameBiz gameBiz,
        string executablePath,
        string? arguments,
        CancellationToken cancellationToken = default)
    {
        string prefixKey = GamePrefixName.For(gameBiz);
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        var fullExecutable = Path.GetFullPath(executablePath);
        var installDirectory = Path.GetDirectoryName(fullExecutable)
            ?? throw new ArgumentException("The executable has no parent directory.", nameof(executablePath));

        var runtime = ResolveRuntime()
            ?? throw new InvalidOperationException("没有可用的运行时，先在「运行环境」页安装或指定一个。");

        var plan = BuildPlan(runtime, prefixKey, installDirectory, fullExecutable, SplitArguments(arguments));

        // 启动前预检：同 prefix 已有进程组时不能静默并发启动（反作弊不放行第二次，见 AGENTS.md「prefix 模型」）。
        // 抛给调用方显示，不做「等一等再启动」的静默重试。
        var occupying = PrefixProcesses.Find(plan.WinePrefix);
        if (occupying.Count > 0)
        {
            throw new PrefixBusyException(plan.WinePrefix, occupying);
        }

        var wrapper = WrapperCommandBuilder.Build(_wrappers.Load(gameBiz.Value), runtime.ProtonScriptPath, plan.Arguments);
        var executable = wrapper is null
            ? new ExecutableSpec(runtime.ProtonScriptPath, "proton")
            : new ExecutableSpec(wrapper.ExecutablePath, Path.GetFileName(wrapper.ExecutablePath));
        var runner = new ProcessRunner(wrapper is null
            ? new RuntimeExecutablePolicy([runtime.RootDirectory])
            : new RuntimeExecutablePolicy([runtime.RootDirectory], [wrapper.ExecutablePath]));
        var request = new ProcessRequest(
            executable,
            wrapper?.Arguments ?? plan.Arguments,
            plan.WorkingDirectory,
            plan.Environment,
            EnvironmentToRemove: plan.EnvironmentToUnset);

        var proton = runner.Start(request, Path.Combine(plan.PrefixRoot, "logs"));

        try
        {
            var previous = _store.Load(plan.PrefixRoot);
            var metadata = PrefixMetadataStore.ForLaunch(prefixKey, runtime, previous, DateTimeOffset.Now);
            _store.Save(plan.PrefixRoot, metadata);
        }
        catch (IOException)
        {
            // Metadata only drives the runtime page; never block a game launch for it.
        }
        catch (UnauthorizedAccessException)
        {
            // Metadata only drives the runtime page; never block a game launch for it.
        }

        // proton 启动即返回、退出码恒 0，所以「游戏起来了没有」只能看进程。
        var watcher = new ProcessWatcher(pollInterval: TimeSpan.FromMilliseconds(500));
        var exeName = Path.GetFileName(fullExecutable);
        bool started = await watcher.WaitForAsync(
            plan.WinePrefix,
            p => p.Executable.EndsWith(exeName, StringComparison.OrdinalIgnoreCase),
            TimeSpan.FromSeconds(90),
            cancellationToken).ConfigureAwait(false);

        if (!started)
        {
            // 交回 proton 自己的句柄，让调用方至少能看到「拉起了但没起来」。
            return proton;
        }

        var found = watcher.Snapshot(plan.WinePrefix)
            .FirstOrDefault(p => p.Executable.EndsWith(exeName, StringComparison.OrdinalIgnoreCase));
        if (found is null)
        {
            return proton;
        }

        StartAfterGameStartPrograms(gameBiz, plan, installDirectory);

        try
        {
            return System.Diagnostics.Process.GetProcessById(found.Pid);
        }
        catch (ArgumentException)
        {
            return proton;
        }
    }

    /// <summary>
    /// Starts an extra program manually with the same Proton environment as the game.
    /// The helper is independent of the game process; no window or exit status is awaited.
    /// </summary>
    public System.Diagnostics.Process StartExtraProgram(
        GameBiz gameBiz,
        ExtraProgram program,
        string installDirectory,
        string executablePath)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(installDirectory);

        var runtime = ResolveRuntime()
            ?? throw new InvalidOperationException("没有可用的运行时，先在「运行环境」页安装或指定一个。");
        var fullExecutable = Path.GetFullPath(executablePath);
        var fullInstallDirectory = Path.GetFullPath(installDirectory);
        if (!File.Exists(fullExecutable))
        {
            throw new FileNotFoundException($"游戏可执行文件不存在：{fullExecutable}", fullExecutable);
        }

        if (!Directory.Exists(fullInstallDirectory))
        {
            throw new DirectoryNotFoundException($"游戏安装目录不存在：{fullInstallDirectory}");
        }

        var prefixKey = GamePrefixName.For(gameBiz);
        var plan = BuildPlan(runtime, prefixKey, fullInstallDirectory, fullExecutable, []);
        return ExtraProgramLauncher.Start(program with { GameBiz = gameBiz.Value }, plan, fullInstallDirectory);
    }

    /// <summary>
    /// Opens the user's terminal in a shell that shares the game's Proton environment and prefix.
    /// This is an explicit diagnostic request, so spawning the terminal is the feature itself.
    /// </summary>
    public System.Diagnostics.Process StartDebugShell(GameBiz gameBiz, string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        var terminal = DebugShell.Resolve()
            ?? throw new InvalidOperationException("未找到可用的终端模拟器（konsole/gnome-terminal/kgx/alacritty/kitty/foot/xterm）。");
        if (string.IsNullOrWhiteSpace(terminal.ResolvedPath))
        {
            throw new InvalidOperationException($"终端 '{terminal.Executable}' 的绝对路径无法解析。");
        }

        var runtime = ResolveRuntime()
            ?? throw new InvalidOperationException("没有可用的运行时，先在「运行环境」页安装或指定一个。");
        var fullExecutable = Path.GetFullPath(executablePath);
        var installDirectory = Path.GetDirectoryName(fullExecutable)
            ?? throw new ArgumentException("The executable has no parent directory.", nameof(executablePath));
        if (!Directory.Exists(installDirectory))
        {
            throw new DirectoryNotFoundException($"游戏安装目录不存在：{installDirectory}");
        }

        var prefixKey = GamePrefixName.For(gameBiz);
        var plan = BuildPlan(runtime, prefixKey, installDirectory, fullExecutable, []);
        var arguments = DebugShell.BuildArguments(terminal, plan);
        var runner = new ProcessRunner(new RuntimeExecutablePolicy([runtime.RootDirectory], [terminal.ResolvedPath]));
        var request = new ProcessRequest(
            new ExecutableSpec(terminal.ResolvedPath, terminal.Executable),
            arguments,
            plan.WorkingDirectory,
            plan.Environment,
            EnvironmentToRemove: plan.EnvironmentToUnset);
        return runner.Start(request);
    }

    private ProtonLaunchPlan BuildPlan(
        ProtonRuntime runtime,
        string prefixKey,
        string installDirectory,
        string fullExecutable,
        IReadOnlyList<string> arguments)
    {
        var prefixRoot = Directory.CreateDirectory(_paths.PrefixDirectory(prefixKey)).FullName;
        var clientRoot = Directory.CreateDirectory(Path.Combine(_paths.DataDirectory, "steamclient")).FullName;
        string? overrides = runtime.Kind == RunnerKind.Proton
            ? null
            : _components.ApplyToPrefix(Path.Combine(prefixRoot, "pfx"));
        string? umuProton = runtime.Kind == RunnerKind.Umu
            ? _runtimeLocator.FirstUsableProton()?.RootDirectory
            : null;
        return new ProtonSession().Build(new ProtonLaunchRequest(
            runtime,
            prefixRoot,
            clientRoot,
            installDirectory,
            fullExecutable,
            arguments,
            EnableMangoHud: _settings.EnableMangoHud && MangoHudProbe.IsAvailable(),
            EnableProtonLog: _settings.EnableProtonLog,
            UmuProtonPath: umuProton,
            WineDllOverrides: overrides));
    }

    private void StartAfterGameStartPrograms(GameBiz gameBiz, ProtonLaunchPlan plan, string installDirectory)
    {
        try
        {
            var programs = _extraPrograms.LoadForGame(gameBiz.Value)
                .Where(x => x.Enabled && x.Timing == ExtraProgramTiming.AfterGameStart);
            foreach (var program in programs)
            {
                try
                {
                    var process = ExtraProgramLauncher.Start(program, plan, installDirectory);
                    Logger.Info($"Started extra program '{program.Name}' (pid={process.Id}) after game start.");
                    process.Dispose();
                }
                catch (Exception ex)
                {
                    Logger.Warn($"Failed to start extra program '{program.Name}': {ex.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Warn($"Failed to load extra programs for '{gameBiz.Value}': {ex.Message}");
        }
    }

    /// <summary>Prefix directory used for a game, kept separate so launch tests can verify the naming.</summary>
    internal string ResolvePrefixDirectory(GameBiz gameBiz, string? profile = null)
    {
        return _paths.PrefixDirectory(GamePrefixName.For(gameBiz), profile);
    }

    /// <summary>
    /// 上游把参数拼成一个字符串（Windows 口径），proton 要的是 argv。
    /// 只处理「双引号包住空格」这一档，够覆盖 Starward 自己产出的参数。
    /// </summary>
    internal static IReadOnlyList<string> SplitArguments(string? arguments)
    {
        return CommandLine.Split(arguments);
    }
}
