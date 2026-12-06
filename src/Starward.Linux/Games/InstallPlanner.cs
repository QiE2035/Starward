using Starward.Core;
using Starward.Core.HoYoPlay;

using GamePackages = Starward.Core.HoYoPlay.GamePackage;

namespace Starward.Linux.Games;

/// <summary>One downloadable archive of an install plan.</summary>
public sealed record InstallArchive(string Url, string Md5, long Size, long DecompressedSize, bool IsAudio, string? Language = null);

/// <summary>
/// What an install would download and occupy. The launcher needs this before it writes a byte, so
/// the numbers come straight from the package metadata rather than from a guess.
/// </summary>
public sealed record InstallPlan(
    string GameBiz,
    string Version,
    IReadOnlyList<InstallArchive> Archives,
    long DownloadBytes,
    long RequiredBytes)
{
    public int AudioArchiveCount => Archives.Count(x => x.IsAudio);
}

public static class InstallPlanner
{
    /// <summary>
    /// Build a plan from the package entry the API returned. Voice packs are optional on purpose:
    /// the Chinese packages are several times the size of the game itself.
    /// </summary>
    public static InstallPlan Build(GamePackages package, GameBiz biz, bool includeAudio = false, bool preDownload = false)
    {
        ArgumentNullException.ThrowIfNull(package);

        GamePackageVersion? version = preDownload ? package.PreDownload : package.Main;
        GamePackageResource resource = version?.Major
            ?? throw new InvalidOperationException($"{biz.Value} 没有可用的完整包（Major），只能做增量更新。");

        var archives = new List<InstallArchive>();
        foreach (GamePackageFile file in resource.GamePackages)
        {
            archives.Add(new InstallArchive(file.Url, file.MD5, file.Size, file.DecompressedSize, IsAudio: false));
        }

        if (includeAudio)
        {
            foreach (GamePackageFile file in resource.AudioPackages)
            {
                archives.Add(new InstallArchive(file.Url, file.MD5, file.Size, file.DecompressedSize, IsAudio: true, file.Language));
            }
        }

        long download = archives.Sum(x => Math.Max(0, x.Size));
        // Decompressed size is what lands on disk; fall back to the compressed size when the API
        // omits it, which happens for a few audio packages.
        long required = archives.Sum(x => x.DecompressedSize > 0 ? x.DecompressedSize : x.Size);

        return new InstallPlan(biz.Value, resource.Version, archives, download, required);
    }

    /// <summary>
    /// Free space on the volume that holds <paramref name="directory"/>, walking up to the nearest
    /// existing parent because the install target often does not exist yet.
    /// </summary>
    public static long FreeBytes(string directory)
    {
        var current = Path.GetFullPath(directory);
        while (!string.IsNullOrEmpty(current) && !Directory.Exists(current))
        {
            current = Path.GetDirectoryName(current);
        }

        return string.IsNullOrEmpty(current) ? 0 : new DriveInfo(current).AvailableFreeSpace;
    }

    public static bool HasRoom(InstallPlan plan, string directory, long reserveBytes = 512L * 1024 * 1024)
        => FreeBytes(directory) >= plan.RequiredBytes + reserveBytes;
}
