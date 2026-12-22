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
    private readonly PrefixMetadataStore _store;
    private readonly AppSettings _settings;

    public GameLaunchService(LinuxPathService? paths = null, ProtonLocator? locator = null, AppSettings? settings = null)
    {
        _paths = paths ?? new LinuxPathService();
        _locator = locator ?? new ProtonLocator();
        _store = new PrefixMetadataStore();
        _settings = settings ?? new AppSettings();
    }

    /// <summary>
    /// 用户显式指定的运行时优先；未指定或已失效时回退到第一个可用运行时。
    /// 没有可用运行时返回 null（调用方负责提示用户去「运行环境」页）。
    /// </summary>
    public ProtonRuntime? ResolveRuntime()
    {
        var runtimes = _locator.Locate();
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
            ?? throw new InvalidOperationException("没有可用的 Proton 运行时，先在「运行环境」页安装或指定一个。");

        var prefixRoot = Directory.CreateDirectory(_paths.PrefixDirectory(prefixKey)).FullName;
        var clientRoot = Directory.CreateDirectory(Path.Combine(_paths.DataDirectory, "steamclient")).FullName;

        var plan = new ProtonSession().Build(new ProtonLaunchRequest(
            runtime,
            prefixRoot,
            clientRoot,
            installDirectory,
            fullExecutable,
            SplitArguments(arguments),
            EnableMangoHud: _settings.EnableMangoHud && MangoHudProbe.IsAvailable(),
            EnableProtonLog: _settings.EnableProtonLog));

        // 启动前预检：同 prefix 已有进程组时不能静默并发启动（反作弊不放行第二次，见 AGENTS.md「prefix 模型」）。
        // 抛给调用方显示，不做「等一等再启动」的静默重试。
        var occupying = PrefixProcesses.Find(plan.WinePrefix);
        if (occupying.Count > 0)
        {
            throw new PrefixBusyException(plan.WinePrefix, occupying);
        }

        var runner = new ProcessRunner(new RuntimeExecutablePolicy([runtime.RootDirectory]));
        var request = new ProcessRequest(
            new ExecutableSpec(runtime.ProtonScriptPath, "proton"),
            plan.Arguments,
            plan.WorkingDirectory,
            plan.Environment,
            EnvironmentToRemove: plan.EnvironmentToUnset);

        var proton = runner.Start(request, Path.Combine(prefixRoot, "logs"));

        try
        {
            var previous = _store.Load(prefixRoot);
            var metadata = PrefixMetadataStore.ForLaunch(prefixKey, runtime, previous, DateTimeOffset.Now);
            _store.Save(prefixRoot, metadata);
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

        try
        {
            return System.Diagnostics.Process.GetProcessById(found.Pid);
        }
        catch (ArgumentException)
        {
            return proton;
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
        if (string.IsNullOrWhiteSpace(arguments))
        {
            return [];
        }

        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        bool quoted = false;
        foreach (char c in arguments)
        {
            if (c == '"')
            {
                quoted = !quoted;
                continue;
            }
            if (!quoted && char.IsWhiteSpace(c))
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }
            current.Append(c);
        }
        if (current.Length > 0)
        {
            result.Add(current.ToString());
        }
        return result;
    }
}
