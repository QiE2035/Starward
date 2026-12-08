// WebView capability re-test.
//
// Responsible for: re-measuring the two WebView capability rows in `docs/linux-port/status.md` §2 after the
//                  fork-built `Uno.UI.WebView.X11.dll` incident, which invalidated every earlier WebView
//                  observation. Two modes:
//                    cutscene -> the upstream `CutsceneResourceWindow` (GameInstall area, no login involved);
//                    local    -> a bare `WebView2` on a generated page (Chinese text + JS), provider only.
// Not responsible for: the app bootstrap, seeding the probe game (App.xaml.cs owns the normal probe), or any
//                  login-related surface — account login stays frozen per R8.1/R8.5.
// Update when: the WebView provider is replaced, or the cutscene page url changes.
#if UPSTREAM_SPIKE

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Core;
using Starward.Core.HoYoPlay;
using Starward.Linux;
using Starward.Features.GameInstall;
using Starward.Features.GameSelector;
using Starward.GameInstall;
using Microsoft.Web.WebView2.Core;
using Starward.Linux.Web;

namespace Starward.LinuxApp.Probes;

internal static class WebViewRetestProbe
{

    /// <summary>Runs one WebView re-test mode; <c>cutscene</c> also needs a real install directory.</summary>
    public static async Task RunAsync(string mode)
    {
        if (mode == "local")
        {
            await RunLocalAsync();
        }
        else if (mode == "filter")
        {
            await RunFilterAsync();
        }
        else
        {
            await RunCutsceneAsync();
        }
    }


    /// <summary>Provider-only check: a generated page with Chinese text and a JS timer, in a bare WebView.</summary>
    private static async Task RunLocalAsync()
    {
        string root = Path.Combine(Path.GetTempPath(), "starward-webview-retest");
        Directory.CreateDirectory(root);
        await File.WriteAllTextAsync(Path.Combine(root, "index.html"), """
            <!doctype html><html><head><meta charset="utf-8"><title>retest</title></head>
            <body style="background:#102030;color:#fff;font:28px sans-serif;padding:40px">
            <div>中文渲染检查：星穹铁道 · 绝区零 · 崩坏3</div>
            <div id="t">js pending</div>
            <script>let n=0;setInterval(()=>{document.getElementById('t').textContent='js ok, tick '+ (++n);},500);</script>
            </body></html>
            """);
        await using LocalContentHost host = LocalContentHost.Start(root);
        var webview = new Microsoft.UI.Xaml.Controls.WebView2 { Visibility = Visibility.Visible };
        var window = new Window { Content = webview, Title = "Starward webview local" };
        window.Activate();
        await webview.EnsureCoreWebView2Async();
        webview.CoreWebView2.Navigate(host.BaseAddress + "index.html");
        Logger.Info($"webview retest: local navigate {host.BaseAddress}index.html");
        for (int i = 0; i < 6; i++)
        {
            await Task.Delay(2000);
            Logger.Info($"webview retest: local t={i} alive");
        }
    }


    /// <summary>Isolates the request-filter interop: bare WebView, the cutscene page, one filter and one handler.</summary>
    private static async Task RunFilterAsync()
    {
        var webview = new Microsoft.UI.Xaml.Controls.WebView2 { Visibility = Visibility.Visible };
        var window = new Window { Content = webview, Title = "Starward webview filter" };
        window.Activate();
        await webview.EnsureCoreWebView2Async();
        webview.CoreWebView2.WebResourceRequested += (_, e) =>
        {
            Logger.Info($"webview retest: filter saw {e.Request.Uri}");
        };
        webview.CoreWebView2.AddWebResourceRequestedFilter("https://starward.local/*", CoreWebView2WebResourceContext.All);
        string url = Environment.GetEnvironmentVariable("STARWARD_PROBE_URL")
            ?? "https://starward-static.scighost.com/game-assets/genshin/cutscene/index.html?version=CNRELWin7.2.0&lang=zh-cn";
        webview.CoreWebView2.Navigate(url);
        Logger.Info($"webview retest: filter navigate {url}");
        for (int i = 0; i < 8; i++)
        {
            await Task.Delay(2000);
            Logger.Info($"webview retest: filter t={i} alive");
        }
    }


    /// <summary>Upstream consumer check: the cutscene resource window loads its page over the real network.</summary>
    private static async Task RunCutsceneAsync()
    {
        Starward.Linux.Platform.AppDataLayout.EnsureSeeded();
        Starward.AppConfig.CheckEnviroment();
        GameId gameId = GameId.FromGameBiz(GameBiz.hk4e_cn);
        string install = Environment.GetEnvironmentVariable("STARWARD_PROBE_INSTALL") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Games", "hk4e_cn");
        GameEntryService.SetInstallPath(gameId, "hyp_cn", install, false);
        Logger.Info($"webview retest: install={install} exists={Directory.Exists(install)}");

        // The window asks HoYoPlay for the game branch, which is only known once the launcher-client map exists;
        // without it the branch is null and the page url loses its version tag.
        var hoyo = Starward.AppConfig.GetService<HoYoPlayService>();
        await hoyo.UpdateLauncherClientMapAsync(LauncherConfigModel.GetEnabled().Select(static x => x.ToLauncherConfig()));
        var branch = await hoyo.GetGameBranchAsync(gameId, default);
        Logger.Info($"webview retest: branch main={branch?.Main?.Tag ?? "null"}");

        CutsceneResourceWindow? window = null;
        try
        {
            window = new CutsceneResourceWindow { CurrentGameId = gameId };
            Logger.Info("webview retest: cutscene window constructed");
            window.Activate();
            Logger.Info("webview retest: cutscene window activated");
        }
        catch (Exception ex)
        {
            // The window's own logging goes through AppConfig.GetLogger, which prints nothing on Linux.
            Logger.Error(ex, "webview retest: cutscene window failed");
        }
        for (int i = 0; i < 8; i++)
        {
            await Task.Delay(2000);
            Logger.Info($"webview retest: cutscene t={i} alive");
        }
    }

}

#endif
