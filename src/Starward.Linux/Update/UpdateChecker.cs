using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NuGet.Versioning;

namespace Starward.Linux.Update;

/// <summary>Outcome of an update probe, shaped for direct display.</summary>
public sealed record UpdateStatus
{
    public required string CurrentVersion { get; init; }

    public string? AvailableVersion { get; init; }

    public bool HasUpdate { get; init; }

    /// <summary>Where the comparison came from: <c>aur</c>, <c>unknown</c>.</summary>
    public required string Source { get; init; }

    public required string Message { get; init; }

    public string? PackageUrl { get; init; }
}

/// <summary>
/// Compares the running build with the packaged version published on the AUR.
/// </summary>
/// <remarks>
/// Starward on Linux is distributed through the AUR, so updating is the package manager's job. The
/// check only tells the user whether their install is behind; it never downloads anything.
/// </remarks>
public sealed class UpdateChecker
{
    /// <summary>Packages checked in order; the first hit wins.</summary>
    public static readonly string[] DefaultPackages = ["starward-bin", "starward", "starward-git"];

    private readonly AurPackageClient _aur;
    private readonly string[] _packages;

    public UpdateChecker(AurPackageClient? aur = null, string[]? packages = null)
    {
        _aur = aur ?? new AurPackageClient();
        _packages = packages is { Length: > 0 } ? packages : DefaultPackages;
    }

    /// <summary>
    /// Query the AUR for the first known package and compare versions. Never throws: a network or
    /// parse failure becomes an <c>unknown</c> status, because a probe must not break settings.
    /// </summary>
    public async Task<UpdateStatus> CheckAsync(string currentVersion, CancellationToken cancellationToken = default)
    {
        foreach (var package in _packages)
        {
            try
            {
                var info = await _aur.GetAsync(package, cancellationToken).ConfigureAwait(false);
                if (info is null)
                {
                    continue;
                }

                return Compare(currentVersion, info);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or UriFormatException)
            {
                return Unknown(currentVersion, $"{package}: {ex.Message}");
            }
        }

        return new UpdateStatus
        {
            CurrentVersion = currentVersion,
            Source = "aur",
            Message = "AUR 上还没有 Starward 的包，更新跟随你安装它的方式。",
        };
    }

    internal static UpdateStatus Compare(string currentVersion, AurPackageInfo info)
    {
        var current = ParseVersion(currentVersion);
        var available = ParseVersion(info.Version);

        if (current is null || available is null)
        {
            return new UpdateStatus
            {
                CurrentVersion = currentVersion,
                AvailableVersion = info.Version,
                HasUpdate = false,
                Source = "aur",
                PackageUrl = info.Url,
                Message = $"AUR 包 {info.Name} 版本为 {info.Version}，无法与本地 {currentVersion} 比较。",
            };
        }

        bool behind = available > current;
        return new UpdateStatus
        {
            CurrentVersion = currentVersion,
            AvailableVersion = info.Version,
            HasUpdate = behind,
            Source = "aur",
            PackageUrl = info.Url,
            Message = behind
                ? $"发现新版本 {info.Version}（本地 {currentVersion}）。用 pacman 或你的 AUR 助手更新 {info.Name}。"
                : $"已是最新（本地 {currentVersion}，AUR {info.Version}）。",
        };
    }

    /// <summary>
    /// Strip the packaging suffix and a leading <c>v</c>: <c>1.2.3-4</c> and <c>v1.2.3</c> are both
    /// <c>1.2.3</c> for comparison purposes.
    /// </summary>
    internal static NuGetVersion? ParseVersion(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
        {
            return null;
        }

        var text = version.Trim();
        if (text.StartsWith('v') || text.StartsWith('V'))
        {
            text = text[1..];
        }

        // AUR "epoch:pkgver-pkgrel" — keep pkgver, drop epoch and pkgrel.
        int colon = text.IndexOf(':');
        if (colon >= 0)
        {
            text = text[(colon + 1)..];
        }

        int dash = text.LastIndexOf('-');
        if (dash > 0)
        {
            text = text[..dash];
        }

        return NuGetVersion.TryParse(text, out var parsed) ? parsed : null;
    }

    private static UpdateStatus Unknown(string currentVersion, string reason) => new()
    {
        CurrentVersion = currentVersion,
        Source = "unknown",
        Message = $"无法确认最新版本：{reason}",
    };
}
