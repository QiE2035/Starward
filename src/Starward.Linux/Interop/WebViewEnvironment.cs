using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Starward.Linux.Interop;

/// <summary>
/// Environment switches WebKitGTK reads while it initialises.
/// </summary>
/// <remarks>
/// On the NVIDIA proprietary driver the DMABUF renderer cannot allocate GBM buffers ("Failed to create
/// GBM buffer of size …"), so every WebView2 renders blank. The switch has to be in the process
/// environment before WebKit's GL setup runs, which is late in startup but still inside this process, so
/// it is written straight through libc rather than through <see cref="Environment"/>: the managed pair
/// keeps its own copy of the environment and WebKit only ever sees the C one.
/// </remarks>
public static class WebViewEnvironment
{
    /// <summary>Switches WebKitGTK to the shared-memory path instead of DMABUF.</summary>
    public const string DmaBufSwitch = "WEBKIT_DISABLE_DMABUF_RENDERER";

    /// <summary>
    /// Make sure this process runs with what WebKit needs. Call before the host builds the first WebView.
    /// </summary>
    public static void EnsureRenderer(
        Func<string, string?>? readVariable = null,
        Func<bool>? nvidiaDetected = null)
        => ApplyDefaults(nvidiaDetected, readVariable);

    /// <summary>
    /// Set <see cref="DmaBufSwitch"/> when the machine runs the NVIDIA proprietary driver and the user has
    /// not decided the value themselves. Returns true when the variable was written here.
    /// </summary>
    public static bool ApplyDefaults(
        Func<bool>? nvidiaDetected = null,
        Func<string, string?>? readVariable = null,
        Action<string, string?>? writeVariable = null)
    {
        readVariable ??= Environment.GetEnvironmentVariable;
        writeVariable ??= NativeWriter;

        if (readVariable(DmaBufSwitch) is not null)
        {
            return false;
        }

        if (!(nvidiaDetected ?? (() => NvidiaDriverDetected()))())
        {
            return false;
        }

        writeVariable(DmaBufSwitch, "1");
        return true;
    }

    /// <summary>
    /// Writes through <c>setenv</c> so the value is visible to libraries loaded later. The managed
    /// <see cref="Environment.SetEnvironmentVariable(string,string?)"/> only updates the runtime's copy,
    /// which is why an in-process switch set that way was measured to have no effect on WebKit (F26).
    /// </summary>
    internal static void NativeWriter(string name, string? value)
    {
        if (setenv(name, value ?? string.Empty, 1) != 0)
        {
            Environment.SetEnvironmentVariable(name, value);
        }
    }

    /// <summary>Reads a variable from the C environment, i.e. what WebKit itself will see.</summary>
    internal static string? NativeReader(string name)
    {
        var pointer = getenv(name);
        return pointer == IntPtr.Zero ? null : Marshal.PtrToStringAnsi(pointer);
    }

    /// <summary>
    /// Reads the proprietary driver node instead of spawning <c>nvidia-smi</c>: <c>/proc</c> is the
    /// contract here, and the file only exists when the kernel module is loaded.
    /// </summary>
    public static bool NvidiaDriverDetected(string procDriver = "/proc/driver/nvidia")
    {
        try
        {
            return File.Exists(Path.Combine(procDriver, "version"));
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    [DllImport("libc", EntryPoint = "setenv", CharSet = CharSet.Ansi)]
    private static extern int setenv(string name, string value, int overwrite);

    [DllImport("libc", EntryPoint = "getenv", CharSet = CharSet.Ansi)]
    private static extern IntPtr getenv(string name);
}
