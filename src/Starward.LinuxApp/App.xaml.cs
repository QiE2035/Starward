using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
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

    /// <summary>The key the running instance owns; a second launch hands its activation over and exits.</summary>
    private const string InstanceKey = "Starward.Linux";

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var instance = AppInstance.FindOrRegisterForKey(InstanceKey);
        if (!instance.IsCurrent)
        {
            // Upstream Starward does the same thing on Windows: the second process forwards what it
            // was activated with and leaves. Redirection rides a Unix socket inside Uno.
            instance.RedirectActivationToAsync(instance.GetActivatedEventArgs()).AsTask().GetAwaiter().GetResult();
            Logger.Info("forwarded the activation to the running instance and exited");
            Environment.Exit(0);
            return;
        }

        var queue = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        instance.Activated += (_, e) => queue?.TryEnqueue(() =>
        {
            Logger.Info($"activation received: {e.Kind}");
            ShowMainWindow();
        });

        MainWindow = new MainWindow();
        MainWindow.Activate();
        _ = StartTrayAsync();

#if UPSTREAM_SPIKE
        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "upstream-page")
        {
            _ = ShowUpstreamProbePageAsync();
        }
#endif
    }

    /// <summary>The rows the panel shows on right-click; ids follow the DBusMenu contract (1-based, 0 is the root).</summary>
    private static MenuItem[] BuildTrayMenu() =>
    [
        new MenuItem(1, "打开 Starward", "show"),
        MenuItem.Separator(2),
        new MenuItem(3, "抽卡记录", "gacha"),
        new MenuItem(4, "战绩", "record"),
        new MenuItem(5, "运行环境", "environment"),
        new MenuItem(6, "设置", "settings"),
        MenuItem.Separator(7),
        new MenuItem(8, "退出", "quit"),
    ];


    private void ShowMainWindow()
    {
        if (MainWindow is null)
        {
            return;
        }
        MainWindow.AppWindow.Show();
        MainWindow.Activate();
    }


    private void HandleTrayAction(string action)
    {
        switch (action)
        {
            case "show":
                ShowMainWindow();
                break;
            case "quit":
                Exit();
                break;
            default:
                if (MainWindow is MainWindow window)
                {
                    window.NavigateTo(action);
                }
                break;
        }
    }


    private async Task StartTrayAsync()
    {
        try
        {
            _tray = await TrayService.StartAsync(TrayItemInfo.Default, BuildTrayMenu());
            // The menu lives on a DBus thread; hop to the UI thread before touching windows.
            _tray.Activated += (_, _) => MainWindow?.DispatcherQueue.TryEnqueue(ShowMainWindow);
            _tray.MenuActionInvoked += (_, action) => MainWindow?.DispatcherQueue.TryEnqueue(() => HandleTrayAction(action));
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

#if UPSTREAM_SPIKE
    /// <summary>
    /// Spike only: host one upstream page in a bare window so its constructor, XAML and service
    /// dependencies are exercised without the port's own shell in the way.
    /// </summary>
    private async Task ShowUpstreamProbePageAsync()
    {
        try
        {
            Starward.Linux.Platform.AppDataLayout.EnsureSeeded();
            Starward.AppConfig.CheckEnviroment();
            Logger.Info($"upstream probe: cache={Starward.AppConfig.CacheFolder} data={Starward.AppConfig.UserDataFolder}");

            var frame = new Microsoft.UI.Xaml.Controls.Frame();
            var window = new Window { Title = "Starward upstream probe", Content = frame };
            window.Activate();

            frame.Navigated += (_, e) =>
            {
                Logger.Info($"upstream probe: navigated to {e.Content?.GetType().Name}");
                if (e.Content is Microsoft.UI.Xaml.FrameworkElement loaded)
                {
                    loaded.Loaded += (_, _) => Logger.Info("upstream probe: Loaded event fired");
                }

                if (e.Content is System.ComponentModel.INotifyPropertyChanged notify)
                {
                    notify.PropertyChanged += (_, args) => Logger.Info($"upstream probe: PropertyChanged {args.PropertyName}");
                }
            };
            UnhandledException += (_, e) => Logger.Error(e.Exception, $"upstream probe: unhandled ({e.Message})");

            var gameId = Starward.Core.HoYoPlay.GameId.FromGameBiz(Starward.Core.GameBiz.hk4e_cn);
            SeedProbeGame(gameId);
            Logger.Info($"upstream probe: navigating to GameSettingPage with {gameId}");
            bool ok = frame.Navigate(typeof(Starward.Features.GameSetting.GameSettingPage), gameId);
            Logger.Info($"upstream probe: navigate returned {ok}, content={frame.Content?.GetType().FullName ?? "null"}");
            for (int i = 0; i < 6; i++)
            {
                await Task.Delay(2000);
                if (frame.Content is Starward.Features.GameSetting.GameSettingPage page)
                {
                    // OnLoaded runs as async void: if it throws before the flags are set, the page stays empty with no log.
                    string area = "n/a";
                    try
                    {
                        var windowId = page.XamlRoot.ContentIslandEnvironment.AppWindowId;
                        var display = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(windowId, Microsoft.UI.Windowing.DisplayAreaFallback.Nearest);
                        area = $"{display.OuterBounds.Width}x{display.OuterBounds.Height}@{display.OuterBounds.X},{display.OuterBounds.Y} primary={display.IsPrimary}";
                    }
                    catch (Exception ex)
                    {
                        area = $"{ex.GetType().Name}: {ex.Message}";
                    }

                    if (i == 1 && Environment.GetEnvironmentVariable("STARWARD_PROBE_APPLY") is "1")
                    {
                        // Drive the upstream save path: change the bound values, then run the page's own apply command.
                        page.ResolutionWidth = 1600;
                        page.ResolutionHeight = 900;
                        page.EnableFullScreen = false;
                        Logger.Info($"upstream probe: typing 1600x900 windowed, apply enabled={page.IsApplyButtonEnable}");
                        page.ApplySettingCommand.Execute(null);
                        var saved = Starward.Features.GameSetting.GameSettingService.GetGameResolutionSetting(page.CurrentGameBiz);
                        Logger.Info($"upstream probe: after apply -> {saved?.Width}x{saved?.Height} fullscreen={saved?.IsFullScreen}");
                    }
                    if (i == 2)
                    {
                        Logger.Info($"upstream probe: apply button enabled={page.IsApplyButtonEnable}, error={page.ErrorMessage}");
                    }


                    var live = Starward.Features.GameSetting.GameSettingService.GetGameResolutionSetting(page.CurrentGameBiz);
                    Logger.Info($"upstream probe: t={2 * (i + 1)}s biz={page.CurrentGameBiz} page full={page.EnableFullScreen} w={page.ResolutionWidth} h={page.ResolutionHeight} custom={page.EnableCustomResolution} live resolution={live?.Width}x{live?.Height} fullscreen={live?.IsFullScreen} area={area} flags base={page.IsBaseSettingEnable} graphics={page.IsGraphicsSettingEnable} language={page.IsLanguageSettingEnable}");
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "upstream probe page failed");
        }
        await Task.CompletedTask;
    }


    /// <summary>
    /// Spike only: prints the visual tree so a blank page can be told apart from a page whose content is
    /// collapsed, zero-sized or missing from the tree.
    /// </summary>
    private static void DumpVisualTree(Microsoft.UI.Xaml.DependencyObject node, int depth)
    {
        if (depth > 9)
        {
            return;
        }

        string description = node switch
        {
            Microsoft.UI.Xaml.FrameworkElement fe => $"{fe.GetType().Name} name={fe.Name} vis={fe.Visibility} size={fe.ActualWidth:F0}x{fe.ActualHeight:F0}",
            _ => node.GetType().Name,
        };
        Logger.Info($"upstream probe: {new string(' ', depth * 2)}{description}");

        int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node);
        for (int i = 0; i < count; i++)
        {
            DumpVisualTree(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i), depth + 1);
        }
    }

    /// <summary>
    /// Spike only: registers a fake install so the settings page takes the "installed" branch. The page asks
    /// <c>GameLauncherService.GetLocalGameVersionAsync</c>, which resolves the install path from the GameEntry table
    /// and reads <c>config.ini</c>; without a row it renders the empty state instead of the settings.
    /// </summary>
    private static void SeedProbeGame(Starward.Core.HoYoPlay.GameId gameId)
    {
        string installPath = Path.Combine(Starward.AppConfig.UserDataFolder!, "probe-game", "hk4e_cn");
        Directory.CreateDirectory(installPath);
        File.WriteAllText(Path.Combine(installPath, "config.ini"), """
            [General]
            channel=1
            sub_channel=0
            cps=mihoyo
            game_version=5.2.0
            """);
        Starward.Features.GameSelector.GameEntryService.SetInstallPath(gameId, "hyp_cn", installPath, false);
        // Write through the upstream service so the page's own read path is exercised end to end (registry seam included).
        Starward.Features.GameSetting.GameSettingService.SetGameResolutionSetting(gameId.GameBiz, new Starward.Features.GameSetting.GraphicsSettings_PCResolution_h431323223
        {
            Width = 1920,
            Height = 1080,
            IsFullScreen = true,
        });
        var roundTrip = Starward.Features.GameSetting.GameSettingService.GetGameResolutionSetting(gameId.GameBiz);
        Logger.Info($"upstream probe: resolution round trip {roundTrip?.Width}x{roundTrip?.Height} fullscreen={roundTrip?.IsFullScreen}");
        var entry = Starward.Features.GameSelector.GameEntryService.GetFromId(gameId);
        var ini = Starward.GameInstall.GameConfigService.GetGameConfigIniAsync(installPath).GetAwaiter().GetResult();
        Logger.Info($"upstream probe: seeded install {installPath} (entry={entry?.InstallPath ?? "null"}, version={ini?.GameVersion?.ToString() ?? "null"}, data={Starward.AppConfig.UserDataFolder})");
    }
#endif
}
