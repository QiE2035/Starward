namespace Starward.Linux.Interop;

/// <summary>
/// Environment switches WebKitGTK needs before it initialises.
/// </summary>
/// <remarks>
/// On NVIDIA the DMABUF renderer cannot allocate GBM buffers ("Failed to create GBM buffer of
/// size …"), so every WebView2 renders blank. Disabling the renderer is the working combination,
/// and the variable has to be set <em>before</em> WebKit starts — it runs in-process, so this has
/// to happen at startup, not when a page opens.
/// </remarks>
public static class WebViewEnvironment
{
    /// <summary>Switches WebKitGTK to the shared-memory path instead of DMABUF.</summary>
    public const string DmaBufSwitch = "WEBKIT_DISABLE_DMABUF_RENDERER";

    /// <summary>
    /// Set <see cref="DmaBufSwitch"/> when the machine runs the NVIDIA proprietary driver and the
    /// user has not decided the value themselves. Returns true when the variable was set here.
    /// </summary>
    public static bool ApplyDefaults(
        Func<bool>? nvidiaDetected = null,
        Func<string, string?>? readVariable = null,
        Action<string, string?>? writeVariable = null)
    {
        readVariable ??= Environment.GetEnvironmentVariable;
        writeVariable ??= (name, value) => Environment.SetEnvironmentVariable(name, value);

        if (readVariable(DmaBufSwitch) is not null)
        {
            return false;
        }

        var nvidia = nvidiaDetected ?? (() => NvidiaDriverDetected());
        if (!nvidia())
        {
            return false;
        }

        writeVariable(DmaBufSwitch, "1");
        return true;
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
}
