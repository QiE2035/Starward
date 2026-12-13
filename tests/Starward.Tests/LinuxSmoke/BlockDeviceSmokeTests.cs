// BlockDeviceSmokeTests：在真机上确认 /sys 这条链路真的读出了设备。
//
// 负责：断言每个真实挂载点都能定位到块设备（不是「未知」），并在测试输出里打印各挂载点的
//       rotational / removable 判定，供与 lsblk 对照（status.md F88）。
// 不负责：构造性解析（那是 LinuxBlockDeviceTests），也不校验具体硬件型号。
// 何时更新：内核搬动 sysfs 属性位置，或需要覆盖网络文件系统时。

using System;
using System.IO;
using System.Linq;
using Starward.Linux.Storage;
using Xunit;
using Xunit.Abstractions;

namespace Starward.Tests.LinuxSmoke;

[Trait("Category", "LinuxSmoke")]
public class BlockDeviceSmokeTests
{
    private readonly ITestOutputHelper _output;

    public BlockDeviceSmokeTests(ITestOutputHelper output) => _output = output;


    [Fact]
    public void Every_mounted_block_device_is_identified()
    {
        LinuxBlockDevice.SysfsRootOverride = null;
        LinuxBlockDevice.MountsFileOverride = null;

        string[] blockDevices = File.ReadAllLines("/proc/self/mounts")
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(fields => fields.Length >= 3 && fields[0].StartsWith("/dev/", StringComparison.Ordinal))
            .Select(fields => fields[1])
            .Distinct()
            .ToArray();

        Assert.NotEmpty(blockDevices);

        foreach (string mountPoint in blockDevices)
        {
            string? disk = LinuxBlockDevice.TryGetDiskDirectory(mountPoint);
            _output.WriteLine($"{mountPoint,-24} disk={disk ?? "(unknown)"} rotational={Format(LinuxBlockDevice.IsRotational(mountPoint))} removable={Format(LinuxBlockDevice.IsRemovableOrOnUsb(mountPoint))}");
            Assert.NotNull(disk);
        }
    }


    [Fact]
    public void The_root_filesystem_answers_both_questions()
    {
        LinuxBlockDevice.SysfsRootOverride = null;
        LinuxBlockDevice.MountsFileOverride = null;

        _output.WriteLine($"/ rotational={Format(LinuxBlockDevice.IsRotational("/"))} removable={Format(LinuxBlockDevice.IsRemovableOrOnUsb("/"))}");

        Assert.NotNull(LinuxBlockDevice.IsRotational("/"));
        Assert.NotNull(LinuxBlockDevice.IsRemovableOrOnUsb("/"));
    }


    private static string Format(bool? value) => value is null ? "unknown" : value.Value ? "yes" : "no";
}
