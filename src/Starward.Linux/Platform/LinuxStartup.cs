// Process-wide start-up for the Linux build.
//
// Responsible for: creating the XDG directories, opening the file log, pointing the database helper at
//                  the seeded user folder and registering the URI schemes — everything that must be ready
//                  before the first window exists.
// Not responsible for: window creation, tray registration or any UI; upstream App.OnLaunched decides those.
// Update when: a new process-wide resource must exist before the host starts.

using System;
using System.IO;
using Starward.Linux;
using Starward.Linux.Interop;

namespace Starward.Linux.Platform;

public static class LinuxStartup
{
    /// <summary>XDG paths resolved once for the whole process.</summary>
    public static LinuxPathService Paths { get; } = new();


    /// <summary>
    /// Prepares the data directories, the log file and the database. Never throws: a read-only or full disk
    /// still has to let the window open, so pages that need the database degrade to their empty state.
    /// </summary>
    public static void Initialize()
    {
        try
        {
            Directory.CreateDirectory(Paths.DataDirectory);
            Directory.CreateDirectory(Paths.CacheDirectory);
            Directory.CreateDirectory(Paths.ConfigDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"[starward] cannot create data directories: {ex.Message}");
        }

        Logger.Initialize(Paths.LogDirectory);
        Logger.Info($"starward starting, data={Paths.DataDirectory}");

        try
        {
            // One database for the whole application: the folder upstream's DatabaseService reads back from
            // config.ini, so the two never diverge.
            AppDataLayout.EnsureSeeded();
            Data.StarwardDatabase.SetDatabase(AppDataLayout.UserDataFolder);
            Logger.Info($"database ready: {Data.StarwardDatabase.DatabasePath} (schema v{Data.StarwardDatabase.SchemaVersion})");
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "database unavailable");
        }
    }


    /// <summary>
    /// Makes Starward the freedesktop handler for <c>starward://</c> and <c>starward-hyp-login://</c>.
    /// Never throws: a read-only home directory must not prevent the window from opening.
    /// </summary>
    public static void RegisterUrlSchemes()
    {
        if (Paths.PortableRoot is not null)
        {
            // A portable installation does not own the user's application/*.desktop entries.
            return;
        }

        try
        {
            string executablePath = ResolveUrlSchemeExecutable();
            var registration = new UrlSchemeRegistration(Paths.DataHome, Paths.ConfigHome);
            registration.Install(executablePath);
            UpdateDesktopDatabase(Path.GetDirectoryName(registration.DesktopFilePath)!);
            Logger.Info($"URL schemes registered for {executablePath}: {string.Join(", ", UrlSchemeRegistration.Schemes)}");
        }
        catch (Exception ex)
        {
            Logger.Warn($"URL scheme registration failed: {ex.Message}");
        }
    }


    /// <summary>
    /// In an installed package the executable is started through <c>/usr/bin/starward</c>, which prepares the
    /// codec shim directory before exec'ing <c>/usr/lib/starward/Starward</c>; the desktop entry must keep
    /// pointing at that launcher instead of the inner binary.
    /// </summary>
    private static string ResolveUrlSchemeExecutable()
    {
        string? processPath = Environment.ProcessPath;
        if (processPath is not null
            && processPath.StartsWith("/usr/lib/starward/", StringComparison.Ordinal)
            && File.Exists("/usr/bin/starward"))
        {
            return "/usr/bin/starward";
        }
        return processPath ?? "starward";
    }


    /// <summary>
    /// Refreshes <c>mimeinfo.cache</c> so GIO-based launchers see the entry we just wrote. Optional:
    /// systems without <c>update-desktop-database</c> still have the desktop entry and <c>mimeapps.list</c>.
    /// </summary>
    private static void UpdateDesktopDatabase(string applicationsDirectory)
    {
        try
        {
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("update-desktop-database")
            {
                ArgumentList = { applicationsDirectory },
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            });
            process?.WaitForExit(1500);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Logger.Debug($"update-desktop-database unavailable: {ex.Message}");
        }
    }
}
