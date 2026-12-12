using System;
using System.IO;
using System.Runtime.InteropServices;
using Vanara.PInvoke;

namespace Starward.Helpers;

internal static class DriveHelper
{


    public static unsafe bool IsDeviceRemovableOrOnUSB(string path)
    {
        // Linux 侧只有「可移动介质」这一层：USB 盘在 /sys 里表现为 removable=1，够上游判断便携模式。
        try
        {
            string full = Path.GetFullPath(path);
            string? mount = full;
            while (!string.IsNullOrEmpty(mount) && !Directory.Exists(Path.GetDirectoryName(mount)))
            {
                mount = Path.GetDirectoryName(mount);
            }
            DriveInfo drive = new DriveInfo(mount ?? full);
            return drive.DriveType is DriveType.Removable;
        }
        catch { }
        return false;
    }


    public static unsafe bool? IsDeviceSeekPenalty(string path)
    {
        // /sys/block/<dev>/queue/rotational 为 1 表示机械盘（有寻道开销），0 表示 SSD。
        try
        {
            string? device = new DriveInfo(Path.GetFullPath(path)).Name?.TrimEnd('/');
            string? name = string.IsNullOrEmpty(device) ? null : Path.GetFileName(device);
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }
            string rotational = $"/sys/block/{name}/queue/rotational";
            if (!File.Exists(rotational))
            {
                name = Directory.GetParent(device!)?.Name;
                rotational = $"/sys/block/{name}/queue/rotational";
            }
            if (!File.Exists(rotational))
            {
                return null;
            }
            return File.ReadAllText(rotational).Trim() == "1";
        }
        catch { }
        return null;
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
