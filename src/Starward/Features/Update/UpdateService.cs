using Microsoft.Extensions.Logging;
using Starward.Helpers;
using Starward.Language;
using Starward.Linux.Update;
using Starward.Setup.Core;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Features.Update;

/// <summary>
/// 更新检查：比对当前构建与 AUR 上发布的包版本，有更新时提示用户用 <c>pacman -Syu</c> 升级。
/// </summary>
/// <remarks>
/// 负责：只读 AUR RPC（契约见 <see cref="AurPackageClient"/>）、把结论写成一句用户可执行的提示。
/// 不负责：下载、校验、替换文件、重启应用 —— AUR 包由系统包管理器安装（<c>requirements.md</c> R4.10：
///         只交付 AUR 包、不做应用内自更新）。原来的 GitHub release 通道与 Windows 安装包下载器已删除。
/// 何时更新：发行方式变了（不再是 AUR 包）才需要改这里。
/// </remarks>
internal sealed class UpdateService
{
    private readonly ILogger<UpdateService> _logger;

    private readonly UpdateChecker _checker = new();


    public UpdateService(ILogger<UpdateService> logger)
    {
        _logger = logger;
    }


    /// <summary>
    /// 查询 AUR 上的版本并返回结论。失败不抛：网络问题表现为 <see cref="UpdateStatus.Source"/> 为 <c>unknown</c>。
    /// </summary>
    public async Task<UpdateStatus> CheckForUpdateAsync(CancellationToken cancellation = default)
    {
        var status = await _checker.CheckAsync(AppConfig.AppVersion, cancellation);
        _logger.LogInformation("Update check ({Source}): {Message}", status.Source, status.Message);
        return status;
    }


    /// <summary>
    /// 启动后的自动检查：有更新就弹一次提示，然后返回 null。
    /// </summary>
    /// <remarks>
    /// 返回值恒为 null 是刻意的，不是占位：调用方（<c>MainView</c>）按「拿到 release 就打开下载窗」使用它，
    /// 而 Linux 版没有可下载的发行物，提示已经由 <see cref="Notify"/> 发出。签名保留是为了不动调用方。
    /// </remarks>
    public async Task<ReleaseInfoDetail?> CheckUpdateAsync(bool disableIgnore = false)
    {
        var status = await CheckForUpdateAsync();
        if (status.HasUpdate && (disableIgnore || !IsIgnoredVersion(status.AvailableVersion)))
        {
            Notify(status);
        }
        return null;
    }


    /// <summary>被用户忽略过的版本不再提示（与设置里的「忽略此版本」一致）。</summary>
    private static bool IsIgnoredVersion(string? availableVersion)
    {
        if (string.IsNullOrWhiteSpace(availableVersion) || string.IsNullOrWhiteSpace(AppConfig.IgnoreVersion))
        {
            return false;
        }
        return string.Equals(availableVersion.Trim(), AppConfig.IgnoreVersion.Trim(), StringComparison.Ordinal);
    }


    private void Notify(UpdateStatus status)
    {
        string message = string.Format(Lang.UpdatePage_AurUpdateAvailable, status.AvailableVersion, status.CurrentVersion);
        try
        {
            InAppToast.MainWindow?.Information(Lang.UpdatePage_NewVersion, message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Show update notification");
        }
    }
}
