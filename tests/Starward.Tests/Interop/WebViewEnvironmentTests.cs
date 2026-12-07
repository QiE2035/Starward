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

    [Theory]
    [InlineData(null, true, true)]
    [InlineData("1", true, false)]
    [InlineData("0", true, false)]
    [InlineData(null, false, false)]
    public void Writes_only_when_the_user_left_it_unset_on_nvidia(string? switchValue, bool nvidia, bool expected)
    {
        var written = new Dictionary<string, string?>();

        var applied = WebViewEnvironment.ApplyDefaults(
            nvidiaDetected: () => nvidia,
            readVariable: _ => switchValue,
            writeVariable: (name, value) => written[name] = value);

        Assert.Equal(expected, applied);
        Assert.Equal(expected ? 1 : 0, written.Count);
    }

    [Fact]
    public void The_default_writer_reaches_the_c_environment_that_webkit_reads()
    {
        var name = "STARWARD_ENV_PROBE_" + Guid.NewGuid().ToString("N");

        WebViewEnvironment.NativeWriter(name, "1");

        Assert.Equal("1", WebViewEnvironment.NativeReader(name));
        Assert.Null(WebViewEnvironment.NativeReader(name + "_absent"));
    }
}
