using Starward.Linux.Interop;
using Xunit;

namespace Starward.Tests.Interop;

public sealed class WebViewEnvironmentTests
{
    [Fact]
    public void Sets_the_switch_on_nvidia_when_the_user_left_it_unset()
    {
        var written = new Dictionary<string, string?>();

        var applied = WebViewEnvironment.ApplyDefaults(
            nvidiaDetected: () => true,
            readVariable: _ => null,
            writeVariable: (name, value) => written[name] = value);

        Assert.True(applied);
        Assert.Equal("1", written[WebViewEnvironment.DmaBufSwitch]);
    }

    [Fact]
    public void Never_overrides_a_value_the_user_chose()
    {
        var written = new Dictionary<string, string?>();

        var applied = WebViewEnvironment.ApplyDefaults(
            nvidiaDetected: () => true,
            readVariable: _ => "0",
            writeVariable: (name, value) => written[name] = value);

        Assert.False(applied);
        Assert.Empty(written);
    }

    [Fact]
    public void Leaves_other_gpus_alone()
    {
        var written = new Dictionary<string, string?>();

        var applied = WebViewEnvironment.ApplyDefaults(
            nvidiaDetected: () => false,
            readVariable: _ => null,
            writeVariable: (name, value) => written[name] = value);

        Assert.False(applied);
        Assert.Empty(written);
    }

    [Fact]
    public void Detects_the_proprietary_driver_through_proc()
    {
        var root = Path.Combine(Path.GetTempPath(), "sw-nvidia-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Assert.False(WebViewEnvironment.NvidiaDriverDetected(root));

            File.WriteAllText(Path.Combine(root, "version"), "NVRM version: NVIDIA UNIX x86_64 Kernel Module  580.95.05\n");
            Assert.True(WebViewEnvironment.NvidiaDriverDetected(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Missing_proc_driver_directory_is_not_an_error()
    {
        Assert.False(WebViewEnvironment.NvidiaDriverDetected("/proc/driver/definitely-not-nvidia"));
    }
}
