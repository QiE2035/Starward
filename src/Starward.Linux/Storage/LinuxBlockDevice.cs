// LinuxBlockDevice: which physical device backs a path, read from the kernel's own filesystems.
//
// Responsible for: answering "is this path on a rotational disk / a removable or USB device" by following
//                  <c>/proc/self/mounts</c> to a block device and then <c>/sys/dev/block/&lt;major&gt;:&lt;minor&gt;</c>
//                  to the disk that owns <c>queue/rotational</c> and <c>removable</c>. Both are documented
//                  kernel interfaces (Documentation/ABI/testing/sysfs-block), so they are read directly.
// Not responsible for: mount points, free space or filesystem names — those stay on <c>DriveInfo</c>.
//                      Guessing: a path whose backing device cannot be identified reports <c>null</c>, never
//                      <c>false</c>, so "SSD" and "unknown" stay distinguishable.
// Update when: a device is reported wrongly, or the kernel moves these attributes (it has not since 2.6).

using System;
using System.Collections.Generic;
using System.IO;

namespace Starward.Linux.Storage;

/// <summary>
/// Block device facts behind a filesystem path, read from the kernel.
/// </summary>
public static class LinuxBlockDevice
{
    /// <summary>Test seam: the sysfs root; <c>null</c> means <c>/sys</c>.</summary>
    internal static string? SysfsRootOverride { get; set; }

    /// <summary>Test seam: the mount table; <c>null</c> means <c>/proc/self/mounts</c>.</summary>
    internal static string? MountsFileOverride { get; set; }

    private static string SysfsRoot => SysfsRootOverride ?? "/sys";

    private static string MountsFile => MountsFileOverride ?? "/proc/self/mounts";


    /// <summary>
    /// <c>true</c> when the disk behind <paramref name="path"/> reports seek penalties (rotational),
    /// <c>false</c> for an SSD, <c>null</c> when the device cannot be identified.
    /// </summary>
    public static bool? IsRotational(string path)
    {
        string? disk = TryGetDiskDirectory(path);
        if (disk is null)
        {
            return null;
        }
        return ReadFlag(Path.Combine(disk, "queue", "rotational"));
    }


    /// <summary>
    /// <c>true</c> when the device behind <paramref name="path"/> is removable media or sits on a USB bus,
    /// <c>null</c> when the device cannot be identified.
    /// </summary>
    public static bool? IsRemovableOrOnUsb(string path)
    {
        string? disk = TryGetDiskDirectory(path);
        if (disk is null)
        {
            return null;
        }
        bool removable = ReadFlag(Path.Combine(disk, "removable")) is true;
        return removable || IsOnUsbBus(disk);
    }


    /// <summary>
    /// The mount point <paramref name="path"/> lives on, taken from the longest matching mount table entry.
    /// </summary>
    public static string? GetMountPoint(string path)
    {
        string full = Normalize(path);
        return FindMount(full)?.MountPoint;
    }


    /// <summary>
    /// The <c>block/&lt;disk&gt;</c> directory in sysfs that owns <paramref name="path"/>, or <c>null</c>.
    /// </summary>
    public static string? TryGetDiskDirectory(string path)
    {
        try
        {
            string full = Normalize(path);
            if (FindMount(full) is not { } mount)
            {
                return null;
            }
            string? name = DeviceName(mount.Device);
            if (name is null)
            {
                return null;
            }
            string? majorMinor = ReadText(Path.Combine(SysfsRoot, "class", "block", name, "dev"))?.Trim();
            if (string.IsNullOrEmpty(majorMinor))
            {
                return null;
            }
            string? resolved = ResolvePath(Path.Combine(SysfsRoot, "dev", "block", majorMinor));
            if (resolved is null)
            {
                return null;
            }
            return FindDiskDirectory(resolved);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }


    private static string Normalize(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }


    /// <summary>
    /// Walks up from the partition (<c>.../block/sda/sda1</c>) to the disk that carries the queue attributes.
    /// </summary>
    private static string? FindDiskDirectory(string directory)
    {
        string? current = Path.TrimEndingDirectorySeparator(directory);
        for (int level = 0; level < 4 && !string.IsNullOrEmpty(current); level++)
        {
            if (Directory.Exists(Path.Combine(current, "queue")))
            {
                return current;
            }
            current = Path.GetDirectoryName(current);
            if (current is not null && !current.StartsWith(SysfsRoot.TrimEnd('/'), StringComparison.Ordinal))
            {
                return null;
            }
        }
        return null;
    }


    /// <summary>USB storage shows up as a <c>usbN</c> device on the path to the block device.</summary>
    private static bool IsOnUsbBus(string diskDirectory)
    {
        foreach (string segment in Path.TrimEndingDirectorySeparator(diskDirectory).Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            if (segment.StartsWith("usb", StringComparison.Ordinal) && segment.Length > 3 && char.IsAsciiDigit(segment[3]))
            {
                return true;
            }
        }
        return false;
    }


    /// <summary><c>/dev/nvme0n1p2[/@]</c> → <c>nvme0n1p2</c>; <c>overlay</c> / <c>tmpfs</c> → <c>null</c>.</summary>
    private static string? DeviceName(string device)
    {
        if (!device.StartsWith("/dev/", StringComparison.Ordinal))
        {
            return null;
        }
        string name = device["/dev/".Length..];
        int subvolume = name.IndexOf('[');
        if (subvolume >= 0)
        {
            name = name[..subvolume];
        }
        name = name.TrimEnd('/');
        return name.Length == 0 || name.Contains('/') ? null : name;
    }


    private static string? ResolvePath(string link)
    {
        var target = Directory.ResolveLinkTarget(link, returnFinalTarget: true);
        if (target is not null)
        {
            return Path.TrimEndingDirectorySeparator(target.FullName);
        }
        return Directory.Exists(link) ? Path.TrimEndingDirectorySeparator(link) : null;
    }


    private static bool? ReadFlag(string file)
    {
        string? text = ReadText(file)?.Trim();
        return text switch
        {
            "1" => true,
            "0" => false,
            _ => null,
        };
    }


    private static string? ReadText(string file)
    {
        try
        {
            return File.Exists(file) ? File.ReadAllText(file) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }


    private readonly record struct MountEntry(string MountPoint, string Device);


    /// <summary>The longest mount table entry whose mount point contains <paramref name="fullPath"/>.</summary>
    private static MountEntry? FindMount(string fullPath)
    {
        string? text;
        try
        {
            text = File.Exists(MountsFile) ? File.ReadAllText(MountsFile) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            text = null;
        }
        if (text is null)
        {
            return null;
        }

        MountEntry? best = null;
        foreach (string line in text.Split('\n'))
        {
            string[] fields = line.TrimEnd('\r').Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 3)
            {
                continue;
            }
            string mountPoint = Unescape(fields[1]);
            if (!Contains(mountPoint, fullPath))
            {
                continue;
            }
            if (best is null || mountPoint.Length > best.Value.MountPoint.Length)
            {
                best = new MountEntry(mountPoint, Unescape(fields[0]));
            }
        }
        return best;
    }


    private static bool Contains(string mountPoint, string fullPath)
    {
        string mount = Path.TrimEndingDirectorySeparator(mountPoint);
        if (mount.Length <= 1)
        {
            // "/" — everything is under it.
            return true;
        }
        return fullPath.Equals(mount, StringComparison.Ordinal)
            || fullPath.StartsWith(mount + "/", StringComparison.Ordinal);
    }


    /// <summary>Mount tables escape space, tab, newline and backslash as <c>\040</c> style octets.</summary>
    private static string Unescape(string value)
    {
        if (!value.Contains('\\'))
        {
            return value;
        }
        var builder = new System.Text.StringBuilder(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            if (value[i] == '\\' && i + 3 < value.Length
                && IsOctal(value[i + 1]) && IsOctal(value[i + 2]) && IsOctal(value[i + 3]))
            {
                builder.Append((char)(((value[i + 1] - '0') << 6) | ((value[i + 2] - '0') << 3) | (value[i + 3] - '0')));
                i += 3;
            }
            else
            {
                builder.Append(value[i]);
            }
        }
        return builder.ToString();

        static bool IsOctal(char c) => c is >= '0' and <= '7';
    }
}
