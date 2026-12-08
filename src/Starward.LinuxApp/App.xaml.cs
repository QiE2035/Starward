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
        else if (probe == "hyp-login")
        {
            _ = ShowHypLoginProbeAsync();
        }
        else if (probe == "webview-min")
        {
            _ = ShowMinimalWebViewProbeAsync();
        }
        else if (probe == "upstream-main" || upstreamShell)
        {
            _ = ShowUpstreamMainWindowAsync();
        }
#endif
    }

    /// <summary>
    /// Loads a two-element page in a bare WebView2 control and keeps reporting for twenty seconds.
    /// This is the control case for the login page's abort: if a trivial page also dies, the host is at fault,
    /// not the page.
    /// </summary>
    private async Task ShowMinimalWebViewProbeAsync()
    {
        try
        {
            string root = Path.Combine(Path.GetTempPath(), "starward-webview-min");
            Directory.CreateDirectory(root);
            string mode = Environment.GetEnvironmentVariable("STARWARD_MIN_MODE") ?? "plain";
            if (mode == "css")
            {
                // The login bundle's stylesheets, and nothing else: tells whether plain CSS in WebKitGTK is enough
                // to trip the abort.
                string bundle = Path.Combine(AppContext.BaseDirectory, "Assets", "Web", "hyp_cn");
                foreach (string css in Directory.GetFiles(bundle, "*.css"))
                {
                    File.Copy(css, Path.Combine(root, Path.GetFileName(css)), true);
                }
                var links = string.Join("\n", Directory.GetFiles(bundle, "*.css")
                    .Select(x => $"<link rel=\"stylesheet\" href=\"{Path.GetFileName(x)}\">"));
                await File.WriteAllTextAsync(Path.Combine(root, "index.html"),
                    $"<!doctype html><html><head><meta charset=\"utf-8\"><title>css</title>{links}</head>" +
                    "<body><div class=\"mhy-game-list\"><div class=\"mhy-game-item\">css only</div></div></body></html>");
                Logger.Info($"webview min: css mode with {links.Length} bytes of links");
            }
            else if (mode == "bundle")
            {
                // The real bundle, served without the API proxy: page markup, CSS and fonts are the same, but
                // every API call fails cross-origin. Separates "the page itself" from "the proxy plus answers".
                string bundle = Path.Combine(AppContext.BaseDirectory, "Assets", "Web", "hyp_cn");
                foreach (string file in Directory.GetFiles(bundle))
                {
                    File.Copy(file, Path.Combine(root, Path.GetFileName(file)), true);
                }
                Logger.Info($"webview min: bundle mode with {Directory.GetFiles(root).Length} files");
            }
            else if (mode == "post")
            {
                // Same trivial page plus the WebView2 bridge: isolates whether the script-message path itself
                // corrupts the process (the login page dies shortly after its first bridge messages).
                await File.WriteAllTextAsync(Path.Combine(root, "index.html"), """
                    <!doctype html><html><head><meta charset="utf-8"><title>post</title></head>
                    <body style="background:#123;color:#fff;font:24px sans-serif">
                    <div id="t">posting</div>
                    <script>
                    let n=0;
                    setInterval(() => {
                        n++;
                        document.getElementById('t').textContent = 'post ' + n;
                        const pad = 'x'.repeat(300 * 1024);
                        window.chrome?.webview?.postMessage(JSON.stringify({ kind: 'listen', name: 'tick', n, pad }));
                    }, 500);
                    </script></body></html>
                    """);
                Logger.Info("webview min: post mode");
            }
            else
            await File.WriteAllTextAsync(Path.Combine(root, "index.html"), """
                <!doctype html><html><head><meta charset="utf-8"><title>min</title></head>
                <body style="background:#123;color:#fff;font:24px sans-serif">
                <div id="t">minimal page</div>
                <script>let n=0;setInterval(()=>{document.getElementById('t').textContent='tick '+ (++n);},1000);</script>
                </body></html>
                """);

            if (mode == "inject")
            {
                // Trivial page plus a document-start user script, sized by STARWARD_MIN_INJECT bytes: tests
                // whether the injection path itself is what corrupts the stack.
                await File.WriteAllTextAsync(Path.Combine(root, "index.html"),
                    "<!doctype html><html><head><meta charset='utf-8'><title>inject</title></head>" +
                    "<body style='background:#123;color:#fff;font:24px sans-serif'><div id=t>inject</div>" +
                    "<script>let n=0;setInterval(()=>{document.getElementById('t').textContent='tick '+(++n);},250)</script></body></html>");
                using var injectHost = Starward.Linux.Web.LocalContentHost.Start(root);
                int size = int.TryParse(Environment.GetEnvironmentVariable("STARWARD_MIN_INJECT"), out int sz) ? sz : 40000;
                string script = "window.__pad = '" + new string('x', size) + "';";
                var iv = new Microsoft.UI.Xaml.Controls.WebView2 { Visibility = Microsoft.UI.Xaml.Visibility.Visible };
                var iw = new Microsoft.UI.Xaml.Window { Content = iv, Title = "Starward inject" };
                iw.Activate();
                await iv.EnsureCoreWebView2Async();
                await iv.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(script);
                iv.CoreWebView2.Navigate(injectHost.BaseAddress + "index.html");
                Logger.Info($"webview min: inject navigate with {size} byte script");
                for (int i = 0; i < 10; i++)
                {
                    await Task.Delay(2000);
                    Logger.Info($"webview min: t={i} alive");
                }
                Logger.Info("webview min: inject survived");
                return;
            }

            if (mode == "bundleproxy")
            {
                // The real bundle served and answered by our proxy, in a bare WebView: no JsScript, no
                // HypLoginWindow. Isolates our injected page script from the server side.
                string bundleDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Web", "hyp_cn");
                await using var proxy = Starward.Linux.Web.HypLoginProxy.Start(bundleDir);
                var bv = new Microsoft.UI.Xaml.Controls.WebView2 { Visibility = Microsoft.UI.Xaml.Visibility.Visible };
                var bw = new Microsoft.UI.Xaml.Window { Content = bv, Title = "Starward bundleproxy" };
                bw.Activate();
                await bv.EnsureCoreWebView2Async();
                bv.CoreWebView2.Navigate(proxy.BaseAddress + "index.html");
                Logger.Info($"webview min: bundleproxy navigate {proxy.BaseAddress}index.html");
                for (int i = 0; i < 10; i++)
                {
                    await Task.Delay(2000);
                    Logger.Info($"webview min: t={i} alive");
                }
                Logger.Info("webview min: bundleproxy survived");
                return;
            }

            if (mode == "proxymin")
            {
                // Trivial HTML served through our proxy into a WebView: no login bundle involved.
                await File.WriteAllTextAsync(Path.Combine(root, "index.html"),
                    "<!doctype html><html><head><meta charset='utf-8'><title>proxymin</title></head>" +
                    "<body style='background:#123;color:#fff;font:24px sans-serif'><div id=t>proxymin</div>" +
                    "<script>let n=0;setInterval(()=>{document.getElementById('t').textContent='tick '+(++n);}," +
                    "250);Promise.all(Array.from({length:__N__},()=>fetch('/hyp/hyp-connect/api/getGames?launcher_id=x').then(r=>r.status)))}" +
                    "</script></body></html>");
                if (Environment.GetEnvironmentVariable("STARWARD_MIN_BIG") is "1")
                {
                    // Copy the bundle's big scripts, then fetch them repeatedly: tests large response bodies
                    // through the listener while WebKit is reading them.
                    string bundleDir = Path.Combine(AppContext.BaseDirectory, "Assets", "Web", "hyp_cn");
                    foreach (string js in Directory.GetFiles(bundleDir, "*.js"))
                    {
                        File.Copy(js, Path.Combine(root, Path.GetFileName(js)), true);
                    }
                    string biggest = Directory.GetFiles(root, "*.js")
                        .OrderByDescending(static x => new FileInfo(x).Length)
                        .Select(Path.GetFileName)
                        .First()!;
                    await File.WriteAllTextAsync(Path.Combine(root, "index.html"),
                        "<!doctype html><html><head><meta charset='utf-8'><title>big</title></head>" +
                        "<body style='background:#123;color:#fff;font:24px sans-serif'><div id=t>big</div>" +
                        $"<script>let n=0;setInterval(()=>{{document.getElementById('t').textContent='tick '+(++n);}},250);" +
                        $"Promise.all(Array.from({{length:40}},()=>fetch('/{biggest}').then(r=>r.arrayBuffer())));" +
                        "</script></body></html>");
                    Logger.Info($"webview min: big mode fetching {biggest} x40");
                }
                await using var proxy = Starward.Linux.Web.HypLoginProxy.Start(root);
                int fetches = int.TryParse(Environment.GetEnvironmentVariable("STARWARD_MIN_FETCH"), out int f) ? f : 20;
                await File.WriteAllTextAsync(Path.Combine(root, "index.html"),
                    (await File.ReadAllTextAsync(Path.Combine(root, "index.html"))).Replace("__N__", fetches.ToString()));
                Logger.Info($"webview min: proxymin with {fetches} fetches");
                var pv = new Microsoft.UI.Xaml.Controls.WebView2 { Visibility = Microsoft.UI.Xaml.Visibility.Visible };
                var pw = new Microsoft.UI.Xaml.Window { Content = pv, Title = "Starward proxymin" };
                pw.Activate();
                await pv.EnsureCoreWebView2Async();
                pv.CoreWebView2.Navigate(proxy.BaseAddress + "index.html");
                Logger.Info($"webview min: proxymin navigate {proxy.BaseAddress}index.html");
                for (int i = 0; i < 10; i++)
                {
                    await Task.Delay(2000);
                    Logger.Info($"webview min: t={i} alive");
                }
                Logger.Info("webview min: proxymin survived");
                return;
            }

            if (mode == "proxy")
            {
                // Drives the login proxy with plain HTTP and no WebView at all: isolates whether the abort
                // comes from the listener path rather than from anything the page renders.
                string bundle = Path.Combine(AppContext.BaseDirectory, "Assets", "Web", "hyp_cn");
                await using var proxy = Starward.Linux.Web.HypLoginProxy.Start(bundle);
                using var client = new System.Net.Http.HttpClient();
                int failures = 0;
                for (int i = 0; i < 240; i++)
                {
                    try
                    {
                        using var resp = await client.GetAsync($"{proxy.BaseAddress}index.html");
                        _ = await resp.Content.ReadAsByteArrayAsync();
                        using var apiResp = await client.GetAsync($"{proxy.BaseAddress}getGames?launcher_id=jGHBHlcOq1");
                        _ = await apiResp.Content.ReadAsStringAsync();
                    }
                    catch (Exception ex)
                    {
                        failures++;
                        if (failures < 3)
                        {
                            Logger.Warn($"webview min: proxy request failed {ex.GetType().Name}");
                        }
                    }
                    if (i % 40 == 39)
                    {
                        Logger.Info($"webview min: proxy stress {i + 1}/240, failures={failures}");
                    }
                }
                Logger.Info($"webview min: proxy stress done, failures={failures}");
                return;
            }

            var host = Starward.Linux.Web.LocalContentHost.Start(root);
            Logger.Info($"webview min: serving {root} at {host.BaseAddress}");

            var webview = new Microsoft.UI.Xaml.Controls.WebView2 { Visibility = Microsoft.UI.Xaml.Visibility.Visible };
            var window = new Microsoft.UI.Xaml.Window { Content = webview, Title = "Starward webview min" };
            window.Activate();
            await webview.EnsureCoreWebView2Async();
            webview.CoreWebView2.Navigate(host.BaseAddress + "index.html");
            Logger.Info("webview min: navigate issued");

            for (int i = 0; i < 10; i++)
            {
                await Task.Delay(2000);
                Logger.Info($"webview min: t={i} alive");
            }
            Logger.Info("webview min: survived twenty seconds");
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "webview min probe failed");
        }
    }


    /// <summary>
    /// Opens the upstream login window on its loopback origin and records every request the page makes,
    /// so "does the login page work without WebView2's response replacement" has an answer with evidence.
    /// </summary>
    private async Task ShowHypLoginProbeAsync()
    {
        try
        {
            Starward.Linux.Platform.AppDataLayout.EnsureSeeded();
            Starward.AppConfig.CheckEnviroment();
            // The proxy only queues lines; draining them here keeps the logger on the UI thread.

            var window = new Starward.Features.Passport.HypLoginWindow
            {
                ServerRegion = Starward.Core.ServerRegion.miHoYo,
            };
            window.Activate();
            Logger.Info("hyp login probe: window activated");

            for (int i = 0; i < 10; i++)
            {
                await Task.Delay(2000);
                var root = window.Content as Microsoft.UI.Xaml.FrameworkElement;
                Logger.Info($"hyp login probe: t={i} content={window.Content?.GetType().Name} size={root?.ActualWidth}x{root?.ActualHeight} title={window.Title}");
                DumpHypVisualTree(window.Content as Microsoft.UI.Xaml.DependencyObject, 0);
                if (Environment.GetEnvironmentVariable("STARWARD_HYPLOGIN_TRACE") is "1")
                {
                    foreach (string line in Starward.Linux.Web.HypLoginProxy.DrainTrace())
                    {
                        Logger.Info($"hyp login page: {line}");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "hyp login probe failed");
        }
    }


    /// <summary>
    /// Walks the login window's tree and logs every element's name, size and visibility.
    /// The window can come up white with only the InfoBar painted, and this says which element is to blame.
    /// </summary>
    private static void DumpHypVisualTree(Microsoft.UI.Xaml.DependencyObject? node, int depth)
    {
        if (node is null || depth > 4)
        {
            return;
        }
        if (node is Microsoft.UI.Xaml.FrameworkElement fe)
        {
            string extra = node is Microsoft.UI.Xaml.Controls.WebView2 wv ? $" source={wv.Source}" : string.Empty;
            Logger.Info($"hyp tree {new string(' ', depth * 2)}{node.GetType().Name} name='{fe.Name}' " +
                $"size={fe.ActualWidth}x{fe.ActualHeight} vis={fe.Visibility}{extra}");
        }
        int count = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(node);
        for (int i = 0; i < count; i++)
        {
            DumpHypVisualTree(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(node, i), depth + 1);
        }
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
                    Logger.Info($"upstream main: t={i} root={root.GetType().Name} actual={root.ActualWidth}x{root.ActualHeight}");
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
