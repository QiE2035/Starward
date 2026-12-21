using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Starward.Features.Database;
using Starward.Features.GamepadControl;
using Starward.Features.Passport;
using Starward.Features.UrlProtocol;
using Starward.Features.ViewHost;
using Starward.Features.Widget;
using Starward.Linux.Interop;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Timers;
using Vanara.PInvoke;
using Windows.ApplicationModel.Activation;


namespace Starward;

public partial class App : Application
{

    private readonly DispatcherQueue _uiDispatcherQueue;

    private readonly Timer _gcTimer = new(TimeSpan.FromSeconds(60));

    public static new App Current => (App)Application.Current;


    public App()
    {
        this.InitializeComponent();
        RequestedTheme = ApplicationTheme.Dark;
        _uiDispatcherQueue = DispatcherQueue.GetForCurrentThread();
        UnhandledException += App_UnhandledException;
        _gcTimer.Elapsed += (_, _) => GC.Collect();
        _gcTimer.Start();
    }


    private void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        string logFile = AppConfig.LogFile;
        if (string.IsNullOrWhiteSpace(logFile))
        {
            string logFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Starward", "log");
            Directory.CreateDirectory(logFolder);
            logFile = Path.Combine(logFolder, $"Starward_{DateTime.Now:yyMMdd}.log");
        }
        var sb = new StringBuilder();
        sb.AppendLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] App Crash:");
        sb.AppendLine(e.Exception.ToString());
        if (e.Exception.Data.Count > 0)
        {
            foreach (DictionaryEntry item in e.Exception.Data)
            {
                sb.AppendLine($"{item.Key}: {item.Value}");
            }
        }
        using var fs = File.Open(logFile, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        using var sw = new StreamWriter(fs);
        sw.Write(sb);
    }


    protected override async void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs _)
    {
        if (AppConfig.IsWidgetProviderProcess)
        {
            DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
            if (!WidgetComServer.Start())
            {
                Environment.Exit(1);
            }
            return;
        }

        string[] args = Environment.GetCommandLineArgs().Skip(1).ToArray();
        string? startupUrl = UrlSchemeArguments.TryGetUrl(Environment.CommandLine, out string parsedUrl) ? parsedUrl : null;


        if (AppConfig.UserDataFolder is null)
        {
            if (await new WelcomeWindow().WaitAsync())
            {
                AppConfig.LoadConfiguration();
            }
            else
            {
                Environment.Exit(0);
            }
        }

        instance = AppInstance.FindOrRegisterForKey("Starward.Main");
        if (!instance.IsCurrent)
        {
            await instance.RedirectActivationToAsync(instance.GetActivatedEventArgs());
            Environment.Exit(0);
        }
        instance = AppInstance.GetCurrent();
        instance.Activated += AppInstance_Activated;

        if (Environment.GetCommandLineArgs().Contains("--hide"))
        {
            // Upstream opens only the tray here. The Linux tray is the StatusNotifierItem item itself, so there is
            // no window to create: EnsureSystemTray puts the item on the bus and the first activation builds the
            // main window.
            EnsureSystemTray();
        }
        else
        {
            m_MainWindow = new MainWindow();
            m_MainWindow.Activate();
        }

        if (startupUrl is not null)
        {
            _uiDispatcherQueue.TryEnqueue(() => HandleProtocolUrl(startupUrl));
        }
    }




    private AppInstance instance;

    private MainWindow m_MainWindow;

    /// <summary>
    /// True while <see cref="Exit"/> runs, so the main window's Closing handler lets the close through instead of
    /// hiding the window.
    /// </summary>
    public bool IsExiting => m_IsExiting;

    private bool m_IsExiting;

    /// <summary>The tray item started by <see cref="EnsureSystemTray"/>; null until the first call.</summary>
    private Task<Starward.Linux.Tray.TrayService?>? m_SystemTrayTask;

    private Starward.Linux.Tray.TrayService? m_TrayService;



    public void EnsureMainWindow()
    {
        m_MainWindow ??= new MainWindow();
        m_MainWindow.Activate();
        m_MainWindow.Show();
    }


    /// <summary>
    /// Puts the tray item on the session bus. Idempotent: every caller shares the first attempt.
    /// </summary>
    /// <remarks>
    /// Upstream creates <see cref="SystemTrayWindow"/> here — a borderless Win32 popup that owns an
    /// <c>H.NotifyIcon</c> icon and draws the menu as two buttons. Linux has neither half: <c>Shell_NotifyIcon</c>
    /// has no counterpart and the popup positions itself through <c>User32.CalculatePopupWindowPosition</c> /
    /// <c>MoveWindow</c>, so that window is not constructed at all. The same two rows go out over
    /// StatusNotifierItem + <c>com.canonical.dbusmenu</c> instead (<c>Starward.Linux/Tray</c>): the labels and the
    /// order are the ones <c>SystemTrayWindow.xaml</c> binds, and each row runs the same method its upstream
    /// command calls (<c>ShowMainWindowCommand</c> → <see cref="EnsureMainWindow"/>, <c>ExitCommand</c> →
    /// <see cref="Exit"/>). Upstream's left-click command (also <c>ShowMainWindowCommand</c>) is the SNI item's
    /// <c>Activate</c>.
    /// </remarks>
    public void EnsureSystemTray()
    {
        m_SystemTrayTask ??= StartSystemTrayAsync();
    }


    private async Task<Starward.Linux.Tray.TrayService?> StartSystemTrayAsync()
    {
        try
        {
            IReadOnlyList<Starward.Linux.Tray.MenuItem> menu =
                Starward.Linux.Tray.SystemTrayMenu.Build(Lang.MainPage_Launcer, Lang.Common_Exit);
            Starward.Linux.Tray.TrayService tray = await Starward
                .Linux.Tray.TrayService
                .StartAsync(Starward.Linux.Tray.TrayItemInfo.Default, menu)
                .ConfigureAwait(false);

            // Both callbacks arrive on the D-Bus reader thread; the window and the exit path are UI-object work.
            tray.Activated += (_, _) => _uiDispatcherQueue.TryEnqueue(EnsureMainWindow);
            tray.MenuActionInvoked += (_, action) => _uiDispatcherQueue.TryEnqueue(() =>
            {
                if (!Starward.Linux.Tray.SystemTrayMenu.Invoke(action, EnsureMainWindow, () => Exit()))
                {
                    Console.Error.WriteLine($"[starward] tray: unknown menu action '{action}'");
                }
            });

            m_TrayService = tray;
            // stderr on purpose: the Serilog file sink of the upstream logger writes nothing on this build (F52).
            Console.Error.WriteLine($"[starward] tray registered={tray.IsRegistered} name={tray.ServiceName} menu={menu.Count} rows");
            return tray;
        }
        catch (Exception ex)
        {
            // No session bus (a bare TTY, a container without one) is an environment fact, not a crash.
            Console.Error.WriteLine($"[starward] tray unavailable: {ex}");
            return null;
        }
    }



    private void AppInstance_Activated(object? sender, AppActivationArguments e)
    {
        try
        {
            _uiDispatcherQueue.TryEnqueue(EnsureMainWindow);
            string? url = null;
            if (e.Data is ILaunchActivatedEventArgs { Arguments: string arguments }
                && UrlSchemeArguments.TryGetUrl(arguments, out string parsedUrl))
            {
                url = parsedUrl;
            }
            else if (e.Data is ProtocolActivatedEventArgs { Uri: Uri uri })
            {
                url = uri.AbsoluteUri;
            }
            if (url is not null)
            {
                _uiDispatcherQueue.TryEnqueue(() => HandleProtocolUrl(url));
            }
        }
        catch (Exception ex)
        {
            Starward.Linux.Logger.Error(ex, "App activation");
        }
    }


    private void HandleProtocolUrl(string url)
    {
        if (url.StartsWith("starward-hyp-login://", StringComparison.OrdinalIgnoreCase))
        {
            Starward.Linux.Logger.Info("Handling starward-hyp-login URL");
            WeakReferenceMessenger.Default.Send(new HypThirdPartyLoginMessage(url));
        }
        else if (url.StartsWith("starward://", StringComparison.OrdinalIgnoreCase))
        {
            Starward.Linux.Logger.Info("Handling starward URL");
            _ = UrlProtocolService.HandleUrlProtocolAsync(url);
        }
    }



    public static AppInstance? FindInstanceForKey(string key)
    {
        foreach (var item in AppInstance.GetInstances())
        {
            if (item.Key == key)
            {
                return item;
            }
        }
        return null;
    }



    public async void Exit(bool quickExit = false)
    {
        // The main window's Closing handler turns a close into a hide when the close option says so. This close is
        // the exit itself, so it has to go through: closing the last window is what ends an Uno X11 session
        // (DispatcherShutdownMode.OnLastWindowClose) — Application.Exit() alone does not terminate the process here.
        m_IsExiting = true;
        m_MainWindow?.Close();
        // Unregisters the StatusNotifierItem object and closes the bus connection, so the panel drops the icon
        // instead of leaving a dead entry behind until the connection times out.
        if (m_TrayService is { } tray)
        {
            m_TrayService = null;
            _ = tray.DisposeAsync();
        }
        GamepadController.RestoreGamepadGuideButtonForGameBar();
        if (!quickExit)
        {
            try
            {
                var timer = new Timer(30_000);
                timer.Elapsed += (_, _) => Environment.Exit(0);
                timer.Start();
                AppInstance.GetCurrent().UnregisterKey();
                DatabaseService.AutoBackupToAppDataLocal();
            }
            catch { }
        }
        Application.Current.Exit();
    }



}
