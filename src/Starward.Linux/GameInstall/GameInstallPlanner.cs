using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Starward.Core;
using Starward.Core.HoYoPlay;

namespace Starward.Linux.GameInstall;

/// <summary>
/// What an install or update would cost: which version the local install is on, what the server offers,
/// how many bytes that is, and whether the disk can take it.
/// </summary>
/// <param name="GameBiz">Game biz, e.g. <c>hk4e_cn</c>.</param>
/// <param name="InstalledVersion">Version read from the local <c>config.ini</c>; null when not installed.</param>
/// <param name="TargetVersion">Version the server calls current.</param>
/// <param name="PredownloadVersion">Version available for predownload, when the server publishes one.</param>
/// <param name="DownloadBytes">Bytes to fetch: a patch when one matches the installed version, else the full package.</param>
/// <param name="InstallBytes">Bytes on disk after the operation.</param>
/// <param name="DiskFreeBytes">Free space where the game lives (or would be installed).</param>
/// <param name="IsPatch">The download is an incremental patch rather than a full package.</param>
public sealed record GameInstallPlan(
    string GameBiz,
    string? InstalledVersion,
    string TargetVersion,
    string? PredownloadVersion,
    long DownloadBytes,
    long InstallBytes,
    long DiskFreeBytes,
    bool IsPatch)
{
    /// <summary>No local install at all.</summary>
    public bool IsFreshInstall => InstalledVersion is null;

    /// <summary>The local install is already on the current version.</summary>
    public bool IsUpToDate => InstalledVersion == TargetVersion;

    /// <summary>A predownload is published and the local install has not applied it yet.</summary>
    public bool HasPredownload => PredownloadVersion is { Length: > 0 } && PredownloadVersion != InstalledVersion;

    /// <summary>
    /// The local build reports a newer version than the official package does.
    /// </summary>
    /// <remarks>
    /// This is real: a channel client (B 服) numbers its builds on its own track, so 7.2.0 local against 5.5.0
    /// official is not an update, it is two numbering schemes. Reporting it as "update to 5.5.0" would talk the
    /// user into a downgrade.
    /// </remarks>
    public bool IsInstalledNewer => InstalledVersion is not null && Compare(InstalledVersion, TargetVersion) > 0;


    /// <summary>The free space covers <see cref="DownloadBytes"/> plus a quarter for unpacking headroom.</summary>
    public bool EnoughSpace => DiskFreeBytes >= DownloadBytes + (DownloadBytes / 4);

    /// <summary>Human-readable summary, used by the UI.</summary>
    public string Describe()
    {
        if (IsInstalledNewer)
        {
            return $"本地 {InstalledVersion} 高于官方 {TargetVersion}（渠道客户端），不在这条路径更新";
        }
        if (IsUpToDate)
        {
            string predownload = HasPredownload ? $"，可预下载 {PredownloadVersion}" : string.Empty;
            return $"已是最新 {TargetVersion}{predownload}";
        }
        string action = IsFreshInstall ? "未安装" : $"{InstalledVersion} → {TargetVersion}";
        string kind = IsPatch ? "增量补丁" : "完整包";
        string space = EnoughSpace ? string.Empty : "，磁盘空间不足";
        return $"{action}：{kind} {Bytes(DownloadBytes)}{space}";
    }

    /// <summary>Compares two dotted versions numerically, ignoring any non-numeric suffix.</summary>
    internal static int Compare(string left, string right)
    {
        static int[] Parts(string text) => text.Split('.', '-', '+')
            .Select(x => int.TryParse(new string(x.TakeWhile(char.IsDigit).ToArray()), out int n) ? n : 0)
            .ToArray();

        int[] a = Parts(left);
        int[] b = Parts(right);
        for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            int x = i < a.Length ? a[i] : 0;
            int y = i < b.Length ? b[i] : 0;
            if (x != y)
            {
                return x.CompareTo(y);
            }
        }
        return 0;
    }


    /// <summary>Formats a byte count the way the plan text wants it.</summary>
    public static string Bytes(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0.##} GiB",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):0.#} MiB",
        _ => $"{bytes} B",
    };
}


/// <summary>
/// Turns the server's package description into a <see cref="GameInstallPlan"/> for one game directory.
/// </summary>
/// <remarks>
/// <para>
/// This is the planning half of the installer only: it answers "what would happen" without touching the network
/// beyond the package query, and without downloading anything. The downloader itself (Sophon chunks) is a
/// separate job and stays on the task list.
/// </para>
/// <para>
/// A patch is only chosen when the server names a patch whose <c>RequiredClientVersion</c> equals the installed
/// version; otherwise the full package is the only thing that works, which mirrors what the official launcher does.
/// </para>
/// </remarks>
public sealed class GameInstallPlanner
{
    private readonly Func<IEnumerable<GameId>?, System.Threading.CancellationToken, System.Threading.Tasks.Task<List<GamePackage>>> _packages;

    /// <summary>Plans against the live package API.</summary>
    public GameInstallPlanner(HoYoPlayClient client)
        : this((ids, ct) => client.GetGamePackageAsync(ids, ct))
    {
    }

    /// <summary>Plans against an arbitrary package source, so tests can supply fixtures.</summary>
    public GameInstallPlanner(Func<IEnumerable<GameId>?, System.Threading.CancellationToken, System.Threading.Tasks.Task<List<GamePackage>>> packages)
    {
        _packages = packages;
    }


    /// <summary>
    /// Builds the plan for <paramref name="gameId"/> installed at <paramref name="installDirectory"/>.
    /// </summary>
    /// <param name="gameId">Game to plan for.</param>
    /// <param name="installDirectory">Directory holding the game, or the directory it would be installed into.</param>
    /// <param name="cancellationToken">Cancels the package query.</param>
    public async System.Threading.Tasks.Task<GameInstallPlan> GetPlanAsync(GameId gameId, string installDirectory, System.Threading.CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(gameId);
        ArgumentException.ThrowIfNullOrWhiteSpace(installDirectory);

        List<GamePackage> packages = await _packages([gameId], cancellationToken);
        GamePackage package = packages.FirstOrDefault(x => x.GameId?.GameBiz == gameId.GameBiz)
                              ?? throw new InvalidOperationException($"服务端没有 {gameId.GameBiz} 的安装包信息");

        GamePackageVersion? main = package.Main;
        GamePackageResource? major = main?.Major;
        if (major is null || major.Version.Length == 0)
        {
            throw new InvalidOperationException($"服务端没有 {gameId.GameBiz} 的完整包信息");
        }

        string? installed = ReadInstalledVersion(installDirectory);
        string target = major.Version;

        GamePackageResource? resource = installed is null ? null : FindPatch(main!, installed);
        bool isPatch = resource is not null;
        resource ??= major;

        long download = resource.GamePackages?.Sum(x => x.Size) ?? 0;
        long onDisk = resource.GamePackages?.Sum(x => x.DecompressedSize) ?? download;

        return new GameInstallPlan(
            gameId.GameBiz,
            installed,
            target,
            package.PreDownload?.Major?.Version,
            download,
            onDisk,
            FreeSpace(installDirectory),
            isPatch);
    }


    /// <summary>Reads <c>game_version</c> out of the local <c>config.ini</c>; null when there is none.</summary>
    internal static string? ReadInstalledVersion(string installDirectory)
    {
        string config = Path.Combine(installDirectory, "config.ini");
        if (!File.Exists(config))
        {
            return null;
        }
        string? version = Games.GameConfigIni.ReadValue(config, "General", "game_version");
        return string.IsNullOrWhiteSpace(version) ? null : version.Trim();
    }


    /// <summary>Finds a patch that can be applied on top of <paramref name="installed"/>.</summary>
    internal static GamePackageResource? FindPatch(GamePackageVersion version, string installed)
    {
        if (version.Patches is not { Count: > 0 })
        {
            return null;
        }
        string required = version.RequiredClientVersion?.Trim() ?? string.Empty;
        // A non-empty required_client_version is a floor, not an exact match: older clients cannot patch at all.
        if (required.Length > 0 && string.CompareOrdinal(installed, required) < 0)
        {
            return null;
        }
        return version.Patches.FirstOrDefault(x => x.Version.Contains(installed, StringComparison.Ordinal));
    }


    /// <summary>Free bytes on the filesystem holding <paramref name="path"/>, or 0 when it cannot be read.</summary>
    internal static long FreeSpace(string path)
    {
        try
        {
            string root = path;
            while (!string.IsNullOrEmpty(root) && !Directory.Exists(root))
            {
                root = Path.GetDirectoryName(root) ?? string.Empty;
            }
            if (root.Length == 0)
            {
                return 0;
            }
            return new DriveInfo(root).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return 0;
        }
    }
}
