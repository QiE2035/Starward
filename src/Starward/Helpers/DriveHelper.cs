using System;
using System.IO;
using System.Runtime.InteropServices;
using Starward.Linux.Storage;
using Vanara.PInvoke;

namespace Starward.Helpers;

internal static class DriveHelper
{


    public static unsafe bool IsDeviceRemovableOrOnUSB(string path)
    {
        return IsDeviceRemovableOrOnUSBOrNull(path) is true;
    }


    /// <summary>
    /// Same question with the "cannot tell" answer kept: <c>null</c> means the backing block device is unknown
    /// (overlay, tmpfs, network mount). The boolean overload stays because upstream callers only need yes/no.
    /// </summary>
    public static bool? IsDeviceRemovableOrOnUSBOrNull(string path)
    {
        // removable=1 是内核给可移动介质的标记；U 盘另外在设备路径上出现 usbN 段。两者都读 sysfs。
        return LinuxBlockDevice.IsRemovableOrOnUsb(path);
    }


    public static unsafe bool? IsDeviceSeekPenalty(string path)
    {
        // <disk>/queue/rotational 为 1 表示机械盘（有寻道开销），0 表示 SSD。设备靠 /proc/self/mounts 定位，
        // 不再拿 DriveInfo.Name（挂载点路径）去拼 /sys/block；认不出设备时返回 null（未知）。
        return LinuxBlockDevice.IsRotational(path);
    }


    private static string? GetPathRoot(string path)
    {
        string? root = Path.GetPathRoot(Path.GetFullPath(path));
        if (!string.IsNullOrWhiteSpace(root) && !root.EndsWith('\\'))
        {
            root += '\\';
        }
        return root;
    }


    public static DriveType GetDriveType(string path)
    {
        try
        {
            string full = Path.GetFullPath(path);
            string? mount = full;
            while (!string.IsNullOrEmpty(mount) && !Directory.Exists(mount))
            {
                mount = Path.GetDirectoryName(mount);
            }
            return new DriveInfo(mount ?? full).DriveType;
        }
        catch { }
        return DriveType.Unknown;
    }



    public static long GetDriveAvailableSpace(string path)
    {
        // Unix 上 Path.GetPathRoot 返回 "/"，Vanara 的 GetDiskFreeSpaceEx 不存在，直接问 DriveInfo。
        try
        {
            string full = Path.GetFullPath(path);
            string? mount = full;
            while (!string.IsNullOrEmpty(mount) && !Directory.Exists(mount))
            {
                mount = Path.GetDirectoryName(mount);
            }
            return new DriveInfo(mount ?? full).AvailableFreeSpace;
        }
        catch { }
        throw new DriveNotFoundException($"The path '{path}' does not have a valid mount point.");
    }


    public static string? GetDriveFormat(string path)
    {
        // Unix 没有卷标/卷序列号这一层，DriveInfo.DriveFormat 给的是文件系统名（ext4/btrfs/...）。
        try
        {
            string full = Path.GetFullPath(path);
            string? mount = full;
            while (!string.IsNullOrEmpty(mount) && !Directory.Exists(mount))
            {
                mount = Path.GetDirectoryName(mount);
            }
            return new DriveInfo(mount ?? full).DriveFormat;
        }
        catch { }
        return null;
    }



    [StructLayout(LayoutKind.Sequential)]
    internal struct STORAGE_PROPERTY_QUERY
    {
        public Kernel32.STORAGE_PROPERTY_ID PropertyId;
        public Kernel32.STORAGE_QUERY_TYPE QueryType;
        public byte AdditionalParameters;
    }


    [StructLayout(LayoutKind.Sequential)]
    internal struct STORAGE_DEVICE_DESCRIPTOR
    {
        public uint Version;
        public uint Size;
        public byte DeviceType;
        public byte DeviceTypeModifier;
        public byte RemovableMedia;
        public byte CommandQueueing;
        public uint VendorIdOffset;
        public uint ProductIdOffset;
        public uint ProductRevisionOffset;
        public uint SerialNumberOffset;
        public Kernel32.STORAGE_BUS_TYPE BusType;
        public uint RawPropertiesLength;
    }

}
