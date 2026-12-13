using System;
using System.IO;
using Starward.Linux.Storage;
using Xunit;

namespace Starward.Tests.Storage;

/// <summary>
/// Defect regression: <c>DriveInfo.Name</c> is a mount point on Linux, so building
/// <c>/sys/block/&lt;name&gt;/queue/rotational</c> from it never resolved and every disk looked unknown.
/// These cases drive a fake sysfs tree and a fake mount table, so the parsing is proven without a real disk.
/// </summary>
public class LinuxBlockDeviceTests : IDisposable
{
    private readonly string _root;

    private readonly string _sys;

    public LinuxBlockDeviceTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "starward-sysfs-" + Guid.NewGuid().ToString("N"));
        _sys = Path.Combine(_root, "sys");
        Directory.CreateDirectory(Path.Combine(_sys, "dev", "block"));
        Directory.CreateDirectory(Path.Combine(_sys, "class", "block"));

        // /dev/sda1: ATA disk, rotational, fixed.
        FakeDisk("pci0000:00/ata1/host0/target0:0:0/0:0:0:0/block/sda", "sda1", "8:17", rotational: "1", removable: "0");

        // /dev/sdb1: USB stick, flash, removable.
        FakeDisk("pci0000:00/usb1/1-1/1-1:1.0/host4/target4:0:0/4:0:0:0/block/sdb", "sdb1", "8:33", rotational: "0", removable: "1");

        File.WriteAllText(Path.Combine(_root, "mounts"), """
            /dev/sda1 / ext4 rw,relatime 0 0
            /dev/sda1 /home ext4 rw,relatime 0 0
            /dev/sda1[/@] /subvol btrfs rw,relatime 0 0
            /dev/sdb1 /run/media/user/USB\040STICK vfat rw 0 0
            overlay /var/lib/docker/overlay2/abc overlay rw 0 0
            """);

        LinuxBlockDevice.SysfsRootOverride = _sys;
        LinuxBlockDevice.MountsFileOverride = Path.Combine(_root, "mounts");
    }

    public void Dispose()
    {
        LinuxBlockDevice.SysfsRootOverride = null;
        LinuxBlockDevice.MountsFileOverride = null;
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }


    /// <summary>
    /// Creates <c>&lt;disk&gt;/queue/rotational</c>, <c>removable</c>, its partition directory, the
    /// <c>class/block/&lt;partition&gt;/dev</c> node and the <c>dev/block/&lt;major&gt;:&lt;minor&gt;</c> symlink
    /// pointing at the partition, the way sysfs presents them.
    /// </summary>
    private void FakeDisk(string devicesRelative, string partition, string majorMinor, string rotational, string removable)
    {
        string disk = Path.Combine(_sys, "devices", devicesRelative);
        Directory.CreateDirectory(Path.Combine(disk, "queue"));
        string partitionDirectory = Path.Combine(disk, partition);
        Directory.CreateDirectory(partitionDirectory);
        File.WriteAllText(Path.Combine(disk, "queue", "rotational"), rotational + "\n");
        File.WriteAllText(Path.Combine(disk, "removable"), removable + "\n");

        Directory.CreateDirectory(Path.Combine(_sys, "class", "block", partition));
        File.WriteAllText(Path.Combine(_sys, "class", "block", partition, "dev"), majorMinor + "\n");

        // 相对软链，和真实 sysfs 一样，被测代码必须解析它才能找到分区所属的磁盘
        Directory.CreateSymbolicLink(
            Path.Combine(_sys, "dev", "block", majorMinor),
            Path.GetRelativePath(Path.Combine(_sys, "dev", "block"), partitionDirectory));
    }


    [Fact]
    public void A_path_on_a_fixed_ata_disk_is_rotational_and_not_removable()
    {
        Assert.True(LinuxBlockDevice.IsRotational("/home/qie2035/Games"));
        Assert.False(LinuxBlockDevice.IsRemovableOrOnUsb("/home/qie2035/Games"));
        Assert.Equal("/home", LinuxBlockDevice.GetMountPoint("/home/qie2035/Games"));
        Assert.EndsWith(Path.Combine("block", "sda"), LinuxBlockDevice.TryGetDiskDirectory("/home/qie2035/Games"));
    }


    [Fact]
    public void A_usb_stick_is_removable_non_rotational_and_on_a_usb_bus()
    {
        Assert.False(LinuxBlockDevice.IsRotational("/run/media/user/USB STICK/SteamLibrary"));
        Assert.True(LinuxBlockDevice.IsRemovableOrOnUsb("/run/media/user/USB STICK/SteamLibrary"));
    }


    [Fact]
    public void A_btrfs_subvolume_device_name_still_finds_the_disk()
    {
        Assert.Equal("/subvol", LinuxBlockDevice.GetMountPoint("/subvol/@games"));
        Assert.True(LinuxBlockDevice.IsRotational("/subvol/@games"));
    }


    [Fact]
    public void An_overlay_filesystem_reports_unknown_instead_of_false()
    {
        Assert.Null(LinuxBlockDevice.IsRotational("/var/lib/docker/overlay2/abc/merged"));
        Assert.Null(LinuxBlockDevice.IsRemovableOrOnUsb("/var/lib/docker/overlay2/abc/merged"));
    }


    [Fact]
    public void Mount_points_match_on_path_boundaries_only()
    {
        // /mediadata 不是 /media/data 的子路径，不能选中那条更长的挂载点
        Assert.Equal("/", LinuxBlockDevice.GetMountPoint("/mediadata/Games"));
        Assert.Equal("/", LinuxBlockDevice.GetMountPoint("/"));
    }


    [Fact]
    public void An_unlisted_device_reports_unknown()
    {
        File.WriteAllText(Path.Combine(_root, "mounts"), "/dev/sdz9 /mnt/odd ext4 rw 0 0\n");
        Assert.Null(LinuxBlockDevice.IsRotational("/mnt/odd/Game"));
        Assert.Null(LinuxBlockDevice.IsRemovableOrOnUsb("/mnt/odd/Game"));
    }


    [Fact]
    public void A_missing_rotational_attribute_reports_unknown()
    {
        string disk = Path.Combine(_sys, "devices", "pci0000:00/ata1/host0/target0:0:0/0:0:0:0/block/sda");
        File.Delete(Path.Combine(disk, "queue", "rotational"));
        Assert.Null(LinuxBlockDevice.IsRotational("/"));
    }
}
