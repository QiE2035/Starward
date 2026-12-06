using System;
using System.IO;
using System.Text;

namespace Starward.Linux.Interop;

/// <summary>
/// Puts Starward in the session's autostart list, the way the Windows build writes a Run key.
/// </summary>
/// <remarks>
/// The freedesktop contract is a <c>.desktop</c> file in <c>$XDG_CONFIG_HOME/autostart</c>; the session
/// manager reads it and launches the app at login. No process is spawned to register or remove it — the
/// file is the whole contract — and the entry reuses the same body as the URL handler so the two cannot
/// drift apart.
/// </remarks>
public sealed class AutostartRegistration
{
    public const string FileName = "com.starward.linux.desktop";

    private readonly string _autostartDirectory;

    public AutostartRegistration(string configHome)
    {
        ArgumentException.ThrowIfNullOrEmpty(configHome);
        _autostartDirectory = Path.Combine(configHome, "autostart");
    }

    public string FilePath => Path.Combine(_autostartDirectory, FileName);

    public bool IsEnabled => File.Exists(FilePath);


    /// <summary>Whether the executable would be started as expected, i.e. the file exists and points at it.</summary>
    public bool PointsAt(string executablePath)
    {
        if (!File.Exists(FilePath))
        {
            return false;
        }
        string body = File.ReadAllText(FilePath);
        return body.Contains($"Exec={Quote(executablePath)}", StringComparison.Ordinal);
    }


    /// <summary>
    /// Enable autostart. <paramref name="minimized"/> passes <c>--minimized</c> so the session login does not
    /// pop the window in the user's face; the app is expected to start in the tray in that case.
    /// </summary>
    public void Enable(string executablePath, bool minimized = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(executablePath);
        Directory.CreateDirectory(_autostartDirectory);
        File.WriteAllText(FilePath, BuildEntry(executablePath, minimized));
        File.SetUnixFileMode(FilePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }


    /// <summary>Disable autostart; a missing file is already the disabled state.</summary>
    public void Disable()
    {
        if (File.Exists(FilePath))
        {
            File.Delete(FilePath);
        }
    }


    /// <summary>The <c>.desktop</c> body for an autostart entry.</summary>
    public static string BuildEntry(string executablePath, bool minimized = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(executablePath);
        var builder = new StringBuilder();
        builder.AppendLine("[Desktop Entry]");
        builder.AppendLine("Type=Application");
        builder.AppendLine("Name=Starward");
        builder.AppendLine("Comment=Game launcher for miHoYo games");
        builder.AppendLine($"Exec={Quote(executablePath)}{(minimized ? " --minimized" : "")}");
        builder.AppendLine("Terminal=false");
        builder.AppendLine("X-GNOME-Autostart-enabled=true");
        builder.AppendLine("StartupWMClass=Starward");
        return builder.ToString();
    }


    private static string Quote(string path) => path.Contains(' ') ? $"\"{path}\"" : path;
}
