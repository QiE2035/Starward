using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Windowing;
using Starward.Linux.Settings;
using Starward.Core;
using Starward.LinuxApp.Pages;

namespace Starward.LinuxApp;

public sealed partial class MainWindow : Window
{
    private readonly AppSettings _settings = new();

    public MainWindow()
    {
        InitializeComponent();
        AppWindow.Closing += OnAppWindowClosing;
        Nav.SelectedItem = Nav.MenuItems[0];
        Type initial = Environment.GetEnvironmentVariable("STARWARD_PROBE") switch
        {
            "webview" => typeof(WebViewProbePage),
            "hyplogin" => typeof(HypLoginPage),
            "cloud" => typeof(LauncherPage),
            "media" => typeof(MediaProbePage),
            "environment" => typeof(EnvironmentPage),
            "selfquery" => typeof(SelfQueryPage),
            "record" => typeof(GameRecordPage),
            "window" => typeof(LauncherPage),
            "window-webview" => typeof(LauncherPage),
            "settings" => typeof(SettingsPage),
            "notices" => typeof(NoticesPage),
            "installinfo" => typeof(LauncherPage),
            "graphics" => typeof(LauncherPage),
            "install" => typeof(LauncherPage),
            _ => typeof(LauncherPage),
        };
        ContentFrame.Navigate(initial);

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "hyplogin")
        {
            // Probe hook: hand the page a callback URL so the handover path can be captured without an account.
            DispatcherQueue.TryEnqueue(async () =>
            {
                await System.Threading.Tasks.Task.Delay(3000);
                if (ContentFrame.Content is HypLoginPage page)
                {
                    string? callback = Environment.GetEnvironmentVariable("STARWARD_PROBE_CALLBACK");
                    if (!string.IsNullOrEmpty(callback))
                    {
                        page.ProbeCallback(callback);
                    }
                }
            });
        }

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "record")
        {
            // Probe hook: type a cookie from the environment so the record path can be captured headlessly.
            DispatcherQueue.TryEnqueue(async () =>
            {
                await System.Threading.Tasks.Task.Delay(1500);
                if (ContentFrame.Content is GameRecordPage page)
                {
                    page.ProbeRoles(Environment.GetEnvironmentVariable("STARWARD_PROBE_COOKIE") ?? string.Empty);
                    if (Environment.GetEnvironmentVariable("STARWARD_PROBE_BOARDS") == "1")
                    {
                        await System.Threading.Tasks.Task.Delay(600);
                        page.ProbeBoards();
                    }
                }
            });
        }

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "cloud"
            && Environment.GetEnvironmentVariable("STARWARD_PROBE_CLOUD") is { Length: > 0 })
        {
            DispatcherQueue.TryEnqueue(async () =>
            {
                await System.Threading.Tasks.Task.Delay(2500);
                // The page needs a game in hand; the probe supplies one the way the launcher does.
                ContentFrame.Navigate(typeof(LauncherPage), new GameBiz(GameBiz.hk4e_cn));
                await System.Threading.Tasks.Task.Delay(800);
                if (ContentFrame.Content is LauncherPage launcher)
                {
                    launcher.ProbeCloud();
                }
            });
        }

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "window-webview")
        {
            // Probe hook: prove a WebView renders inside a secondary window, not only in the main one.
            DispatcherQueue.TryEnqueue(async () =>
            {
                await System.Threading.Tasks.Task.Delay(2500);
                SecondaryWindow.Open(typeof(HypLoginPage), null, "Starward · 登录");
            });
        }

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "install")
        {
            // Probe hook: run a real install through the upstream pipeline into a scratch directory.
            DispatcherQueue.TryEnqueue(async () =>
            {
                await System.Threading.Tasks.Task.Delay(2500);
                if (ContentFrame.Content is LauncherPage launcher)
                {
                    launcher.ProbeUninstall();
                    launcher.ProbeInstall();
                    await System.Threading.Tasks.Task.Delay(12000);
                    launcher.ScrollToBottom();
                }
            });
        }

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "graphics")
        {
            DispatcherQueue.TryEnqueue(async () =>
            {
                await System.Threading.Tasks.Task.Delay(2500);
                if (ContentFrame.Content is LauncherPage launcher)
                {
                    if (Environment.GetEnvironmentVariable("STARWARD_PROBE_RES") is { Length: > 0 } spec)
                    {
                        launcher.ProbeApplyResolution(spec);
                    }
                    launcher.ScrollToBottom();
                }
            });
        }

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "gacha")
        {
            // Probe hook: import whatever STARWARD_PROBE_UIGF points at, then let the page settle for capture.
            DispatcherQueue.TryEnqueue(async () =>
            {
                await System.Threading.Tasks.Task.Delay(2000);
                // The page keys everything off the selected game, so the probe picks one like the launcher does.
                ContentFrame.Navigate(typeof(GachaPage), new GameBiz(GameBiz.hk4e_cn));
                await System.Threading.Tasks.Task.Delay(500);
                if (ContentFrame.Content is GachaPage page)
                {
                    page.ProbeImport(Environment.GetEnvironmentVariable("STARWARD_PROBE_UIGF") ?? string.Empty);
                    await System.Threading.Tasks.Task.Delay(800);
                    if (Environment.GetEnvironmentVariable("STARWARD_PROBE_TREND") is { Length: > 0 })
                    {
                        page.ProbeTrend();
                    }
                    if (Environment.GetEnvironmentVariable("STARWARD_PROBE_PITY") is { Length: > 0 })
                    {
                        page.ProbePity();
                        await System.Threading.Tasks.Task.Delay(300);
                        await page.ScrollToBottomAsync();
                    }
                    await System.Threading.Tasks.Task.Delay(500);
                    string? export = Environment.GetEnvironmentVariable("STARWARD_PROBE_EXPORT");
                    if (!string.IsNullOrEmpty(export))
                    {
                        page.ProbeExport(export);
                    }
                    string? sync = Environment.GetEnvironmentVariable("STARWARD_PROBE_SYNC");
                    if (!string.IsNullOrEmpty(sync))
                    {
                        page.ProbeSyncFromCache(sync);
                    }
                }
            });
        }

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "settings"
            && Environment.GetEnvironmentVariable("STARWARD_PROBE_AUTOSTART") is { Length: > 0 } autostart)
        {
            // Probe hook: write or remove the autostart entry so the file can be checked from the shell,
            // which is the only way to see it without clicking a checkbox.
            DispatcherQueue.TryEnqueue(async () =>
            {
                await System.Threading.Tasks.Task.Delay(1500);
                if (ContentFrame.Content is SettingsPage page)
                {
                    page.ProbeAutostart(autostart == "1");
                }
            });
        }

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "installinfo")
        {
            // Probe hook: ask for install metadata without a pointer, so the numbers can be captured.
            DispatcherQueue.TryEnqueue(async () =>
            {
                await System.Threading.Tasks.Task.Delay(2500);
                if (ContentFrame.Content is LauncherPage page)
                {
                    await page.ProbeInstallInfoAsync();
                    await System.Threading.Tasks.Task.Delay(600);
                    page.ProbeScrollToInstallInfo();
                }
            });
        }

        if (Environment.GetEnvironmentVariable("STARWARD_PROBE") == "window")
        {
            // Probe hook: open the second window automatically so the multi-window path can be checked
            // without a pointer.
            DispatcherQueue.TryEnqueue(async () =>
            {
                await System.Threading.Tasks.Task.Delay(2500);
                SecondaryWindow.Open(typeof(LauncherPage), new Starward.Core.GameBiz(Starward.Core.GameBiz.hk4e_cn), "Starward · 原神");
            });
        }
    }

    /// <summary>
    /// Bring the window forward and show the page registered under <paramref name="tag"/>; used by the tray menu.
    /// </summary>
    public void NavigateTo(string tag)
    {
        AppWindow.Show();
        Activate();

        foreach (object entry in Nav.MenuItems)
        {
            if (entry is NavigationViewItem { Tag: string entryTag } && entryTag == tag)
            {
                Nav.SelectedItem = entry;
                return;
            }
        }
    }


    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem { Tag: string tag })
        {
            return;
        }

        var page = tag switch
        {
            "gacha" => typeof(GachaPage),
            "record" => typeof(GameRecordPage),
            "environment" => typeof(EnvironmentPage),
            "selfquery" => typeof(SelfQueryPage),
            "window" => typeof(LauncherPage),
            "window-webview" => typeof(LauncherPage),
            "settings" => typeof(SettingsPage),
            "notices" => typeof(NoticesPage),
            "installinfo" => typeof(LauncherPage),
            "graphics" => typeof(LauncherPage),
            "install" => typeof(LauncherPage),
            _ => typeof(LauncherPage),
        };

        if (ContentFrame.CurrentSourcePageType != page)
        {
            ContentFrame.Navigate(page);
        }
    }

    /// <summary>
    /// Honour the close preference: with a live tray item the window can go away while the process
    /// keeps running. Without a tray nothing could bring it back, so the close is allowed through.
    /// </summary>
    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (App.TrayRegistered && _settings.CloseWindow == CloseWindowOption.MinimizeToTray)
        {
            args.Cancel = true;
            sender.Hide();
        }
    }
}
