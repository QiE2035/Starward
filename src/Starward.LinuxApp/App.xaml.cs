using System;
using System.IO;
using System.Linq;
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
            // One database for both shells: the folder upstream's DatabaseService uses (it reads the
            // same path back from config.ini), so the port helper and upstream never diverge.
            Starward.Linux.Platform.AppDataLayout.EnsureSeeded();
            StarwardDatabase.SetDatabase(Starward.Linux.Platform.AppDataLayout.UserDataFolder);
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

        // Routing: the upstream shell is the destination; the port's own window stays as the fallback until the
        // upstream one covers every entry point. In a spike build the upstream shell is the default, and
        // STARWARD_SHELL=port keeps the transitional one around for A/B comparison.
        bool upstreamShell = false;
#if UPSTREAM_SPIKE
        upstreamShell = Environment.GetEnvironmentVariable("STARWARD_SHELL") != "port";
#endif
        if (!upstreamShell)
        {
            MainWindow = new MainWindow();
            MainWindow.Activate();
        }
        _ = StartTrayAsync();

#if UPSTREAM_SPIKE
        string? probe = Environment.GetEnvironmentVariable("STARWARD_PROBE");
        if (probe == "upstream-page")
        {
            _ = ShowUpstreamProbePageAsync();
        }
        else if (probe == "webview-retest")
        {
            _ = Probes.WebViewRetestProbe.RunAsync(
                Environment.GetEnvironmentVariable("STARWARD_PROBE_PAGE") ?? "cutscene");
        }
        else if (probe == "upstream-main" || upstreamShell)
        {
            _ = ShowUpstreamMainWindowAsync();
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
    /// Spike only: host the upstream <see cref="Starward.Features.ViewHost.MainWindow"/> (its XAML, MainView,
    /// navigation host and every service it pulls in) instead of the port's own shell.
    /// </summary>
    /// <remarks>This is the direction of travel: the shell should eventually <em>be</em> the upstream window.</remarks>
    private async Task ShowUpstreamMainWindowAsync()
    {
        try
        {
            Starward.Linux.Platform.AppDataLayout.EnsureSeeded();
            Starward.AppConfig.CheckEnviroment();
            Logger.Info($"upstream main: cache={Starward.AppConfig.CacheFolder} data={Starward.AppConfig.UserDataFolder}");

            Starward.Linux.Platform.AppLifecycle.ExitRequested += () =>
                Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() =>
                {
                    Logger.Info("upstream main: exit requested by upstream window");
                    Exit();
                });

            UnhandledException += (_, e) => Logger.Error(e.Exception, $"upstream main: unhandled ({e.Message})");

            // Seed one installed game so the shell's own selector/launcher path is exercised, not just its empty state.
            SeedProbeGame(Starward.Core.HoYoPlay.GameId.FromGameBiz(Starward.Core.GameBiz.hk4e_cn));

            Logger.Info("upstream main: constructing upstream MainWindow");
            var window = new Starward.Features.ViewHost.MainWindow();
            Logger.Info($"upstream main: constructed, windowId={window.AppWindow?.Id.Value}");
            window.Activate();
            Logger.Info($"upstream main: activated, content={window.Content?.GetType().FullName ?? "null"}");

            if (window.Content is Microsoft.UI.Xaml.UIElement probes)
            {
                probes.AddHandler(Microsoft.UI.Xaml.UIElement.PointerMovedEvent,
                    new Microsoft.UI.Xaml.Input.PointerEventHandler((s2, e) =>
                        Logger.Info($"upstream main: pointer moved {e.GetCurrentPoint(null).Position}")), true);
                probes.AddHandler(Microsoft.UI.Xaml.UIElement.PointerPressedEvent,
                    new Microsoft.UI.Xaml.Input.PointerEventHandler((s2, e) =>
                        Logger.Info($"upstream main: pointer pressed {e.GetCurrentPoint(null).Position}")), true);
                // 键盘探针：指针与键盘分属两条投递链，键盘能进来说明窗口拿到了焦点、只差指针命中测试。
                probes.AddHandler(Microsoft.UI.Xaml.UIElement.KeyDownEvent,
                    new Microsoft.UI.Xaml.Input.KeyEventHandler((s2, e) =>
                        Logger.Info($"upstream main: key down {e.Key}")), true);
            }

            for (int i = 0; i < 8; i++)
            {
                await Task.Delay(2000);
                if (window.Content is Microsoft.UI.Xaml.FrameworkElement root)
                {
                    var probeWindow = root.XamlRoot;
                    var size = window.AppWindow.Size;
                    Logger.Info($"upstream main: t={i} root={root.GetType().Name} actual={root.ActualWidth}x{root.ActualHeight} scale={probeWindow?.RasterizationScale} appWindow={size.Width}x{size.Height}");
                    if (i == 3) { DumpImages(root, "shell"); }
                }
                if (i == 1)
                {
                    try
                    {
                        var installed = Starward.Features.GameSelector.GameEntryService.GetInstalledEntries();
                        Logger.Info($"upstream main: installed entries={installed.Count} [{string.Join(", ", installed.Select(x => $"{x.GameId}/{x.LauncherId} -> {x.InstallPath}"))}]");
                        var path = Starward.Features.GameLauncher.GameLauncherService.GetGameInstallPath(Starward.Core.HoYoPlay.GameId.FromGameBiz(Starward.Core.GameBiz.hk4e_cn));
                        Logger.Info($"upstream main: hk4e_cn install path={path ?? "null"}");
                    }
                    catch (Exception entryEx)
                    {
                        Logger.Error(entryEx, "upstream main: entry probe failed");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "upstream main: failed");
            Console.Error.WriteLine(ex);
        }
    }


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
            // Upstream pages reach for AppBackground.Current (BackgroundSwitcher, page headers). In the real shell the
            // MainView XAML instantiates it; a bare probe window has to provide one or the first page throws.
            var host = new Microsoft.UI.Xaml.Controls.Grid();
            host.Children.Add(new Starward.Features.Background.AppBackground());
            host.Children.Add(frame);
            var window = new Window { Title = "Starward upstream probe", Content = host };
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
            MergeUpstreamResources();

            var gameId = Starward.Core.HoYoPlay.GameId.FromGameBiz(Starward.Core.GameBiz.hk4e_cn);
            SeedProbeGame(gameId);
            // STARWARD_PROBE_PAGE picks which upstream page the probe hosts; setting is the default because it
            // is the one that writes through to the prefix registry.
            // MainView feeds the background layer through an x:Bind on its own CurrentGameId; the probe hosts
            // AppBackground bare, so the same assignment has to happen here or the page sits on a black canvas.
            Starward.Features.Background.AppBackground.Current.CurrentGameId = gameId;
            if (Environment.GetEnvironmentVariable("STARWARD_PROBE_PAGE") == "setting-pages")
            {
                // 数据面取证：设置页的九个子页各自读真实值（路径、版本、磁盘、语言、热键），
                // 逐页挂上去后把可见文本收成一行，用来判断「渲染出来了但值是空的」这类问题。
                host.Loaded += async (_, _) =>
                {
                    foreach (var settingPage in Starward.LinuxApp.Probes.PageSweep.SettingPages)
                    {
                        try
                        {
                            bool navigated = frame.Navigate(settingPage);
                            await Task.Delay(2500);
                            if (frame.Content is Microsoft.UI.Xaml.FrameworkElement hosted)
                            {
                                Logger.Info($"setting {settingPage.Name}: navigate={navigated} size={(int)hosted.ActualWidth}x{(int)hosted.ActualHeight} texts={SummarizeTexts(hosted)}");
                            }
                            else
                            {
                                Logger.Info($"setting {settingPage.Name}: navigate={navigated} content=null");
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.Error(ex, $"setting {settingPage.Name}: failed ({ex.Message})");
                        }
                    }
                    Logger.Info("setting pages done");
                };
                Logger.Info($"upstream probe: setting pages armed with {Starward.LinuxApp.Probes.PageSweep.SettingPages.Count} pages");
                return;
            }
            if (Environment.GetEnvironmentVariable("STARWARD_PROBE_PAGE") == "sweep")
            {
                // 逐目录取证：把 PageSweep.Targets 里的上游页面依次挂进同一个 Frame，
                // 每页记「navigate 是否成功 / 内容类型 / 实际尺寸」，异常逐页捕获，一页炸不带走整轮。
                host.Loaded += async (_, _) =>
                {
                    foreach (var target in Starward.LinuxApp.Probes.PageSweep.Targets)
                    {
                        var sweepGameId = Starward.Core.HoYoPlay.GameId.FromGameBiz(target.Biz);
                        try
                        {
                            bool navigated = frame.Navigate(target.PageType, sweepGameId);
                            await Task.Delay(3000);
                            if (frame.Content is Microsoft.UI.Xaml.FrameworkElement swept)
                            {
                                // 文本摘要同时给出数据面：渲染成功但值全空，是两类不同的问题。
                                Logger.Info($"sweep {target.Name}: navigate={navigated} content={swept.GetType().Name} size={(int)swept.ActualWidth}x{(int)swept.ActualHeight} texts={SummarizeTexts(swept)}");
                            }
                            else
                            {
                                Logger.Info($"sweep {target.Name}: navigate={navigated} content=null");
                            }
                        }
                        catch (Exception ex)
                        {
                            Logger.Error(ex, $"sweep {target.Name}: failed ({ex.Message})");
                        }
                    }
                    Logger.Info("sweep done");
                };
                Logger.Info($"upstream probe: sweep armed with {Starward.LinuxApp.Probes.PageSweep.Targets.Count} pages");
                return;
            }
            if (Environment.GetEnvironmentVariable("STARWARD_PROBE_PAGE") == "install-dialog")
            {
                // GameInstall 验收：上游 InstallGameDialog 是 ContentDialog，靠 XamlRoot 弹出；
                // 这里只验证「能构造 + 能弹 + 能取到上游控件」，不触发真实下载。
                Starward.Features.Background.AppBackground.Current.CurrentGameId = gameId;
                host.Loaded += async (_, _) =>
                {
                    try
                    {
                        // 先把对话框依赖的三段资源单独打出来：缺哪一段就在哪一段，不用靠截图猜分支。
                        var hoyo = Starward.AppConfig.GetService<Starward.GameInstall.HoYoPlayService>();
                        // 外壳里是 GameSwitcher 在切启动器时建 LauncherConfig→GameId 的映射；探针不起 MainView，
                        // 就得自己走同一句，否则 GetLauncherConfig 恒 null、对话框只会显示「游戏资源不存在」。
                        var launchers = Starward.Features.GameSelector.LauncherConfigModel.GetEnabled();
                        await hoyo.UpdateLauncherClientMapAsync(launchers.Select(x => x.ToLauncherConfig()));
                        Logger.Info($"install probe: launcherConfig={hoyo.GetLauncherConfig(gameId)?.Id ?? "null"}");
                        var gameConfig = await hoyo.GetGameConfigAsync(gameId);
                        Logger.Info($"install probe: gameConfig={(gameConfig is null ? "null" : $"{gameConfig.DefaultDownloadMode}")}");
                        var package = await hoyo.GetGamePackageAsync(gameId);
                        Logger.Info($"install probe: package main={(package?.Main?.Major?.Version ?? "null")}");
                        // CurrentGameId 必须显式给：空值会直接落到「游戏资源不存在」分支，看起来像 API 坏了。
                        var dialog = new Starward.Features.GameInstall.InstallGameDialog { CurrentGameId = gameId, XamlRoot = host.XamlRoot };
                        Logger.Info($"upstream probe: install dialog XamlRoot={host.XamlRoot is not null}");
                        var result = await dialog.ShowAsync();
                        Logger.Info($"upstream probe: install dialog closed with {result}");
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(ex, $"upstream probe: install dialog failed ({ex.Message})");
                    }
                };
                Logger.Info("upstream probe: install dialog probe armed");
                return;
            }
            if (Environment.GetEnvironmentVariable("STARWARD_PROBE_PAGE") == "acrylic")
            {
                // A/B 取证：同一张壁纸，左边 AcrylicBrush（与上游 CustomAcrylicBrush 同参数），右边纯 FallbackColor。
                // 用来分清「模糊没生效」与「背景本身是纯色、模糊看不出来」这两种完全不同的结论。
                host.Loaded += async (_, _) =>
                {
                    await Task.Delay(800);
                    var abRoot = new Microsoft.UI.Xaml.Controls.Grid();
                    // A checkerboard is the honest test: a crisp pattern outside the panel that turns into a smooth
                    // gradient inside it proves the backdrop is blurred, not merely tinted.
                    var checker = new Microsoft.UI.Xaml.Controls.Grid();
                    for (int cy = 0; cy < 14; cy++)
                    {
                        var line = new Microsoft.UI.Xaml.Controls.StackPanel
                        {
                            Orientation = Microsoft.UI.Xaml.Controls.Orientation.Horizontal,
                        };
                        for (int cx = 0; cx < 30; cx++)
                        {
                            line.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle
                            {
                                Width = 40,
                                Height = 40,
                                Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(
                                    (cx + cy) % 2 == 0 ? Microsoft.UI.Colors.Tomato : Microsoft.UI.Colors.SteelBlue),
                            });
                        }
                        checker.Children.Add(line);
                    }
                    abRoot.Children.Add(checker);

                    var acrylic = new Microsoft.UI.Xaml.Media.AcrylicBrush
                    {
                        FallbackColor = Windows.UI.Color.FromArgb(0xF5, 0x2C, 0x2C, 0x2C),
                        TintColor = Windows.UI.Color.FromArgb(0xFF, 0xF0, 0xF0, 0xF0),
                        TintOpacity = 0.6,
                    };
                    Logger.Info($"acrylic ab: brush alwaysUseFallback={acrylic.AlwaysUseFallback} tintOpacity={acrylic.TintOpacity} backgroundSource={acrylic.BackgroundSource}");

                    var row = new Microsoft.UI.Xaml.Controls.StackPanel
                    {
                        Orientation = Microsoft.UI.Xaml.Controls.Orientation.Horizontal,
                        HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Center,
                        VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment.Center,
                        Spacing = 32,
                    };
                    row.Children.Add(AcrylicSwatch(acrylic, "AcrylicBrush TintOpacity=0.6"));
                    row.Children.Add(AcrylicSwatch(
                        new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0xF5, 0x2C, 0x2C, 0x2C)),
                        "solid FallbackColor"));
                    abRoot.Children.Add(row);

                    host.Children.Clear();
                    host.Children.Add(abRoot);
                    Logger.Info("acrylic ab: panelled");
                };
                Logger.Info("upstream probe: acrylic ab armed");
                return;
            }

            bool launcherPage = Environment.GetEnvironmentVariable("STARWARD_PROBE_PAGE") == "launcher";
            Logger.Info($"upstream probe: navigating to {(launcherPage ? "GameLauncherPage" : "GameSettingPage")} with {gameId}");
            bool ok = launcherPage
                ? frame.Navigate(typeof(Starward.Features.GameLauncher.GameLauncherPage), gameId)
                : frame.Navigate(typeof(Starward.Features.GameSetting.GameSettingPage), gameId);
            Logger.Info($"upstream probe: navigate returned {ok}, content={frame.Content?.GetType().FullName ?? "null"}");
            if (frame.Content is Microsoft.UI.Xaml.UIElement probeHost)
            {
                probeHost.AddHandler(Microsoft.UI.Xaml.UIElement.PointerPressedEvent,
                    new Microsoft.UI.Xaml.Input.PointerEventHandler((_, e) =>
                        Logger.Info($"upstream probe: pointer pressed {e.GetCurrentPoint(null).Position}")), true);
                if (frame.Content is Starward.Features.GameLauncher.GameLauncherPage probeLauncherPage)
                {
                    var startButton = probeLauncherPage.FindName("Button_StartGame") as Starward.Features.GameLauncher.StartGameButton;
                    var command = startButton?.GameCommand;
                    Logger.Info($"upstream probe: start button={(startButton is null ? "null" : "found")} command={(command is null ? "null" : command.GetType().Name)} canExecute={(command?.CanExecute(null))}");
                    if (startButton is not null)
                    {
                        _ = Task.Run(async () =>
                        {
                            for (int i = 0; i < 6; i++)
                            {
                                await Task.Delay(1000);
                                var c = startButton.GameCommand;
                                var inner = startButton.FindName("Button_GameAction") as Microsoft.UI.Xaml.Controls.Button;
                                Logger.Info($"upstream probe: +{i + 1}s command={(c is null ? "null" : c.GetType().Name)} innerCommand={(inner?.Command is null ? "null" : inner.Command.GetType().Name)}");
                                if (i == 5 && Environment.GetEnvironmentVariable("STARWARD_PROBE_INVOKE") == "2")
                                {
                                    _ = Task.Run(async () =>
                                    {
                                        try
                                        {
                                            var svc = Starward.AppConfig.GetService<Starward.Features.GameLauncher.GameLauncherService>();
                                            Logger.Info("upstream probe: calling service StartGameAsync");
                                            var proc = await svc.StartGameAsync(probeLauncherPage.CurrentGameId!, "/home/qie2035/Games/hk4e_cn");
                                            Logger.Info($"upstream probe: service returned {(proc is null ? "null" : proc.ProcessName + " pid=" + proc.Id)}");
                                        }
                                        catch (Exception ex)
                                        {
                                            Logger.Info($"upstream probe: service threw {ex.GetType().Name}: {ex.Message}");
                                        }
                                    });
                                }
                                if (i == 5 && Environment.GetEnvironmentVariable("STARWARD_PROBE_INVOKE") == "1")
                                {
                                    Logger.Info($"upstream probe: invoking start command, state={probeLauncherPage.GameState}");
                                    probeLauncherPage.DispatcherQueue.TryEnqueue(() => c?.Execute(null));
                                }
                            }
                        });
                    }
                }
                probeHost.AddHandler(Microsoft.UI.Xaml.UIElement.TappedEvent,
                    new Microsoft.UI.Xaml.Input.TappedEventHandler((_, e) =>
                        Logger.Info($"upstream probe: tapped {e.GetPosition(null)}")), true);
            }
            for (int i = 0; i < 6; i++)
            {
                await Task.Delay(2000);
                if (frame.Content is Starward.Features.GameLauncher.GameLauncherPage launcher)
                {
                    // The launcher's whole UI is one state machine; log the state and the action text it produced.
                    var state = typeof(Starward.Features.GameLauncher.GameLauncherPage)
                        .GetProperty("GameState")?.GetValue(launcher);
                    var text = typeof(Starward.Features.GameLauncher.GameLauncherPage)
                        .GetProperty("GameInstallPath")?.GetValue(launcher);
                    if (i == 2)
                    {
                        DumpTextBlocks(launcher);
                        DumpBackground();
                        DumpImages(launcher, "launcher");
                    }
                    if (i == 5)
                    {
                        DumpImages(launcher, "launcher+10s");
                    }
                    Logger.Info($"upstream probe: launcher state={state} installPath={text} " +
                        $"langStartGame='{Starward.Language.Lang.LauncherPage_StartGame}' langInstall='{Starward.Language.Lang.LauncherPage_InstallGame}'");
                }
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
        // STARWARD_PROBE_INSTALL points the launcher at a real client; without it the probe seeds a throwaway
        // folder (config.ini plus an empty exe) so the page takes the installed branch without touching real data.
        string? realInstall = Environment.GetEnvironmentVariable("STARWARD_PROBE_INSTALL");
        string installPath = realInstall ?? Path.Combine(Starward.AppConfig.UserDataFolder!, "probe-game", "hk4e_cn");
        if (realInstall is null)
        {
            Directory.CreateDirectory(installPath);
            File.WriteAllText(Path.Combine(installPath, "config.ini"), """
                [General]
                channel=1
                sub_channel=0
                cps=mihoyo
                game_version=5.2.0
                """);
            // A stub executable so the launcher takes the "installed" branch instead of the gear button;
            // nothing is executed, the file only has to exist for IsGameExeExistsAsync.
            File.WriteAllText(Path.Combine(installPath, "YuanShen.exe"), "");
        }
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

    /// <summary>
    /// Spike only: walk the visual tree and report every TextBlock, so a missing label can be told apart from a
    /// label rendered in the background colour.
    /// </summary>
    /// Pulls the resource graph declared by upstream App.xaml into the head application.
    /// The head owns the only instantiated Application, so converters, brushes and styles upstream App.xaml
    /// declares would otherwise never be resolvable. Remove once the head hands the process to upstream Starward.App.
    /// </summary>
    private static void MergeUpstreamResources()
    {
#if UPSTREAM_SPIKE
        try
        {
            if (Environment.GetEnvironmentVariable("STARWARD_PROBE_MERGE") == "0")
            {
                Logger.Info("upstream resources merge skipped (STARWARD_PROBE_MERGE=0)");
                return;
            }

            var upstream = new Starward.App();
            var target = Current.Resources;
            // Only the flat keys travel: upstream's own merged dictionaries (its XamlControlsResources and the
            // per-feature style dictionaries) would otherwise outrank the head's theme dictionary and repaint the
            // whole shell. Feature dictionaries are already reachable through their own page-level Source lookups.
            foreach (var key in upstream.Resources.Keys)
            {
                if (!target.ContainsKey(key))
                {
                    target[key] = upstream.Resources[key];
                }
            }
            Logger.Info($"upstream resources merged: keys={target.Count} " +
                $"converter={(target.TryGetValue("BoolToVisibilityReversedConverter", out var c) ? c?.GetType().Name : "missing")}");
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "upstream resources merge failed");
        }
#endif
    }

    /// <summary>
    /// Spike only: report the background layer's state, so "black page" can be told apart from "no image source".
    /// </summary>
    private static void DumpBackground()
    {
        try
        {
            var bg = Starward.Features.Background.AppBackground.Current;
            var source = bg.BackgroundImageSource as Microsoft.UI.Xaml.Media.Imaging.BitmapImage;
            Logger.Info($"background: game={bg.CurrentGameId} source={source?.UriSource ?? (object?)bg.BackgroundImageSource?.GetType().Name} " +
                $"isVideo={bg.IsVideoPlaying} canvases={bg.GameBackgrounds?.Count}");
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "background: state dump failed");
        }
    }


    /// <summary>
    /// Collects the distinct non empty labels a page shows, up to a dozen of them. Rendering success and
    /// data presence are different questions; this answers the second one without dumping the whole tree.
    /// </summary>
    private static string SummarizeTexts(Microsoft.UI.Xaml.DependencyObject root)
    {
        var texts = new System.Collections.Generic.List<string>();
        void Walk(Microsoft.UI.Xaml.DependencyObject node, int depth)
        {
            if (depth > 24 || texts.Count >= 12) { return; }
            int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++)
            {
                var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i);
                if (child is Microsoft.UI.Xaml.Controls.TextBlock tb && !string.IsNullOrWhiteSpace(tb.Text) && tb.ActualWidth > 0)
                {
                    var text = tb.Text.Trim();
                    if (!texts.Contains(text)) { texts.Add(text); }
                }
                Walk(child, depth + 1);
            }
        }
        Walk(root, 0);
        return "[" + string.Join(" | ", texts) + "]";
    }

    /// <summary>
    /// Logs every image-bearing element with the three things that decide whether it is visible: the source it
    /// resolved to, the size layout gave it, and the opacity its template set. Template parts start at opacity 0
    /// and are revealed by a visual state, so a state that was never applied looks exactly like a missing image.
    /// </summary>
    /// <summary>
    /// Spike only: one A/B swatch for the acrylic probe — same size, same label, brush chosen by the caller.
    /// </summary>
    private static Microsoft.UI.Xaml.Controls.Border AcrylicSwatch(Microsoft.UI.Xaml.Media.Brush brush, string label)
    {
        var border = new Microsoft.UI.Xaml.Controls.Border
        {
            Width = 240,
            Height = 320,
            CornerRadius = new Microsoft.UI.Xaml.CornerRadius(12),
            Background = brush,
        };
        border.Child = new Microsoft.UI.Xaml.Controls.TextBlock
        {
            Text = label,
            Margin = new Microsoft.UI.Xaml.Thickness(12),
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White),
        };
        return border;
    }

    private static void DumpImages(Microsoft.UI.Xaml.DependencyObject root, string tag)
    {
        int plain = 0, exCount = 0, hidden = 0;

        void Report(Microsoft.UI.Xaml.Controls.Image image, string owner)
        {
            string source = image.Source switch
            {
                null => "null",
                Microsoft.UI.Xaml.Media.Imaging.BitmapImage bitmap when bitmap.UriSource is not null => bitmap.UriSource.ToString(),
                var other => other.GetType().Name,
            };
            if (image.Opacity < 0.05 || image.Visibility != Microsoft.UI.Xaml.Visibility.Visible) { hidden++; }
            string pixels = image.Source is Microsoft.UI.Xaml.Media.Imaging.BitmapImage bmp
                ? $" pixels={bmp.PixelWidth}x{bmp.PixelHeight}" : "";
            Logger.Info($"image[{tag}] owner={owner} src={source} size={image.ActualWidth:F0}x{image.ActualHeight:F0} " +
                $"opacity={image.Opacity:F2} vis={image.Visibility} stretch={image.Stretch}{pixels}");
        }

        void Walk(Microsoft.UI.Xaml.DependencyObject node, int depth)
        {
            if (depth > 24) { return; }
            int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++)
            {
                var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i);
                if (child is Microsoft.UI.Xaml.Controls.Image plainImage)
                {
                    plain++;
                    Report(plainImage, "Image");
                }
                if (child is Scighost.WinUI.ImageEx.ImageEx ex)
                {
                    exCount++;
                    string state = "none";
                    if (Microsoft.UI.Xaml.VisualStateManager.GetVisualStateGroups(ex) is { Count: > 0 } groups)
                    {
                        var group = groups[0];
                        state = group.CurrentState?.Name ?? "(no current state)";
                    }
                    Logger.Info($"image[{tag}] ImageEx src={ex.Source} size={ex.ActualWidth:F0}x{ex.ActualHeight:F0} " +
                        $"want={ex.Width}x{ex.Height} vis={ex.Visibility} state={state}");
                    // The template part is the only thing that paints; report it even when the control looks fine.
                    int inner = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(ex);
                    for (int j = 0; j < inner; j++)
                    {
                        var part = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(ex, j);
                        if (part is Microsoft.UI.Xaml.Controls.Image templateImage) { Report(templateImage, "ImageEx>Image"); }
                    }
                }
                Walk(child, depth + 1);
            }
        }

        Walk(root, 0);
        Logger.Info($"image[{tag}] total plain={plain} imageEx={exCount} not-painted={hidden}");
    }

    private static void DumpTextBlocks(Microsoft.UI.Xaml.DependencyObject root)
    {
        void Walk(Microsoft.UI.Xaml.DependencyObject node, int depth)
        {
            if (depth > 24) { return; }
            int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < count; i++)
            {
                var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i);
                if (child is Starward.Features.GameLauncher.StartGameButton button)
                {
                    Logger.Info($"startgamebutton state={button.GameState} installing={button.GameStateIsInstalling} " +
                        $"text='{button.StartGameButtonText}' size={button.ActualWidth:F0}x{button.ActualHeight:F0}");
                }
                if (child is Microsoft.UI.Xaml.Controls.TextBlock tb && !string.IsNullOrEmpty(tb.Text))
                {
                    Logger.Info($"textblock '{tb.Text}' size={tb.ActualWidth:F1}x{tb.ActualHeight:F1} " +
                        $"vis={tb.Visibility} opacity={tb.Opacity:F2} fg={tb.Foreground}");
                }
                Walk(child, depth + 1);
            }
        }
        Walk(root, 0);
    }
#endif
}
