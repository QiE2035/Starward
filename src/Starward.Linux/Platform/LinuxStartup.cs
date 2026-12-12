// Process-wide start-up for the Linux build.
//
// Responsible for: creating the XDG directories, opening the file log and pointing the database helper at
//                  the seeded user folder — everything that must be ready before the first window exists.
// Not responsible for: window creation, tray registration or any UI; upstream App.OnLaunched decides those.
// Update when: a new process-wide resource must exist before the host starts.

using System;
using System.IO;
using Starward.Linux;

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
}
