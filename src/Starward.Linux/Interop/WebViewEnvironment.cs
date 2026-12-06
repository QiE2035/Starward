namespace Starward.Linux.Interop;

/// <summary>
/// Environment switches WebKitGTK needs before it initialises, plus the restart that makes them
/// effective.
/// </summary>
/// <remarks>
/// On NVIDIA the DMABUF renderer cannot allocate GBM buffers ("Failed to create GBM buffer of
/// size …"), so every WebView2 renders blank. The switch is read before managed code gets a say —
/// setting it from inside the running process was measured to have no effect (F26) — so the
/// process restarts itself once with the switch already in its environment.
/// </remarks>
public static class WebViewEnvironment
{
    /// <summary>Switches WebKitGTK to the shared-memory path instead of DMABUF.</summary>
    public const string DmaBufSwitch = "WEBKIT_DISABLE_DMABUF_RENDERER";

    /// <summary>Marks the restarted process so the restart cannot loop.</summary>
    public const string ReexecMarker = "STARWARD_REEXEC";

    /// <summary>
    /// Make sure this process runs with what WebKit needs, restarting it once when the machine
    /// needs the switch and the environment does not carry it yet.
    /// </summary>
    public static void EnsureRenderer(
        Func<string, string?>? readVariable = null,
        Func<bool>? nvidiaDetected = null)
    {
        readVariable ??= Environment.GetEnvironmentVariable;
        nvidiaDetected ??= () => NvidiaDriverDetected();

        if (!ShouldReexec(readVariable, nvidiaDetected()))
        {
            return;
        }

        if (!TryRestart(readVariable, nvidiaDetected))
        {
            // Restarting was not possible: set it here so at least children inherit it.
            ApplyDefaults(nvidiaDetected, readVariable);
        }
    }

    /// <summary>Decide whether this process should restart itself to pick up the switch.</summary>
    public static bool ShouldReexec(Func<string, string?> readVariable, bool nvidiaDetected)
        => nvidiaDetected
           && readVariable(DmaBufSwitch) is null
           && readVariable(ReexecMarker) is null;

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

        if (!(nvidiaDetected ?? (() => NvidiaDriverDetected()))())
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

    private static bool TryRestart(Func<string, string?> readVariable, Func<bool> nvidiaDetected)
    {
        if (!ShouldReexec(readVariable, nvidiaDetected()))
        {
            return false;
        }

        var executable = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executable))
        {
            return false;
        }

        try
        {
            var startInfo = new System.Diagnostics.ProcessStartInfo(executable)
            {
                UseShellExecute = false,
                WorkingDirectory = Environment.CurrentDirectory,
            };
            startInfo.Environment[DmaBufSwitch] = "1";
            startInfo.Environment[ReexecMarker] = "1";

            // `dotnet Starward.LinuxApp.dll` has to be restarted the same way. There the process path is
            // the muxer and the assembly path is the first command line argument, so passing only the
            // arguments after it restarts dotnet with no application at all.
            bool hosted = Path.GetFileNameWithoutExtension(executable) is "dotnet";
            var commandLine = Environment.GetCommandLineArgs();
            if (hosted)
            {
                startInfo.ArgumentList.Add(commandLine[0]);
                foreach (var argument in commandLine.Skip(1))
                {
                    startInfo.ArgumentList.Add(argument);
                }
            }
            else
            {
                foreach (var argument in commandLine.Skip(1))
                {
                    startInfo.ArgumentList.Add(argument);
                }
            }

            System.Diagnostics.Process.Start(startInfo);
            Console.Error.WriteLine($"[starward] restarted with {DmaBufSwitch}=1");
            Environment.Exit(0);
            return true;
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Console.Error.WriteLine($"[starward] could not restart with {DmaBufSwitch}: {exception.Message}");
            return false;
        }
    }
}
