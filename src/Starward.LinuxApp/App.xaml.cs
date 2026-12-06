using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Starward.Linux;
using Starward.Linux.Data;
using Starward.Linux.Tray;

namespace Starward.LinuxApp;

public partial class App : Application
{
    public static App? Current { get; private set; }

    public Window? MainWindow { get; private set; }

    /// <summary>True when a tray item actually reached the shell's watcher.</summary>
    public static bool TrayRegistered => Current?._tray?.IsRegistered == true;

    /// <summary>
    /// Raised once the tray registration has finished (successful or not). Pages built before that
    /// point would otherwise render the tray-dependent option as unavailable and never revisit it.
    /// </summary>
    public static event EventHandler? TrayAvailabilityChanged;

    private TrayService? _tray;

    /// <summary>XDG paths resolved once; every page shares this instance.</summary>
    public static LinuxPathService Paths { get; } = new();

    public App()
    {
        Current = this;
        InitializeComponent();
        InitializeStorage();
    }

    /// <summary>
    /// Create the data directories, start file logging and open the database.
    /// </summary>
    /// <remarks>
    /// Failing here must not stop the window from opening: a read-only or full disk still lets the
    /// user see what went wrong, and the pages that need the database degrade to empty state.
    /// </remarks>
    private static void InitializeStorage()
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
        Logger.Info($"starward starting, version={typeof(App).Assembly.GetName().Version}, data={Paths.DataDirectory}");

        try
        {
            StarwardDatabase.SetDatabase(Paths.DataDirectory);
            Logger.Info($"database ready: {StarwardDatabase.DatabasePath} (schema v{StarwardDatabase.SchemaVersion})");
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "database unavailable");
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow = new MainWindow();
        MainWindow.Activate();
        _ = StartTrayAsync();
    }

    private async Task StartTrayAsync()
    {
        try
        {
            _tray = await TrayService.StartAsync(TrayItemInfo.Default);
            _tray.Activated += (_, _) =>
            {
                MainWindow?.DispatcherQueue.TryEnqueue(() => MainWindow.Activate());
            };
            Console.Error.WriteLine($"[starward] tray registered={_tray.IsRegistered} name={_tray.ServiceName}");
            TrayAvailabilityChanged?.Invoke(null, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[starward] tray unavailable: {ex.Message}");
        }
        finally
        {
            TrayAvailabilityChanged?.Invoke(null, EventArgs.Empty);
        }
    }
}
