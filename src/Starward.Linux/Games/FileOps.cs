using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Linux.Games;

/// <summary>
/// The two filesystem primitives the installer needs that Windows gets from the kernel: how much room is
/// left on a volume, and linking a file into place instead of copying it.
/// </summary>
/// <remarks>
/// Upstream answers both with <c>Kernel32</c>: <c>GetDiskFreeSpaceEx</c> for the pre-flight check and
/// <c>CreateHardLink</c> when a patch reuses unchanged files (<c>GameInstallRunner.cs:430</c>,
/// <c>GenshinHotUpdateStep.cs:173</c>). Those P/Invokes resolve against <c>kernel32.dll</c> and throw
/// <see cref="DllNotFoundException"/> here, so the Linux path asks the platform directly: <see cref="DriveInfo"/>
/// for space and <c>link(2)</c> for hard links, copying when a link is not possible (different volume, or a
/// filesystem that refuses links).
/// </remarks>
public static class FileOps
{
    /// <summary>Free bytes on the volume holding <paramref name="path"/>, or null when it cannot be read.</summary>
    public static long? FreeBytes(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        try
        {
            // A path that does not exist yet (the install folder is created later) is measured at its
            // nearest existing ancestor; a path with no existing ancestor at all has no volume to report.
            string? probe = Path.GetFullPath(path);
            while (probe is not null && !Directory.Exists(probe) && !File.Exists(probe))
            {
                probe = Path.GetDirectoryName(probe);
            }
            if (probe is null)
            {
                return null;
            }
            string root = Path.GetPathRoot(probe) ?? "/";
            return new DriveInfo(root).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
        {
            return null;
        }
    }


    /// <summary>Whether <paramref name="requiredBytes"/> fit under <paramref name="path"/>, with a little headroom.</summary>
    /// <param name="headroom">Extra bytes to keep free; the installer writes temp files next to the target.</param>
    public static bool HasRoomFor(string path, long requiredBytes, long headroom = 512L * 1024 * 1024)
    {
        long? free = FreeBytes(path);
        return free is null || free.Value >= requiredBytes + headroom;
    }


    /// <summary>
    /// Puts <paramref name="source"/> at <paramref name="destination"/> as a hard link, falling back to a copy.
    /// </summary>
    /// <returns>True when it was a real link, false when the bytes were copied.</returns>
    public static async Task<bool> TryLinkOrCopyAsync(string source, string destination, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        if (!File.Exists(source))
        {
            throw new FileNotFoundException("要链接的文件不存在", source);
        }

        string? folder = Path.GetDirectoryName(Path.GetFullPath(destination));
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }
        if (File.Exists(destination))
        {
            File.Delete(destination);
        }

        if (TryLink(source, destination))
        {
            return true;
        }

        await CopyAsync(source, destination, ct).ConfigureAwait(false);
        return false;
    }


    private static bool TryLink(string source, string destination)
    {
        try
        {
            // link(2): both names point at one inode, which is what the patch step wants (no extra bytes).
            return link(Path.GetFullPath(source), Path.GetFullPath(destination)) == 0;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // Not a POSIX libc (or the symbol is missing): let the caller copy.
            return false;
        }
    }


    private static async Task CopyAsync(string source, string destination, CancellationToken ct)
    {
        await using FileStream input = new(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        await using FileStream output = new(destination, FileMode.Create, FileAccess.Write, FileShare.None);
        await input.CopyToAsync(output, ct).ConfigureAwait(false);
    }


    [DllImport("libc", EntryPoint = "link", SetLastError = true)]
    private static extern int link(string oldpath, string newpath);
}
