using System;
using System.IO;
using System.Runtime.InteropServices;
using Vanara.PInvoke;

namespace Starward.Helpers;

internal static class DriveHelper
{


    public static unsafe bool IsDeviceRemovableOrOnUSB(string path)
    {
#if STARWARD_LINUX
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
#else
        try
        {
            DriveInfo drive = new DriveInfo(path);
            if (drive.DriveType is DriveType.Removable)
            {
                return true;
            }
            string fileName = $@"\\.\{drive.Name.Trim('\\')}";
            using Kernel32.SafeHFILE hDevice = Kernel32.CreateFile(fileName, 0, FileShare.ReadWrite | FileShare.Delete, null, FileMode.Open, 0, HFILE.NULL);
            if (hDevice.IsInvalid)
            {
                return false;
            }
            STORAGE_PROPERTY_QUERY query = new()
            {
                PropertyId = Kernel32.STORAGE_PROPERTY_ID.StorageDeviceProperty,
                QueryType = Kernel32.STORAGE_QUERY_TYPE.PropertyStandardQuery,
            };
            Span<byte> buffer = stackalloc byte[512];
            fixed (byte* pBuffer = buffer)
            {
                bool result = Kernel32.DeviceIoControl(hDevice,
                                                       Kernel32.IOControlCode.IOCTL_STORAGE_QUERY_PROPERTY,
                                                       (nint)(&query),
                                                       (uint)sizeof(STORAGE_PROPERTY_QUERY),
                                                       (nint)pBuffer,
                                                       (uint)buffer.Length,
                                                       out uint bytesReturned,
                                                       IntPtr.Zero);
                if (!result || bytesReturned < sizeof(STORAGE_DEVICE_DESCRIPTOR))
                {
                    return false;
                }
                STORAGE_DEVICE_DESCRIPTOR* desc = (STORAGE_DEVICE_DESCRIPTOR*)pBuffer;
                return desc->BusType == Kernel32.STORAGE_BUS_TYPE.BusTypeUsb;
            }
        }
        catch { }
        return false;
#endif
    }


    public static unsafe bool? IsDeviceSeekPenalty(string path)
    {
#if STARWARD_LINUX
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
#else
        try
        {
            DriveInfo drive = new DriveInfo(path);
            string fileName = $@"\\.\{drive.Name.Trim('\\')}";
            using Kernel32.SafeHFILE hDevice = Kernel32.CreateFile(fileName, 0, FileShare.ReadWrite | FileShare.Delete, null, FileMode.Open, 0, HFILE.NULL);
            if (hDevice.IsInvalid)
            {
                return null;
            }
            STORAGE_PROPERTY_QUERY query = new()
            {
                PropertyId = Kernel32.STORAGE_PROPERTY_ID.StorageDeviceSeekPenaltyProperty,
                QueryType = Kernel32.STORAGE_QUERY_TYPE.PropertyStandardQuery,
            };
            Span<byte> buffer = stackalloc byte[512];
            fixed (byte* pBuffer = buffer)
            {
                bool result = Kernel32.DeviceIoControl(hDevice,
                                                       Kernel32.IOControlCode.IOCTL_STORAGE_QUERY_PROPERTY,
                                                       (nint)(&query),
                                                       (uint)sizeof(STORAGE_PROPERTY_QUERY),
                                                       (nint)pBuffer,
                                                       (uint)buffer.Length,
                                                       out uint bytesReturned,
                                                       IntPtr.Zero);
                if (!result || bytesReturned < sizeof(Kernel32.DEVICE_SEEK_PENALTY_DESCRIPTOR))
                {
                    return null;
                }
                Kernel32.DEVICE_SEEK_PENALTY_DESCRIPTOR* desc = (Kernel32.DEVICE_SEEK_PENALTY_DESCRIPTOR*)pBuffer;
                return desc->IncursSeekPenalty;
            }
        }
        catch { }
        return null;
#endif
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
#if STARWARD_LINUX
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
#else
        string? root = GetPathRoot(path);
        if (string.IsNullOrWhiteSpace(root))
        {
            return DriveType.Unknown;
        }
        return (DriveType)Kernel32.GetDriveType(root);
#endif
    }



    public static long GetDriveAvailableSpace(string path)
    {
#if STARWARD_LINUX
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
#else
        string? root = GetPathRoot(path);
        if (string.IsNullOrWhiteSpace(root))
        {
            throw new DriveNotFoundException($"The path '{path}' does not have a valid root directory.");
        }
        else
        {
            if (!Kernel32.GetDiskFreeSpaceEx(root, out ulong freeBytesAvailable, out ulong totalNumberOfBytes, out ulong totalNumberOfFreeBytes))
            {
                Kernel32.GetLastError().ThrowIfFailed($"Failed to get disk free space information for path '{path}'.");
            }
            return (long)freeBytesAvailable;
        }
#endif
    }


    public static string? GetDriveFormat(string path)
    {
#if STARWARD_LINUX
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
#else
        string? root = GetPathRoot(path);
        if (string.IsNullOrWhiteSpace(root))
        {
            return null;
        }
        else
        {
            if (!Kernel32.GetVolumeInformation(root, out string? volumeName, out uint volumeSerialNumber, out uint maximumComponentLength, out Kernel32.FileSystemFlags fileSystemFlags, out string? fileSystemName))
            {
                Kernel32.GetLastError().ThrowIfFailed($"Failed to get volume information for path '{path}'.");
            }
            return fileSystemName;
        }
#endif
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
