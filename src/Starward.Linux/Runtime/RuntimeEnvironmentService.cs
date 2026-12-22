using System.Globalization;
using Starward.Linux.Games;
using Starward.Linux.Settings;

namespace Starward.Linux.Runtime;

/// <summary>默认运行时下拉框的一项；Id 为 null 表示自动选择首个可用运行时。</summary>
public sealed record DefaultRuntimeOption(string? Id, string Label);

/// <summary>「运行环境」页展示的运行时行。</summary>
public sealed record RuntimeRow(
    string Id,
    string DisplayName,
    string Version,
    string Source,
    string RootDirectory,
    bool IsUsable,
    bool IsRecommended,
    bool IsEffectiveDefault,
    bool IsExplicitDefault)
{
    public string Subtitle => $"{Version} · {Source}";

    public bool CanSetDefault => IsUsable && !IsExplicitDefault;

    public bool IsUnavailable => !IsUsable;

    public string Kind { get; init; } = "Proton";

    public bool CanRemove { get; init; }
}

/// <summary>One installed component version as the page lists it.</summary>
public sealed record ComponentVersionRow(string Version, bool IsActive, string ActionTag, string RemoveTag)
{
    public string Label => IsActive ? $"{Version} · 使用中" : Version;

    public bool CanActivate => !IsActive;

    public bool CanDeactivate => IsActive;
}

/// <summary>「运行环境」页展示的已安装 prefix 行。</summary>
public sealed record PrefixRow(
    string GameId,
    string Name,
    string Directory,
    string RunnerText,
    string SizeText,
    string CreatedText,
    string LastUsedText,
    bool IsRunning,
    bool IsInitialized)
{
    public string StatusText => IsRunning ? "使用中" : IsInitialized ? "空闲" : "未初始化";

    public bool CanModify => !IsRunning;

    public string GameName { get; init; } = string.Empty;

    public string DetailsText => $"{RunnerText} · {SizeText} · 上次使用 {LastUsedText} · 创建 {CreatedText}";
}

/// <summary>一次页面刷新得到的只读快照。</summary>
public sealed record RuntimeEnvironmentSnapshot(
    IReadOnlyList<RuntimeRow> Runtimes,
    IReadOnlyList<DefaultRuntimeOption> Options,
    string? SelectedDefaultOptionId,
    IReadOnlyList<PrefixRow> Prefixes,
    IReadOnlyList<string> Diagnostics,
    bool MangoHudAvailable,
    bool EnableMangoHud,
    bool EnableProtonLog)
{
    public bool HasDiagnosticsProblems { get; init; } = true;

    public bool ShowComponentSources { get; init; }

    public string ProtonSource { get; init; } = string.Empty;

    public string DxvkSource { get; init; } = string.Empty;

    public string Vkd3dSource { get; init; } = string.Empty;

    public string DxvkActiveText { get; init; } = string.Empty;

    public string Vkd3dActiveText { get; init; } = string.Empty;

    public IReadOnlyList<ComponentVersionRow> DxvkVersions { get; init; } = [];

    public IReadOnlyList<ComponentVersionRow> Vkd3dVersions { get; init; } = [];
}

/// <summary>前缀维护操作的结果；Message 可直接显示给用户。</summary>
public sealed record PrefixMaintenanceResult(bool Success, string Message);

/// <summary>
/// 负责：运行环境页背后的读取、默认运行时偏好、前缀重建/清理和诊断命令；
/// 实际文件删除集中在这里，页面只负责确认和刷新。
/// 不负责：安装 runner/组件（M4），也不写 wine 注册表或改游戏配置。
/// 何时更新：增加兜底 runner、前缀元数据格式或维护动作时。
/// </summary>
public sealed class RuntimeEnvironmentService
{
    private readonly RuntimeLocator _runtimeLocator;
    private readonly PrefixMetadataStore _store;
    private readonly string _prefixesRoot;
    private readonly string _dataDirectory;
    private readonly string _runtimesRoot;
    private readonly AppSettings _settings;
    private readonly Func<string, IReadOnlyList<PrefixProcess>> _findProcesses;
    private readonly Func<bool> _mangoHudAvailable;
    private readonly ComponentManager _components;
    private readonly RunnerInstaller _runnerInstaller;
    private readonly CustomRunnerStore _customRunners;


    public RuntimeEnvironmentService(
        string prefixesRoot,
        AppSettings? settings = null,
        ProtonLocator? locator = null,
        PrefixMetadataStore? store = null,
        Func<string, IReadOnlyList<PrefixProcess>>? findProcesses = null,
        Func<bool>? mangoHudAvailable = null,
        string? dataDirectory = null,
        RuntimeLocator? runtimeLocator = null,
        FallbackRunnerLocator? fallback = null,
        ComponentManager? components = null,
        RunnerInstaller? runnerInstaller = null,
        CustomRunnerStore? customRunners = null,
        ReleaseDownloader? releases = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefixesRoot);
        _prefixesRoot = prefixesRoot;
        _dataDirectory = dataDirectory
            ?? Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(prefixesRoot)))
            ?? throw new ArgumentException("无法推断数据目录。", nameof(prefixesRoot));
        _runtimesRoot = Path.Combine(_dataDirectory, "runtimes");
        _settings = settings ?? new AppSettings();
        var protonLocator = locator ?? new ProtonLocator(managedRoot: _runtimesRoot);
        var fallbackLocator = fallback ?? (locator is null ? new FallbackRunnerLocator(_runtimesRoot) : null);
        _runtimeLocator = runtimeLocator ?? new RuntimeLocator(protonLocator, fallbackLocator);
        _store = store ?? new PrefixMetadataStore();
        _findProcesses = findProcesses ?? (path => PrefixProcesses.Find(path));
        _mangoHudAvailable = mangoHudAvailable ?? MangoHudProbe.IsAvailable;
        _components = components ?? new ComponentManager(_dataDirectory, _settings, releases);
        _runnerInstaller = runnerInstaller ?? new RunnerInstaller(_runtimesRoot, releases);
        _customRunners = customRunners ?? new CustomRunnerStore(_runtimesRoot);
    }


    /// <summary>扫描运行时、前缀与宿主依赖，并给出可读的诊断。</summary>
    public RuntimeEnvironmentSnapshot Read()
    {
        var catalog = new RuntimeCatalog(_runtimeLocator, _store, _prefixesRoot);
        var entries = catalog.Runtimes();
        string? wanted = _settings.DefaultRuntimeId;
        var explicitDefault = string.IsNullOrWhiteSpace(wanted)
            ? null
            : entries.FirstOrDefault(x => x.Runtime.Id == wanted && x.Runtime.IsUsable);
        var effective = explicitDefault ?? entries.FirstOrDefault(x => x.Runtime.IsUsable);
        bool mangoHud = _mangoHudAvailable();

        var runtimes = entries
            .Select(entry => new RuntimeRow(
                entry.Runtime.Id,
                entry.Runtime.DisplayName,
                entry.Runtime.Version,
                entry.Source,
                entry.Runtime.Kind == RunnerKind.Custom ? entry.Runtime.ProtonScriptPath : entry.Runtime.RootDirectory,
                entry.Runtime.IsUsable,
                entry.IsRecommended,
                effective is not null && entry.Runtime.Id == effective.Runtime.Id,
                explicitDefault is not null && entry.Runtime.Id == explicitDefault.Runtime.Id)
            {
                Kind = entry.Runtime.Kind.ToString(),
                CanRemove = entry.Runtime.IsManaged || entry.Runtime.Kind == RunnerKind.Custom,
            })
            .ToArray();

        var options = new List<DefaultRuntimeOption>
        {
            new(null, effective is null
                ? "自动"
                : $"自动（{effective.Runtime.DisplayName} {effective.Runtime.Version}）"),
        };
        options.AddRange(entries
            .Where(x => x.Runtime.IsUsable)
            .Select(x => new DefaultRuntimeOption(
                x.Runtime.Id,
                $"{x.Runtime.DisplayName} {x.Runtime.Version}")));

        var diagnostics = new List<string>();
        if (effective is null)
        {
            diagnostics.Add("未找到可用的运行时。");
        }
        if (!string.IsNullOrWhiteSpace(wanted) && explicitDefault is null)
        {
            diagnostics.Add(effective is null
                ? $"默认运行时“{wanted}”不可用。"
                : $"默认运行时“{wanted}”不可用，已回退到 {effective.Runtime.DisplayName} {effective.Runtime.Version}。");
        }
        if (!mangoHud)
        {
            diagnostics.Add("未找到 MangoHud Vulkan 层，HUD 不可用。");
        }
        if (effective is not null && effective.Runtime.IsFallback)
        {
            diagnostics.Add($"当前使用兜底 runner：{effective.Runtime.DisplayName}。组件管理仅对 Wine/umu-run 生效。");
        }

        var summaries = catalog.Prefixes();
        var prefixes = new List<PrefixRow>(summaries.Count);
        foreach (var summary in summaries)
        {
            var metadata = _store.Load(summary.Directory);
            var pfx = Path.Combine(summary.Directory, "pfx");
            bool initialized = Directory.Exists(pfx);
            bool running = FindProcesses(pfx).Count > 0;
            var runner = string.IsNullOrWhiteSpace(metadata?.RunnerId)
                ? "未知"
                : $"{metadata.RunnerId} {metadata.RuntimeVersion}".Trim();
            prefixes.Add(new PrefixRow(
                summary.GameId,
                Path.GetFileName(summary.Directory),
                summary.Directory,
                runner,
                FormatSize(summary.SizeBytes),
                FormatTime(summary.CreatedAt),
                FormatTime(summary.LastLaunchedAt),
                running,
                initialized)
            {
                GameName = GameDisplayName(summary.GameId),
            });

            if (!initialized)
            {
                diagnostics.Add($"前缀 {summary.GameId} 尚未初始化（缺少 pfx）。");
            }
            if (metadata is not null)
            {
                bool runnerUsable = entries.Any(x => x.Runtime.Id == metadata.RunnerId && x.Runtime.IsUsable);
                if (!string.IsNullOrWhiteSpace(metadata.RunnerId) && !runnerUsable)
                {
                    diagnostics.Add($"前缀 {summary.GameId} 使用的运行时 {metadata.RunnerId} 不可用。");
                }
                else if (effective is not null && PrefixMetadataStore.IsRuntimeDrift(metadata, effective.Runtime))
                {
                    diagnostics.Add($"前缀 {summary.GameId} 记录的运行时 {metadata.RunnerId} {metadata.RuntimeVersion} 与当前默认 {effective.Runtime.DisplayName} {effective.Runtime.Version} 不一致。");
                }
            }
        }
        if (diagnostics.Count == 0)
        {
            diagnostics.Add("未发现异常。");
        }

        var dxvkVersions = BuildComponentRows(ComponentKind.Dxvk, "Dxvk");
        var vkd3dVersions = BuildComponentRows(ComponentKind.Vkd3d, "Vkd3d");
        return new RuntimeEnvironmentSnapshot(
            runtimes,
            options,
            explicitDefault?.Runtime.Id,
            prefixes,
            diagnostics,
            mangoHud,
            _settings.EnableMangoHud,
            _settings.EnableProtonLog)
        {
            HasDiagnosticsProblems = diagnostics.Count > 0 && diagnostics[0] != "未发现异常。",
            ShowComponentSources = effective is not null && effective.Runtime.Kind != RunnerKind.Proton,
            ProtonSource = _settings.ProtonSource,
            DxvkSource = _settings.DxvkSource,
            Vkd3dSource = _settings.Vkd3dSource,
            DxvkActiveText = _components.ActiveVersion(ComponentKind.Dxvk) ?? "未启用",
            Vkd3dActiveText = _components.ActiveVersion(ComponentKind.Vkd3d) ?? "未启用",
            DxvkVersions = dxvkVersions,
            Vkd3dVersions = vkd3dVersions,
        };
    }


    /// <summary>
    /// 写入全局默认运行时；null/空白表示恢复自动。只接受当前可用运行时，失效的 id
    /// 不落盘——用户可以在页面看到回退诊断，但配置不会被下一层“猜”成别的值。
    /// </summary>
    public bool SetDefaultRuntime(string? runtimeId)
    {
        if (string.IsNullOrWhiteSpace(runtimeId))
        {
            _settings.DefaultRuntimeId = null;
            return true;
        }

        var runtime = _runtimeLocator.Locate().FirstOrDefault(x => x.Id == runtimeId);
        if (runtime is null || !runtime.IsUsable)
        {
            return false;
        }

        _settings.DefaultRuntimeId = runtime.Id;
        return true;
    }

    public void SetEnableMangoHud(bool value)
    {
        _settings.EnableMangoHud = value;
    }

    public void SetEnableProtonLog(bool value)
    {
        _settings.EnableProtonLog = value;
    }

    public bool SetProtonSource(string? source)
    {
        string normalized = source?.Trim() ?? string.Empty;
        if (!ReleaseDownloader.IsValidRepository(normalized))
        {
            return false;
        }
        _settings.ProtonSource = normalized;
        return true;
    }

    public bool SetComponentSource(ComponentKind kind, string? source) =>
        _components.SetSource(kind, source);

    public ComponentOperationResult SetComponentActive(ComponentKind kind, string? version) =>
        _components.SetActive(kind, version);

    public ComponentOperationResult RemoveComponent(ComponentKind kind, string version) =>
        _components.Remove(kind, version);

    public Task<ComponentOperationResult> InstallComponentAsync(
        ComponentKind kind,
        IProgress<string>? status = null,
        CancellationToken cancellationToken = default) =>
        _components.InstallLatestAsync(kind, status, cancellationToken);

    public Task<ComponentOperationResult> InstallProtonAsync(
        IProgress<string>? status = null,
        CancellationToken cancellationToken = default) =>
        _runnerInstaller.InstallLatestAsync(_settings.ProtonSource, status, cancellationToken);

    public ComponentOperationResult AddCustomRunner(string name, string executable, string? arguments)
    {
        if (!_customRunners.Add(name, executable, arguments, out var runner) || runner is null)
        {
            return new ComponentOperationResult(false, "自定义 runner 需要名称和存在的绝对可执行文件路径。");
        }
        return new ComponentOperationResult(true, $"已添加自定义 runner：{runner.Name}。");
    }

    /// <summary>Delete a managed Proton install or a custom runner; system runners stay untouched.</summary>
    public ComponentOperationResult RemoveRuntime(string runtimeId)
    {
        var runtime = _runtimeLocator.Find(runtimeId);
        if (runtime is null)
        {
            return new ComponentOperationResult(false, "找不到该运行时。");
        }

        if (runtime.Kind == RunnerKind.Custom)
        {
            string id = runtime.Id.StartsWith("custom:", StringComparison.Ordinal)
                ? runtime.Id["custom:".Length..]
                : runtime.Id;
            if (!_customRunners.Remove(id))
            {
                return new ComponentOperationResult(false, "找不到该自定义 runner。");
            }
        }
        else if (runtime.IsManaged && runtime.Kind == RunnerKind.Proton)
        {
            string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_runtimesRoot));
            string candidate = Path.TrimEndingDirectorySeparator(Path.GetFullPath(runtime.RootDirectory));
            if (!candidate.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            {
                return new ComponentOperationResult(false, "运行时路径不在 Starward 运行时目录内，拒绝删除。");
            }
            if (!Directory.Exists(candidate))
            {
                return new ComponentOperationResult(false, "运行时目录不存在。");
            }
            if ((File.GetAttributes(candidate) & System.IO.FileAttributes.ReparsePoint) != 0)
            {
                return new ComponentOperationResult(false, "运行时目录是符号链接，拒绝删除。");
            }
            if (HasRunningPrefix(runtime.Id))
            {
                return new ComponentOperationResult(false, "该运行时正被一个运行中的前缀使用，请先退出游戏。");
            }
            try
            {
                Directory.Delete(candidate, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return new ComponentOperationResult(false, $"删除运行时失败：{ex.Message}");
            }
        }
        else
        {
            return new ComponentOperationResult(false, "系统发现的 runner 不能在此删除。");
        }

        if (string.Equals(_settings.DefaultRuntimeId, runtime.Id, StringComparison.Ordinal))
        {
            _settings.DefaultRuntimeId = null;
        }
        return new ComponentOperationResult(true, $"已删除运行时 {runtime.DisplayName}。");
    }

    private IReadOnlyList<ComponentVersionRow> BuildComponentRows(ComponentKind kind, string name)
    {
        string? active = _components.ActiveVersion(kind);
        return _components.Installed(kind)
            .Select(version => new ComponentVersionRow(
                version,
                string.Equals(version, active, StringComparison.Ordinal),
                $"{name}|{version}",
                $"{name}|{version}"))
            .ToArray();
    }

    private bool HasRunningPrefix(string runtimeId)
    {
        try
        {
            if (!Directory.Exists(_prefixesRoot))
            {
                return false;
            }
            foreach (var directory in Directory.EnumerateDirectories(_prefixesRoot))
            {
                var metadata = _store.Load(directory);
                if (metadata is not null
                    && string.Equals(metadata.RunnerId, runtimeId, StringComparison.Ordinal)
                    && FindProcesses(Path.Combine(directory, "pfx")).Count > 0)
                {
                    return true;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
        return false;
    }


    /// <summary>删除 pfx 和元数据，保留 prefix 根目录与日志，下次启动由 Proton 重建。</summary>
    public PrefixMaintenanceResult RebuildPrefix(string directory)
    {
        var result = ResolvePrefixDirectory(directory, out var root);
        if (!result.Success)
        {
            return result;
        }
        if (FindProcesses(Path.Combine(root, "pfx")).Count > 0)
        {
            return new PrefixMaintenanceResult(false, "该 prefix 仍有进程在运行，请先退出游戏。");
        }
        try
        {
            var pfx = Path.Combine(root, "pfx");
            if (Directory.Exists(pfx))
            {
                Directory.Delete(pfx, recursive: true);
            }
            var metadata = PrefixMetadataStore.GetPath(root);
            if (File.Exists(metadata))
            {
                File.Delete(metadata);
            }
            return new PrefixMaintenanceResult(true, $"已重建前缀 {directory}。");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new PrefixMaintenanceResult(false, $"重建前缀失败：{ex.Message}");
        }
    }


    /// <summary>删除整个 prefix 目录（含 pfx、元数据与日志）。</summary>
    public PrefixMaintenanceResult CleanPrefix(string directory)
    {
        var result = ResolvePrefixDirectory(directory, out var root);
        if (!result.Success)
        {
            return result;
        }
        if (FindProcesses(Path.Combine(root, "pfx")).Count > 0)
        {
            return new PrefixMaintenanceResult(false, "该 prefix 仍有进程在运行，请先退出游戏。");
        }
        try
        {
            Directory.Delete(root, recursive: true);
            return new PrefixMaintenanceResult(true, $"已清理前缀 {directory}。");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new PrefixMaintenanceResult(false, $"清理前缀失败：{ex.Message}");
        }
    }


    /// <summary>给一行 runner 生成可复制到终端执行的只读诊断命令。</summary>
    public string BuildDiagnosticCommand(string runtimeId)
    {
        var runtime = _runtimeLocator.Find(runtimeId);
        if (runtime is null)
        {
            return string.Empty;
        }

        string proton = ShellQuote(runtime.ProtonScriptPath);
        string version = ShellQuote(Path.Combine(runtime.RootDirectory, "version"));
        return $"printf 'proton: '; test -x {proton} && echo OK || echo MISSING; "
             + $"cat {version} 2>/dev/null || true; "
             + "printf 'MangoHud layer: '; "
             + "grep -l MangoHud /usr/share/vulkan/implicit_layer.d/*.json /etc/vulkan/implicit_layer.d/*.json 2>/dev/null || echo MISSING";
    }


    private PrefixMaintenanceResult ResolvePrefixDirectory(string directory, out string root)
    {
        root = string.Empty;
        if (string.IsNullOrWhiteSpace(directory)
            || !string.Equals(directory, Path.GetFileName(directory), StringComparison.Ordinal)
            || directory is "." or "..")
        {
            return new PrefixMaintenanceResult(false, "前缀路径不合法。");
        }

        string rootFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(_prefixesRoot));
        string candidate = Path.GetFullPath(Path.Combine(rootFull, directory));
        if (!string.Equals(Path.GetDirectoryName(candidate), rootFull, StringComparison.Ordinal))
        {
            return new PrefixMaintenanceResult(false, "前缀路径不合法。");
        }
        if (!Directory.Exists(candidate))
        {
            return new PrefixMaintenanceResult(false, "找不到前缀目录。");
        }
        if ((File.GetAttributes(candidate) & System.IO.FileAttributes.ReparsePoint) != 0)
        {
            return new PrefixMaintenanceResult(false, "前缀目录是符号链接，拒绝自动删除。");
        }
        root = candidate;
        return new PrefixMaintenanceResult(true, string.Empty);
    }


    private IReadOnlyList<PrefixProcess> FindProcesses(string prefixPath)
    {
        try
        {
            return _findProcesses(prefixPath);
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }
    }


    private static string FormatSize(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        return unit == 0
            ? $"{bytes} B"
            : value.ToString("0.##", CultureInfo.InvariantCulture) + " " + units[unit];
    }

    private static string GameDisplayName(string gameId)
    {
        return gameId switch
        {
            "hk4e_cn" => "原神",
            "hk4e_bilibili" => "原神（B 服）",
            "hk4e_global" => "原神（国际服）",
            "hkrpg_cn" => "崩坏：星穹铁道",
            "hkrpg_bilibili" => "崩坏：星穹铁道（B 服）",
            "nap_cn" => "绝区零",
            "nap_bilibili" => "绝区零（B 服）",
            "hyg_cn" => "星布谷地",
            "bh3_cn" or "bh3_glb" => "崩坏3",
            _ => gameId,
        };
    }


    private static string FormatTime(DateTimeOffset? value)
    {
        return value?.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? "—";
    }


    private static string ShellQuote(string value)
    {
        return "'" + value.Replace("'", "'\\''") + "'";
    }
}
